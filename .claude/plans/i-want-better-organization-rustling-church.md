# Plan: Data Directory Reorganization

## Context

All runtime data files (Links.json, profiles) currently sit loose alongside the exe in the output directory. Moving them into a `SymbolicLinkManager/` subdirectory gives a cleaner release layout. This also renames the profile folders to match the three ComboBox categories (SystemProfiles, DefaultProfiles, UserProfiles) and converts the hardcoded `SystemLinkScanner.DefaultTargets` to JSON files for consistency.

`Profiles.json` at the project root is confirmed unused — delete it.

## Target Release Layout

```
SymbolicLinkManager.exe
SymbolicLinkManager/
  Links.json
  SystemProfiles/
    OneDriveRedirects.json
    ShellFolderJunctions.json
  DefaultProfiles/
    CrossDriveRelocation.json
    DeclutterDocuments.json
    DeclutterUserProfile.json
  UserProfiles/          ← created at runtime, not in source
```

## Source Tree Changes

Inside `SymbolicLinkManager/` (the project folder):

1. **Delete** `Profiles.json` (root of project folder — unused).
2. **Create** folder `SymbolicLinkManager/` (mirrors the output subdirectory).
3. **Move** `Profiles/CrossDriveRelocation.json` → `SymbolicLinkManager/DefaultProfiles/CrossDriveRelocation.json`
4. **Move** `Profiles/DeclutterDocuments.json` → `SymbolicLinkManager/DefaultProfiles/DeclutterDocuments.json`
5. **Move** `Profiles/DeclutterUserProfile.json` → `SymbolicLinkManager/DefaultProfiles/DeclutterUserProfile.json`
6. **Create** `SymbolicLinkManager/SystemProfiles/OneDriveRedirects.json` — serialized from the hardcoded `SystemLinkScanner.DefaultTargets[0]`.
7. **Create** `SymbolicLinkManager/SystemProfiles/ShellFolderJunctions.json` — serialized from `DefaultTargets[1]`.
8. **Move** `Links.json` (if present in project root) → `SymbolicLinkManager/Links.json`.
   - If it only exists in `bin/`, create an empty seed file at the new source path so the copy rule fires.

## Code Changes

### `SymbolicLinkManager.csproj`

Replace the existing `ItemGroup` file-copy rules:

```xml
<ItemGroup>
  <None Include="SymbolicLinkManager\Links.json">
    <CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>
  </None>
  <None Include="SymbolicLinkManager\SystemProfiles\*.json">
    <CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>
  </None>
  <None Include="SymbolicLinkManager\DefaultProfiles\*.json">
    <CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>
  </None>
</ItemGroup>
```

Note: `PreserveNewest` (was `Always`) prevents a rebuild from overwriting Links.json edited at runtime.

### `MainWindow.xaml.cs` — path constants (lines 18–23)

```csharp
private static readonly string DataDir =
    Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "SymbolicLinkManager");
private static readonly string LinksJsonPath =
    Path.Combine(DataDir, "Links.json");
private static readonly string SystemProfilesDir =
    Path.Combine(DataDir, "SystemProfiles");
private static readonly string DefaultProfilesDir =
    Path.Combine(DataDir, "DefaultProfiles");
private static readonly string UserProfilesDir =
    Path.Combine(DataDir, "UserProfiles");
```

### `MainWindow.xaml.cs` — `LoadProfiles()` (lines 121–124)

Replace the hardcoded `SystemLinkScanner.DefaultTargets` loop with a file-based load:

```csharp
// Windows System group — loaded from SystemProfiles/
var systemFiles = Directory.Exists(SystemProfilesDir)
    ? Directory.GetFiles(SystemProfilesDir, "*.json").OrderBy(f => f).ToList()
    : new List<string>();
if (systemFiles.Count > 0)
{
    FiltersComboBox.Items.Add(CreateGroupHeader("Windows System"));
    foreach (var file in systemFiles)
        TryAddSystemProfileItem(file);
}
```

Add a new helper alongside `TryAddProfileItem`:

```csharp
private void TryAddSystemProfileItem(string file)
{
    try
    {
        var target = JsonSerializer.Deserialize<SystemLinkTarget>(File.ReadAllText(file),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        if (target == null) return;
        FiltersComboBox.Items.Add(new ComboBoxItem { Content = target.Name, Tag = target });
    }
    catch { }
}
```

Also rename all references to `ProfilesDir` → `DefaultProfilesDir` (used in `LoadProfiles()` lines 127–134).

### `Services/SystemLinkScanner.cs`

Remove the `DefaultTargets` static field (lines 8–43) — it's replaced by JSON files. Keep `Scan(SystemLinkTarget)` unchanged.

## Migration Note

After the first build with the new layout, the old `Links.json` and `UserProfiles/` in the output root will be ignored. Manually copy them into the new `SymbolicLinkManager/` subfolder in the output dir before running.

## Verification

1. `dotnet build` — no errors.
2. Run the app; ComboBox shows "Windows System" group with OneDrive Redirects and Shell Folder Junctions loaded from files.
3. Confirm "Built-in" group still shows the three DefaultProfiles.
4. Save a user profile; verify it appears in `<output>/SymbolicLinkManager/UserProfiles/`.
5. Add/save a link; verify `<output>/SymbolicLinkManager/Links.json` is updated.
6. Rebuild — verify Links.json is not overwritten (PreserveNewest).
