# Plan: Polish Copy Profile / Add Link Dialogs + Fix Edit Link Duplicate Bug

## Context

Three related issues in dialog UX:
1. **Copy Profile** uses `InputDialog.cs` — a plain programmatically-built WPF window with no styles, inconsistent with the rest of the app.
2. **Add Link to Profile** (`AddLinkForm.xaml`) uses unstyled Labels, plain TextBoxes, and centered buttons — inconsistent with `LinkForm.xaml`'s modern styling.
3. **Edit Link** always triggers the "duplicate" error because the duplicate check at `LinkForm.xaml.cs:202` compares against all entries in `Links.json`, including the entry being edited, so it always finds a match with itself.

---

## Task 1 — Fix Edit Link duplicate bug + edit mode labels

**File: `SymbolicLinkManager/LinkForm.xaml.cs`**

- Add field: `private readonly LinkPair? _originalLink;`
- In constructor, after `link` is applied: `_originalLink = link;`
- When `link != null`, set `Title = "Edit Link"` and `CreateButton.Content = "Save";`
- Fix duplicate check (~line 202) to exclude the original entry:
  ```csharp
  if (links.Any(l => l.Link == Link.Link && l.Target == Link.Target
      && !(_originalLink != null
           && l.Link == _originalLink.Link
           && l.Target == _originalLink.Target)))
  ```

**File: `SymbolicLinkManager/LinkForm.xaml`**

- Add `x:Name="CreateButton"` to the "Create" button (line ~210).
- **Note:** after adding `x:Name` externally, do Build → Clean Solution in VS before running.

---

## Task 2 — Replace InputDialog with a modern CopyProfileDialog

**New file: `SymbolicLinkManager/CopyProfileDialog.xaml`**

Styled like `LinkForm.xaml`:
- `SizeToContent="WidthAndHeight"`, `MinWidth="360"`, `ResizeMode="NoResize"`, `Background="#F0F0F0"`, `WindowStartupLocation="CenterOwner"`
- `Window.Resources`: AccentButton, OutlineButton, SectionHeader, ModernTextBox styles (copy from `LinkForm.xaml`)
- Content: `<Border Background="White" Padding="24">` → `<StackPanel MinWidth="320">`
  - `<TextBlock Style="{StaticResource SectionHeader}" Text="PROFILE NAME"/>`
  - `<TextBox x:Name="NameTextBox" Style="{StaticResource ModernTextBox}" Margin="0,0,0,24"/>`
  - `<StackPanel Orientation="Horizontal" HorizontalAlignment="Right">`
    - `<Button Content="Cancel" Style="{StaticResource OutlineButton}" IsCancel="True" Margin="0,0,8,0"/>`
    - `<Button x:Name="CopyButton" Content="Copy" Style="{StaticResource AccentButton}" IsDefault="True"/>`

**New file: `SymbolicLinkManager/CopyProfileDialog.xaml.cs`**

- Constructor takes `string defaultName`; sets `NameTextBox.Text = defaultName`, selects all, wires Copy button click to `DialogResult = true`
- Public property `string? ProfileName` returns `NameTextBox.Text`

**File: `SymbolicLinkManager/MainWindow.xaml.cs`** (`CopyProfile_Click`, ~line 1002)

Replace:
```csharp
string? name = InputDialog.Show("Enter a name for your copy of this profile:", "Copy Profile", _activeProfile.Name);
if (string.IsNullOrWhiteSpace(name)) return;
```
With:
```csharp
var dlg = new CopyProfileDialog(_activeProfile.Name) { Owner = this };
if (dlg.ShowDialog() != true) return;
string name = dlg.ProfileName!;
if (string.IsNullOrWhiteSpace(name)) return;
```

**Delete: `SymbolicLinkManager/InputDialog.cs`** — no remaining callers after the above change.

---

## Task 3 — Modernize AddLinkForm styling

**File: `SymbolicLinkManager/AddLinkForm.xaml`**

Full rewrite of layout to match `LinkForm.xaml` pattern:
- Add `Window.Resources` with AccentButton, OutlineButton, SectionHeader, ModernTextBox, ReadOnlyTextBox, FormRadioButton styles (identical to LinkForm).
- Change `Background="#F0F0F0"`, `SizeToContent="WidthAndHeight"`, `ResizeMode="NoResize"`, `WindowStartupLocation="CenterOwner"`.
- Wrap content in `<Border Background="White" Padding="24"><StackPanel MinWidth="400">`.
- Replace each `<Label Content="...">` + `<TextBox>` pair with a section block:
  ```xml
  <TextBlock Style="{StaticResource SectionHeader}" Text="RELATIVE LINK PATH"/>
  <TextBox x:Name="RelativeLinkTextBox" Style="{StaticResource ModernTextBox}" Margin="0,0,0,16" .../>
  ```
- Same for Target path.
- `<Separator Margin="0,0,0,20" Background="#E0E0E0"/>`
- TYPE and ATTRIBUTE as a side-by-side `<Grid>` with two `<StackPanel>`s, each with a SectionHeader and FormRadioButton-styled radios (matching LinkForm layout exactly).
- `<Separator Margin="0,0,0,20" Background="#E0E0E0"/>`
- LINK PREVIEW and TARGET PREVIEW as two stacked section blocks with `ReadOnlyTextBox`.
- Buttons right-aligned: `Cancel` (OutlineButton, IsCancel) + `Add` (AccentButton, IsDefault).

No changes needed to `AddLinkForm.xaml.cs` — the code-behind logic is correct as-is.

---

## Verification

1. **Edit Link bug**: Right-click an existing link in `< All Links >` → Edit Link → leave values unchanged → click Save. Should save without "duplicate" error. Also verify changing link path to a truly duplicate entry still shows the error.
2. **Copy Profile**: Select a Built-in profile → click Copy Profile → confirm a styled dialog with blue "Copy" button and proper text field appears. Confirm the copy is created and selected.
3. **Add Link to Profile**: Select a User profile → click Add Link → confirm the dialog matches LinkForm's visual style (white card, section headers, modern text boxes, right-aligned blue Add button).
