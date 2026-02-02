using System.Reflection;
using System.Text.Json;
using WinServicesFix.Core.Models;

namespace WinServicesFix.Core.Services;

public class ServiceDefaultsProvider
{
    private readonly Dictionary<string, ServiceDefaultsFile> _cachedDefaults = new();

    public ServiceDefaultsFile? GetDefaultsForVersion(WindowsVersion version)
    {
        // Try edition-specific first (e.g., windows10_pro, windows10_home)
        var editionKey = GetEditionKey(version);
        if (!string.IsNullOrEmpty(editionKey))
        {
            var editionDefaults = GetDefaultsForVersion(editionKey);
            if (editionDefaults != null)
                return editionDefaults;
        }

        // Fall back to generic version (e.g., windows10)
        return GetDefaultsForVersion(version.ShortName);
    }

    private static string? GetEditionKey(WindowsVersion version)
    {
        if (string.IsNullOrEmpty(version.Edition))
            return null;

        var edition = version.Edition.ToLowerInvariant();

        // Map edition names to our file suffixes
        if (edition.Contains("home") || edition == "core")
            return $"{version.ShortName}_home";

        if (edition.Contains("pro") || edition.Contains("professional") ||
            edition.Contains("enterprise") || edition.Contains("education"))
            return $"{version.ShortName}_pro";

        return null;
    }

    public ServiceDefaultsFile? GetDefaultsForVersion(string shortName)
    {
        if (_cachedDefaults.TryGetValue(shortName, out var cached))
            return cached;

        var defaults = LoadEmbeddedDefaults(shortName);
        if (defaults != null)
            _cachedDefaults[shortName] = defaults;

        return defaults;
    }

    private static ServiceDefaultsFile? LoadEmbeddedDefaults(string shortName)
    {
        var assembly = Assembly.GetExecutingAssembly();
        var resourceName = $"WinServicesFix.Core.Data.Defaults.{shortName}.json";

        try
        {
            using var stream = assembly.GetManifestResourceStream(resourceName);
            if (stream == null)
                return null;

            using var reader = new StreamReader(stream);
            var json = reader.ReadToEnd();

            return JsonSerializer.Deserialize<ServiceDefaultsFile>(json);
        }
        catch
        {
            return null;
        }
    }

    public static ServiceDefaultsFile? LoadFromFile(string filePath)
    {
        try
        {
            var json = File.ReadAllText(filePath);
            return JsonSerializer.Deserialize<ServiceDefaultsFile>(json);
        }
        catch
        {
            return null;
        }
    }

    public static bool SaveToFile(ServiceDefaultsFile defaults, string filePath)
    {
        try
        {
            var options = new JsonSerializerOptions
            {
                WriteIndented = true
            };
            var json = JsonSerializer.Serialize(defaults, options);
            File.WriteAllText(filePath, json);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static ServiceDefaultsFile ExportCurrentSystem(ServiceManager serviceManager, WindowsVersion version)
    {
        var services = serviceManager.GetAllServices();

        var defaults = new ServiceDefaultsFile
        {
            WindowsVersion = version.Name,
            WindowsBuild = version.BuildNumber.ToString(),
            Edition = version.Edition,
            ExportDate = DateTime.Now,
            Services = services
                .Where(s => s.IsMicrosoft)
                .Select(s => new ServiceDefault
                {
                    Name = s.Name,
                    DisplayName = s.DisplayName,
                    DefaultStartType = s.StartType,
                    ShouldBeRunning = s.IsRunning ? true : null,
                    Description = s.Description
                })
                .OrderBy(s => s.DisplayName)
                .ToList()
        };

        return defaults;
    }

    public List<string> GetAvailableVersions()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var resourceNames = assembly.GetManifestResourceNames();

        return resourceNames
            .Where(n => n.StartsWith("WinServicesFix.Core.Data.Defaults.") && n.EndsWith(".json"))
            .Select(n => n
                .Replace("WinServicesFix.Core.Data.Defaults.", "")
                .Replace(".json", ""))
            .ToList();
    }
}
