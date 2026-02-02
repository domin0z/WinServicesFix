using System.Text.Json;
using WinServicesFix.Core.Models;

namespace WinServicesFix.Core.Services;

public class BackupManager
{
    private readonly ServiceManager _serviceManager;

    public BackupManager(ServiceManager serviceManager)
    {
        _serviceManager = serviceManager;
    }

    public ServiceDefaultsFile CreateBackup(WindowsVersion version, bool microsoftOnly = false)
    {
        var services = _serviceManager.GetAllServices();

        if (microsoftOnly)
        {
            services = services.Where(s => s.IsMicrosoft).ToList();
        }

        return new ServiceDefaultsFile
        {
            WindowsVersion = version.Name,
            WindowsBuild = version.BuildNumber.ToString(),
            Edition = version.Edition,
            ExportDate = DateTime.Now,
            Services = services.Select(s => new ServiceDefault
            {
                Name = s.Name,
                DisplayName = s.DisplayName,
                DefaultStartType = s.StartType,
                ShouldBeRunning = s.IsRunning ? true : null,
                Description = s.Description
            }).ToList()
        };
    }

    public bool SaveBackup(ServiceDefaultsFile backup, string filePath)
    {
        try
        {
            var options = new JsonSerializerOptions
            {
                WriteIndented = true
            };
            var json = JsonSerializer.Serialize(backup, options);
            File.WriteAllText(filePath, json);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public ServiceDefaultsFile? LoadBackup(string filePath)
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

    public string GenerateBackupFilename()
    {
        return $"services_backup_{Environment.MachineName}_{DateTime.Now:yyyyMMdd_HHmmss}.json";
    }
}
