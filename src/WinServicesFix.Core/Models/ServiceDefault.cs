using System.Text.Json.Serialization;

namespace WinServicesFix.Core.Models;

public class ServiceDefault
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("displayName")]
    public string DisplayName { get; set; } = string.Empty;

    [JsonPropertyName("defaultStartType")]
    public ServiceStartType DefaultStartType { get; set; }

    [JsonPropertyName("shouldBeRunning")]
    public bool? ShouldBeRunning { get; set; }

    [JsonPropertyName("description")]
    public string? Description { get; set; }
}
