# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Purpose

SymbolicLinkManager is a Windows tool for managing symbolic links, hard links, and junctions across drives and folders — conceptually similar to [GameSave Manager](https://www.gamesave-manager.com/). Its core use cases are:

1. **Cross-drive relocation**: Move user data folders (e.g. `C:\Users\User\AppData\Roaming\SomeGame`) to a secondary drive (`D:\Users\User\AppData\Roaming\SomeGame`) and leave a junction in their place. This keeps the entire D: drive as a single backup target without needing to hunt down scattered save locations on C:.

2. **Centralized saves**: Redirect game save folders from wherever they land (`My Documents`, `AppData`, etc.) into a single canonical location like `Saved Games` or `My Games` for easy backup and organization.

3. **Documents clutter reduction**: Prevent games from spamming `My Documents` with dozens of subdirectories by redirecting them to `Saved Games` instead.

**Admin requirements**: Symbolic links (`mklink`, `mklink /D`) require elevation. Junctions (`mklink /J`) and hard links (`mklink /H`) do **not** require admin rights. The app warns when not running as admin but remains functional for junction/hard link operations.

## Build and Run

```bash
dotnet build SymbolicLinkManager.sln
dotnet build SymbolicLinkManager.sln -c Release
dotnet run --project SymbolicLinkManager/SymbolicLinkManager.csproj
```

The app requires **administrator privileges** for full symbolic link functionality. Running without admin shows a warning dialog but doesn't crash.

There are no automated tests.

## Architecture

WPF desktop app targeting `.NET 8.0-windows`. No MVVM framework — the code-behind files handle UI logic directly with `ObservableCollection<LinkPair>` for binding.

**Data flow**: `Links.json` (copied to output dir at build) → deserialized into `List<LinkPair>` → bound to two synchronized `ListBox` controls in `MainWindow`.

### Key files

- `Json/LinkPair.cs` — core model; implements `INotifyPropertyChanged`; contains the `LinkTypeEnum` (File/Directory/Hard/Junction), `LinkAttributeEnum` (None/Hidden/System), and `LinkValidityEnum` enums; has a `Validate()` method that checks filesystem existence.
- `Json/LinkData.cs` — thin wrapper (`{ Links: LinkPair[] }`) used only for JSON serialization.
- `MainWindow.xaml.cs` — loads data, manages the link list, delegates to `LinkForm` for create/edit. Context menu drives Recreate/Show/Hide/System/Delete operations by shelling out to `cmd.exe`.
- `LinkForm.xaml.cs` — handles four creation scenarios based on whether the link path and target path already exist. Generates `mklink` command previews. Shells out to `cmd.exe` for actual link creation and `ATTRIB` for attribute flags.
- `Converters/IntEqualsConverter.cs` — used by radio buttons to bind `LinkType` int to checked state.
- `Converters/BoolToHideConverter.cs` — toggles "Hide"/"Unhide" button label.

### Link operations

All link creation/modification is done by spawning `cmd.exe /c <command>`. The generated commands use `mklink`, `mklink /D`, `mklink /H`, `mklink /J`, and `ATTRIB +H`/`+S`. Reparse points are detected via `FileAttributes.ReparsePoint`.

### File safety invariant — never delete user files

**Recreate Link must never delete real files.** The delete step uses:
- `rd /Q "<link>"` for Directory/Junction types — safe: removes the reparse point only; refuses non-empty real directories (no `/S` flag); cannot touch files.
- `del /F "<link>"` for File/Hard types — removes the link entry; only dangerous if `link.Link` points to a real file rather than a symlink, which would only occur if the entry is miscategorized.

Never add `/S` to `rd` and never use `del /F /S` or equivalent recursive deletes anywhere in Recreate or Delete logic.

## Known issues / unfinished work

- `SaveProfile_Click` and `LoadProfile_Click` in `MainWindow.xaml.cs` are stub handlers — profile functionality is not implemented.
- `LinkForm.xaml.cs` Scenario 2A has a TODO to move `Directory.Move` into a `cmd.exe` call for consistency with the rest of file operations.
