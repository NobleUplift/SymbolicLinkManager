# Plan: Move and Create Link (+ Scenario 2A TODO fix)

## Context

The app's primary use case is cross-drive relocation: move a real folder from C: to D:, then leave a junction in its place. Currently there is no single-click workflow for this in the main window — the user would have to manually move the folder themselves and then use Recreate Link. When a link entry has **LinkValidity = WrongType (red)** (a real file/folder sits at the link path) and **TargetValidity = Missing (yellow)** (nothing at the target path yet), the app knows exactly what to do: move the real content to the target, then create the link. This is the most powerful operation the app can perform and deserves a first-class context menu option.

Separately, `LinkForm.xaml.cs` Scenario 2A has a TODO to move `Directory.Move`/`File.Move` into `cmd.exe` calls for consistency. We'll fix that at the same time.

---

## Changes

### 1. `SymbolicLinkManager/MainWindow.xaml.cs`

#### A. Add "Move and Create Link" to the context menu

In `LinkDataGrid_PreviewMouseRightButtonDown()` (around line 396), after adding the "Create Link"/"Recreate Link" item, add:

```csharp
if (link.LinkValidity == (int)LinkValidityEnum.WrongType &&
    link.TargetValidity == (int)LinkValidityEnum.Missing)
{
    var moveCreateItem = new MenuItem { Header = "Move and Create Link" };
    moveCreateItem.Click += MoveAndCreateLink_Click;
    menu.Items.Add(moveCreateItem);
}
```

#### B. Add `MoveAndCreateLink_Click` handler

New private method. Logic:

1. **Guard checks** (re-validate conditions): LinkValidity == WrongType, TargetValidity == Missing. Show MessageBox and return if not met.
2. **Determine source type**: `Directory.Exists(link.Link)` vs `File.Exists(link.Link)`.
3. **Build mklink command** (same switch as `RecreateLink_Click`).
4. **Confirmation dialog**: show source → destination paths, ask Yes/No.
5. **Ensure target parent exists**: `Directory.CreateDirectory(Path.GetDirectoryName(link.Target))`.
6. **Move operation** (separate Process from mklink):
   - *File or Hard link*: `move /Y "<link>" "<target>"` via `cmd.exe /c`. Success = exit code 0.
   - *Directory or Junction*: `robocopy "<link>" "<target>" /E /MOVE /COPYALL /NP /NFL /NDL /NJS /NJH` via `cmd.exe /c`. Success = exit code **< 8** (robocopy convention). After a successful robocopy, if the source dir still exists (robocopy `/MOVE` removes files/subdirs but may leave the empty root), clean it up with `rd /Q "<link>"` as a second cmd.exe call.
7. **If move failed**: show error, call `link.Validate()`, refresh grid. Do NOT run mklink.
8. **mklink operation** (second Process): run `mklinkCmd` via `cmd.exe /c`. Success = exit code 0.
9. **Post-op**: call `link.Validate()`, call `SaveLinksToJson()` or `AppendLinkToJson(link)` using the same pattern as `RecreateLink_Click` (line 565–568), call `LinkDataGrid.Items.Refresh()`.
10. **Result dialog**: show all commands run and combined output/error.

---

### 2. `SymbolicLinkManager/LinkForm.xaml.cs` — Fix Scenario 2A TODO (lines 253–263)

Replace:
```csharp
if (Directory.Exists(Link.Link) && !linkIsLink)
{
    Directory.Move(Link.Link, Link.Target);
    MessageBox.Show(Link.Link + " moved to " + Link.Target + ".", ...);
}
else if (File.Exists(Link.Link) && !linkIsLink)
{
    File.Move(Link.Link, Link.Target);
    MessageBox.Show(Link.Link + " moved to " + Link.Target + ".", ...);
}
```

With cmd.exe equivalents:
- Directory: `robocopy "<link>" "<target>" /E /MOVE /COPYALL /NP /NFL /NDL /NJS /NJH`, success if exit < 8. Follow with `rd /Q "<link>"` if dir still exists.
- File: `move /Y "<link>" "<target>"`, success if exit == 0.

Ensure target parent exists (`Directory.CreateDirectory(...)`) before running move. Preserve the existing exception handling block and the error `MessageBox.Show` on failure.

---

## Critical files

- `SymbolicLinkManager/MainWindow.xaml.cs` — context menu builder (~line 394) and new handler method
- `SymbolicLinkManager/LinkForm.xaml.cs` — Scenario 2A block (~lines 247–283)
- `SymbolicLinkManager/Json/LinkPair.cs` — `LinkValidityEnum` values (WrongType = 4, Missing = 2) referenced in conditions

## Robocopy exit code note

Robocopy returns 0–7 on success and 8+ on error. Since `cmd.exe && chaining` checks for exit code 0 only, we cannot chain robocopy and mklink in a single command string. The two operations (move + mklink) must be run as **separate Process calls** with explicit success checks between them.

---

## Verification

1. Build and run the app as admin.
2. Create a link entry where the link path points to a real folder on C: and the target path is a non-existent path on D: (or same drive).
3. Scan Links to confirm: Link cell = red (WrongType), Target cell = yellow (Missing).
4. Right-click → confirm "Move and Create Link" appears (and "Create Link"/"Recreate Link" also appear).
5. Click "Move and Create Link" → confirm dialog → accept.
6. Verify: folder is gone from original location, folder exists at target, a junction/symlink exists at original location pointing to target.
7. Confirm Link cell = green (Valid) after the operation.
8. Test failure path: run again on same entry (now Valid) — "Move and Create Link" should no longer appear in the context menu.
9. Test Scenario 2A in LinkForm: open Create Link dialog with a real folder at the Link path and a non-existent Target — confirm the move runs via cmd.exe and the result dialog shows the robocopy/move command output.
