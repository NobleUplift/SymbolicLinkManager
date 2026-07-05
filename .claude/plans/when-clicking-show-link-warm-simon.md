# Plan: Show/Hide/System Link — ATTRIB popup + profile-aware visibility

## Context

Show Link, Hide Link, and System Link currently run `ATTRIB` silently and update `link.LinkAttribute`, but give the user no feedback that the filesystem operation ran. They also appear in the context menu regardless of which view is active — including read-only System and Default profiles where running ATTRIB makes no sense (those views are display-only). User profiles should behave like Add Link: store the attribute in the profile JSON for use when the link is later created, but not touch the filesystem.

## Behavior by view

| View | Show/Hide/System visible? | Action |
|---|---|---|
| `< All Links >` | Yes | Run ATTRIB, show result popup |
| System profile (`_activeSystemTarget != null`) | No | — |
| Default profile (`_activeProfile.IsReadOnly == true`) | No | — |
| User profile (`_activeProfile.IsReadOnly == false`) | Yes | Update `_activeProfile.Links[index].LinkAttribute` + `SaveActiveProfile()`, no popup |

## Files to modify

**`SymbolicLinkManager/MainWindow.xaml.cs`** — three areas:

### 1. `RunAttrib` (~line 375) — return captured output

Change return type from `void` to `(int exitCode, string output, string error)` so callers can show a result popup.

```csharp
private (int exitCode, string output, string error) RunAttrib(string flags, string path)
{
    var psi = new ProcessStartInfo
    {
        FileName = "cmd.exe",
        Arguments = $"/c ATTRIB {flags} \"{path}\"",
        UseShellExecute = false,
        CreateNoWindow = true,
        RedirectStandardOutput = true,
        RedirectStandardError = true
    };
    using var p = Process.Start(psi);
    string output = p.StandardOutput.ReadToEnd();
    string error = p.StandardError.ReadToEnd();
    p.WaitForExit();
    return (p.ExitCode, output, error);
}
```

### 2. Context menu building (~lines 453–471) — guard with `canShowHideSystem`

Wrap the Show/Hide/System item additions in a condition that excludes System targets and read-only profiles:

```csharp
bool canShowHideSystem = _activeSystemTarget == null &&
                         (_activeProfile == null || !_activeProfile.IsReadOnly);

if (canShowHideSystem)
{
    if (isHidden)
    {
        var showItem = new MenuItem { Header = "Show Link" };
        showItem.Click += ShowLink_Click;
        menu.Items.Add(showItem);
    }
    else
    {
        var hideItem = new MenuItem { Header = "Hide Link" };
        hideItem.Click += HideLink_Click;
        menu.Items.Add(hideItem);
    }

    if (link.LinkAttribute == (int)LinkAttributeEnum.Hidden)
    {
        var sysItem = new MenuItem { Header = "System Link" };
        sysItem.Click += SystemLink_Click;
        menu.Items.Add(sysItem);
    }
}
```

### 3. Click handlers (~lines 753–781) — branch on view type

Each handler checks `_activeProfile`:
- **`null`** → All Links: run ATTRIB, capture result, show popup (matching the style used by `DeleteLink_Click`), save Links.json.
- **non-null, non-read-only** → User profile: find the matching `ProfileLinkEntry` by index in `LinkPairs`, update its `LinkAttribute`, call `SaveActiveProfile()`. No ATTRIB, no popup.

Example for `ShowLink_Click`:

```csharp
private void ShowLink_Click(object sender, RoutedEventArgs e)
{
    var link = LinkDataGrid.SelectedItem as LinkPair;
    if (link == null) return;

    if (_activeProfile == null)
    {
        string cmd = $"ATTRIB -H -S \"{link.Link}\"";
        var (exitCode, output, error) = RunAttrib("-H -S", link.Link);
        link.LinkAttribute = (int)LinkAttributeEnum.None;
        SaveLinksToJson();
        string combined = string.Join("\n", new[] { output, error }.Where(s => !string.IsNullOrWhiteSpace(s)));
        string result = exitCode == 0 ? "Success" : $"Failed (exit code {exitCode})";
        MessageBox.Show($"Command:\n{cmd}\n\n{result}\n{combined}".Trim(), "Show Link",
            MessageBoxButton.OK, exitCode == 0 ? MessageBoxImage.Information : MessageBoxImage.Error);
    }
    else
    {
        int index = LinkPairs.IndexOf(link);
        if (index >= 0) _activeProfile.Links[index].LinkAttribute = (int)LinkAttributeEnum.None;
        link.LinkAttribute = (int)LinkAttributeEnum.None;
        SaveActiveProfile();
    }

    LinkDataGrid.Items.Refresh();
}
```

`HideLink_Click` and `SystemLink_Click` follow the same pattern with their respective flags (`+H` / `+H +S`) and enum values (`Hidden` / `System`).

## Verification

1. Build and run the app.
2. **All Links view**: right-click a valid link → Hide Link → confirm ATTRIB popup appears with command text and "Success". Re-open context menu → "Show Link" should appear.
3. **All Links view**: right-click → System Link (only visible after hiding) → confirm popup.
4. **Default profile**: right-click any entry → confirm Show/Hide/System do not appear in the context menu.
5. **System profile**: same as above — those items must be absent.
6. **User profile**: right-click → Hide Link → no popup; check the profile's JSON file to confirm `LinkAttribute` changed to `1`. Re-open context menu → Show Link visible.
