using System.CommandLine;
using System.Security.Principal;
using WinServicesFix.Core.Models;
using WinServicesFix.Core.Services;

namespace WinServicesFix.CLI;

class Program
{
    static async Task<int> Main(string[] args)
    {
        var rootCommand = new RootCommand("Windows Services Fix - Reset Windows services to their default configuration");

        // Analyze command
        var analyzeCommand = new Command("analyze", "Analyze services and show differences from defaults");
        var showAllOption = new Option<bool>("--all", "Show all services, not just differences");
        analyzeCommand.AddOption(showAllOption);
        analyzeCommand.SetHandler(RunAnalyze, showAllOption);
        rootCommand.AddCommand(analyzeCommand);

        // Backup command
        var backupCommand = new Command("backup", "Backup current service configuration");
        var outputOption = new Option<string?>(new[] { "-o", "--output" }, "Output file path (default: auto-generated)");
        var msOnlyBackupOption = new Option<bool>("--microsoft-only", "Only backup Microsoft services");
        backupCommand.AddOption(outputOption);
        backupCommand.AddOption(msOnlyBackupOption);
        backupCommand.SetHandler(RunBackup, outputOption, msOnlyBackupOption);
        rootCommand.AddCommand(backupCommand);

        // Restore command
        var restoreCommand = new Command("restore", "Restore services from a backup file");
        var inputArg = new Argument<string>("file", "Backup file to restore from");
        var dryRunRestoreOption = new Option<bool>("--dry-run", "Preview changes without applying");
        restoreCommand.AddArgument(inputArg);
        restoreCommand.AddOption(dryRunRestoreOption);
        restoreCommand.SetHandler(RunRestore, inputArg, dryRunRestoreOption);
        rootCommand.AddCommand(restoreCommand);

        // Reset command
        var resetCommand = new Command("reset", "Reset services to Windows defaults");
        var dryRunOption = new Option<bool>("--dry-run", "Preview changes without applying");
        var servicesOption = new Option<string?>(new[] { "-s", "--services" }, "Comma-separated list of service names to reset");
        var customFileOption = new Option<string?>(new[] { "-f", "--file" }, "Use custom defaults file instead of built-in");
        resetCommand.AddOption(dryRunOption);
        resetCommand.AddOption(servicesOption);
        resetCommand.AddOption(customFileOption);
        resetCommand.SetHandler(RunReset, dryRunOption, servicesOption, customFileOption);
        rootCommand.AddCommand(resetCommand);

        // Export command (export current system as a "known good" baseline)
        var exportCommand = new Command("export", "Export current system's service configuration as a baseline");
        var exportOutputOption = new Option<string?>(new[] { "-o", "--output" }, "Output file path");
        exportCommand.AddOption(exportOutputOption);
        exportCommand.SetHandler(RunExport, exportOutputOption);
        rootCommand.AddCommand(exportCommand);

        // Report command
        var reportCommand = new Command("report", "Generate a report of service configuration");
        var reportOutputOption = new Option<string?>(new[] { "-o", "--output" }, "Output file path");
        reportCommand.AddOption(reportOutputOption);
        reportCommand.SetHandler(RunReport, reportOutputOption);
        rootCommand.AddCommand(reportCommand);

        return await rootCommand.InvokeAsync(args);
    }

    static void RunAnalyze(bool showAll)
    {
        PrintHeader();

        var versionDetector = new WindowsVersionDetector();
        var version = versionDetector.Detect();
        Console.WriteLine($"Detected: {version}");
        Console.WriteLine();

        var serviceManager = new ServiceManager();
        var defaultsProvider = new ServiceDefaultsProvider();

        var defaults = defaultsProvider.GetDefaultsForVersion(version);
        if (defaults == null)
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine($"No built-in defaults found for {version.ShortName}");
            Console.WriteLine("Available versions: " + string.Join(", ", defaultsProvider.GetAvailableVersions()));
            Console.ResetColor();
            return;
        }

        var currentServices = serviceManager.GetAllServices();
        var resetEngine = new ServiceResetEngine(serviceManager);
        var changes = resetEngine.AnalyzeServices(currentServices, defaults);

        if (changes.Count == 0)
        {
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine("All Microsoft services are at their default configuration!");
            Console.ResetColor();
            return;
        }

        Console.WriteLine($"Found {changes.Count} service(s) differing from defaults:");
        Console.WriteLine();

        foreach (var change in changes.OrderBy(c => c.DisplayName))
        {
            Console.ForegroundColor = ConsoleColor.White;
            Console.Write($"  {change.DisplayName}");
            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.WriteLine($" ({change.ServiceName})");
            Console.ResetColor();

            if (change.StartTypeChanged)
            {
                Console.Write("    Start Type: ");
                Console.ForegroundColor = ConsoleColor.Red;
                Console.Write(change.CurrentStartType);
                Console.ResetColor();
                Console.Write(" -> ");
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine(change.TargetStartType);
                Console.ResetColor();
            }

            if (change.RunStateNeedsChange)
            {
                var currentState = change.CurrentlyRunning ? "Running" : "Stopped";
                var targetState = change.ShouldBeRunning!.Value ? "Running" : "Stopped";
                Console.Write("    State: ");
                Console.ForegroundColor = ConsoleColor.Red;
                Console.Write(currentState);
                Console.ResetColor();
                Console.Write(" -> ");
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine(targetState);
                Console.ResetColor();
            }

            Console.WriteLine();
        }
    }

    static void RunBackup(string? output, bool microsoftOnly)
    {
        PrintHeader();

        var versionDetector = new WindowsVersionDetector();
        var version = versionDetector.Detect();

        var serviceManager = new ServiceManager();
        var backupManager = new BackupManager(serviceManager);

        var backup = backupManager.CreateBackup(version, microsoftOnly);
        var filePath = output ?? backupManager.GenerateBackupFilename();

        if (backupManager.SaveBackup(backup, filePath))
        {
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"Backup saved to: {filePath}");
            Console.WriteLine($"Services backed up: {backup.Services.Count}");
            Console.ResetColor();
        }
        else
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine("Failed to save backup!");
            Console.ResetColor();
        }
    }

    static void RunRestore(string inputFile, bool dryRun)
    {
        PrintHeader();

        if (!CheckAdmin())
            return;

        if (!File.Exists(inputFile))
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"File not found: {inputFile}");
            Console.ResetColor();
            return;
        }

        var backupManager = new BackupManager(new ServiceManager());
        var backup = backupManager.LoadBackup(inputFile);

        if (backup == null)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine("Failed to load backup file!");
            Console.ResetColor();
            return;
        }

        Console.WriteLine($"Restoring from: {inputFile}");
        Console.WriteLine($"Backup created: {backup.ExportDate}");
        Console.WriteLine($"Windows version: {backup.WindowsVersion}");
        Console.WriteLine($"Services in backup: {backup.Services.Count}");
        Console.WriteLine();

        var versionDetector = new WindowsVersionDetector();
        var version = versionDetector.Detect();
        var serviceManager = new ServiceManager();
        var resetEngine = new ServiceResetEngine(serviceManager);

        resetEngine.OnProgress += msg => Console.WriteLine(msg);

        var currentServices = serviceManager.GetAllServices();
        var changes = resetEngine.AnalyzeServices(currentServices, backup, microsoftOnly: false);

        if (changes.Count == 0)
        {
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine("All services already match the backup!");
            Console.ResetColor();
            return;
        }

        var report = resetEngine.ApplyChanges(changes, version, dryRun);

        Console.WriteLine();
        Console.WriteLine(report.GenerateTextReport());
    }

    static void RunReset(bool dryRun, string? services, string? customFile)
    {
        PrintHeader();

        if (!dryRun && !CheckAdmin())
            return;

        var versionDetector = new WindowsVersionDetector();
        var version = versionDetector.Detect();
        Console.WriteLine($"Detected: {version}");
        Console.WriteLine();

        var serviceManager = new ServiceManager();
        ServiceDefaultsFile? defaults;

        if (!string.IsNullOrEmpty(customFile))
        {
            defaults = ServiceDefaultsProvider.LoadFromFile(customFile);
            if (defaults == null)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"Failed to load custom defaults file: {customFile}");
                Console.ResetColor();
                return;
            }
            Console.WriteLine($"Using custom defaults from: {customFile}");
        }
        else
        {
            var defaultsProvider = new ServiceDefaultsProvider();
            defaults = defaultsProvider.GetDefaultsForVersion(version);
            if (defaults == null)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"No built-in defaults found for {version.ShortName}");
                Console.ResetColor();
                return;
            }
        }

        var currentServices = serviceManager.GetAllServices();
        var resetEngine = new ServiceResetEngine(serviceManager);

        resetEngine.OnProgress += msg => Console.WriteLine(msg);

        var changes = resetEngine.AnalyzeServices(currentServices, defaults);

        // Filter to specific services if requested
        if (!string.IsNullOrEmpty(services))
        {
            var serviceList = services.Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            changes = changes.Where(c => serviceList.Contains(c.ServiceName)).ToList();
        }

        if (changes.Count == 0)
        {
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine("No changes needed - all services are at their default configuration!");
            Console.ResetColor();
            return;
        }

        Console.WriteLine($"Services to modify: {changes.Count}");
        Console.WriteLine();

        if (dryRun)
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("DRY RUN - No changes will be applied");
            Console.ResetColor();
            Console.WriteLine();
        }

        var report = resetEngine.ApplyChanges(changes, version, dryRun);

        Console.WriteLine();
        Console.WriteLine(report.GenerateTextReport());
    }

    static void RunExport(string? output)
    {
        PrintHeader();

        var versionDetector = new WindowsVersionDetector();
        var version = versionDetector.Detect();

        var serviceManager = new ServiceManager();
        var exported = ServiceDefaultsProvider.ExportCurrentSystem(serviceManager, version);

        var filePath = output ?? $"defaults_{version.ShortName}_{DateTime.Now:yyyyMMdd}.json";

        if (ServiceDefaultsProvider.SaveToFile(exported, filePath))
        {
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"Exported to: {filePath}");
            Console.WriteLine($"Services exported: {exported.Services.Count}");
            Console.ResetColor();
            Console.WriteLine();
            Console.WriteLine("You can use this file as a custom baseline with:");
            Console.WriteLine($"  WinServicesFix reset -f \"{filePath}\"");
        }
        else
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine("Failed to export!");
            Console.ResetColor();
        }
    }

    static void RunReport(string? output)
    {
        PrintHeader();

        var versionDetector = new WindowsVersionDetector();
        var version = versionDetector.Detect();

        var serviceManager = new ServiceManager();
        var defaultsProvider = new ServiceDefaultsProvider();

        var defaults = defaultsProvider.GetDefaultsForVersion(version);
        var currentServices = serviceManager.GetAllServices();

        var report = new System.Text.StringBuilder();
        report.AppendLine("═══════════════════════════════════════════════════════════════");
        report.AppendLine("              WINDOWS SERVICES CONFIGURATION REPORT            ");
        report.AppendLine("═══════════════════════════════════════════════════════════════");
        report.AppendLine();
        report.AppendLine($"  Computer:        {Environment.MachineName}");
        report.AppendLine($"  Windows Version: {version}");
        report.AppendLine($"  Generated:       {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        report.AppendLine($"  Total Services:  {currentServices.Count}");
        report.AppendLine($"  Microsoft:       {currentServices.Count(s => s.IsMicrosoft)}");
        report.AppendLine($"  Third-party:     {currentServices.Count(s => !s.IsMicrosoft)}");
        report.AppendLine();

        if (defaults != null)
        {
            var resetEngine = new ServiceResetEngine(serviceManager);
            var changes = resetEngine.AnalyzeServices(currentServices, defaults);
            report.AppendLine($"  Services differing from defaults: {changes.Count}");
        }
        else
        {
            report.AppendLine($"  (No defaults available for {version.ShortName})");
        }

        report.AppendLine();
        report.AppendLine("───────────────────────────────────────────────────────────────");
        report.AppendLine("                    MICROSOFT SERVICES                          ");
        report.AppendLine("───────────────────────────────────────────────────────────────");
        report.AppendLine();

        foreach (var service in currentServices.Where(s => s.IsMicrosoft).OrderBy(s => s.DisplayName))
        {
            var status = service.IsRunning ? "Running" : "Stopped";
            report.AppendLine($"  {service.DisplayName}");
            report.AppendLine($"    Name: {service.Name} | Start: {service.StartType} | Status: {status}");
            report.AppendLine();
        }

        report.AppendLine("───────────────────────────────────────────────────────────────");
        report.AppendLine("                    THIRD-PARTY SERVICES                        ");
        report.AppendLine("───────────────────────────────────────────────────────────────");
        report.AppendLine();

        foreach (var service in currentServices.Where(s => !s.IsMicrosoft).OrderBy(s => s.DisplayName))
        {
            var status = service.IsRunning ? "Running" : "Stopped";
            report.AppendLine($"  {service.DisplayName}");
            report.AppendLine($"    Name: {service.Name} | Start: {service.StartType} | Status: {status}");
            report.AppendLine();
        }

        report.AppendLine("═══════════════════════════════════════════════════════════════");

        var reportText = report.ToString();

        if (!string.IsNullOrEmpty(output))
        {
            File.WriteAllText(output, reportText);
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"Report saved to: {output}");
            Console.ResetColor();
        }
        else
        {
            Console.WriteLine(reportText);
        }
    }

    static void PrintHeader()
    {
        Console.WriteLine();
        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine("  ╔═══════════════════════════════════════════════════════════╗");
        Console.WriteLine("  ║              WINDOWS SERVICES FIX                         ║");
        Console.WriteLine("  ║     Reset Windows services to default configuration       ║");
        Console.WriteLine("  ╚═══════════════════════════════════════════════════════════╝");
        Console.ResetColor();
        Console.WriteLine();
    }

    static bool CheckAdmin()
    {
        using var identity = WindowsIdentity.GetCurrent();
        var principal = new WindowsPrincipal(identity);
        var isAdmin = principal.IsInRole(WindowsBuiltInRole.Administrator);

        if (!isAdmin)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine("ERROR: This operation requires Administrator privileges!");
            Console.WriteLine("Please run this program as Administrator.");
            Console.ResetColor();
            return false;
        }

        return true;
    }
}
