# Plan: Inline Link-Type / Attribute Checkboxes per Row

## Context

Currently the 6 property checkboxes (File, Directory, Hard, Junction, Hidden, System) live in a dedicated `PropertiesPanel` row above the list and only become meaningful when a row is selected. The user wants these visible inline — one checkbox per column, to the left of "Link" — for every row at a glance, with abbreviated/aligned column headers.

## Approach

Replace the `PropertiesPanel` StackPanel **and** the two synchronized `ListBox` controls with a single **DataGrid** whose first 6 columns are the checkbox flags and the last 2 are Link / Target paths. The DataGrid gives us built-in column headers that automatically align with cell content, eliminating all the manual scroll-sync and selection-sync glue code.

---

## File Changes

### `SymbolicLinkManager/MainWindow.xaml`

**Outer Grid RowDefinitions**: remove the `Height="Auto"` row that held PropertiesPanel — go from 4 rows to 3.

**Remove** (lines 58–78): the `PropertiesPanel` StackPanel.

**Remove** (lines 81–150): both `DockPanel` blocks containing `LinkListBox` and `TargetListBox`.

**Add** a `DataGrid` at `Grid.Row="2" Grid.ColumnSpan="2"`:

```
x:Name="LinkDataGrid"
ItemsSource="{Binding LinkPairs}"
AutoGenerateColumns="False"
IsReadOnly="True"
SelectionMode="Single" SelectionUnit="FullRow"
CanUserSortColumns="False" CanUserResizeRows="False" CanUserReorderColumns="False"
HeadersVisibility="Column"
```

**RowStyle** — Setter for ContextMenu combining all 7 items:
- Open Link Root, Open Target Root, Recreate Link, Show Link, Hide Link, System Link, Delete Link

`GetContextMenuLinkPair` already resolves via `PlacementTarget.DataContext`; `DataGridRow.DataContext` is the `LinkPair`, so it works unchanged.

**Columns** (in order):

| Name | Header element | Width | Binding |
|------|---------------|-------|---------|
| LF | `<TextBlock Text="LF" ToolTip="Link File"/>` | 28 fixed | `LinkType` param=1 |
| LD | `<TextBlock Text="LD" ToolTip="Link Directory"/>` | 28 fixed | `LinkType` param=2 |
| LH | `<TextBlock Text="LH" ToolTip="Link Hard"/>` | 28 fixed | `LinkType` param=3 |
| LJ | `<TextBlock Text="LJ" ToolTip="Link Junction"/>` | 28 fixed | `LinkType` param=4 |
| AH | `<TextBlock Text="AH" ToolTip="Attribute Hidden"/>` | 28 fixed | `LinkAttribute` param=1 |
| AS | `<TextBlock Text="AS" ToolTip="Attribute System"/>` | 28 fixed | `LinkAttribute` param=2 |
| Link | `DataGridTextColumn` | `Width="*"` | `{Binding Link}` |
| Target | `DataGridTextColumn` | `Width="*"` | `{Binding Target}` |

Each checkbox column is a `DataGridTemplateColumn` with a `CellTemplate` containing:
```xml
<CheckBox IsChecked="{Binding ..., Converter={StaticResource IntEqualsConverter}, ConverterParameter=N, Mode=OneWay}"
          IsEnabled="False" HorizontalAlignment="Center" VerticalAlignment="Center"/>
```

Color coding — preserved via `CellStyle` on the two text columns (not row-level, keeps per-column semantics):
- Link column: `DataTrigger Binding="{Binding LinkValidity}"` → LightGreen (1) / LightCoral (2)
- Target column: `DataTrigger Binding="{Binding TargetValidity}"` → LightGreen (1) / LightCoral (2)

---

### `SymbolicLinkManager/MainWindow.xaml.cs`

**Remove field**: `_isSyncingScroll`

**Constructor** (lines 57–58): remove `LinkListBox.ItemsSource = LinkPairs` and `TargetListBox.ItemsSource = LinkPairs` (DataGrid binds via XAML `ItemsSource="{Binding LinkPairs}"`).

**`FiltersComboBox_SelectionChanged`** (lines 171–173): remove `LinkListBox.ItemsSource` / `TargetListBox.ItemsSource` assignments.

**`LoadProfileLinks`** (lines 195–198): replace the 4 ListBox refresh/selection lines with:
```csharp
LinkDataGrid.UnselectAll();
```

**Remove entirely**:
- `LinkListBox_SelectionChanged` (lines 272–286)
- `TargetListBox_SelectionChanged` (lines 288–302)
- `GetScrollViewer` static helper (lines 304–314)
- `LinkListBox_ScrollChanged` (lines 316–322)
- `TargetListBox_ScrollChanged` (lines 324–330)
- `RefreshPropertiesPanel` (lines 601–608)

**`ScanAllLinks`** (lines 584–593): replace the 4 ListBox lines with:
```csharp
LinkDataGrid.Items.Refresh();
LinkDataGrid.UnselectAll();
```

**All context-menu Click handlers** — change the fallback from `LinkListBox.SelectedItem as LinkPair` to `LinkDataGrid.SelectedItem as LinkPair` (affects: RecreateLink, ShowLink, HideLink, SystemLink, DeleteLink, OpenLinkRoot, OpenTargetRoot — 7 handlers).

**Replace `RefreshPropertiesPanel()` calls** (in RecreateLink, ShowLink, HideLink, SystemLink, DeleteLink) with `LinkDataGrid.Items.Refresh()`. `LinkValidity`/`TargetValidity` already fire `PropertyChanged` (the DataGrid cell styles will auto-update), but `LinkAttribute` does not — `Items.Refresh()` handles that. The `DeleteLink_Click` call can simply be removed (item leaves the collection).

---

## Verification

1. `dotnet build SymbolicLinkManager.sln` — no errors
2. Run the app; confirm:
   - List shows 6 checkbox columns then Link then Target, with column headers LF LD LH LJ AH AS Link Target
   - Hovering a header shows the tooltip (e.g. "Link File")
   - Checkboxes reflect the correct type/attribute for each row without needing to click
   - Green/red coloring on Link and Target cells still works
   - Right-click on any row shows all 7 context menu items and they function correctly
   - Scan Links updates colors and resets selection
   - Profile switching works (links reload, selection clears)
