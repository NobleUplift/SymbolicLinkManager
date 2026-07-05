# Plan: Rename "Scan Links" → "Refresh Links" + New "Scan Links" Import Button

## Context

The existing "Scan Links" button re-validates all links in the current view (calls `Validate()` on each `LinkPair`) — which is really a "refresh" operation, not a scan. The rename makes the label accurate.

The new "Scan Links" is the inverse of "Create All Links": a user who already has a working system of symbolic links/junctions can point the tool at a folder, and it will discover and import those links into Links.json so they can manage them going forward. It only appears in `< All Links >` view, where Links.json is the active data source.

---

## Files to Modify

1. `SymbolicLinkManager/MainWindow.xaml`
2. `SymbolicLinkManager/MainWindow.xaml.cs`
3. `SymbolicLinkManager/Services/SystemLinkScanner.cs`

---

## Change 1 — MainWindow.xaml (lines 122–123)

Replace the existing unnamed, always-visible Scan Links button with two buttons:

```xml
<Button x:Name="ScanLinksButton" Content="Scan Links" Click="ScanLinks_Click"
        Margin="0,0,6,0" Style="{StaticResource OutlineButton}" Visibility="Collapsed"/>
<Button x:Name="RefreshLinksButton" Content="Refresh Links" Click="RefreshLinks_Click"
        Style="{StaticResource OutlineButton}"/>
```

- `ScanLinksButton` starts `Collapsed`; visibility is explicitly set in the `FiltersComboBox_SelectionChanged` else-branch.
- `RefreshLinksButton` keeps no right margin (matches original). `ScanLinksButton` gets `Margin="0,0,6,0"` like all other non-final buttons.

---

## Change 2 — MainWindow.xaml.cs

### 2a — Rename handler (line 1110)

```csharp
private void RefreshLinks_Click(object sender, RoutedEventArgs e)
{
    ScanAllLinks();
    MessageBox.Show("Successfully refreshed links.", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
}
```

### 2b — FiltersComboBox_SelectionChanged: add one `ScanLinksButton.Visibility` line per branch

- **Profile branch** (after line 256, `DeleteProfileButton` line): add `ScanLinksButton.Visibility = Visibility.Collapsed;`
- **SystemTarget branch** (after line 277, `DeleteProfileButton` line): add `ScanLinksButton.Visibility = Visibility.Collapsed;`
- **Else / All Links branch** (after line 294, `DeleteProfileButton` line): add `ScanLinksButton.Visibility = Visibility.Visible;`

The existing `if (LinkDataGrid == null) return;` guard fires before any field access during `InitializeComponent`, so no null-guard is needed for `ScanLinksButton`.

### 2c — New ScanLinks_Click handler (insert before the closing `}` of the class, after `RefreshLinks_Click`)

```csharp
private void ScanLinks_Click(object sender, RoutedEventArgs e)
{
    var dialog = new System.Windows.Forms.FolderBrowserDialog
    {
        Description = "Select a folder to scan for existing symbolic links and junctions",
        UseDescriptionForTitle = true
    };

    if (dialog.ShowDialog() != System.Windows.Forms.DialogResult.OK)
        return;

    var found = SystemLinkScanner.ScanDirectory(dialog.SelectedPath);

    int added = 0;
    int skipped = 0;

    foreach (var pair in found)
    {
        bool alreadyExists = LinkPairs.Any(
            lp => lp.Link.Equals(pair.Link, StringComparison.OrdinalIgnoreCase));

        if (alreadyExists)
        {
            skipped++;
        }
        else
        {
            LinkPairs.Add(pair);
            AppendLinkToJson(pair);
            added++;
        }
    }

    LinkDataGrid.Items.Refresh();
    LinkDataGrid.UnselectAll();

    MessageBox.Show(
        $"Found {found.Count} link{(found.Count == 1 ? "" : "s")}. " +
        $"Added {added} new, {skipped} already in list.",
        "Scan Complete", MessageBoxButton.OK, MessageBoxImage.Information);
}
```

Uses `System.Windows.Forms.FolderBrowserDialog` to match the existing pattern in `LinkForm.xaml.cs` (lines 96, 123).

---

## Change 3 — Services/SystemLinkScanner.cs

Add two new methods after the existing `Scan()` method:

```csharp
public static List<LinkPair> ScanDirectory(string dirPath)
{
    var results = new List<LinkPair>();
    ScanDirectoryRecursive(dirPath, results, depth: 0);
    return results;
}

private const int MaxDepth = 10;

private static void ScanDirectoryRecursive(string dirPath, List<LinkPair> results, int depth)
{
    if (depth > MaxDepth) return;

    IEnumerable<FileSystemInfo> entries;
    try
    {
        entries = new DirectoryInfo(dirPath)
            .EnumerateFileSystemInfos("*", SearchOption.TopDirectoryOnly);
    }
    catch { return; }

    foreach (var entry in entries)
    {
        bool isReparsePoint = (entry.Attributes & FileAttributes.ReparsePoint) != 0;
        bool isDirectory    = (entry.Attributes & FileAttributes.Directory)    != 0;

        if (isReparsePoint)
        {
            try
            {
                string? linkTarget = isDirectory
                    ? new DirectoryInfo(entry.FullName).ResolveLinkTarget(false)?.FullName
                    : new FileInfo(entry.FullName).ResolveLinkTarget(false)?.FullName;

                if (linkTarget == null) continue;

                var pair = new LinkPair
                {
                    Link          = entry.FullName,
                    Target        = linkTarget,
                    LinkType      = isDirectory ? (int)LinkTypeEnum.Junction : (int)LinkTypeEnum.File,
                    LinkAttribute = (int)LinkAttributeEnum.None
                };
                pair.Validate();
                results.Add(pair);
            }
            catch { }
        }
        else if (isDirectory)
        {
            ScanDirectoryRecursive(entry.FullName, results, depth + 1);
        }
    }
}
```

**Why manual recursion:** `SearchOption.AllDirectories` follows junctions and symlinks, risking infinite loops on circular reparse points. The manual approach captures a reparse point at each level without entering it, then recurses only into real directories.

**LinkType assignment:** Matches the existing `Scan()` method — `Junction` for directory reparse points, `File` for file reparse points.

---

## Verification

1. Build with `dotnet build SymbolicLinkManager.sln` — should compile cleanly.
2. Run the app. Confirm "Scan Links" is visible on startup (in `< All Links >` mode) and "Refresh Links" is also visible.
   - Startup flow: `InitializeComponent()` fires `FiltersComboBox_SelectionChanged` with `LinkDataGrid == null`, early-returns. Then `LoadProfiles()` adds items to the ComboBox, which causes WPF to re-fire `SelectionChanged` with `LinkDataGrid` now initialized — the else-branch runs and sets `ScanLinksButton.Visibility = Visible`. This is the same mechanism that makes `CreateLinkButton` visible on startup.
3. Switch to a profile — "Scan Links" disappears, "Refresh Links" stays.
4. Switch back to `< All Links >` — "Scan Links" reappears.
5. Click "Scan Links", pick a folder containing junctions/symlinks, confirm the summary message shows correct counts and that new rows appear in the grid with correct link/target paths and green/yellow validity.
6. Click "Refresh Links" — links re-validate and the success message says "refreshed".
