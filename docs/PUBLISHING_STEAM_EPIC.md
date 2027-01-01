# Publishing HOLY FPV to Steam, Epic Games Store & itch.io

This guide documents how to package the standalone Windows 64-bit release build (`export/windows/`) and integrate platform services (leaderboards, achievements, cloud save paths) using the existing [`IPlatformServices`](../src/HolyFpv.Core/Platform/IPlatformServices.cs) abstraction.

---

## 1. Release Build & Export Layout

### Prerequisites
- Portable Godot 4.8 .NET (`tools/godot/Godot_v4.8-stable_mono_win64/`)
- .NET 10 SDK (`dotnet --version`)
- Godot 4.8 .NET export templates installed under `%APPDATA%\Godot\export_templates\4.8.stable.mono\`

### Export Command
Run the full verification suite first, then export the Windows x86_64 Release build:

```powershell
# 1. Run full build, unit tests, map clearance & headless simulation tests
powershell -ExecutionPolicy Bypass -File tools/scripts/verify.ps1

# 2. Export Windows 64-bit Release build
& .\tools\godot\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe `
    --headless --path godot --export-release "Windows Desktop" "../export/windows/HOLY_FPV.exe"
```

### Expected Output (`export/windows/`)
Upload the **entire contents** of `export/windows/` as your Windows x64 depot/artifact root:

```text
export/windows/
├── HOLY_FPV.exe                             # Godot 4.8 Windows x64 runtime executable
├── HOLY_FPV.pck                             # Packed scenes, GLB models, shaders, themes
└── data_HolyFpv.Godot_windows_x86_64/       # Self-contained .NET runtime + HolyFpv.Godot.dll + HolyFpv.Core.dll
```

> **Smoke-test the exported binary** before uploading:
> ```powershell
> & .\export\windows\HOLY_FPV.exe --headless --quit-after 15
> ```
> Confirm exit code `0` with zero script or resource load errors.

---

## 2. Platform Abstraction (`IPlatformServices`)

All storefront integrations sit behind `HolyFpv.Core.Platform.IPlatformServices` (`src/HolyFpv.Core/Platform/IPlatformServices.cs`), keeping `HolyFpv.Core` physics, race timing, and UI decoupled from vendor SDKs:

```csharp
public interface IPlatformServices
{
    string PlatformName { get; }
    string PlayerDisplayName { get; }
    string SaveRootDirectory { get; }
    void UnlockAchievement(string achievementId);
    void SubmitLeaderboardTime(string boardId, double timeSec, bool isRanked);
}
```

- **Default offline implementation:** `LocalPlatformServices` stores local personal bests, calibration, presets, and settings under `user://` (`%APPDATA%\Godot\app_userdata\HOLY FPV\`).
- **Ranked vs. Unranked enforcement:** `SubmitLeaderboardTime` only submits when `isRanked == true` (stock airframe presets with unmodified weight/thrust scale). Custom physics builds remain local-only and display the `UNRANKED` badge automatically.
- **Recommended Leaderboard Board IDs:**
  - `bando_factory_freestyle_5in_3lap` / `bando_factory_freestyle_5in_hotlap`
  - `bando_factory_race_5in_3lap` / `bando_factory_race_5in_hotlap`
  - `bando_factory_cinewhoop_35in_3lap` / `bando_factory_cinewhoop_35in_hotlap`

---

## 3. Steam Publishing (SteamPipe + GodotSteam)

### 3.1 Integrating `GodotSteam` with `IPlatformServices`
1. Install the **GodotSteam** GDExtension (or C# Steamworks.NET NuGet package `Steamworks.NET` in `godot/HolyFpv.Godot.csproj`).
2. Implement `SteamPlatformServices : IPlatformServices` inside `godot/Scripts/Platform/SteamPlatformServices.cs`:
   - `PlatformName` → `"Steam"`
   - `PlayerDisplayName` → `SteamFriends.GetPersonaName()` (or `Steam.GetPersonaName()`)
   - `SaveRootDirectory` → `ProjectSettings.GlobalizePath("user://")` (synced via **Steam Auto-Cloud** rules below)
   - `UnlockAchievement(id)` → `SteamUserStats.SetAchievement(id); SteamUserStats.StoreStats();`
   - `SubmitLeaderboardTime(boardId, timeSec, isRanked)` → if `isRanked`, convert `timeSec` to integer milliseconds (`(int)Math.Round(timeSec * 1000.0)`) and call `UploadLeaderboardScore` (sort method: `Ascending`, display type: `TimeMilliSeconds`).
3. Call `SteamAPI.RunCallbacks()` in `_Process` on `MainController` (or a dedicated `PlatformBootstrap` autoload).
4. Place `steam_appid.txt` only in local dev builds (**never** ship `steam_appid.txt` in the Steam depot; Steam client injects the AppID at launch).

### 3.2 Steam Cloud Configuration
In Steamworks Partner → **Application → Steam Cloud → Auto-Cloud**:
- **Root:** `WinAppDataRoaming`
- **Subdirectory:** `Godot/app_userdata/HOLY FPV`
- **Pattern:** `*.json` (includes `settings.json`, `calibration.json`, `presets/*.json`, `records/*.json` when recursive is enabled)

### 3.3 SteamPipe Build & Depot Scripts
Create `tools/steam/depot_windows_x64.vdf`:

```vdf
"DepotBuildConfig"
{
    "DepotID" "<YOUR_WINDOWS_DEPOT_ID>"
    "ContentRoot" "..\..\export\windows"
    "FileMapping"
    {
        "LocalPath" "*"
        "DepotPath" "."
        "recursive" "1"
    }
    "FileExclusion" "*.pdb"
    "FileExclusion" "steam_appid.txt"
}
```

Create `tools/steam/app_build.vdf`:

```vdf
"appbuild"
{
    "appid" "<YOUR_STEAM_APP_ID>"
    "desc" "HOLY FPV Windows x64 Release"
    "buildoutput" "..\..\export\steam_output"
    "contentroot" "..\..\export\windows"
    "setlive" ""
    "preview" "0"
    "depots"
    {
        "<YOUR_WINDOWS_DEPOT_ID>" "depot_windows_x64.vdf"
    }
}
```

Upload with `steamcmd`:

```powershell
& steamcmd.exe +login <STEAM_BUILDER_ACCOUNT> +run_app_build (Resolve-Path tools\steam\app_build.vdf) +quit
```

### 3.4 Steam Launch Options & Store Checklist
- **Executable:** `HOLY_FPV.exe`
- **OS / Architecture:** Windows 64-bit (`x86_64`)
- **Controller Support:** Declare **Partial / Full Controller Support** and note **USB HID FPV Radio (EdgeTX / OpenTX / ELRS / TBS)** compatibility in the store description.
- **Steam Input:** Recommend **disabling Steam Input translation** for generic HID FPV radios (EdgeTX/OpenTX) so raw 8-axis HID channels reach Godot unmodified; DualSense/Xbox gamepads work with either native HID or Steam Input.

---

## 4. Epic Games Store Publishing (BuildPatchTool + EOS)

### 4.1 Integrating Epic Online Services (EOS) with `IPlatformServices`
1. Add the **Epic Online Services C# SDK** (or `godot-epic-online-services` GDExtension) and configure Product ID, Sandbox ID, Deployment ID, Client ID, and Client Secret via build-time config.
2. Implement `EosPlatformServices : IPlatformServices` inside `godot/Scripts/Platform/EosPlatformServices.cs`:
   - `PlatformName` → `"Epic"`
   - `PlayerDisplayName` → EOS Connect / Auth display name
   - `SaveRootDirectory` → `ProjectSettings.GlobalizePath("user://")` (backed by EOS Player Data Storage or Epic Cloud Save)
   - `UnlockAchievement(id)` → `AchievementsInterface.UnlockAchievements(...)`
   - `SubmitLeaderboardTime(boardId, timeSec, isRanked)` → if `isRanked`, ingest a stat (`StatsInterface.IngestStat`) in milliseconds configured as `MIN` aggregation for the corresponding EOS Leaderboard definition.
3. Tick `PlatformInterface.Tick()` every frame in `_Process`.

### 4.2 Uploading with Epic `BuildPatchTool`
Download `BuildPatchTool` from the Epic Games Developer Portal and upload `export/windows/`:

```powershell
& BuildPatchTool.exe `
    -OrganizationId="<YOUR_ORG_ID>" `
    -ProductId="<YOUR_PRODUCT_ID>" `
    -ArtifactId="<YOUR_ARTIFACT_ID>" `
    -ClientId="<YOUR_BPT_CLIENT_ID>" `
    -ClientSecretEnvVar="EPIC_BPT_CLIENT_SECRET" `
    -Mode="UploadBinary" `
    -BuildRoot="export\windows" `
    -CloudDir="export\epic_cloud_cache" `
    -BuildVersion="1.0.0-win64" `
    -AppLaunch="HOLY_FPV.exe" `
    -AppArgs="" `
    -FileIgnoreList="*.pdb"
```

After upload completes:
1. Open **Epic Games Dev Portal → Artifacts and Binaries** and assign the uploaded `1.0.0-win64` binary to your **Dev** or **Stage** sandbox.
2. Test launch via the **Epic Games Launcher** (verify Vulkan initialization, audio, USB HID controller detection, and Cloud Save sync).
3. Promote the verified build to **Live** upon store approval.

---

## 5. Direct / Beta Distribution via itch.io (`butler`)

For rapid community beta testing with FPV pilots before Steam/Epic launch:

```powershell
# Authenticate once
butler login

# Push Windows x64 build to the win64 channel
butler push export/windows <your-itch-user>/holy-fpv:win64 --userversion 1.0.0

# Check channel status
butler status <your-itch-user>/holy-fpv:win64
```

Include a `.itch.toml` inside `export/windows/` (optional) so the itch desktop app knows the primary launch binary:

```toml
[[actions]]
name = "play"
path = "HOLY_FPV.exe"
platform = "windows"
```

---

## 6. Pre-Release QA Gate Checklist

Before pushing any build to Steam, Epic, or itch.io:
1. `powershell -ExecutionPolicy Bypass -File tools/scripts/verify.ps1` exits `0` (Debug + Release builds, xUnit suite, `MapClearanceVerify.tscn`, `HeadlessSimTest.tscn`).
2. Live GPU visual & performance check (`--path godot -- --verify-visual`) achieves `>= 60 FPS` average on `Medium` preset and zero UI/shader defects.
3. Exported `export/windows/HOLY_FPV.exe --headless --quit-after 15` exits `0` cleanly.
4. No debug symbols (`*.pdb`), `steam_appid.txt`, or local `user://` save files exist inside `export/windows/`.
