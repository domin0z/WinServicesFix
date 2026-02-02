using System.Text.Json.Serialization;

namespace WinServicesFix.Core.Models;

public class ServiceDefaultsFile
{
    [JsonPropertyName("windowsVersion")]
    public string WindowsVersion { get; set; } = string.Empty;

    [JsonPropertyName("windowsBuild")]
    public string? WindowsBuild { get; set; }

    [JsonPropertyName("edition")]
    public string? Edition { get; set; }

    [JsonPropertyName("exportDate")]
    public DateTime? ExportDate { get; set; }

    [JsonPropertyName("services")]
    public List<ServiceDefault> Services { get; set; } = new();
}
