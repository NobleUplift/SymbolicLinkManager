# Plan: Profile System

## Context

The app currently hard-codes all links into `Links.json` with resolved absolute paths. There is no way to share a link configuration across users or machines, because paths contain the local username and drive letter. The goal is a profile system where bundled (read-only) profiles ship with the app as relative, variable-substituted templates. Users save a copy to make it theirs, customise the root variables, and add or remove entries. The profile is displayed in the Filters ComboBox; selecting one shows its links resolved against the current user's active roots. All actual link creation (filesystem operations) still writes to `Links.json`; profiles are purely template definitions.

---

## New Data Models

### `Json/ProfileLinkEntry.cs`
```csharp
public class ProfileLinkEntry
{
    public string RelativeLinkPath { get; set; }    // e.g. "League of Legends"
    public string RelativeTargetPath { get; set; }  // often same, but can differ
    public int LinkType { get; set; }
    public int LinkAttribute { get; set; }
}
```

### `Json/Profile.cs`
```csharp
public class Profile
{
    public string Name { get; set; }
    public bool IsReadOnly { get; set; }
    public List<string> DefaultLinkRoots { get; set; }    // ordered list; first is selected by default
    public List<string> DefaultTargetRoots { get; set; }
    public List<ProfileLinkEntry> Links { get; set; } = new();
}
```

---

## Variable Expansion

### `Services/VariableExpander.cs` (new static class)

Supports two forms:
- `%VAR%` — delegated to `Environment.ExpandEnvironmentVariables()`
- `%VAR:old=new%` — batch-style string substitution: expand `%VAR%`, then replace every occurrence of `old` with `new` in the result

```csharp
public static string Expand(string template)
{
    // 1. Match %VAR:old=new% with regex, handle manually
    // 2. Pass remainder through Environment.ExpandEnvironmentVariables()
}
```

Regex for substitution form: `%([^%:]+):([^=]+)=([^%]*)%`
- Group 1 = variable name
- Group 2 = search string
- Group 3 = replacement string

**Full path resolution**: `string Resolve(string root, string relative)` → `Path.Combine(Expand(root), relative)`

---

## File & Directory Structure

```
SymbolicLinkManager/          ← project source
  Profiles/                   ← bundled, committed to git, IsReadOnly: true
    DeclutterDocuments.json
    CrossDriveRelocation.json
  UserProfiles/               ← user-saved, gitignored
    <custom profiles>.json
  Links.json                  ← existing, all-links materialised store
```

`LinksJsonPath` pattern already used in `MainWindow.xaml.cs` and `LinkForm.xaml.cs`:
```csharp
private static readonly string ProfilesDir =
    Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Profiles");
private static readonly string UserProfilesDir =
    Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "UserProfiles");
```

Add to `.gitignore`:
```
SymbolicLinkManager/UserProfiles/
UserProfiles/
```

Add to `SymbolicLinkManager.csproj` so bundled profiles copy to output:
```xml
<ItemGroup>
  <None Include="Profiles\*.json">
    <CopyToOutputDirectory>Always</CopyToOutputDirectory>
  </None>
</ItemGroup>
```

---

## Bundled Profiles

### `Profiles/DeclutterDocuments.json`
Name: `"Declutter Documents of Games"`
```json
{
  "Name": "Declutter Documents of Games",
  "IsReadOnly": true,
  "DefaultLinkRoots": [
    "%ONEDRIVE%\\Documents",
    "%USERPROFILE%\\Documents"
  ],
  "DefaultTargetRoots": [
    "%USERPROFILE:C=D%\\Saved Games",
    "%USERPROFILE%\\Saved Games"
  ],
  "Links": [
    { "RelativeLinkPath": "Assassin's Creed Unity",    "RelativeTargetPath": "Assassin's Creed Unity",    "LinkType": 4, "LinkAttribute": 1 },
    { "RelativeLinkPath": "Assassin's Creed Rogue",    "RelativeTargetPath": "Assassin's Creed Rogue",    "LinkType": 4, "LinkAttribute": 1 },
    { "RelativeLinkPath": "Avalanche Studios",          "RelativeTargetPath": "Avalanche Studios",          "LinkType": 4, "LinkAttribute": 1 },
    { "RelativeLinkPath": "BYOND",                     "RelativeTargetPath": "BYOND",                     "LinkType": 4, "LinkAttribute": 1 },
    { "RelativeLinkPath": "Call of Duty",              "RelativeTargetPath": "Call of Duty",              "LinkType": 4, "LinkAttribute": 1 },
    { "RelativeLinkPath": "Call of Duty Modern Warfare","RelativeTargetPath": "Call of Duty Modern Warfare","LinkType": 4, "LinkAttribute": 1 },
    { "RelativeLinkPath": "CAPCOM",                    "RelativeTargetPath": "CAPCOM",                    "LinkType": 4, "LinkAttribute": 1 },
    { "RelativeLinkPath": "curseforge",                "RelativeTargetPath": "curseforge",                "LinkType": 4, "LinkAttribute": 1 },
    { "RelativeLinkPath": "DayZ",                      "RelativeTargetPath": "DayZ",                      "LinkType": 4, "LinkAttribute": 1 },
    { "RelativeLinkPath": "Dolphin Emulator",          "RelativeTargetPath": "Dolphin Emulator",          "LinkType": 4, "LinkAttribute": 1 },
    { "RelativeLinkPath": "DyingLight",                "RelativeTargetPath": "DyingLight",                "LinkType": 4, "LinkAttribute": 1 },
    { "RelativeLinkPath": "dying light 2",             "RelativeTargetPath": "dying light 2",             "LinkType": 4, "LinkAttribute": 1 },
    { "RelativeLinkPath": "EA Games",                  "RelativeTargetPath": "EA Games",                  "LinkType": 4, "LinkAttribute": 1 },
    { "RelativeLinkPath": "GOG Galaxy",                "RelativeTargetPath": "GOG Galaxy",                "LinkType": 4, "LinkAttribute": 1 },
    { "RelativeLinkPath": "ICARUS",                    "RelativeTargetPath": "ICARUS",                    "LinkType": 4, "LinkAttribute": 1 },
    { "RelativeLinkPath": "League of Legends",         "RelativeTargetPath": "League of Legends",         "LinkType": 4, "LinkAttribute": 1 },
    { "RelativeLinkPath": "MCEdit",                    "RelativeTargetPath": "MCEdit",                    "LinkType": 4, "LinkAttribute": 1 },
    { "RelativeLinkPath": "Orcs Must Die",             "RelativeTargetPath": "Orcs Must Die",             "LinkType": 4, "LinkAttribute": 1 },
    { "RelativeLinkPath": "Starcraft",                 "RelativeTargetPath": "Starcraft",                 "LinkType": 4, "LinkAttribute": 1 },
    { "RelativeLinkPath": "STAR WARS Battlefront II",  "RelativeTargetPath": "STAR WARS Battlefront II",  "LinkType": 4, "LinkAttribute": 1 },
    { "RelativeLinkPath": "Telltale Games",            "RelativeTargetPath": "Telltale Games",            "LinkType": 4, "LinkAttribute": 1 }
  ]
}
```

### `Profiles/CrossDriveRelocation.json`
Name: `"Cross-Drive Relocation"`
```json
{
  "Name": "Cross-Drive Relocation",
  "IsReadOnly": true,
  "DefaultLinkRoots": ["%USERPROFILE%"],
  "DefaultTargetRoots": ["%USERPROFILE:C=D%"],
  "Links": [
    { "RelativeLinkPath": ".eclipse", "RelativeTargetPath": "AppData\\Roaming\\.eclipse", "LinkType": 4, "LinkAttribute": 0 },
    { "RelativeLinkPath": ".m2",      "RelativeTargetPath": "AppData\\Roaming\\.m2",      "LinkType": 4, "LinkAttribute": 0 },
    { "RelativeLinkPath": ".ssh",     "RelativeTargetPath": "AppData\\Roaming\\.ssh",     "LinkType": 4, "LinkAttribute": 1 },
    { "RelativeLinkPath": "Downloads","RelativeTargetPath": "Downloads",                   "LinkType": 4, "LinkAttribute": 0 },
    { "RelativeLinkPath": "Saved Games","RelativeTargetPath": "Saved Games",              "LinkType": 4, "LinkAttribute": 0 }
  ]
}
```

---

## UI Changes — `MainWindow.xaml`

Add **Row 1** between the toolbar and the properties panel — shown only when a profile is active, collapsed for "All Links":

```xml
<Grid Grid.Row="1" Grid.ColumnSpan="2" x:Name="RootSelectorRow" Visibility="Collapsed">
  <Grid.ColumnDefinitions>
    <ColumnDefinition Width="*"/>
    <ColumnDefinition Width="*"/>
  </Grid.ColumnDefinitions>

  <!-- Link Root -->
  <StackPanel Grid.Column="0" Orientation="Horizontal" Margin="5,2">
    <Label Content="Link Root:" VerticalAlignment="Center"/>
    <ComboBox x:Name="LinkRootComboBox" Width="300" IsEditable="True"
              SelectionChanged="LinkRootComboBox_SelectionChanged"
              LostFocus="LinkRoot_LostFocus"/>
  </StackPanel>

  <!-- Target Root -->
  <StackPanel Grid.Column="1" Orientation="Horizontal" Margin="5,2">
    <Label Content="Target Root:" VerticalAlignment="Center"/>
    <ComboBox x:Name="TargetRootComboBox" Width="300" IsEditable="True"
              SelectionChanged="TargetRootComboBox_SelectionChanged"
              LostFocus="TargetRoot_LostFocus"/>
  </StackPanel>
</Grid>
```

Shift PropertiesPanel to **Row 2**, list columns to **Row 3**.

Update Grid row definitions:
```xml
<RowDefinition Height="Auto"/>  <!-- toolbar -->
<RowDefinition Height="Auto"/>  <!-- root selectors -->
<RowDefinition Height="Auto"/>  <!-- properties -->
<RowDefinition Height="*"/>     <!-- list columns -->
```

Add **"Add Link"** button to the toolbar (after "Create Link"), initially `Visibility="Collapsed"`:
```xml
<Button x:Name="AddLinkButton" Content="Add Link to Profile"
        Click="AddLink_Click" Margin="5" Height="26" Visibility="Collapsed"/>
```

---

## MainWindow Logic — `MainWindow.xaml.cs`

### State
```csharp
private Profile _activeProfile = null;  // null = "All Links"
private string _activeLinkRoot = "";
private string _activeTargetRoot = "";
```

### `LoadProfiles()`
Called from constructor after `LoadLinksFromJson()`. Loads all `.json` files from `ProfilesDir` and `UserProfilesDir`, deserializes each as `Profile`, adds name to `FiltersComboBox`. Bundled profiles come first.

### `FiltersComboBox_SelectionChanged()`
- If "< All Links >" selected: set `_activeProfile = null`, hide `RootSelectorRow` and `AddLinkButton`, reload from `Links.json`, run `ScanAllLinks()`
- If profile selected: set `_activeProfile`, populate `LinkRootComboBox.ItemsSource` and `TargetRootComboBox.ItemsSource` from profile's `DefaultLinkRoots`/`DefaultTargetRoots`, set active roots to first item each, show `RootSelectorRow` and `AddLinkButton` (disable `AddLinkButton` if `IsReadOnly`), call `LoadProfileLinks()`

### `LoadProfileLinks()`
Converts each `ProfileLinkEntry` into a display `LinkPair`:
```csharp
var pair = new LinkPair
{
    Link   = VariableExpander.Resolve(_activeLinkRoot,   entry.RelativeLinkPath),
    Target = VariableExpander.Resolve(_activeTargetRoot, entry.RelativeTargetPath),
    LinkType      = entry.LinkType,
    LinkAttribute = entry.LinkAttribute
};
```
Replaces `LinkPairs` contents, runs `ScanAllLinks()` (without save — don't write profile validity back to Links.json).

### Root ComboBox handlers
When selection or text changes: update `_activeLinkRoot` / `_activeTargetRoot`, call `LoadProfileLinks()` to re-resolve.

### `SaveProfile_Click()`
- If `_activeProfile == null`: no-op (or show message)
- If `_activeProfile.IsReadOnly`: prompt for new name → serialize copy with `IsReadOnly = false` to `UserProfiles\{name}.json` → reload profiles ComboBox → select new profile
- If user profile: serialize current `_activeProfile` (with any root changes) back to its file

### `AddLink_Click()`
Opens `AddLinkForm` (new dialog, see below). On `DialogResult = true`, appends the returned `ProfileLinkEntry` to `_activeProfile.Links`, saves the profile file, calls `LoadProfileLinks()`.

### `CreateLink_Click()` — unchanged
Still opens `LinkForm`, still writes to `Links.json`. If a profile is active, pre-populate `LinkForm` with `_activeLinkRoot` and `_activeTargetRoot` as hints (passed as constructor params).

### `DeleteLink_Click()` — context-sensitive
- All Links mode: existing behaviour (remove from `LinkPairs`, save `Links.json`)
- Profile mode: remove corresponding `ProfileLinkEntry` from `_activeProfile.Links`, save profile file, call `LoadProfileLinks()`

---

## New Dialog — `AddLinkForm.xaml` / `AddLinkForm.xaml.cs`

Minimal form, shown only in profile context:

Fields:
- `RelativeLinkPath` TextBox (label: "Relative Link Path")
- `RelativeTargetPath` TextBox (label: "Relative Target Path", pre-filled to match link path as user types)
- Link Type radio buttons (Junction pre-selected)
- Link Attribute radio buttons (None pre-selected)
- Read-only preview: `{activeLinkRoot}\{relativeLinkPath}` → `{activeTargetRoot}\{relativeTargetPath}`
- Create / Cancel buttons

Returns a `ProfileLinkEntry` on `DialogResult = true`. Does NOT create any filesystem link.

---

## Files to Create/Modify

| File | Action |
|------|--------|
| `Json/ProfileLinkEntry.cs` | Create |
| `Json/Profile.cs` | Create |
| `Services/VariableExpander.cs` | Create |
| `AddLinkForm.xaml` | Create |
| `AddLinkForm.xaml.cs` | Create |
| `Profiles/DeclutterDocuments.json` | Create |
| `Profiles/CrossDriveRelocation.json` | Create |
| `MainWindow.xaml` | Modify — add root row, Add Link button, shift row indices |
| `MainWindow.xaml.cs` | Modify — profile loading, filtering, root management |
| `LinkForm.xaml.cs` | Modify — accept optional root hints as constructor params |
| `SymbolicLinkManager.csproj` | Modify — copy Profiles\ and UserProfiles\ dirs |
| `.gitignore` | Modify — exclude `UserProfiles/` |

---

## Verification

1. Build: `dotnet build` — zero errors.
2. Launch app. FiltersComboBox shows "< All Links >", "Declutter Documents of Games", "Cross-Drive Relocation".
3. Select "< All Links >": root row hidden, existing links load, scan runs.
4. Select "Declutter Documents of Games": root row appears, `LinkRootComboBox` shows `%ONEDRIVE%\Documents` / `%USERPROFILE%\Documents`, links display as resolved full paths (e.g. `D:\Users\Patrick\OneDrive\Documents\League of Legends`), validity colours apply.
5. Switch `LinkRootComboBox` to `%USERPROFILE%\Documents`: list re-resolves to `C:\Users\Patrick\Documents\League of Legends`.
6. Click "Add Link to Profile": blocked with a message ("Save a copy of this profile first").
7. Click "Save Profile": prompt for name, saves to `UserProfiles\`. New profile appears in ComboBox.
8. Select the new user profile, click "Add Link to Profile": `AddLinkForm` opens, enter "Starfield", confirm → entry appears in list.
9. Click "Create Link" while profile active: `LinkForm` opens pre-populated with active roots, creates filesystem link, saves to `Links.json`.
10. Switch to "< All Links >": newly created link appears there.

# Plan: SymbolicLinkManager MVP Fixes

## Context

The tool is meant to be trusted with managing permanent filesystem-level symbolic links, junctions, and hard links across drives. Right now it cannot be trusted because: mutations are never written to disk (restart loses all changes), a core recovery operation (Recreate Link) is a stub, Show/Hide/System only update an in-memory integer without touching the filesystem, and the path resolution for Links.json is fragile. These issues together mean the UI is essentially a lie — it shows state that doesn't reflect reality and doesn't persist changes the user makes.

---

## Tier 1 — Blocking trust (must fix for MVP)

### 1. Fix Links.json path resolution
**Problem:** `"Links.json"` is a relative path, resolved against CWD. When the .exe is double-clicked from Explorer, CWD is typically `C:\Windows\System32`, not the app directory.

**Fix:** Define a shared constant in both files:
```csharp
private static readonly string LinksJsonPath =
    Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Links.json");
```
Replace all literal `"Links.json"` strings in `MainWindow.xaml.cs` and `LinkForm.xaml.cs` with `LinksJsonPath`.

---

### 2. Add persistence — save after every mutation
**Problem:** Delete, Show, Hide, System, and even Scan (which updates validity state) all modify `LinkPairs` in memory but never write back to disk.

**Fix:** Add `SaveLinksToJson()` to `MainWindow.xaml.cs`:
```csharp
private void SaveLinksToJson()
{
    try
    {
        var data = new LinkData { Links = LinkPairs.ToList() };
        var json = JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(LinksJsonPath, json);
    }
    catch (Exception ex)
    {
        MessageBox.Show($"Failed to save: {ex.Message}", "Save Error",
            MessageBoxButton.OK, MessageBoxImage.Error);
    }
}
```
Call `SaveLinksToJson()` at the end of:
- `DeleteLink_Click`
- `ShowLink_Click`
- `HideLink_Click`
- `SystemLink_Click`
- `ScanLinks_Click` (persists updated validity state)

`CreateLink_Click` already delegates saving to `LinkForm` (which calls `SaveLinkToJson` internally) — verify that also uses the fixed path constant.

---

### 3. Make Show/Hide/System actually apply filesystem attributes
**Problem:** These handlers set `link.LinkAttribute` in memory but never call `ATTRIB`. The file's real attributes are unchanged; the UI is showing a lie.

**Fix:** Add a `RunAttrib()` helper and call it before updating the model:

```csharp
private void RunAttrib(string flags, string path)
{
    var psi = new ProcessStartInfo
    {
        FileName = "cmd.exe",
        Arguments = $"/c ATTRIB {flags} \"{path}\"",
        UseShellExecute = false,
        CreateNoWindow = true
    };
    using var p = Process.Start(psi);
    p?.WaitForExit();
}
```

In each handler (these already retrieve the selected `LinkPair` via `LinkListBox.SelectedItem`):
- `ShowLink_Click`: call `RunAttrib("-H -S", link.Link)` before setting attribute
- `HideLink_Click`: call `RunAttrib("+H", link.Link)`
- `SystemLink_Click`: call `RunAttrib("+H +S", link.Link)`

---

### 4. Implement Recreate Link
**Problem:** `RecreateLink_Click` only calls `RefreshPropertiesPanel()`. It's the primary recovery path for broken links and does nothing.

**Fix:** Build the delete + recreate command sequence from the selected `LinkPair`:

```csharp
private void RecreateLink_Click(object sender, RoutedEventArgs e)
{
    var link = LinkListBox.SelectedItem as LinkPair;
    if (link == null) return;

    string deleteCmd = link.LinkType == (int)LinkTypeEnum.File
        ? $"del /F \"{link.Link}\""
        : $"rd /Q \"{link.Link}\"";

    string mklinkCmd = link.LinkType switch
    {
        (int)LinkTypeEnum.File      => $"mklink \"{link.Link}\" \"{link.Target}\"",
        (int)LinkTypeEnum.Directory => $"mklink /D \"{link.Link}\" \"{link.Target}\"",
        (int)LinkTypeEnum.Hard      => $"mklink /H \"{link.Link}\" \"{link.Target}\"",
        (int)LinkTypeEnum.Junction  => $"mklink /J \"{link.Link}\" \"{link.Target}\"",
        _ => null
    };
    if (mklinkCmd == null) return;

    var psi = new ProcessStartInfo
    {
        FileName = "cmd.exe",
        Arguments = $"/c {deleteCmd} && {mklinkCmd}",
        UseShellExecute = false,
        CreateNoWindow = true
    };
    using var p = Process.Start(psi);
    p?.WaitForExit();

    link.Validate();
    SaveLinksToJson();
    RefreshPropertiesPanel();
}
```

Note: `LinkTypeEnum` values are `File=1, Directory=2, Hard=3, Junction=4` — cast to int when comparing against `link.LinkType` (which is stored as `int`).

---

### 5. Prevent crashes in Validate() / IsReparsePoint()
**Problem:** `IsReparsePoint()` calls `File.GetAttributes()` which throws `FileNotFoundException` if the path doesn't exist. `Validate()` has no outer try/catch, so Scan Links can crash the app.

**Fix in `LinkPair.cs`:**
```csharp
private static bool IsReparsePoint(string path)
{
    try
    {
        if (!File.Exists(path) && !Directory.Exists(path)) return false;
        return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
    }
    catch { return false; }
}
```

Wrap the body of `Validate()` in a try/catch that sets both validity values to `Invalid` on exception.

---

## Tier 2 — Significant jank (fix for MVP)

### 6. Replace OpenFileDialog with FolderBrowserDialog for folder selection
**Problem:** `LinkForm` uses `OpenFileDialog` with `FileName = "Select Folder"` hack to select directories. This is confusing and error-prone (user has to know not to actually select a file).

**Fix:**
- Add `<UseWindowsForms>true</UseWindowsForms>` to `SymbolicLinkManager.csproj`
- In `BrowseLink_Click` and `BrowseTarget_Click` in `LinkForm.xaml.cs`, replace `Microsoft.Win32.OpenFileDialog` with `System.Windows.Forms.FolderBrowserDialog` when the selected link type is Directory or Junction:

```csharp
var dialog = new System.Windows.Forms.FolderBrowserDialog
{
    Description = "Select the folder to link",
    UseDescriptionForTitle = true
};
if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
    LinkTextBox.Text = dialog.SelectedPath;
```

For File and Hard link types, keep the existing `OpenFileDialog` (those operate on files, not folders).

---

### 7. Fix Profiles.json syntax error
**Problem:** `Profiles.json` is missing a closing `}` on the first profile object. This will cause a deserialization error when profile functionality is implemented.

**Fix:** Correct the JSON so each object in the `Profiles` array is properly closed.

---

## Files to modify

| File | Changes |
|------|---------|
| `SymbolicLinkManager/MainWindow.xaml.cs` | Add `LinksJsonPath` constant, `SaveLinksToJson()`, `RunAttrib()`, implement `RecreateLink_Click`, call `SaveLinksToJson()` in Delete/Show/Hide/System/Scan handlers |
| `SymbolicLinkManager/LinkForm.xaml.cs` | Use `LinksJsonPath` constant, replace `OpenFileDialog` with `FolderBrowserDialog` for directory/junction types |
| `SymbolicLinkManager/Json/LinkPair.cs` | Fix `IsReparsePoint()`, add try/catch in `Validate()` |
| `SymbolicLinkManager/SymbolicLinkManager.csproj` | Add `<UseWindowsForms>true</UseWindowsForms>` |
| `SymbolicLinkManager/Profiles.json` | Fix JSON syntax error |

---

## Out of scope for this pass

- **Profile save/load**: Large feature; foundation (JSON model, UI) needs to be designed from scratch. Not blocking basic link management trust.
- **Filter ComboBox**: Cosmetic stub; not blocking trust.
- **Admin re-elevation**: When not admin and creating a symlink, the current exit-code error message is sufficient for MVP. Re-launching with UAC prompt is a UX improvement for a later pass.
- **Dead commented-out code cleanup**: Safe to defer; doesn't affect correctness.

---

## Verification

1. Build: `dotnet build SymbolicLinkManager.sln` — must have zero errors.
2. Run the app (no admin). Verify: UAC warning appears, Hard/Junction radio buttons are enabled, File/Directory are disabled.
3. Create a Junction link via the form. Verify: entry appears in both listboxes, `Links.json` is updated on disk.
4. Close and relaunch. Verify: the junction entry reloads correctly.
5. Right-click → Scan Links. Verify: valid links go green, invalid go red, no crash even if a path doesn't exist.
6. Right-click → Hide Link. Verify: `link.LinkAttribute` updates in UI AND the actual filesystem attribute changes (check with `attrib <path>` in cmd).
7. Delete a link entry. Close, relaunch. Verify: entry is gone from `Links.json`.
8. Right-click a red (invalid) link → Recreate Link. Verify: mklink runs, link turns green.
9. Open Create Link form, select Directory type, click Browse. Verify: folder picker dialog appears (not file picker).
