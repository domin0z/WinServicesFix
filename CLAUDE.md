# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

WinServicesFix is a Windows utility that resets built-in Windows services to their default configurations. It's designed for computer technicians recovering systems where malware has disabled critical services (networking, USB, etc.).

## Build Commands

```bash
# Restore dependencies
dotnet restore

# Build all projects
dotnet build

# Build release versions
dotnet build -c Release

# Publish self-contained CLI executable
dotnet publish src/WinServicesFix.CLI -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish/cli

# Publish self-contained GUI executable
dotnet publish src/WinServicesFix.GUI -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish/gui
```

## Architecture

### Project Structure
- **WinServicesFix.Core** - Shared library with all business logic
- **WinServicesFix.CLI** - Command-line interface using System.CommandLine
- **WinServicesFix.GUI** - WPF desktop application

### Core Components

**Models** (`src/WinServicesFix.Core/Models/`):
- `ServiceInfo` - Current state of a Windows service
- `ServiceDefault` - Expected default configuration for a service
- `ServiceDefaultsFile` - Collection of defaults for a Windows version (JSON serializable)
- `ServiceChange` - Represents a pending or applied change to a service
- `WindowsVersion` - Detected Windows version info

**Services** (`src/WinServicesFix.Core/Services/`):
- `WindowsVersionDetector` - Detects Windows version (7/8/8.1/10/11) via registry
- `ServiceManager` - Queries and modifies Windows services using P/Invoke to advapi32.dll
- `ServiceDefaultsProvider` - Loads embedded JSON defaults or custom baseline files
- `ServiceResetEngine` - Compares current services to defaults and applies changes
- `BackupManager` - Creates/restores service configuration backups

### Service Defaults Data

Default service configurations are stored as embedded JSON resources in `src/WinServicesFix.Core/Data/Defaults/`. Files are named by Windows version and edition:
- `windows10_home.json`, `windows10_pro.json`
- `windows11_home.json`, `windows11_pro.json`
- `windows7_home.json`, `windows7_pro.json`
- etc.

The app auto-detects the Windows edition and loads the appropriate defaults. Pro defaults are also used for Enterprise/Education editions.

The `defaultStartType` values map to Windows service start types:
- 0 = Boot, 1 = System, 2 = Automatic, 3 = Manual, 4 = Disabled, 5 = Automatic (Delayed Start)

### Key Design Decisions
- Only modifies Microsoft/Windows built-in services (third-party services are shown but never touched)
- Supports custom baselines exported from clean systems
- Requires Administrator privileges for modifications (GUI uses UAC manifest)
- Uses P/Invoke for reliable service configuration changes (more reliable than WMI)

## CLI Usage

```bash
WinServicesFix analyze              # Show services differing from defaults
WinServicesFix backup -o backup.json  # Backup current state
WinServicesFix restore backup.json    # Restore from backup
WinServicesFix reset --dry-run        # Preview all changes
WinServicesFix reset                  # Apply all changes
WinServicesFix reset -s wuauserv,bits # Reset specific services
WinServicesFix export -o baseline.json # Export current system as baseline
```

## Adding Support for New Windows Versions

1. Create a new JSON file in `src/WinServicesFix.Core/Data/Defaults/` (e.g., `windows12.json`)
2. Export from a clean Windows install using `WinServicesFix export`
3. Update `WindowsVersionDetector.GetWindowsName()` if needed for version detection
