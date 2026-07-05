# Plan: Add "Create All Links" Button for Profiles

## Context
Users working with a profile view want to materialize all its links in one action rather than right-clicking each row individually. The button mirrors what "Create Link" / "Recreate Link" does per-row, but runs the full list and produces a summary report. It belongs only in profile views (read-only and editable) — not in "All Links" or SystemLinkTarget views.

**Result UI: popup dialog (not inline column).** The grid already communicates per-row outcome via validity colors (which update automatically after each `link.Validate()` call). The dialog's job is: aggregate counts, exact command strings, and error output for failures — none of which fit in a DataGrid cell. An inline result column would be permanently visible but only meaningful for seconds after a batch run.

---

## Files to Modify

- `SymbolicLinkManager/MainWindow.xaml` — add button
- `SymbolicLinkManager/MainWindow.xaml.cs` — visibility logic, refactor, batch handler

## New Files

- `SymbolicLinkManager/CreateAllLinksResultWindow.xaml`
- `SymbolicLinkManager/CreateAllLinksResultWindow.xaml.cs`

---

## Step 1 — Extract command-building helpers in MainWindow.xaml.cs

Refactor `RecreateLink_Click` (lines 527–632) to extract reusable private static helpers. `RecreateLink_Click` becomes a thin wrapper around `TryCreateLink`.

**`BuildMklinkCommand(LinkPair link) → string?`**
Switch on `link.LinkType` → returns `mklink`, `mklink /D`, `mklink /H`, or `mklink /J` command string. Returns `null` if type is unset.

**`BuildDeleteCommand(LinkPair link) → string`**
`del /F "{link.Link}"` for File/Hard; `rd /Q "{link.Link}"` for Directory/Junction.

**`BuildAttribFlags(LinkPair link) → string?`**
Switch on `link.LinkAttribute` → `"+H +S"`, `"+H"`, or `null`.

**`TryCreateLink(LinkPair link) → LinkCreationResult`** (see Step 4 for result model)
Encapsulates all subprocess logic from `RecreateLink_Click`:
- Determines `isRecreate` from `link.LinkValidity` (Valid/Broken/Mismatch = true)
- Detects path existence via `File.GetAttributes()` (handles broken symlinks)
- Guard: in create mode, if path exists → return skipped result ("Stale status — scan first")
- Guard: in recreate mode, if path exists but is not a reparse point → return skipped result ("Real file/folder at path — manual action required")
- Builds full command: `[deleteCmd &&] mklinkCmd [&& ATTRIB ...]`
- Spawns `cmd.exe /c {fullCmd}`, captures stdout/stderr/exit code
- Calls `link.Validate()`
- Returns `LinkCreationResult` with success/failure, command string, and output

**Must not** call `MessageBox.Show` or save JSON — callers control those.

`RecreateLink_Click` refactored to:
```csharp
var result = TryCreateLink(link);
// ... show MessageBox from result fields (same behavior as today)
AppendLinkToJson(link);
LinkDataGrid.Items.Refresh();
```

---

## Step 2 — Add button to MainWindow.xaml

Insert between `CreateLinkButton` and `AddLinkButton` (after line 117):
```xml
<Button x:Name="CreateAllLinksButton" Content="Create All Links"
        Click="CreateAllLinks_Click" Margin="0,0,6,0"
        Style="{StaticResource AccentButton}" Visibility="Collapsed"/>
```

---

## Step 3 — Update visibility logic in FiltersComboBox_SelectionChanged

| Branch | CreateAllLinksButton |
|---|---|
| Profile (any) | `Visible` |
| SystemLinkTarget | `Collapsed` |
| All Links | `Collapsed` |

Add `CreateAllLinksButton.Visibility = Visibility.Visible;` at line 254 (profile branch).
Add `CreateAllLinksButton.Visibility = Visibility.Collapsed;` in the other two branches.

---

## Step 4 — Create result model

Define `LinkCreationResult` in `CreateAllLinksResultWindow.xaml.cs`:
```csharp
public class LinkCreationResult
{
    public string Status { get; init; }   // "Success", "Failed", "Skipped"
    public string Link { get; init; }
    public string Target { get; init; }
    public string Detail { get; init; }   // command string + output, or skip reason
}
```

---

## Step 5 — Implement CreateAllLinks_Click in MainWindow.xaml.cs

```
States to attempt (Missing=2, Broken=3, Mismatch=5):
  → call TryCreateLink(link), append to json on success

States to skip:
  Valid=1       → "Already valid"
  WrongType=4   → "Real file/folder at path — use Move and Create Link"
  AccessDenied=6 → "Access denied"
  default       → "Unknown status"

After loop:
  LinkDataGrid.Items.Refresh()
  new CreateAllLinksResultWindow(results) { Owner = this }.ShowDialog()
```

Do **not** call `SaveLinksToJson()` — "Create All Links" only appears in profile views where `_activeProfile != null`, so only `AppendLinkToJson(link)` applies (same branch as `RecreateLink_Click`).

---

## Step 6 — Create result dialog (CreateAllLinksResultWindow.xaml + .xaml.cs)

**Window:** `Width="700"`, `Height="500"`, `MinWidth="500"`, `MinHeight="300"`, `ResizeMode="CanResize"`, `WindowStartupLocation="CenterOwner"`, `ShowInTaskbar="False"`

**Layout:**
1. **Summary bar** (white Border, bottom border): `Succeeded: N` (green `#107C10`) · `Failed: N` (red `#C42B1C`) · `Skipped: N` (gray `#555555`)
2. **Results DataGrid** (`IsReadOnly="True"`, vertically scrollable, alternating rows matching main grid style):
   - **Result** (80px): "Success" / "Failed" / "Skipped" — cell background tinted green (`#DFF6DD`), red (`#FDE7E9`), or gray (`#E8E8E8`) matching existing validity color language
   - **Link** (`Width="*"`): full link path
   - **Target** (`Width="*"`): full target path
   - **Detail** (`Width="1.5*"`): command + output for Success/Failed; skip reason for Skipped
3. **Close button** (right-aligned OutlineButton, `IsCancel="True"`)

**Constructor:** accepts `IReadOnlyList<LinkCreationResult>`, populates `ObservableCollection` bound to DataGrid, sets summary counts on `TextBlock` elements directly.

Copy `AccentButton`/`OutlineButton` style resources into this window's `Window.Resources` (same definitions as MainWindow.xaml lines 16–79).

---

## Verification

1. Build with `dotnet build SymbolicLinkManager.sln`
2. Select a profile with a mix of Valid, Missing, and Broken links
3. Click "Create All Links" — verify:
   - Button is visible in profile view, absent in All Links and system views
   - Valid rows appear as "Skipped — Already valid" in dialog
   - Missing rows attempt creation; result dialog shows command and Success/Failed
   - Row colors in main grid update correctly after dialog closes
4. Select a read-only profile — verify "Create All Links" is still visible
5. Switch to "< All Links >" — verify button disappears
