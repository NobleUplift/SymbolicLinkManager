# Profile Expansion Plan

## Context

Two batch scripts (Nicholas and Patrick) used to manage symlinks manually. This plan extracts their repeating patterns into new/updated built-in profiles. The user explicitly requested a "Treat AppData\Roaming as $HOME" profile for Linux-style dotfiles.

**Variable substitution note**: `VariableExpander.cs` uses case-sensitive `string.Replace`, so `%PUBLIC:C=D%` (uppercase C) correctly yields `D:\Users\Public` without mangling the lowercase `c` in "Public". Same applies to `%APPDATA:C=D%`, `%LOCALAPPDATA:C=D%`, and `%PROGRAMDATA:C=D%`.

---

## Change 1 — New profile: "Cross-Drive Relocation: AppData\Roaming as $HOME"

**File**: `SymbolicLinkManager/DefaultProfiles/TreatAppDataRoamingAsHome.json`

Linux tools (Eclipse, Maven, NetBeans, Perforce, git, etc.) dump dotfiles directly into `%USERPROFILE%` on Windows. This profile redirects those into `%APPDATA%` where they belong.

- Directories → Junction (LinkType 4, no admin needed)
- Files → File symlink (LinkType 1, requires admin)
- `.ssh` → Hidden (LinkAttribute 1)

```json
{
  "Name": "Cross-Drive Relocation: AppData\\Roaming as $HOME",
  "IsReadOnly": true,
  "DefaultLinkRoots": [ "%USERPROFILE%" ],
  "DefaultTargetRoots": [ "%APPDATA%" ],
  "Links": [
    { "RelativeLinkPath": ".eclipse",        "RelativeTargetPath": ".eclipse",        "LinkType": 4, "LinkAttribute": 0 },
    { "RelativeLinkPath": ".m2",             "RelativeTargetPath": ".m2",             "LinkType": 4, "LinkAttribute": 0 },
    { "RelativeLinkPath": ".netbeans",       "RelativeTargetPath": ".netbeans",       "LinkType": 4, "LinkAttribute": 0 },
    { "RelativeLinkPath": ".netbeans-derby", "RelativeTargetPath": ".netbeans-derby", "LinkType": 4, "LinkAttribute": 0 },
    { "RelativeLinkPath": ".p4merge",        "RelativeTargetPath": ".p4merge",        "LinkType": 4, "LinkAttribute": 0 },
    { "RelativeLinkPath": ".p4qt",           "RelativeTargetPath": ".p4qt",           "LinkType": 4, "LinkAttribute": 0 },
    { "RelativeLinkPath": ".ssh",            "RelativeTargetPath": ".ssh",            "LinkType": 4, "LinkAttribute": 1 },
    { "RelativeLinkPath": ".gitconfig",      "RelativeTargetPath": ".gitconfig",      "LinkType": 1, "LinkAttribute": 0 },
    { "RelativeLinkPath": ".drjava",         "RelativeTargetPath": ".drjava",         "LinkType": 1, "LinkAttribute": 0 }
  ]
}
```

**Relationship with CrossDriveRelocation**: That profile already has `.eclipse`, `.m2`, `.ssh` creating direct `C:\Users\…` → `D:\Users\…\AppData\Roaming\…` links in one step. This new profile is the same-drive version (or a composable alternative). No conflict — they create identical link paths but target differently; users would choose one approach.

---

## Change 2 — Modify CrossDriveRelocation.json: rename + add standard shell folders

**File**: `SymbolicLinkManager/DefaultProfiles/CrossDriveRelocation.json`

Rename `"Name"` from `"Cross-Drive Relocation"` to `"Cross-Drive Relocation: User Profile"`.

Both scripts redirect Desktop, Documents, Music, Pictures, Videos. Only Downloads is currently in this profile. Add the missing five with LinkType 4 (Junction), LinkAttribute 1 (Hidden — matches the `ATTRIB +H` both scripts apply):

```json
{ "RelativeLinkPath": "Desktop",   "RelativeTargetPath": "Desktop",   "LinkType": 4, "LinkAttribute": 1 },
{ "RelativeLinkPath": "Documents", "RelativeTargetPath": "Documents", "LinkType": 4, "LinkAttribute": 1 },
{ "RelativeLinkPath": "Music",     "RelativeTargetPath": "Music",     "LinkType": 4, "LinkAttribute": 1 },
{ "RelativeLinkPath": "Pictures",  "RelativeTargetPath": "Pictures",  "LinkType": 4, "LinkAttribute": 1 },
{ "RelativeLinkPath": "Videos",    "RelativeTargetPath": "Videos",    "LinkType": 4, "LinkAttribute": 1 }
```

Insert before the existing `Downloads` entry so shell folders are grouped together.

---

## Change 3 — New profile: "Cross-Drive Relocation: AppData\Roaming"

**File**: `SymbolicLinkManager/DefaultProfiles/AppDataRoamingCrossDrive.json`

Moves common app data in `%APPDATA%` from C: to D:. Both users have Mozilla, MySQL, Skype, TS3Client. File symlinks (.gitconfig, .gitk) require admin.

```json
{
  "Name": "Cross-Drive Relocation: AppData\\Roaming",
  "IsReadOnly": true,
  "DefaultLinkRoots": [ "%APPDATA%" ],
  "DefaultTargetRoots": [ "%APPDATA:C=D%" ],
  "Links": [
    { "RelativeLinkPath": "Mozilla",     "RelativeTargetPath": "Mozilla",     "LinkType": 4, "LinkAttribute": 0 },
    { "RelativeLinkPath": "MySQL",       "RelativeTargetPath": "MySQL",       "LinkType": 4, "LinkAttribute": 0 },
    { "RelativeLinkPath": "Skype",       "RelativeTargetPath": "Skype",       "LinkType": 4, "LinkAttribute": 0 },
    { "RelativeLinkPath": "TS3Client",   "RelativeTargetPath": "TS3Client",   "LinkType": 4, "LinkAttribute": 0 },
    { "RelativeLinkPath": "FileZilla",   "RelativeTargetPath": "FileZilla",   "LinkType": 4, "LinkAttribute": 0 },
    { "RelativeLinkPath": "Ubisoft",     "RelativeTargetPath": "Ubisoft",     "LinkType": 4, "LinkAttribute": 0 },
    { "RelativeLinkPath": ".minecraft",  "RelativeTargetPath": ".minecraft",  "LinkType": 4, "LinkAttribute": 0 },
    { "RelativeLinkPath": ".m2",         "RelativeTargetPath": ".m2",         "LinkType": 4, "LinkAttribute": 0 },
    { "RelativeLinkPath": ".ssh",        "RelativeTargetPath": ".ssh",        "LinkType": 4, "LinkAttribute": 1 },
    { "RelativeLinkPath": ".gitconfig",  "RelativeTargetPath": ".gitconfig",  "LinkType": 1, "LinkAttribute": 0 },
    { "RelativeLinkPath": ".gitk",       "RelativeTargetPath": ".gitk",       "LinkType": 1, "LinkAttribute": 0 }
  ]
}
```

---

## Change 4 — New profile: "Cross-Drive Relocation: AppData\Local"

**File**: `SymbolicLinkManager/DefaultProfiles/AppDataLocalCrossDrive.json`

Patrick redirects `AppData\Local\Google` (whole folder); Nicholas redirects `Google\Chrome` (subfolder). Using Patrick's broader approach.

```json
{
  "Name": "Cross-Drive Relocation: AppData\\Local",
  "IsReadOnly": true,
  "DefaultLinkRoots": [ "%LOCALAPPDATA%" ],
  "DefaultTargetRoots": [ "%LOCALAPPDATA:C=D%" ],
  "Links": [
    { "RelativeLinkPath": "Google",            "RelativeTargetPath": "Google",            "LinkType": 4, "LinkAttribute": 0 },
    { "RelativeLinkPath": "Microsoft\\OneNote","RelativeTargetPath": "Microsoft\\OneNote","LinkType": 4, "LinkAttribute": 0 },
    { "RelativeLinkPath": "Tor",               "RelativeTargetPath": "Tor",               "LinkType": 4, "LinkAttribute": 0 }
  ]
}
```

---

## Change 5 — New profile: "Cross-Drive Relocation: Public Folders"

**File**: `SymbolicLinkManager/DefaultProfiles/PublicFoldersCrossDrive.json`

Both scripts redirect `C:\Users\Public\*` to `D:\Users\Public\*`. `%PUBLIC%` = `C:\Users\Public`; `%PUBLIC:C=D%` = `D:\Users\Public` (case-sensitive replace, `c` in "Public" is lowercase and unaffected).

```json
{
  "Name": "Cross-Drive Relocation: Public Folders",
  "IsReadOnly": true,
  "DefaultLinkRoots": [ "%PUBLIC%" ],
  "DefaultTargetRoots": [ "%PUBLIC:C=D%" ],
  "Links": [
    { "RelativeLinkPath": "Desktop",   "RelativeTargetPath": "Desktop",   "LinkType": 4, "LinkAttribute": 1 },
    { "RelativeLinkPath": "Documents", "RelativeTargetPath": "Documents", "LinkType": 4, "LinkAttribute": 1 },
    { "RelativeLinkPath": "Music",     "RelativeTargetPath": "Music",     "LinkType": 4, "LinkAttribute": 1 },
    { "RelativeLinkPath": "Pictures",  "RelativeTargetPath": "Pictures",  "LinkType": 4, "LinkAttribute": 1 },
    { "RelativeLinkPath": "Videos",    "RelativeTargetPath": "Videos",    "LinkType": 4, "LinkAttribute": 1 }
  ]
}
```

---

## Change 6 — New profile: "Cross-Drive Relocation: ProgramData"

**File**: `SymbolicLinkManager/DefaultProfiles/ProgramDataCrossDrive.json`

Both scripts move `%PROGRAMDATA%` entries to D:. `%PROGRAMDATA:C=D%` = `D:\ProgramData` (no `C` in "ProgramData" other than the drive letter).

```json
{
  "Name": "Cross-Drive Relocation: ProgramData",
  "IsReadOnly": true,
  "DefaultLinkRoots": [ "%PROGRAMDATA%" ],
  "DefaultTargetRoots": [ "%PROGRAMDATA:C=D%" ],
  "Links": [
    { "RelativeLinkPath": "MySQL", "RelativeTargetPath": "MySQL", "LinkType": 4, "LinkAttribute": 0 }
  ]
}
```

---

## Not included

- **Steam/Origin game binaries** — Steam's own library folder feature handles this better.
- **Game-specific AppData entries** (uTorrent, Xfire, Dwarfs, Natural Selection 2, PAYDAY 2) — already covered or too app-specific; could be added to DeclutterDocuments in a separate pass.
- **Documents → AppData junctions** (DisplayFusion Backups, Gizmo, WebCam Media, Curse in Documents) — Nicholas-specific, not a general pattern.
- **"My Games" → "Saved Games" alias** — `Documents\My Games` as a dir symlink pointing to `Saved Games\`. Worth a future discussion but needs clarification on whether `RelativeTargetPath: ""` (pointing to the root itself) is supported.
- **Amnesia/Source mod paths** — one-off custom content symlinks, too specific.

---

## Verification

1. Build: `dotnet build SymbolicLinkManager.sln`
2. Run the app and open the profile ComboBox — verify all new profiles appear under "Built-in" group with correct names.
3. For each new profile, select it and confirm the link list renders without errors.
4. Test "Cross-Drive Relocation: AppData\Roaming as $HOME" end-to-end: create a test `.eclipse` folder in `%APPDATA%`, run Create Link — confirm junction created at `%USERPROFILE%\.eclipse`.
5. Confirm `%PUBLIC:C=D%` expands correctly by opening a profile using it in the app (or adding a unit test to VariableExpander if desired).
