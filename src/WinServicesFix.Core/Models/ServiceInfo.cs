using System.Text.Json.Serialization;

namespace WinServicesFix.Core.Models;

public class ServiceInfo
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("displayName")]
    public string DisplayName { get; set; } = string.Empty;

    [JsonPropertyName("startType")]
    public ServiceStartType StartType { get; set; }

    [JsonPropertyName("isRunning")]
    public bool IsRunning { get; set; }

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("isMicrosoft")]
    public bool IsMicrosoft { get; set; }

    public ServiceInfo Clone()
    {
        return new ServiceInfo
        {
            Name = Name,
            DisplayName = DisplayName,
            StartType = StartType,
            IsRunning = IsRunning,
            Description = Description,
            IsMicrosoft = IsMicrosoft
        };
    }
}
