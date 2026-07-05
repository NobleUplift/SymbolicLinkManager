# Plan: Grouped ComboBox for Profile/System Link Categories

## Context

The FiltersComboBox currently shows a flat list of all profiles with no visual distinction between built-in read-only profiles (from `Profiles/`) and user-created profiles (from `UserProfiles/`). The user also wants a third category — **Windows System** — for pre-defined scan targets that detect Windows-created symlinks/junctions (OneDrive folder redirects, legacy shell folder junctions) not tracked by any profile.

The chosen UI is a grouped ComboBox: non-selectable bold/gray category headers separating three groups, equivalent to HTML `<optgroup>`. This is implemented with manually inserted disabled `ComboBoxItem` separators (consistent with existing code-behind style — no `CollectionViewSource` needed).

## Final ComboBox Structure

```
< All Links >               ← index 0, always first, ungrouped
── Windows System ──        ← header (IsEnabled=false)
  OneDrive Redirects        ← Tag: SystemLinkTarget
  Shell Folder Junctions    ← Tag: SystemLinkTarget
── Built-in ──              ← header (IsEnabled=false, only if dir has files)
  Cross-Drive Relocation    ← Tag: (Profile, filePath)
  Declutter Documents       ← Tag: (Profile, filePath)
── My Profiles ──           ← header (IsEnabled=false, only if dir has files)
  My Gaming Setup           ← Tag: (Profile, filePath)
```

---

## Step 1 — New file: `SymbolicLinkManager/Json/SystemLinkTarget.cs`

Simple data class. No JSON serialization needed (targets are hardcoded).

```csharp
namespace SymbolicLinkManager.Json;

public class SystemLinkTarget
{
    public string Name { get; set; }
    public List<string> PathsToCheck { get; set; } = new();
}
```

---

## Step 2 — New file: `SymbolicLinkManager/Services/SystemLinkScanner.cs`

Hardcoded pre-defined targets plus the scan logic.

```csharp
using SymbolicLinkManager.Json;

namespace SymbolicLinkManager.Services;

public static class SystemLinkScanner
{
    public static readonly IReadOnlyList<SystemLinkTarget> DefaultTargets = new[]
    {
        new SystemLinkTarget
        {
            Name = "OneDrive Redirects",
            PathsToCheck = new List<string>
            {
                @"%USERPROFILE%\Desktop",
                @"%USERPROFILE%\Documents",
                @"%USERPROFILE%\Pictures",
                @"%USERPROFILE%\Music",
                @"%USERPROFILE%\Videos",
                @"%USERPROFILE%\Favorites",
            }
        },
        new SystemLinkTarget
        {
            Name = "Shell Folder Junctions",
            PathsToCheck = new List<string>
            {
                @"%USERPROFILE%\Application Data",
                @"%USERPROFILE%\Local Settings",
                @"%USERPROFILE%\My Documents",
                @"%USERPROFILE%\My Music",
                @"%USERPROFILE%\My Pictures",
                @"%USERPROFILE%\My Videos",
                @"%USERPROFILE%\NetHood",
                @"%USERPROFILE%\PrintHood",
                @"%USERPROFILE%\Recent",
                @"%USERPROFILE%\SendTo",
                @"%USERPROFILE%\Start Menu",
                @"%USERPROFILE%\Templates",
                @"%USERPROFILE%\Cookies",
            }
        }
    };

    public static List<LinkPair> Scan(SystemLinkTarget target)
    {
        var results = new List<LinkPair>();
        foreach (var rawPath in target.PathsToCheck)
        {
            var path = Environment.ExpandEnvironmentVariables(rawPath);
            try
            {
                var attrs = File.GetAttributes(path);
                if (!attrs.HasFlag(FileAttributes.ReparsePoint)) continue;

                bool isDir = attrs.HasFlag(FileAttributes.Directory);
                string? linkTarget = isDir
                    ? new DirectoryInfo(path).ResolveLinkTarget(false)?.FullName
                    : new FileInfo(path).ResolveLinkTarget(false)?.FullName;

                if (linkTarget == null) continue;

                var pair = new LinkPair
                {
                    Link = path,
                    Target = linkTarget,
                    LinkType = isDir ? (int)LinkTypeEnum.Junction : (int)LinkTypeEnum.File,
                    LinkAttribute = (int)LinkAttributeEnum.None
                };
                pair.Validate();
                results.Add(pair);
            }
            catch { /* skip inaccessible paths */ }
        }
        return results;
    }
}
```

`File.GetAttributes()` throws if the path doesn't exist — the catch handles that.
`DirectoryInfo.ResolveLinkTarget()` is available in .NET 6+ (project targets .NET 8).

---

## Step 3 — Update `MainWindow.xaml.cs`

### 3a. Add field (near `_activeProfile`, line 27)

```csharp
private SystemLinkTarget? _activeSystemTarget = null;
```

### 3b. Replace `LoadProfiles()` (lines 114–136)

New version separates the two directories into labeled groups and inserts the Windows System group first:

```csharp
private void LoadProfiles()
{
    while (FiltersComboBox.Items.Count > 1)
        FiltersComboBox.Items.RemoveAt(1);

    // Windows System group — always present (hardcoded targets)
    FiltersComboBox.Items.Add(CreateGroupHeader("Windows System"));
    foreach (var target in SystemLinkScanner.DefaultTargets)
        FiltersComboBox.Items.Add(new ComboBoxItem { Content = target.Name, Tag = target });

    // Built-in group
    var builtInFiles = Directory.Exists(ProfilesDir)
        ? Directory.GetFiles(ProfilesDir, "*.json").OrderBy(f => f).ToList()
        : new List<string>();
    if (builtInFiles.Count > 0)
    {
        FiltersComboBox.Items.Add(CreateGroupHeader("Built-in"));
        foreach (var file in builtInFiles)
            TryAddProfileItem(file);
    }

    // My Profiles group
    var userFiles = Directory.Exists(UserProfilesDir)
        ? Directory.GetFiles(UserProfilesDir, "*.json").OrderBy(f => f).ToList()
        : new List<string>();
    if (userFiles.Count > 0)
    {
        FiltersComboBox.Items.Add(CreateGroupHeader("My Profiles"));
        foreach (var file in userFiles)
            TryAddProfileItem(file);
    }
}

private static ComboBoxItem CreateGroupHeader(string text) => new ComboBoxItem
{
    Content = text,
    IsEnabled = false,
    FontWeight = FontWeights.Bold,
    Foreground = Brushes.Gray,
    Padding = new Thickness(4, 6, 0, 2),
};

private void TryAddProfileItem(string file)
{
    try
    {
        var profile = JsonSerializer.Deserialize<Profile>(File.ReadAllText(file),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        if (profile == null) return;
        FiltersComboBox.Items.Add(new ComboBoxItem { Content = profile.Name, Tag = (profile, file) });
    }
    catch { /* skip malformed profiles */ }
}
```

### 3c. Update `FiltersComboBox_SelectionChanged()` (lines 138–171)

Add the `SystemLinkTarget` branch between the profile branch and the else branch:

```csharp
else if (FiltersComboBox.SelectedItem is ComboBoxItem { Tag: SystemLinkTarget systemTarget })
{
    _activeProfile = null;
    _activeSystemTarget = systemTarget;
    RootSelectorRow.Visibility = Visibility.Collapsed;
    AddLinkButton.Visibility = Visibility.Collapsed;

    LinkPairs.Clear();
    foreach (var pair in SystemLinkScanner.Scan(systemTarget))
        LinkPairs.Add(pair);
    LinkDataGrid.Items.Refresh();
    LinkDataGrid.UnselectAll();
}
```

Also set `_activeSystemTarget = null;` in both the profile branch and the else (`< All Links >`) branch.

---

## Step 4 — Update `MainWindow.xaml` (optional width increase)

The ComboBox is currently `Width="150"`. "Shell Folder Junctions" (22 chars) may be clipped. Increase to `Width="180"`.

File: `SymbolicLinkManager/MainWindow.xaml`, line 27.

---

## Files to modify

| File | Change |
|------|--------|
| `SymbolicLinkManager/Json/SystemLinkTarget.cs` | **New** — data class |
| `SymbolicLinkManager/Services/SystemLinkScanner.cs` | **New** — DefaultTargets + Scan() |
| `SymbolicLinkManager/MainWindow.xaml.cs` | Add field, refactor LoadProfiles(), add branch in SelectionChanged |
| `SymbolicLinkManager/MainWindow.xaml` | Widen ComboBox to 180px |

No changes needed to `LinkPair.cs`, `Profile.cs`, or any XAML beyond the width tweak.

---

## Verification

1. Build: `dotnet build SymbolicLinkManager.sln`
2. Run the app and open the FiltersComboBox dropdown — confirm three labeled groups appear with non-selectable bold/gray headers.
3. Select "OneDrive Redirects" — DataGrid should populate with any OneDrive-redirected shell folders detected on the machine (Desktop, Documents, etc. if OneDrive folder backup is active).
4. Select "Shell Folder Junctions" — DataGrid should show legacy compat junctions (`Application Data`, `Local Settings`, etc.) with green validity indicators.
5. Select a Built-in profile — behavior unchanged from before.
6. Select a user profile — behavior unchanged; "Add Link to Profile" button appears.
7. Select `< All Links >` — reverts to Links.json view as before.
8. Confirm that clicking a group header does nothing (it cannot be selected).
