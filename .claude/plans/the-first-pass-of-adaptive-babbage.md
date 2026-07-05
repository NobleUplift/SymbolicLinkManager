# Plan: Two-Pass Refresh Links

## Context

The "Refresh Links" button in `< All Links >` view currently does one thing: re-validate each link's filesystem status (correct type, target reachable, etc.). Links that were added via the "Scan Links" folder scanner — or manually — often have a blank Profile column because no `ProfileId` was ever assigned.

The goal is to add a **second pass** that runs after validation: for any link whose `ProfileId` is null, try to identify which profile it belongs to by matching its fully-expanded path against the link entries in every loaded profile. If a match is found, stamp the link's `ProfileId` so the Profile column populates automatically.

---

## Files to Modify

- `SymbolicLinkManager/MainWindow.xaml.cs`

---

## Implementation

### 1. New method: `AssignMissingProfileIds()` → `bool`

Add a private method near `ApplyProfileNames()` (around line 350). Returns `true` if any links were updated.

**Algorithm:**
1. Collect all `(Profile profile, string filePath)` pairs by iterating `FiltersComboBox.Items` and matching items whose `Tag` is a `(Profile, string)` tuple. This reuses the already-loaded profiles without a second disk read.
2. For each `LinkPair` in `LinkPairs` where `ProfileId` is null or empty:
   - For each profile:
     - For each `linkRoot` in `profile.DefaultLinkRoots`:
       - Expand: `expandedRoot = VariableExpander.Expand(linkRoot)`
       - Build a root prefix with a trailing separator to avoid false prefix matches (e.g., `AppData` matching `AppDataLocal`)
       - Check `link.Link.StartsWith(rootWithSep, OrdinalIgnoreCase)`
       - On match: compute `relativePath = Path.GetRelativePath(expandedRoot, link.Link)`
       - Scan `profile.Links` for an entry where `RelativeLinkPath == relativePath` (OrdinalIgnoreCase)
       - On entry match: set `link.ProfileId = Path.GetRelativePath(DataDir, filePath).Replace('\\', '/')` and break out of all three loops
3. Return whether any `ProfileId` was set.

```csharp
private bool AssignMissingProfileIds()
{
    var profiles = new List<(Profile profile, string filePath)>();
    foreach (var item in FiltersComboBox.Items)
        if (item is ComboBoxItem { Tag: (Profile p, string fp) })
            profiles.Add((p, fp));

    bool anyAssigned = false;
    foreach (var link in LinkPairs)
    {
        if (!string.IsNullOrEmpty(link.ProfileId)) continue;

        bool matched = false;
        foreach (var (profile, filePath) in profiles)
        {
            foreach (var linkRoot in profile.DefaultLinkRoots)
            {
                string expanded = VariableExpander.Expand(linkRoot);
                string rootWithSep = expanded.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                                     + Path.DirectorySeparatorChar;
                if (!link.Link.StartsWith(rootWithSep, StringComparison.OrdinalIgnoreCase)) continue;

                string rel = Path.GetRelativePath(expanded, link.Link);
                foreach (var entry in profile.Links)
                {
                    if (!string.Equals(entry.RelativeLinkPath, rel, StringComparison.OrdinalIgnoreCase)) continue;
                    link.ProfileId = Path.GetRelativePath(DataDir, filePath).Replace('\\', '/');
                    anyAssigned = true;
                    matched = true;
                    break;
                }
                if (matched) break;
            }
            if (matched) break;
        }
    }
    return anyAssigned;
}
```

### 2. Modify `RefreshLinks_Click` (line 1217)

After the first pass (`ScanAllLinks()`), run the second pass only when in `< All Links >` view (`_activeProfile == null`). If any ProfileIds were assigned, update the display names and save.

```csharp
private void RefreshLinks_Click(object sender, RoutedEventArgs e)
{
    ScanAllLinks(); // first pass: validates status, saves Links.json
    if (_activeProfile == null && AssignMissingProfileIds())
    {
        ApplyProfileNames();
        SaveLinksToJson();
        LinkDataGrid.Items.Refresh();
    }
    MessageBox.Show("Successfully refreshed links.", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
}
```

`ScanAllLinks()` already calls `SaveLinksToJson()` when `_activeProfile == null`, so the second save only fires when the second pass actually changed something — no unnecessary double-writes on clean refreshes.

---

## Key reused utilities

| Utility | Location | Role |
|---|---|---|
| `VariableExpander.Expand()` | `Services/VariableExpander.cs` | Expands `%VAR%` and `%VAR:old=new%` roots to real paths |
| `Path.GetRelativePath()` | BCL | Extracts relative suffix after the root |
| `ApplyProfileNames()` | `MainWindow.xaml.cs:350` | Maps `ProfileId` → `ProfileName` for display |
| `SaveLinksToJson()` | `MainWindow.xaml.cs:120` | Persists updated `LinkPairs` to Links.json |
| `_profileNameById` | `MainWindow.xaml.cs:38` | Already populated; no extra disk I/O needed |

---

## Verification

1. Build and run the app.
2. In `< All Links >`, add a link entry manually (or via Scan Links) that matches a path covered by a built-in profile, but leave ProfileId blank.
3. Click "Refresh Links".
4. Confirm the Profile column now shows the correct profile name.
5. Close and reopen the app; confirm the ProfileId persisted in Links.json.
6. Confirm links that already had a ProfileId are not changed.
7. Confirm links that match no profile remain blank (no spurious assignment).
