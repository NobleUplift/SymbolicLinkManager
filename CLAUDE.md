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

**Data flow**: `SymbolicLinkManager/Links.json` → deserialized into `List<LinkPair>` → bound to the link datagrid in `MainWindow`.

### Runtime data layout

All user data lives in a `SymbolicLinkManager/` subdirectory next to the exe:

```
SymbolicLinkManager.exe
SymbolicLinkManager/
  Links.json                                       ← user's link list; created on first save
  SystemProfiles/                                  ← shown as "Windows System" group in the ComboBox
    OneDriveRedirects.json                         ← Profile format (link entries)
    ShellFolderJunctions.json                      ← SystemLinkTarget format (scan-only)
  DefaultProfiles/                                 ← shown as "Built-in" group in the ComboBox
    CrossDriveRelocation_APPDATA.json
    CrossDriveRelocation_LOCALAPPDATA.json
    CrossDriveRelocation_ProgramData.json
    CrossDriveRelocation_PUBLIC.json
    CrossDriveRelocation_USERPROFILE.json
    CrossDriveRelocation_USERPROFILEAsLinuxHome.json
    DeclutterGames_UserProfile.json
    DeclutterGames_USERPROFILEDocuments.json
  UserProfiles/                                    ← shown as "My Profiles" group; created at runtime
    <user-saved copies>
```

### Profile naming rules

These rules apply to both built-in profiles (`DefaultProfiles/`) and user-created profiles (`UserProfiles/`). The `NewProfileDialog` auto-generates both the display name and the filename from the Category, Link Root, and Target Root fields using the rules below.

#### Filename format

```
<Category>_<LinkVar>[_<TargetVar>].json
```

- **Category** — alphanumeric characters only; spaces and special characters are stripped. Describes the operation family: `CrossDriveRelocation`, `DeclutterGames`, etc.
- **LinkVar** — alphanumeric extraction of the link root value (see *ID extraction* below).
- **TargetVar** — only appended when the target root's env var name **differs** from the link root's env var name (see *same-vs-different var* rule below).

**ID extraction** (`StripSpecialChars` in `NewProfileDialog.xaml.cs`): all non-alphanumeric characters are removed from the raw string:
- `%APPDATA%` → `APPDATA`
- `%LOCALAPPDATA%` → `LOCALAPPDATA`
- `%USERPROFILE%` → `USERPROFILE`
- `%ProgramData%` → `ProgramData`
- `Saved Games` → `SavedGames`
- `%`, `:`, `=`, `-`, spaces — all stripped

**Same-vs-different var rule**: the env var *name* is extracted by stripping `%` delimiters and discarding any `:old=new` substitution suffix:
- `%LOCALAPPDATA%` → base name `LOCALAPPDATA`
- `%LOCALAPPDATA:C=D%` → base name `LOCALAPPDATA` (substitution ignored)
- `%APPDATA%` → base name `APPDATA`

If `EnvVarName(linkRoot) == EnvVarName(targetRoot)` (case-insensitive) → **single suffix**:
`%LOCALAPPDATA%` → `%LOCALAPPDATA:C=D%` gives `CrossDriveRelocation_LOCALAPPDATA.json`

If `EnvVarName(linkRoot) != EnvVarName(targetRoot)` → **dual suffix** (`_<LinkVar>_<TargetVar>`):
`%LOCALAPPDATA%` → `%APPDATA%` gives `CrossDriveRelocation_LOCALAPPDATA_APPDATA.json`

#### Display name format (`Name` field in JSON)

```
<Category>: <LinkRoot>                      (same env var)
<Category>: <LinkRoot> to <TargetRoot>      (different env vars)
```

- `%LOCALAPPDATA%` → `%LOCALAPPDATA:C=D%` → `"Cross-Drive Relocation: %LOCALAPPDATA%"`
- `%LOCALAPPDATA%` → `%APPDATA%` → `"Cross-Drive Relocation: %LOCALAPPDATA% to %APPDATA%"`

The display name uses the raw root strings (including `%` and substitutions), not the stripped ID form.

#### Sort order

The filename controls sort order in the Built-in group (files load alphabetically by filename, not by the `Name` field in JSON). Keep names within a category consistently prefixed so they group together.

`SystemProfiles/` and `DefaultProfiles/` use `CopyToOutputDirectory Always` — every build overwrites them. `UserProfiles/` and `Links.json` have no copy rule and are never touched by the build.

`SystemProfiles/` can contain two JSON formats (detected at load time by the presence of `PathsToCheck`):
- **`SystemLinkTarget`** (`Name`, `PathsToCheck`) — scans those paths for existing reparse points.
- **`Profile`** (`Name`, `IsReadOnly`, `DefaultLinkRoots`, `DefaultTargetRoots`, `Links`) — behaves identically to a built-in profile; useful for system-level link templates (e.g. OneDrive Redirects).

### Key files

- `Json/LinkPair.cs` — core model; implements `INotifyPropertyChanged`; contains the `LinkTypeEnum` (File/Directory/Hard/Junction), `LinkAttributeEnum` (None/Hidden/System), and `LinkValidityEnum` enums; has a `Validate()` method that checks filesystem existence.
- `Json/LinkData.cs` — thin wrapper (`{ Links: LinkPair[] }`) used only for JSON serialization.
- `Json/Profile.cs` — profile model with `Name`, `IsReadOnly`, `DefaultLinkRoots`, `DefaultTargetRoots`, `Links`.
- `Json/ProfileLinkEntry.cs` — a single relative link entry within a profile.
- `Json/SystemLinkTarget.cs` — scan-only target with `Name` and `PathsToCheck`.
- `Services/SystemLinkScanner.cs` — `Scan(SystemLinkTarget)` walks `PathsToCheck` and returns existing reparse points as `LinkPair` objects.
- `Services/VariableExpander.cs` — expands `%VAR%` and `%VAR:old=new%` substitutions (e.g. `%USERPROFILE:C=D%`).
- `MainWindow.xaml.cs` — loads data, manages the link list, delegates to `LinkForm` for create/edit. Context menu drives Recreate/Show/Hide/System/Delete operations by shelling out to `cmd.exe`.
- `LinkForm.xaml.cs` — handles four creation scenarios based on whether the link path and target path already exist. Generates `mklink` command previews. Shells out to `cmd.exe` for actual link creation and `ATTRIB` for attribute flags.
- `Converters/IntEqualsConverter.cs` — used by radio buttons to bind `LinkType` int to checked state.
- `Converters/BoolToHideConverter.cs` — toggles "Hide"/"Unhide" button label.

### Terminology

These terms have distinct meanings and must not be conflated in UI labels or code:

- **Add Link**: Adds a link entry to a profile without creating anything on the filesystem.
- **Remove Link**: Removes a link entry from a profile.
- **Create Link**: Creates a link on the filesystem (runs `mklink`).
- **Delete Link**: Deletes a link from the filesystem (runs `del` or `rd`). Available in all views when the link exists. In `< All Links >` the entry is also removed from `Links.json`; in profile views the entry stays and revalidates to Missing so the user can recreate it.

### Link operations

All link creation/modification is done by spawning `cmd.exe /c <command>`. The generated commands use `mklink`, `mklink /D`, `mklink /H`, `mklink /J`, and `ATTRIB +H`/`+S`. Reparse points are detected via `FileAttributes.ReparsePoint`.

**ATTRIB must always include `/L`** when operating on a symlink or junction path. Without `/L`, `ATTRIB` follows the reparse point and sets attributes on the *target* instead of the link itself. Every `ATTRIB` call in this codebase uses `RunAttrib()` in `MainWindow.xaml.cs`, which appends `/L` automatically — do not bypass it or strip the flag.

### File safety invariant — never delete user files

**Recreate Link must never delete real files.** The delete step uses:
- `rd /Q "<link>"` for Directory/Junction types — safe: removes the reparse point only; refuses non-empty real directories (no `/S` flag); cannot touch files.
- `del /F "<link>"` for File/Hard types — removes the link entry; only dangerous if `link.Link` points to a real file rather than a symlink, which would only occur if the entry is miscategorized.

Never add `/S` to `rd` and never use `del /F /S` or equivalent recursive deletes anywhere in Recreate or Delete logic.

## Toolbar Button Styles

Two button styles exist in the toolbar (`MainWindow.xaml`):

- **`AccentButton`** (blue `#0078D4`) — any button whose primary purpose writes to a JSON file. Currently: Copy Profile, Create Link, Create All Links, Add Link, Scan Links.
- **`DangerButton`** (red `#C42B1C`) — destructive actions that cannot be undone. Currently: Delete Profile.
- **`OutlineButton`** (gray border) — read-only and secondary actions. Currently: Reload Profiles, Refresh Links.

The dividing line is whether the button's main job is to persist data. Side-effect writes (e.g. Refresh Links saving Links.json as part of re-validation) do not qualify.

### Copy Profile button visibility rules

The "Copy Profile" button (`CopyProfileButton`) is only shown for **Built-in profiles** (files from `DefaultProfilesDir`). It is hidden in all other views:

| View | Button |
|---|---|
| `< All Links >` | Hidden — auto-saves |
| Built-in profile (`DefaultProfiles/`) | **Visible** — copies to `UserProfiles/` |
| User profile (`UserProfiles/`) | Hidden — auto-saves |
| System profile (`SystemProfiles/` as Profile) | Hidden — reference only, cannot be copied |
| System scan target (`SystemLinkTarget`) | Hidden |

Visibility is set in `FiltersComboBox_SelectionChanged` using `filePath.StartsWith(DefaultProfilesDir, ...)` to distinguish built-in from system profiles (both have `IsReadOnly = true`, so `IsReadOnly` alone is not sufficient).

## Status Colors

Link and Target cells are colored based on `LinkValidityEnum`. Values map to integers used in XAML `DataTrigger`s.

| Color | Enum value | Meaning |
|---|---|---|
| Green `#DFF6DD` | `Valid = 1` | Exists as the correct type; resolves to the expected path |
| Yellow `#FFF9DB` | `Missing = 2` | Nothing exists at this path — not yet created |
| Orange `#FEECD0` | `Broken = 3` | Reparse point exists but its target is missing or inaccessible |
| Red `#FDE7E9` | `WrongType = 4` | Real file/folder instead of a link (Link), or target type mismatch (Target) |
| Purple `#EFE6FF` | `Mismatch = 5` | Link works but wrong link type (file vs directory) or points to a different path than Links.json |
| Gray `#E8E8E8` | `AccessDenied = 6` | Cannot read the path — permission error |

Non-green states show a tooltip via `LinkStatusMessage` / `TargetStatusMessage` properties on `LinkPair`, which are null for Valid (suppressing the tooltip).

The Target column does not use Orange (Broken) or Purple (Mismatch) — those states only apply to the Link side.

## Known issues / unfinished work

- `LinkForm.xaml.cs` Scenario 2A has a TODO to move `Directory.Move` into a `cmd.exe` call for consistency with the rest of file operations.
