# Plan: Convert ShellFolderJunctions to Profile Format

## Context

`ShellFolderJunctions.json` is currently a `SystemLinkTarget` (scan-only) — it tells the scanner which paths to probe for reparse points but carries no target information. This makes it useless in two ways:

1. Links discovered from it never get a `ProfileId` stamped (because `AssignMissingProfileIds` only iterates `Profile`-format entries), so the Profile column in `< All Links >` stays blank.
2. The app has no knowledge of *where* each junction should point, so deleted links cannot be recreated.

The fix is a pure data change: replace the file content with a proper `Profile` format. No C# code changes are needed — `TryAddSystemProfileItem` already detects the format at load time by checking for the `PathsToCheck` property, and falls through to `Profile` deserialization when it's absent.

## Implementation

**File to replace:** `SymbolicLinkManager/SymbolicLinkManager/SystemProfiles/ShellFolderJunctions.json`

Replace the entire file with:

```json
{
  "Name": "Shell Folder Junctions",
  "IsReadOnly": true,
  "DefaultLinkRoots": [ "%USERPROFILE%" ],
  "DefaultTargetRoots": [ "%USERPROFILE%" ],
  "Links": [
    { "RelativeLinkPath": "Application Data", "RelativeTargetPath": "AppData\\Roaming",                                        "LinkType": 4, "LinkAttribute": 2 },
    { "RelativeLinkPath": "Cookies",          "RelativeTargetPath": "AppData\\Roaming\\Microsoft\\Windows\\Cookies",           "LinkType": 4, "LinkAttribute": 2 },
    { "RelativeLinkPath": "Local Settings",   "RelativeTargetPath": "AppData\\Local",                                          "LinkType": 4, "LinkAttribute": 2 },
    { "RelativeLinkPath": "My Documents",     "RelativeTargetPath": "Documents",                                               "LinkType": 4, "LinkAttribute": 2 },
    { "RelativeLinkPath": "My Music",         "RelativeTargetPath": "Music",                                                   "LinkType": 4, "LinkAttribute": 2 },
    { "RelativeLinkPath": "My Pictures",      "RelativeTargetPath": "Pictures",                                                "LinkType": 4, "LinkAttribute": 2 },
    { "RelativeLinkPath": "My Videos",        "RelativeTargetPath": "Videos",                                                  "LinkType": 4, "LinkAttribute": 2 },
    { "RelativeLinkPath": "NetHood",          "RelativeTargetPath": "AppData\\Roaming\\Microsoft\\Windows\\Network Shortcuts", "LinkType": 4, "LinkAttribute": 2 },
    { "RelativeLinkPath": "PrintHood",        "RelativeTargetPath": "AppData\\Roaming\\Microsoft\\Windows\\Printer Shortcuts", "LinkType": 4, "LinkAttribute": 2 },
    { "RelativeLinkPath": "Recent",           "RelativeTargetPath": "AppData\\Roaming\\Microsoft\\Windows\\Recent",           "LinkType": 4, "LinkAttribute": 2 },
    { "RelativeLinkPath": "SendTo",           "RelativeTargetPath": "AppData\\Roaming\\Microsoft\\Windows\\SendTo",           "LinkType": 4, "LinkAttribute": 2 },
    { "RelativeLinkPath": "Start Menu",       "RelativeTargetPath": "AppData\\Roaming\\Microsoft\\Windows\\Start Menu",       "LinkType": 4, "LinkAttribute": 2 },
    { "RelativeLinkPath": "Templates",        "RelativeTargetPath": "AppData\\Roaming\\Microsoft\\Windows\\Templates",        "LinkType": 4, "LinkAttribute": 2 }
  ]
}
```

**Why these roots work:** Every one of the 13 link paths is directly under `%USERPROFILE%` (e.g. `Application Data`, `NetHood`), and every target is also under `%USERPROFILE%` (e.g. `AppData\Roaming`, `AppData\Roaming\Microsoft\Windows\Network Shortcuts`). Using identical link and target roots with distinct relative paths is exactly the pattern the Profile format was designed for.

**LinkAttribute note:** Windows sets both Hidden and System on these junctions. `LinkAttributeEnum` currently has no combined value (`Hidden=1`, `System=2` are separate). Using `System=2` is the more significant of the two; the Hidden attribute can be set manually if needed. A future `HiddenAndSystem=3` enum value + `RunAttrib` update is out of scope here.

## How It Fixes `< All Links >` Profile Column

`AssignMissingProfileIds` iterates all `ComboBoxItem { Tag: (Profile p, string fp) }` entries. `OneDriveRedirects.json` (also in `SystemProfiles/` as a `Profile`) is already picked up this way. Once `ShellFolderJunctions.json` becomes a `Profile`, its entries participate in the same matching: the scanner expands `%USERPROFILE%`, computes the relative suffix (e.g. `NetHood`), and matches it against `RelativeLinkPath`. The ProfileId is then stamped as `"SystemProfiles/ShellFolderJunctions.json"`.

## Verification

1. Build and run the app.
2. Select "Shell Folder Junctions" in the profile dropdown — it should display all 13 entries with Link = `%USERPROFILE%\<name>` and Target = `%USERPROFILE%\<path>`.
3. Click "Refresh Links" in `< All Links >`. Links whose paths match (e.g. `Application Data`, `NetHood`) should have their Profile column populated with "Shell Folder Junctions".
4. Verify the profile shows in the "Windows System" group (not "Built-in"), same as OneDrive Redirects.
5. Verify "Copy Profile" button is hidden when this profile is selected (system profile behavior).
