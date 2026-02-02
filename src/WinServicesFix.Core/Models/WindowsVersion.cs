namespace WinServicesFix.Core.Models;

public class WindowsVersion
{
    public string Name { get; set; } = string.Empty;
    public string ShortName { get; set; } = string.Empty;
    public int MajorVersion { get; set; }
    public int MinorVersion { get; set; }
    public int BuildNumber { get; set; }
    public string? Edition { get; set; }

    public override string ToString()
    {
        var result = Name;
        if (!string.IsNullOrEmpty(Edition))
            result += $" {Edition}";
        if (BuildNumber > 0)
            result += $" (Build {BuildNumber})";
        return result;
    }

    public static readonly WindowsVersion Unknown = new() { Name = "Unknown", ShortName = "unknown" };
}
