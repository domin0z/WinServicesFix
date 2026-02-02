namespace WinServicesFix.Core.Models;

public class ServiceChange
{
    public string ServiceName { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;

    public ServiceStartType CurrentStartType { get; set; }
    public ServiceStartType TargetStartType { get; set; }

    public bool CurrentlyRunning { get; set; }
    public bool? ShouldBeRunning { get; set; }

    public bool StartTypeChanged => CurrentStartType != TargetStartType;
    public bool RunStateNeedsChange => ShouldBeRunning.HasValue && CurrentlyRunning != ShouldBeRunning.Value;

    public bool Applied { get; set; }
    public bool Success { get; set; }
    public string? ErrorMessage { get; set; }
}
