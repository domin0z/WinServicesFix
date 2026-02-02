using Microsoft.Win32;
using WinServicesFix.Core.Models;

namespace WinServicesFix.Core.Services;

public class WindowsVersionDetector
{
    public WindowsVersion Detect()
    {
        var osVersion = Environment.OSVersion;
        var buildNumber = GetBuildNumber();
        var edition = GetWindowsEdition();

        var version = new WindowsVersion
        {
            MajorVersion = osVersion.Version.Major,
            MinorVersion = osVersion.Version.Minor,
            BuildNumber = buildNumber,
            Edition = edition
        };

        // Determine Windows version name based on build numbers
        (version.Name, version.ShortName) = GetWindowsName(osVersion.Version.Major, osVersion.Version.Minor, buildNumber);

        return version;
    }

    private static (string name, string shortName) GetWindowsName(int major, int minor, int build)
    {
        // Windows version detection based on version numbers
        // https://docs.microsoft.com/en-us/windows/win32/sysinfo/operating-system-version

        if (major == 10 && minor == 0)
        {
            // Windows 10 or 11 - differentiated by build number
            if (build >= 22000)
                return ("Windows 11", "windows11");
            else
                return ("Windows 10", "windows10");
        }

        if (major == 6)
        {
            return minor switch
            {
                3 => ("Windows 8.1", "windows81"),
                2 => ("Windows 8", "windows8"),
                1 => ("Windows 7", "windows7"),
                0 => ("Windows Vista", "windowsvista"),
                _ => ("Windows (Unknown 6.x)", "unknown")
            };
        }

        if (major == 5)
        {
            return minor switch
            {
                2 => ("Windows Server 2003/XP x64", "windowsxp"),
                1 => ("Windows XP", "windowsxp"),
                0 => ("Windows 2000", "windows2000"),
                _ => ("Windows (Unknown 5.x)", "unknown")
            };
        }

        return ("Unknown Windows Version", "unknown");
    }

    private static int GetBuildNumber()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            if (key != null)
            {
                // Try CurrentBuildNumber first (string)
                var buildStr = key.GetValue("CurrentBuildNumber") as string;
                if (int.TryParse(buildStr, out int build))
                    return build;

                // Fall back to CurrentBuild
                buildStr = key.GetValue("CurrentBuild") as string;
                if (int.TryParse(buildStr, out build))
                    return build;
            }
        }
        catch
        {
            // Ignore registry errors
        }

        return Environment.OSVersion.Version.Build;
    }

    private static string? GetWindowsEdition()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            return key?.GetValue("EditionID") as string;
        }
        catch
        {
            return null;
        }
    }
}
