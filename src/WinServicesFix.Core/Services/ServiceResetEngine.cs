using WinServicesFix.Core.Models;

namespace WinServicesFix.Core.Services;

public class ServiceResetEngine
{
    private readonly ServiceManager _serviceManager;
    private readonly TimeSpan _serviceTimeout = TimeSpan.FromSeconds(30);

    public event Action<string>? OnProgress;
    public event Action<ServiceChange>? OnServiceProcessed;

    public ServiceResetEngine(ServiceManager serviceManager)
    {
        _serviceManager = serviceManager;
    }

    public List<ServiceChange> AnalyzeServices(
        List<ServiceInfo> currentServices,
        ServiceDefaultsFile defaults,
        bool microsoftOnly = true)
    {
        var changes = new List<ServiceChange>();

        // Create lookup for current services
        var currentLookup = currentServices.ToDictionary(s => s.Name, StringComparer.OrdinalIgnoreCase);

        foreach (var defaultService in defaults.Services)
        {
            if (!currentLookup.TryGetValue(defaultService.Name, out var current))
                continue; // Service not installed on this system

            if (microsoftOnly && !current.IsMicrosoft)
                continue;

            // Check if change is needed
            bool startTypeChanged = current.StartType != defaultService.DefaultStartType;
            bool runStateChanged = defaultService.ShouldBeRunning.HasValue &&
                                   current.IsRunning != defaultService.ShouldBeRunning.Value;

            if (startTypeChanged || runStateChanged)
            {
                changes.Add(new ServiceChange
                {
                    ServiceName = defaultService.Name,
                    DisplayName = defaultService.DisplayName,
                    CurrentStartType = current.StartType,
                    TargetStartType = defaultService.DefaultStartType,
                    CurrentlyRunning = current.IsRunning,
                    ShouldBeRunning = defaultService.ShouldBeRunning
                });
            }
        }

        return changes;
    }

    public ChangeReport ApplyChanges(
        List<ServiceChange> changes,
        WindowsVersion windowsVersion,
        bool dryRun = false)
    {
        var report = new ChangeReport
        {
            WindowsVersion = windowsVersion.ToString(),
            DryRun = dryRun,
            Changes = changes
        };

        if (dryRun)
        {
            OnProgress?.Invoke("Dry run mode - no changes will be applied");
            return report;
        }

        int processed = 0;
        foreach (var change in changes)
        {
            processed++;
            OnProgress?.Invoke($"Processing {processed}/{changes.Count}: {change.DisplayName}");

            try
            {
                ApplySingleChange(change);
            }
            catch (Exception ex)
            {
                change.Applied = true;
                change.Success = false;
                change.ErrorMessage = ex.Message;
            }

            OnServiceProcessed?.Invoke(change);
        }

        OnProgress?.Invoke($"Completed: {report.SuccessfulChanges} successful, {report.FailedChanges} failed");

        return report;
    }

    private void ApplySingleChange(ServiceChange change)
    {
        change.Applied = true;
        var errors = new List<string>();

        // Change start type if needed
        if (change.StartTypeChanged)
        {
            if (!_serviceManager.SetServiceStartType(change.ServiceName, change.TargetStartType, out var error))
            {
                errors.Add($"Start type: {error}");
            }
        }

        // Change running state if needed
        if (change.RunStateNeedsChange)
        {
            if (change.ShouldBeRunning!.Value)
            {
                if (!_serviceManager.StartService(change.ServiceName, _serviceTimeout, out var error))
                {
                    errors.Add($"Start: {error}");
                }
            }
            else
            {
                if (!_serviceManager.StopService(change.ServiceName, _serviceTimeout, out var error))
                {
                    errors.Add($"Stop: {error}");
                }
            }
        }

        if (errors.Count > 0)
        {
            change.Success = false;
            change.ErrorMessage = string.Join("; ", errors);
        }
        else
        {
            change.Success = true;
        }
    }
}
