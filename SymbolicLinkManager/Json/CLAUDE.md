# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Json package

The `Json/` folder contains all data models that are serialized to or deserialized from JSON files. All serialization uses `System.Text.Json` with `PropertyNameCaseInsensitive = true` so that JSON field names are matched case-insensitively on load.

### Models and their roles

**`LinkData`** — the root object written to `Links.json`. A thin wrapper with a single `List<LinkPair> Links` property. It exists only so the file has a named root object rather than a bare array.

**`LinkPair`** — the core model for a single link entry. Implements `INotifyPropertyChanged` for WPF binding. Fields persisted to JSON: `Link`, `Target`, `LinkType`, `LinkAttribute`, `ProfileId`. Fields that are runtime-only (decorated with `[JsonIgnore]`) and never persisted: `LinkValidity`, `TargetValidity`, `LinkStatusMessage`, `TargetStatusMessage`, `ProfileName`.

- `ProfileId` — relative path from `DataDir` to the profile JSON file that owns this link (e.g. `"DefaultProfiles/CrossDriveRelocation_LOCALAPPDATA.json"`). Written with forward slashes regardless of OS. Used to populate the Profile column in `< All Links >` view.
- `ProfileName` — human-readable display name resolved at runtime by `ApplyProfileNames()` in `MainWindow`. Never persisted; always derived from `ProfileId` via the `_profileNameById` dictionary.

**`Profile`** — a named collection of link templates. Fields: `Name`, `IsReadOnly`, `DefaultLinkRoots` (list of env-var path roots for link locations), `DefaultTargetRoots` (same for targets), `Links` (list of `ProfileLinkEntry`). Full paths are never stored in a profile; they are computed at display time by combining the selected root with each entry's relative path via `VariableExpander.Resolve()`.

**`ProfileLinkEntry`** — a single entry within a profile's `Links` list. Contains `RelativeLinkPath`, `RelativeTargetPath`, `LinkType`, and `LinkAttribute`. Paths are relative to whichever root the user has selected, not absolute.

**`SystemLinkTarget`** — used for scan-only entries in `SystemProfiles/`. Contains `Name` and `PathsToCheck` (a list of absolute paths, env vars expanded at scan time). Has no `Links` list — it is never used to create links, only to discover existing reparse points.

### Enum types (defined in `LinkPair.cs`)

```csharp
LinkTypeEnum:    None=0, File=1, Directory=2, Hard=3, Junction=4
LinkAttributeEnum: None=0, Hidden=1, System=2
LinkValidityEnum:  Unknown=0, Valid=1, Missing=2, Broken=3, WrongType=4, Mismatch=5, AccessDenied=6
```

The integer values of `LinkValidityEnum` are used directly as `DataTrigger` values in `MainWindow.xaml` to drive status cell background colors.

### Profile format detection

`SystemProfiles/` can contain files in either format. `MainWindow.TryAddSystemProfileItem()` distinguishes them by checking for the presence of a `PathsToCheck` property using `JsonDocument.Parse()` before committing to a full deserialization. If `PathsToCheck` is present → deserialize as `SystemLinkTarget`; otherwise → deserialize as `Profile`.

### `LinkPair.Validate()`

Runs two independent checks — `ValidateLink()` and `ValidateTarget()` — each wrapped in its own try/catch so an error on one side doesn't suppress the other. Catches `UnauthorizedAccessException` separately to produce `AccessDenied` status rather than generic `Unknown`.

`ValidateLink()` logic in order:
1. Empty path → `Missing`
2. `LinkType == None` → `Unknown`
3. Hard link → delegate to `ValidateHardLink()` (no reparse point attribute)
4. `File.GetAttributes()` fails → `Missing`
5. No `ReparsePoint` attribute → `WrongType` (real file/folder in the way)
6. Reparse point is wrong kind (file vs directory) → `Mismatch`
7. Target doesn't resolve or doesn't exist → `Broken`
8. Target resolves but path doesn't match `LinkPair.Target` in JSON → `Mismatch`
9. All pass → `Valid`

`ValidateTarget()` only checks that the target path exists and has the expected type (file or directory). It does not use `Broken` or `Mismatch` — those states only apply to the link side.
