# WinServicesFix - Project Status

**Last Updated:** 2026-02-01

## Current State: MVP Complete & Working

The application builds and runs successfully. Both CLI and GUI are functional.

## What's Done

### Core Functionality
- [x] Windows version detection (7/8/8.1/10/11)
- [x] Windows edition detection (Home/Pro)
- [x] Service querying via ServiceController and Registry
- [x] Service modification via P/Invoke to advapi32.dll
- [x] Comparison of current services against defaults
- [x] Backup/restore service configurations to JSON
- [x] Export current system as a "known good" baseline
- [x] Dry-run mode for previewing changes
- [x] Change reports

### Default Configurations
- [x] Windows 7 Home & Pro
- [x] Windows 8 Home & Pro
- [x] Windows 8.1 Home & Pro
- [x] Windows 10 Home & Pro
- [x] Windows 11 Home & Pro

### Applications
- [x] CLI application with all commands (analyze, backup, restore, reset, export, report)
- [x] GUI application with WPF interface
- [x] Self-contained single-file publishing (no .NET install required)
- [x] UAC manifest for GUI auto-elevation

### Recent Fixes
- [x] Fixed WPF threading issue in GUI (accessing UI elements from background thread)

## What's Left To Do

### High Priority
- [ ] Test on actual infected/misconfigured systems
- [ ] Refine service defaults from actual clean Windows installs (current defaults are approximate)
- [ ] Add more services to the defaults (current lists cover main services but not all)

### Medium Priority
- [ ] Add selective service reset in GUI (checkboxes work, but could be improved)
- [ ] Add search/filter in GUI
- [ ] Better error handling for protected services
- [ ] Handle service dependencies when starting/stopping

### Low Priority / Future
- [ ] Windows XP/Vista support (separate build targeting .NET Framework 2.0)
- [ ] Add logging to file
- [ ] Add command to compare two systems
- [ ] Installer/portable zip packaging

## Build Commands

```bash
# Build
dotnet build

# Publish self-contained executables
dotnet publish src/WinServicesFix.CLI -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish/cli
dotnet publish src/WinServicesFix.GUI -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish/gui
```

## File Locations

- **CLI executable:** `publish/cli/WinServicesFix.exe` (67 MB)
- **GUI executable:** `publish/gui/WinServicesFixGUI.exe` (155 MB)
- **Service defaults:** `src/WinServicesFix.Core/Data/Defaults/*.json`

## Notes

- The built-in service defaults are approximate and should be refined by exporting from your own clean Windows installations
- Use `WinServicesFix.exe export -o mydefaults.json` on a clean system, then use that file with `reset -f mydefaults.json` on infected systems
