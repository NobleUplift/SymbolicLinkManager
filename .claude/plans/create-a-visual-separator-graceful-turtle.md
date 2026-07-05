# Plan: Toolbar separator, conditional buttons, dynamic context menu, LinkForm redesign

## Context

Four related improvements to the main window and the Create Link popup:
1. A visual separator groups profile management buttons away from link operation buttons
2. Button visibility is tightened so only the contextually correct action button appears
3. The "Recreate Link" context menu item dynamically reads "Create Link" when the link is missing
4. The LinkForm popup is redesigned with modern WPF styling and its sizing is fixed

---

## 1. Toolbar separator + button visibility (`MainWindow.xaml`)

**Current toolbar order** (all always visible):
`[Profiles] [ComboBox] [Save Profile] [Load Profile] [Delete Profile] [Create Link] [Add Link to Profile] [Scan Links]`

**Target state**:
`[Profiles] [ComboBox] [Save Profile] [Load Profile] [Delete Profile] | [Create Link] [Add Link] [Scan Links]`

Changes:
- Add `<Separator/>` between Delete Profile and Create Link buttons in the StackPanel
- Add `x:Name="CreateLinkButton"` to the Create Link button
- Start Create Link with `Visibility="Collapsed"` (default hidden; only "All Links" mode shows it)
- Rename "Add Link to Profile" label to "Add Link" (shorter, cleaner)
- Add `Tag="RecreateLink"` to the "Recreate Link" `<MenuItem>` (used for dynamic text, avoids x:Name issues with ContextMenu namescope)

---

## 2. Button visibility logic (`MainWindow.xaml.cs`)

In `FiltersComboBox_SelectionChanged`, update the three branches:

| Mode | CreateLinkButton | AddLinkButton | DeleteProfileButton |
|---|---|---|---|
| All Links | Visible | Collapsed | Collapsed |
| SystemLinkTarget | Collapsed | Collapsed | Collapsed |
| IsReadOnly profile (Built-in) | Collapsed | Collapsed | Collapsed |
| User profile (IsReadOnly=false) | Collapsed | Visible | Visible |

Current code at line 180 sets `AddLinkButton.IsEnabled = !profile.IsReadOnly` (disabled but visible for read-only). Change to `Visibility` instead:
```csharp
AddLinkButton.Visibility = profile.IsReadOnly ? Visibility.Collapsed : Visibility.Visible;
CreateLinkButton.Visibility = Visibility.Collapsed;
```

"All Links" branch (line ~213): add `CreateLinkButton.Visibility = Visibility.Visible;`

---

## 3. Dynamic context menu text (`MainWindow.xaml.cs`)

In `LinkDataGrid_PreviewMouseRightButtonDown`, after selecting the row, update the menu item:

```csharp
if (row.Item is LinkPair link)
{
    bool linkExists = link.LinkValidity == (int)LinkValidityEnum.Valid;
    foreach (var item in LinkDataGrid.ContextMenu.Items.OfType<MenuItem>())
    {
        if (item.Tag?.ToString() == "RecreateLink")
        {
            item.Header = linkExists ? "Recreate Link" : "Create Link";
            break;
        }
    }
}
```

- Valid (green) → "Recreate Link"
- Invalid (red) or Unknown → "Create Link"

The handler `RecreateLink_Click` already handles both cases correctly (skips the delete step when the link path doesn't exist), so no handler changes are needed.

---

## 4. LinkForm redesign (`LinkForm.xaml`)

**Root cause of layout bug**: `<Grid Width="375">` inside a `Width="375"` window with margins on every element causes the Browse buttons (Column 3, Auto width) to overflow. The fix is to remove both fixed sizes and let the window size to content.

**Window properties** (replace fixed Height/Width):
```xml
SizeToContent="WidthAndHeight"
ResizeMode="NoResize"
WindowStartupLocation="CenterOwner"
```

**Layout overhaul** — replace the brittle 4-column/10-row grid with a `StackPanel` inside a padded `Border`:

```
Border (Padding="24", Background="White")
  └─ StackPanel (MinWidth="460")
       ├─ [LINK PATH label]
       ├─ Grid: TextBox (Width=*) | Browse Button (Auto)
       ├─ [TARGET PATH label]
       ├─ Grid: TextBox (Width=*) | Browse Button (Auto)
       ├─ Separator
       ├─ Grid (2 equal columns)
       │    ├─ StackPanel: [TYPE label] + 4 RadioButtons
       │    └─ StackPanel: [ATTRIBUTE label] + 3 RadioButtons
       ├─ Separator
       ├─ [COMMAND PREVIEW label]
       ├─ ReadOnly TextBox (TextWrapping=Wrap)
       └─ StackPanel (Right-aligned): [Cancel] [Create]
```

**`Window.Resources` styles** to add:
- `AccentButton`: #0078D4 background, white text, CornerRadius="4", hover=#106EBE, press=#005A9E, via ControlTemplate
- `OutlineButton`: transparent background, #CCC border, CornerRadius="4", hover fills #F0F0F0, via ControlTemplate
- `BrowseButton`: `BasedOn OutlineButton`, narrower padding
- `SectionHeader` TextBlock: FontSize=11, FontWeight=SemiBold, Foreground=#666, Margin="0,0,0,6"
- `ModernTextBox`: Padding="8,6", BorderBrush=#CCC, focus trigger sets BorderBrush=#0078D4

**Default radio button selections** (currently none set in XAML for new links):
- `LinkTypeJunctionRadioButton IsChecked="True"` — most common type in the data
- `LinkAttributeNoneRadioButton IsChecked="True"`

**Keyboard shortcuts**:
- `IsDefault="True"` on Create button (Enter submits)
- `IsCancel="True"` on Cancel button (Escape closes)

---

## Files changed

| File | Changes |
|---|---|
| `SymbolicLinkManager/MainWindow.xaml` | Separator, x:Name on Create Link, Tag on Recreate MenuItem, rename Add Link label |
| `SymbolicLinkManager/MainWindow.xaml.cs` | Button visibility in `FiltersComboBox_SelectionChanged`, dynamic menu text in `PreviewMouseRightButtonDown` |
| `SymbolicLinkManager/LinkForm.xaml` | Full redesign: SizeToContent, modern styles, layout overhaul |

`LinkForm.xaml.cs` — **no changes**; all code-behind logic remains identical.

---

## Verification

1. Run the app (`dotnet run --project SymbolicLinkManager/SymbolicLinkManager.csproj`)
2. **Separator**: Confirm vertical divider appears between Delete Profile and Create Link
3. **All Links mode**: Create Link visible; Add Link hidden
4. **Select a Built-in profile**: Both Create Link and Add Link hidden
5. **Select a Windows System target**: Both hidden
6. **Select (or create) a user profile**: Only Add Link visible
7. **Scan links**: Right-click a green row → "Recreate Link"; right-click a red row → "Create Link"
8. **LinkForm**: Click Create Link in All Links mode → dialog opens, no horizontal clipping, Browse buttons fully visible, window sized to content, cannot be resized
