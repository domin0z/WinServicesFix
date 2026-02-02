using System.Runtime.InteropServices;
using System.ServiceProcess;
using Microsoft.Win32;
using WinServicesFix.Core.Models;

namespace WinServicesFix.Core.Services;

public class ServiceManager
{
    // P/Invoke for changing service start type (more reliable than WMI)
    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    private static extern IntPtr OpenSCManager(string? machineName, string? databaseName, uint dwAccess);

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    private static extern IntPtr OpenService(IntPtr hSCManager, string lpServiceName, uint dwDesiredAccess);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool ChangeServiceConfig(
        IntPtr hService,
        uint dwServiceType,
        uint dwStartType,
        uint dwErrorControl,
        string? lpBinaryPathName,
        string? lpLoadOrderGroup,
        IntPtr lpdwTagId,
        string? lpDependencies,
        string? lpServiceStartName,
        string? lpPassword,
        string? lpDisplayName);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool CloseServiceHandle(IntPtr hSCObject);

    private const uint SC_MANAGER_ALL_ACCESS = 0xF003F;
    private const uint SERVICE_CHANGE_CONFIG = 0x0002;
    private const uint SERVICE_QUERY_CONFIG = 0x0001;
    private const uint SERVICE_NO_CHANGE = 0xFFFFFFFF;

    public List<ServiceInfo> GetAllServices()
    {
        var services = new List<ServiceInfo>();

        foreach (var sc in ServiceController.GetServices())
        {
            try
            {
                var info = new ServiceInfo
                {
                    Name = sc.ServiceName,
                    DisplayName = sc.DisplayName,
                    StartType = GetStartType(sc.ServiceName),
                    IsRunning = sc.Status == ServiceControllerStatus.Running,
                    IsMicrosoft = IsMicrosoftService(sc.ServiceName)
                };

                services.Add(info);
            }
            catch
            {
                // Skip services we can't query
            }
            finally
            {
                sc.Dispose();
            }
        }

        return services.OrderBy(s => s.DisplayName).ToList();
    }

    public ServiceInfo? GetService(string serviceName)
    {
        try
        {
            using var sc = new ServiceController(serviceName);
            return new ServiceInfo
            {
                Name = sc.ServiceName,
                DisplayName = sc.DisplayName,
                StartType = GetStartType(sc.ServiceName),
                IsRunning = sc.Status == ServiceControllerStatus.Running,
                IsMicrosoft = IsMicrosoftService(sc.ServiceName)
            };
        }
        catch
        {
            return null;
        }
    }

    private ServiceStartType GetStartType(string serviceName)
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Services\{serviceName}");
            if (key != null)
            {
                var startValue = key.GetValue("Start");
                if (startValue is int start)
                {
                    // Check for delayed auto-start
                    if (start == 2) // Automatic
                    {
                        var delayedStart = key.GetValue("DelayedAutostart");
                        if (delayedStart is int delayed && delayed == 1)
                            return ServiceStartType.AutomaticDelayedStart;
                    }

                    return (ServiceStartType)start;
                }
            }
        }
        catch
        {
            // Fall through to default
        }

        return ServiceStartType.Manual;
    }

    public bool IsMicrosoftService(string serviceName)
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Services\{serviceName}");
            if (key != null)
            {
                var imagePath = key.GetValue("ImagePath") as string;
                if (!string.IsNullOrEmpty(imagePath))
                {
                    var lowerPath = imagePath.ToLowerInvariant();

                    // Check for common Microsoft service paths
                    if (lowerPath.Contains(@"\windows\") ||
                        lowerPath.Contains(@"\system32\") ||
                        lowerPath.Contains(@"\syswow64\") ||
                        lowerPath.Contains("svchost.exe") ||
                        lowerPath.StartsWith("system32") ||
                        lowerPath.StartsWith(@"%systemroot%"))
                    {
                        return true;
                    }
                }

                // Check Description for Microsoft
                var description = key.GetValue("Description") as string;
                if (!string.IsNullOrEmpty(description) &&
                    description.Contains("Microsoft", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }
        catch
        {
            // If we can't determine, assume not Microsoft
        }

        return false;
    }

    public bool SetServiceStartType(string serviceName, ServiceStartType startType, out string? errorMessage)
    {
        errorMessage = null;

        try
        {
            IntPtr scManager = OpenSCManager(null, null, SC_MANAGER_ALL_ACCESS);
            if (scManager == IntPtr.Zero)
            {
                errorMessage = $"Failed to open Service Control Manager. Error: {Marshal.GetLastWin32Error()}";
                return false;
            }

            try
            {
                IntPtr service = OpenService(scManager, serviceName, SERVICE_CHANGE_CONFIG | SERVICE_QUERY_CONFIG);
                if (service == IntPtr.Zero)
                {
                    errorMessage = $"Failed to open service '{serviceName}'. Error: {Marshal.GetLastWin32Error()}";
                    return false;
                }

                try
                {
                    uint winStartType = startType switch
                    {
                        ServiceStartType.Automatic => 2,
                        ServiceStartType.AutomaticDelayedStart => 2, // Set to auto, then set delayed flag
                        ServiceStartType.Manual => 3,
                        ServiceStartType.Disabled => 4,
                        _ => 3 // Default to manual
                    };

                    bool result = ChangeServiceConfig(
                        service,
                        SERVICE_NO_CHANGE,
                        winStartType,
                        SERVICE_NO_CHANGE,
                        null, null, IntPtr.Zero, null, null, null, null);

                    if (!result)
                    {
                        errorMessage = $"Failed to change service config. Error: {Marshal.GetLastWin32Error()}";
                        return false;
                    }

                    // Handle delayed auto-start via registry
                    if (startType == ServiceStartType.AutomaticDelayedStart || startType == ServiceStartType.Automatic)
                    {
                        SetDelayedAutoStart(serviceName, startType == ServiceStartType.AutomaticDelayedStart);
                    }

                    return true;
                }
                finally
                {
                    CloseServiceHandle(service);
                }
            }
            finally
            {
                CloseServiceHandle(scManager);
            }
        }
        catch (Exception ex)
        {
            errorMessage = ex.Message;
            return false;
        }
    }

    private static void SetDelayedAutoStart(string serviceName, bool delayed)
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(
                $@"SYSTEM\CurrentControlSet\Services\{serviceName}", writable: true);
            if (key != null)
            {
                if (delayed)
                    key.SetValue("DelayedAutostart", 1, RegistryValueKind.DWord);
                else
                    key.DeleteValue("DelayedAutostart", throwOnMissingValue: false);
            }
        }
        catch
        {
            // Best effort - delayed start flag is secondary
        }
    }

    public bool StartService(string serviceName, TimeSpan timeout, out string? errorMessage)
    {
        errorMessage = null;
        try
        {
            using var sc = new ServiceController(serviceName);
            if (sc.Status == ServiceControllerStatus.Running)
                return true;

            if (sc.Status == ServiceControllerStatus.Stopped)
            {
                sc.Start();
                sc.WaitForStatus(ServiceControllerStatus.Running, timeout);
                return true;
            }

            errorMessage = $"Service is in unexpected state: {sc.Status}";
            return false;
        }
        catch (Exception ex)
        {
            errorMessage = ex.Message;
            return false;
        }
    }

    public bool StopService(string serviceName, TimeSpan timeout, out string? errorMessage)
    {
        errorMessage = null;
        try
        {
            using var sc = new ServiceController(serviceName);
            if (sc.Status == ServiceControllerStatus.Stopped)
                return true;

            if (sc.CanStop)
            {
                sc.Stop();
                sc.WaitForStatus(ServiceControllerStatus.Stopped, timeout);
                return true;
            }

            errorMessage = "Service cannot be stopped";
            return false;
        }
        catch (Exception ex)
        {
            errorMessage = ex.Message;
            return false;
        }
    }
}
