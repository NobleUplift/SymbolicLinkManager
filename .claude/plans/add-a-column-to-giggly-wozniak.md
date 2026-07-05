# Plan: Profile Column + New Profile Dialog

## Context

Two related features:

1. **Profile column** in `< All Links >`: Links.json has no record of which profile a link came from. Users can't tell at a glance which profile owns a link. We add a `ProfileId` field to `LinkPair` (persisted to JSON), a lookup dict for display, and a new DataGrid column.

2. **New Profile dialog overhaul**: The current "New Profile" flow reuses `CopyProfileDialog` (single name TextBox). Profiles are named by the convention `<Category>_<LinkParentDirectory>.json` (per CLAUDE.md), so the dialog should drive that structure with two typeable dropdowns pre-populated from extant profiles.

---

## Critical Files

- `SymbolicLinkManager/Json/LinkPair.cs` — add `ProfileId` + `ProfileName`
- `SymbolicLinkManager/MainWindow.xaml` — add Profile column; toggle its visibility
- `SymbolicLinkManager/MainWindow.xaml.cs` — profile id tracking, lookup dict, column visibility, new dialog call
- `SymbolicLinkManager/NewProfileDialog.xaml` *(create)*
- `SymbolicLinkManager/NewProfileDialog.xaml.cs` *(create)*

---

## Implementation

### 1 — `LinkPair.cs`

Add two properties after `LinkAttribute`:

```csharp
public string? ProfileId { get; set; }  // persisted — relative path from DataDir, e.g. "DefaultProfiles/CrossDrive_AppDataLocal.json"

[System.Text.Json.Serialization.JsonIgnore]
private string? _profileName;
[System.Text.Json.Serialization.JsonIgnore]
public string? ProfileName
{
    get => _profileName;
    set { if (_profileName != value) { _profileName = value; Notify(nameof(ProfileName)); } }
}
```

### 2 — `MainWindow.xaml.cs`

**New fields** (alongside `_activeProfile`):

```csharp
private string? _activeProfilePath = null;
private readonly Dictionary<string, string> _profileNameById = new(StringComparer.OrdinalIgnoreCase);
```

**`LoadProfiles()`** — clear `_profileNameById` at the top, then populate it inside `TryAddProfileItem` and `TryAddSystemProfileItem` for Profile-type items:

```csharp
_profileNameById.Clear();
// ...inside TryAddProfileItem, after deserializing profile:
string relId = Path.GetRelativePath(DataDir, file).Replace('\\', '/');
_profileNameById[relId] = profile.Name;
```

**`FiltersComboBox_SelectionChanged`** — in the profile branch, after setting `_activeProfile`:

```csharp
_activeProfilePath = filePath;
```

In the All Links branch, clear it:

```csharp
_activeProfilePath = null;
```

And in the All Links branch, after `LoadLinksFromJson()`, call `ApplyProfileNames()`.

**New helper `ApplyProfileNames()`**:

```csharp
private void ApplyProfileNames()
{
    foreach (var link in LinkPairs)
    {
        if (link.ProfileId == null) { link.ProfileName = null; continue; }
        link.ProfileName = _profileNameById.TryGetValue(link.ProfileId, out var name) ? name : link.ProfileId;
    }
}
```

Also call `ApplyProfileNames()` at the end of `LoadProfiles()` (so reloading profiles refreshes names for already-loaded links).

**Profile ID assignment** — set `link.ProfileId` before `AppendLinkToJson(link)` in the three places where `_activeProfilePath` is set:

- `CreateAllLinks_Click`: inside the loop, before `AppendLinkToJson(link)`
- `RecreateLink_Click`: before `AppendLinkToJson(link)` in the profile branch
- `MoveAndCreateLink_Click`: before `AppendLinkToJson(link)` in the profile branch

```csharp
if (_activeProfilePath != null)
    link.ProfileId = Path.GetRelativePath(DataDir, _activeProfilePath).Replace('\\', '/');
AppendLinkToJson(link);
```

**Column visibility** — add `ProfileColumn` DataGrid column (named `x:Name="ProfileColumn"` in XAML), then toggle it in `FiltersComboBox_SelectionChanged`:

- All Links branch: `ProfileColumn.Visibility = Visibility.Visible;`
- Profile branch: `ProfileColumn.Visibility = Visibility.Collapsed;`
- System target branch: `ProfileColumn.Visibility = Visibility.Collapsed;`

**`NewProfile_Click`** — replace `CopyProfileDialog` usage with `NewProfileDialog`:

```csharp
private void NewProfile_Click(object sender, RoutedEventArgs e)
{
    var (categories, linkParentDirs) = GetProfileParts();
    var dlg = new NewProfileDialog(categories, linkParentDirs) { Owner = this };
    if (dlg.ShowDialog() != true) return;

    string category = dlg.Category.Trim();
    string dir = dlg.LinkParentDirectory.Trim();
    if (string.IsNullOrEmpty(category) || string.IsNullOrEmpty(dir)) return;

    string fileName = $"{category}_{dir}.json";
    string name = $"{category}_{dir}";
    Directory.CreateDirectory(UserProfilesDir);
    string destPath = Path.Combine(UserProfilesDir, fileName);

    var profile = new Profile
    {
        Name = name,
        IsReadOnly = false,
        DefaultLinkRoots = new List<string>(),
        DefaultTargetRoots = new List<string>(),
        Links = new List<ProfileLinkEntry>()
    };
    File.WriteAllText(destPath, JsonSerializer.Serialize(profile, new JsonSerializerOptions { WriteIndented = true }));
    LoadProfiles();

    foreach (ComboBoxItem item in FiltersComboBox.Items)
    {
        if (item.Tag is (Profile p, string path) && path.Equals(destPath, StringComparison.OrdinalIgnoreCase))
        {
            FiltersComboBox.SelectedItem = item;
            break;
        }
    }
}
```

**New helper `GetProfileParts()`** — scans DefaultProfiles/ and UserProfiles/ for filenames matching `<X>_<Y>.json` and returns distinct categories and directories:

```csharp
private (List<string> categories, List<string> dirs) GetProfileParts()
{
    var cats = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
    var dirs = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
    foreach (var dir in new[] { DefaultProfilesDir, UserProfilesDir })
    {
        if (!Directory.Exists(dir)) continue;
        foreach (var file in Directory.GetFiles(dir, "*.json"))
        {
            var stem = Path.GetFileNameWithoutExtension(file);
            int idx = stem.IndexOf('_');
            if (idx > 0 && idx < stem.Length - 1)
            {
                cats.Add(stem[..idx]);
                dirs.Add(stem[(idx + 1)..]);
            }
        }
    }
    return (cats.ToList(), dirs.ToList());
}
```

### 3 — `MainWindow.xaml`

Add the Profile column after the Target column. Mark it with `x:Name` so code-behind can toggle visibility. Default to `Collapsed` (shown only in All Links view):

```xml
<DataGridTextColumn x:Name="ProfileColumn" Header="Profile"
                    Binding="{Binding ProfileName}" Width="160"
                    Visibility="Collapsed">
    <DataGridTextColumn.CellStyle>
        <Style TargetType="DataGridCell" BasedOn="{StaticResource GridCell}">
            <Setter Property="Foreground" Value="#555555"/>
        </Style>
    </DataGridTextColumn.CellStyle>
</DataGridTextColumn>
```

### 4 — `NewProfileDialog.xaml` (new file)

Window sized ~450×220. Contains:
- Row for **Category**: label + `IsEditable="True"` ComboBox (`CategoryComboBox`)
- Row for **Link Parent Directory**: label + `IsEditable="True"` ComboBox (`LinkParentDirComboBox`)
- Row showing generated filename preview (gray TextBlock: e.g. `CrossDrive_AppDataRoaming.json`)
- Cancel (OutlineButton) + Create (AccentButton, IsDefault=true) buttons

Both ComboBoxes fire `TextChanged` (via `AddHandler` in code-behind or `KeyUp`/`SelectionChanged`) to update the preview label in real time.

### 5 — `NewProfileDialog.xaml.cs` (new file)

```csharp
public partial class NewProfileDialog : Window
{
    public string Category => CategoryComboBox.Text;
    public string LinkParentDirectory => LinkParentDirComboBox.Text;

    public NewProfileDialog(IEnumerable<string> categories, IEnumerable<string> linkParentDirs)
    {
        InitializeComponent();
        CategoryComboBox.ItemsSource = categories.ToList();
        LinkParentDirComboBox.ItemsSource = linkParentDirs.ToList();
        Loaded += (_, _) => CategoryComboBox.Focus();
    }

    private void UpdatePreview()
    {
        string cat = CategoryComboBox.Text.Trim();
        string dir = LinkParentDirComboBox.Text.Trim();
        FilenamePreview.Text = (cat.Length > 0 || dir.Length > 0)
            ? $"{cat}_{dir}.json"
            : string.Empty;
    }

    private void CategoryComboBox_KeyUp(object sender, KeyEventArgs e) => UpdatePreview();
    private void CategoryComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdatePreview();
    private void LinkParentDirComboBox_KeyUp(object sender, KeyEventArgs e) => UpdatePreview();
    private void LinkParentDirComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdatePreview();

    private void CreateButton_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(CategoryComboBox.Text) || string.IsNullOrWhiteSpace(LinkParentDirComboBox.Text))
        {
            MessageBox.Show("Both Category and Link Parent Directory are required.", "New Profile",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        DialogResult = true;
    }
}
```

---

## Post-implementation note on `NewProfile_Click` selection

The current `NewProfile_Click` searches by `p.Name == name`. After this change, we search by file path instead (more precise, avoids false matches if two profiles share a name):

```csharp
if (item.Tag is (Profile p, string path) && path.Equals(destPath, StringComparison.OrdinalIgnoreCase))
```

---

## Verification

1. **Build**: `dotnet build SymbolicLinkManager.sln` — zero errors
2. **Profile column**:
   - Run the app, `< All Links >` is selected → Profile column visible, shows blank for legacy links
   - Switch to any profile → Profile column disappears
   - Switch back to `< All Links >` → column reappears
3. **ProfileId written**:
   - Select a user profile, click "Create All Links" on a Missing link
   - Open `Links.json` — the newly written entry should have `"ProfileId": "UserProfiles/<filename>.json"`
   - Profile column should show the profile's Name for that entry
4. **New Profile dialog**:
   - Click "New Profile" from `< All Links >` → dialog opens with Category and Link Parent Directory dropdowns
   - Dropdowns list existing categories (CrossDrive, DeclutterGames, etc.) and directories (AppDataLocal, AppDataRoaming, etc.)
   - Typing updates the filename preview in real time
   - Create → profile created as `UserProfiles/<Category>_<LinkParentDirectory>.json` and selected in ComboBox
   - Both fields empty → validation warning, no create
