namespace WinServicesFix.Core.Models;

public class ChangeReport
{
    public DateTime Timestamp { get; set; } = DateTime.Now;
    public string WindowsVersion { get; set; } = string.Empty;
    public string ComputerName { get; set; } = Environment.MachineName;
    public bool DryRun { get; set; }

    public List<ServiceChange> Changes { get; set; } = new();

    public int TotalChanges => Changes.Count;
    public int SuccessfulChanges => Changes.Count(c => c.Applied && c.Success);
    public int FailedChanges => Changes.Count(c => c.Applied && !c.Success);

    public string GenerateTextReport()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("═══════════════════════════════════════════════════════════════");
        sb.AppendLine("                    WINDOWS SERVICES FIX REPORT                 ");
        sb.AppendLine("═══════════════════════════════════════════════════════════════");
        sb.AppendLine();
        sb.AppendLine($"  Computer:        {ComputerName}");
        sb.AppendLine($"  Windows Version: {WindowsVersion}");
        sb.AppendLine($"  Timestamp:       {Timestamp:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"  Mode:            {(DryRun ? "DRY RUN (no changes applied)" : "LIVE")}");
        sb.AppendLine();
        sb.AppendLine("───────────────────────────────────────────────────────────────");
        sb.AppendLine("                         SUMMARY                                ");
        sb.AppendLine("───────────────────────────────────────────────────────────────");
        sb.AppendLine($"  Total services to modify: {TotalChanges}");

        if (!DryRun)
        {
            sb.AppendLine($"  Successfully modified:    {SuccessfulChanges}");
            sb.AppendLine($"  Failed:                   {FailedChanges}");
        }

        sb.AppendLine();
        sb.AppendLine("───────────────────────────────────────────────────────────────");
        sb.AppendLine("                         DETAILS                                ");
        sb.AppendLine("───────────────────────────────────────────────────────────────");
        sb.AppendLine();

        foreach (var change in Changes.OrderBy(c => c.DisplayName))
        {
            sb.AppendLine($"  {change.DisplayName} ({change.ServiceName})");

            if (change.StartTypeChanged)
            {
                sb.AppendLine($"    Start Type: {change.CurrentStartType} → {change.TargetStartType}");
            }

            if (change.RunStateNeedsChange)
            {
                var currentState = change.CurrentlyRunning ? "Running" : "Stopped";
                var targetState = change.ShouldBeRunning!.Value ? "Running" : "Stopped";
                sb.AppendLine($"    State:      {currentState} → {targetState}");
            }

            if (change.Applied)
            {
                sb.AppendLine($"    Result:     {(change.Success ? "SUCCESS" : $"FAILED - {change.ErrorMessage}")}");
            }

            sb.AppendLine();
        }

        sb.AppendLine("═══════════════════════════════════════════════════════════════");

        return sb.ToString();
    }
}
