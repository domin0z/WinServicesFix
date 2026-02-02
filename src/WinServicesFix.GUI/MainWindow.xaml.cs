using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using Microsoft.Win32;
using WinServicesFix.Core.Models;
using WinServicesFix.Core.Services;

namespace WinServicesFix.GUI;

public partial class MainWindow : Window
{
    private readonly WindowsVersionDetector _versionDetector = new();
    private readonly ServiceManager _serviceManager = new();
    private readonly ServiceDefaultsProvider _defaultsProvider = new();
    private readonly BackupManager _backupManager;

    private WindowsVersion _windowsVersion = WindowsVersion.Unknown;
    private ServiceDefaultsFile? _currentDefaults;
    private ObservableCollection<ServiceChangeViewModel> _serviceChanges = new();

    public MainWindow()
    {
        InitializeComponent();
        _backupManager = new BackupManager(_serviceManager);
        dgServices.ItemsSource = _serviceChanges;

        Loaded += MainWindow_Loaded;
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        DetectWindowsVersion();
    }

    private void DetectWindowsVersion()
    {
        _windowsVersion = _versionDetector.Detect();
        txtWindowsVersion.Text = $"Windows Version: {_windowsVersion}";

        _currentDefaults = _defaultsProvider.GetDefaultsForVersion(_windowsVersion);
        if (_currentDefaults == null)
        {
            txtStatus.Text = $"No built-in defaults for {_windowsVersion.ShortName}. Use 'Restore' with a backup file.";
        }
    }

    private async void BtnAnalyze_Click(object sender, RoutedEventArgs e)
    {
        SetBusy(true, "Analyzing services...");

        // Capture UI values before background thread
        var showAll = chkShowAll.IsChecked == true;
        var currentDefaults = _currentDefaults;

        try
        {
            var changes = await Task.Run(() =>
            {
                var currentServices = _serviceManager.GetAllServices();
                var results = new List<ServiceChangeViewModel>();

                if (currentDefaults != null)
                {
                    var resetEngine = new ServiceResetEngine(_serviceManager);
                    var serviceChanges = resetEngine.AnalyzeServices(currentServices, currentDefaults);

                    foreach (var change in serviceChanges)
                    {
                        results.Add(new ServiceChangeViewModel
                        {
                            ServiceName = change.ServiceName,
                            DisplayName = change.DisplayName,
                            CurrentStartType = change.CurrentStartType,
                            TargetStartType = change.TargetStartType,
                            IsRunning = change.CurrentlyRunning,
                            IsSelected = true,
                            NeedsChange = true
                        });
                    }

                    // Add services that don't need changes if "Show All" is checked
                    if (showAll)
                    {
                        var changedNames = results.Select(c => c.ServiceName).ToHashSet(StringComparer.OrdinalIgnoreCase);
                        foreach (var service in currentServices.Where(s => s.IsMicrosoft && !changedNames.Contains(s.Name)))
                        {
                            results.Add(new ServiceChangeViewModel
                            {
                                ServiceName = service.Name,
                                DisplayName = service.DisplayName,
                                CurrentStartType = service.StartType,
                                TargetStartType = service.StartType,
                                IsRunning = service.IsRunning,
                                IsSelected = false,
                                NeedsChange = false
                            });
                        }
                    }
                }
                else
                {
                    // No defaults - just show current services
                    foreach (var service in currentServices.Where(s => s.IsMicrosoft))
                    {
                        results.Add(new ServiceChangeViewModel
                        {
                            ServiceName = service.Name,
                            DisplayName = service.DisplayName,
                            CurrentStartType = service.StartType,
                            TargetStartType = service.StartType,
                            IsRunning = service.IsRunning,
                            IsSelected = false,
                            NeedsChange = false
                        });
                    }
                }

                return results;
            });

            _serviceChanges.Clear();
            foreach (var change in changes.OrderBy(c => c.DisplayName))
            {
                _serviceChanges.Add(change);
            }

            var needsChange = _serviceChanges.Count(c => c.NeedsChange);
            txtStatus.Text = $"Found {_serviceChanges.Count} services, {needsChange} need changes";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Error analyzing services: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void BtnBackup_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Filter = "JSON files (*.json)|*.json|All files (*.*)|*.*",
            FileName = _backupManager.GenerateBackupFilename()
        };

        if (dialog.ShowDialog() == true)
        {
            var backup = _backupManager.CreateBackup(_windowsVersion, microsoftOnly: false);
            if (_backupManager.SaveBackup(backup, dialog.FileName))
            {
                MessageBox.Show($"Backup saved successfully!\nServices: {backup.Services.Count}", "Backup Complete", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                MessageBox.Show("Failed to save backup!", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private void BtnRestore_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = "JSON files (*.json)|*.json|All files (*.*)|*.*"
        };

        if (dialog.ShowDialog() == true)
        {
            var backup = _backupManager.LoadBackup(dialog.FileName);
            if (backup != null)
            {
                _currentDefaults = backup;
                txtStatus.Text = $"Loaded backup from {backup.ExportDate} ({backup.Services.Count} services)";
                BtnAnalyze_Click(sender, e);
            }
            else
            {
                MessageBox.Show("Failed to load backup file!", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private void BtnExport_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Filter = "JSON files (*.json)|*.json|All files (*.*)|*.*",
            FileName = $"defaults_{_windowsVersion.ShortName}_{DateTime.Now:yyyyMMdd}.json"
        };

        if (dialog.ShowDialog() == true)
        {
            var exported = ServiceDefaultsProvider.ExportCurrentSystem(_serviceManager, _windowsVersion);
            if (ServiceDefaultsProvider.SaveToFile(exported, dialog.FileName))
            {
                MessageBox.Show($"Baseline exported successfully!\nServices: {exported.Services.Count}\n\nYou can use this file on other computers to match this system's configuration.", "Export Complete", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                MessageBox.Show("Failed to export!", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private void BtnSelectAll_Click(object sender, RoutedEventArgs e)
    {
        foreach (var item in _serviceChanges.Where(c => c.NeedsChange))
        {
            item.IsSelected = true;
        }
    }

    private void BtnSelectNone_Click(object sender, RoutedEventArgs e)
    {
        foreach (var item in _serviceChanges)
        {
            item.IsSelected = false;
        }
    }

    private void BtnPreview_Click(object sender, RoutedEventArgs e)
    {
        var selected = _serviceChanges.Where(c => c.IsSelected && c.NeedsChange).ToList();
        if (selected.Count == 0)
        {
            MessageBox.Show("No services selected for changes.", "Preview", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var preview = string.Join("\n", selected.Select(s =>
            $"• {s.DisplayName}: {s.CurrentStartType} → {s.TargetStartType}"));

        MessageBox.Show($"The following {selected.Count} service(s) will be modified:\n\n{preview}", "Preview Changes", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private async void BtnApply_Click(object sender, RoutedEventArgs e)
    {
        var selected = _serviceChanges.Where(c => c.IsSelected && c.NeedsChange).ToList();
        if (selected.Count == 0)
        {
            MessageBox.Show("No services selected for changes.", "Apply", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var result = MessageBox.Show(
            $"Are you sure you want to modify {selected.Count} service(s)?\n\nThis will change their startup types to the default values.",
            "Confirm Changes",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (result != MessageBoxResult.Yes)
            return;

        SetBusy(true, "Applying changes...");

        try
        {
            var changes = selected.Select(s => new ServiceChange
            {
                ServiceName = s.ServiceName,
                DisplayName = s.DisplayName,
                CurrentStartType = s.CurrentStartType,
                TargetStartType = s.TargetStartType,
                CurrentlyRunning = s.IsRunning
            }).ToList();

            var resetEngine = new ServiceResetEngine(_serviceManager);
            var successCount = 0;
            var failCount = 0;

            await Task.Run(() =>
            {
                var report = resetEngine.ApplyChanges(changes, _windowsVersion, dryRun: false);
                successCount = report.SuccessfulChanges;
                failCount = report.FailedChanges;
            });

            MessageBox.Show(
                $"Changes applied!\n\nSuccessful: {successCount}\nFailed: {failCount}",
                "Complete",
                MessageBoxButton.OK,
                failCount > 0 ? MessageBoxImage.Warning : MessageBoxImage.Information);

            // Refresh the list
            BtnAnalyze_Click(sender, e);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Error applying changes: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void SetBusy(bool busy, string? status = null)
    {
        btnAnalyze.IsEnabled = !busy;
        btnBackup.IsEnabled = !busy;
        btnRestore.IsEnabled = !busy;
        btnExport.IsEnabled = !busy;
        btnApply.IsEnabled = !busy;
        btnPreview.IsEnabled = !busy;
        progressBar.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        progressBar.IsIndeterminate = busy;

        if (status != null)
            txtStatus.Text = status;
        else if (!busy)
            txtStatus.Text = "Ready";
    }
}

public class ServiceChangeViewModel : INotifyPropertyChanged
{
    private bool _isSelected;

    public string ServiceName { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public ServiceStartType CurrentStartType { get; set; }
    public ServiceStartType TargetStartType { get; set; }
    public bool IsRunning { get; set; }
    public bool NeedsChange { get; set; }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            _isSelected = value;
            OnPropertyChanged();
        }
    }

    public string StatusText => IsRunning ? "Running" : "Stopped";

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
