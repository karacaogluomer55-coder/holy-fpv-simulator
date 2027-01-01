# HOLY FPV — Complete Handoff & Next-Iteration Specification (For OpenCode / Continuing Agents)

**Last Updated:** 2027-01-02  
**Current Released Version:** `v3.0.0` (Latest on GitHub)  
**Git Branch / HEAD:** `main` (clean, all feature branches merged & pushed)  
**GitHub Repo:** `https://github.com/karacaogluomer55-coder/holy-fpv-simulator`  
**GitHub Pages Showcase:** `https://karacaogluomer55-coder.github.io/holy-fpv-simulator/`  
**User Language:** Turkish (respond to the user in clear, natural Turkish; keep code/identifiers/docs clean).

---

## 1. Environment & Local Machine State

| Tool / Component | Exact Installed State / Path |
| :--- | :--- |
| **OS & Hardware** | Windows 11 · AMD Ryzen 7 7730U (8C/16T) · AMD Radeon Vega 8 iGPU (no dGPU) · 16 GB RAM |
| **Workspace Root** | `C:\Users\karac\Desktop\Holy freestyle_fpv simulater` |
| **Portable Godot 4.8 `.NET`** | `tools\godot\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe` (gitignored) |
| **Godot Export Templates** | Installed in `%APPDATA%\Godot\export_templates\4.8.stable.mono\` |
| **.NET SDK** | `.NET 11.0.101` (`HolyFpv.Core`, `HolyFpv.Core.Tests`, `HolyFpv.Godot` all target `net10.0` + `Godot.NET.Sdk/4.8.0`) |
| **Blender** | `C:\Program Files\Blender Foundation\Blender 5.3\blender.exe` (bundled Python w/ `numpy` at `...\5.3\python\bin\python.exe`) |
| **GitHub CLI (`gh`)** | Authenticated as `karacaogluomer55-coder` (`repo`, `gist`, `read:org`, `workflow`) |
| **Design System Reference** | `C:\Users\karac\Downloads\awesome-design-md-main\design-md\bmw-m\DESIGN.md` (BMW M Motorsport dark theme) |
| **Current Windows Exports** | `export\windows\HOLY_FPV.exe` (v3.0.0), `export\HOLY_FPV_v3.0.0_Windows_x64.zip` (`87.1 MB`) |

---

## 2. Everything Completed So Far (`v1.0.0-mvp` → `v2.0.0` → `v3.0.0`)

### Release History (All Merged to `main`, Tagged & Published on GitHub Releases)
1. **`v1.0.0-mvp`** (`chore/setup-repo-and-godot`, `feat/physics-core`, `feat/input-and-calibration`, `feat/race-ghost-platform`, `feat/3d-assets-and-bando-map`, `feat/godot-drone-audio-camera-ui`, `chore/qa-and-release-build`)
   - Pure-C# **480 Hz Quadcopter Physics Engine** (`HolyFpv.Core.Physics`): 4-motor asymmetric RPM spin-up/braking lag, inflow thrust attenuation, reaction yaw torque, anisotropic drag, deterministic propwash turbulence, 4S/6S LiPo OCV + internal resistance sag + infinite battery toggle, Actual & Betaflight rate curves, 3-axis PID (D-on-measurement LPF, anti-windup, Airmode), Acro/Angle/Horizon, Betaflight Manual-Arm high-throttle (>5%) safety lockout, Turtle Mode, optional Realistic Damage (per-arm prop bend/motor failure).
   - **3 Stock Quads + Custom Garage:** `5" Freestyle 6S` (650g, 7.2:1 TWR, 25°/115°), `5" Race 6S` (500g, 10.2:1 TWR, 40°/120°), `3.5" Cinewhoop 4S` (320g, 5.1:1 TWR, 15°/110°), JSON preset CRUD + Reset-to-Stock (`PresetStore`).
   - **Universal Controller Engine:** USB HID FPV radios (RadioMaster, EdgeTX, OpenTX, TBS, BetaFPV, Mode 1–4 + analog CH5–CH8 2/3-pos AUX switch thresholds & digital buttons), DualShock 4 / DualSense 5 (`SpringCenterZero` & `FullRange`), smooth Keyboard+Mouse flight mapper, Calibration Wizard (`user://calibration.json`).
   - **Bando Factory + 14-Gate Closed-Loop Race Engine:** Tunneling-proof segment-plane gate detection, 3-Lap Race & Rolling Hotlap, split deltas, per-stock-drone PBs (`UNRANKED` for custom physics), 30 Hz Ghost Recorder & Slerp Player, `IPlatformServices` Steam/Epic seam.
   - **Procedural 4-Motor Audio & BMW M UI + Betaflight OSD:** 44.1 kHz C# `AudioStreamGenerator` brushless harmonic/propwash/wind/impact/gate synthesizer + full UI & OSD.

2. **`v2.0.0`** (`feat/v2-analog-vtx-and-core`, `feat/v2-pbr-textures-and-assets`, `feat/v2-forward-plus-atmosphere-and-analog`, `feat/v2-stadium-and-track-builder`, `chore/v2-qa-and-release`, `docs/github-showcase-and-pages`)
   - Upgraded renderer to **Godot 4.8 `Forward+` Vulkan** with 4 quality tiers (`Low` / `Medium` / `High` [Default] / `Ultra` with SDFGI) and 3 **Times of Day** (`GoldenHour`, `OvercastWet`, `NightNeon`).
   - Generated **21 seamless 1024×1024 PBR textures** (VRAM BC7/S3TC + mipmaps) across 7 sets (`asphalt_wet`, `concrete_industrial`, `rust_corrugated`, `stadium_turf`, `dirt_track`, `carbon_weave`, `wood_crate`) + `yard_pbr_wet.gdshader` wet puddle SSR reflections.
   - Implemented **5.8 GHz Analog VTX Signal Model (`VtxSignalModel`)** with 60 Hz multi-segment 3D concrete-wall occlusion raycast, real-time RF snow/scanlines/NTSC chroma bleed/rolling sync-tear/impact breakout in `fpv_lens.gdshader`, live OSD `RSSI % R1 600mW` + `! LOW RSSI !`, and `Analog 5.8G` / `Digital HD` / `Clean` switcher.
   - Built **Empty Stadium Arena (`StadiumArena.tscn`, 180×120m)** + **In-Game Track & Texture Builder (`TrackBuilderController`, `TrackBuilderHud`)**: 12 placeable objects, 9 surface materials, 5 arena ground textures, Undo/Redo (`Ctrl+Z`/`Ctrl+Y`), JSON Save/Load (`user://tracks/`), Sample 8-Gate track, and 1-click `TEST FLY` & `RACE TRACK`.
   - Added ground-effect propwash dust particles, 6 Bando environment props, MIT `LICENSE`, `README.md`, `CHANGELOG.md`, `CONTRIBUTING.md`, and Hallmark-verified (`0 FAIL`) **GitHub Pages** site (`docs/index.html`).

3. **`v3.0.0`** (`feat/v3-physics-realism-and-audio-opt`, `feat/v3-megafactory-and-horizon-assets`, `feat/v3-physical-sky-sun-and-optimization`, `chore/v3-qa-release-and-showcase`)
   - **Expanded 84×52×22m Mega-Factory (`bando_factory_hall.glb`):** Sawtooth steel roof trusses, 2 collapsed dive skylights, 38m safety-yellow double-girder bridge crane (cab + hanging hook), 2-tier steel mezzanines & stairs, West turbine wing with twin giant riveted boiler tanks & 3 curved flyable overhead pipe arches, switchgear, 16 high-bay lamps, exterior loading dock — material-merged into **7 draw calls** (`20,008` tris) with 0 gate intrusions.
   - **Outdoor World Realism:** Custom `realistic_sky.gdshader` (Rayleigh+Mie HDR sun disc, volumetric clouds, horizon haze, starry moonlit night), `bando_horizon_ring.glb` (360° valley hills + distant cooling towers/smokestacks in 3 shadowless draw calls), raycast-occluded optical sun lens glare in `fpv_lens.gdshader` + `FpvCameraRig.cs`.
   - **Physics Realism:** `GroundEffectModel` (Cheeseman-Bennett `+14–16%` thrust cushion within `0.65m`) + `WindModel` (`Calm`/`LightBreeze`/`Gusty` with altitude shear + `90%` indoor shelter under Mega-Factory roof).
   - **Deep Optimization:** Draw calls cut **`-35%`** (`445 → 290`), Godot Occlusion Culling (`4` solid-wall `BoxOccluder3D`s), 145m prop LOD + shadow culling, zero-alloc `DroneRig` cached raycasts, batched `PropAudioEngine` `PushBuffer(ReadOnlySpan<Vector2>)`, static sky radiance cubemap (`+11–14 FPS`), and AMD FSR 1.0 (`Native 100%` / `FSR 80%` / `FSR 67%`).

### Verified Baseline Health (v3.0.0)
- **`verify.ps1`:** 100% PASS — Debug & Release builds (0w/0e), **182/182** xUnit core tests, `MapClearanceVerify.tscn` (67 colliders, 90 PBR surfaces, 14/14 gates clear), `HeadlessSimTest.tscn` **13/13** checks.
- **Radeon Vega 8 iGPU Benchmarks (1280×720, VSync OFF, Forward+):**
  - `Medium`: **77.3 FPS** (`71.9` 1% low, `5.60 ms` GPU, `291` draws)
  - `High (Default, Native)`: **64.8 FPS** (`53.1` 1% low, `7.82 ms` GPU, **`290` draws**)
  - `High (FSR 80%)`: **68.2 FPS** (`58.6` 1% low, `6.79 ms` GPU, **`290` draws**)
  - `Ultra (SDFGI + 2× MSAA)`: **33.3 FPS** (`20.4` 1% low, `22.23 ms` GPU, `415` draws)

---

## 3. Repository & Key File Map

```text
src/
├── HolyFpv.Core/
│   ├── Builder/      # TrackEnums.cs, CustomTrackDefinition.cs, TrackUndoStack.cs, CustomTrackStore.cs
│   ├── Damage/       # DamageModel.cs
│   ├── Input/        # StickCommand.cs, RawInputFrame.cs, AuxSwitchBinding.cs, ControllerProfile.cs, InputProcessor.cs, KbmFlightMapper.cs, CalibrationStore.cs
│   ├── Physics/      # FlightMode.cs, RateProfile.cs, PidController.cs, ArmingStateMachine.cs, MotorModel.cs, AeroDragModel.cs, BatteryModel.cs, GroundEffectModel.cs, WindModel.cs, FlightState.cs, PhysicsStepOutput.cs, QuadPhysicsStepper.cs
│   ├── Platform/     # IPlatformServices.cs, LocalPlatformServices.cs
│   ├── Presets/      # QuadParameters.cs, DronePresetCatalog.cs, PresetStore.cs
│   ├── Race/         # GateDefinition.cs, RaceCourse.cs, BandoCourseData.cs, RaceSession.cs, GhostTrack.cs, RaceRecordStore.cs
│   ├── UI/           # OsdFormatter.cs
│   └── Video/        # VideoFeedMode.cs, VtxSignalState.cs, VtxSignalModel.cs
└── HolyFpv.Core.Tests/  # 182 xUnit tests covering every Core subsystem

godot/
├── project.godot, HolyFpv.Godot.csproj, HolyFpv.Godot.sln, export_presets.cfg
├── Assets/
│   ├── Models/       # 24 Blender 5.3 .glb files (3 drones, 84m Mega-Factory, Silo, Horizon Ring, Stadium, props, gates, builder pieces)
│   ├── Shaders/      # fpv_lens.gdshader, realistic_sky.gdshader, yard_pbr_wet.gdshader, stadium_ground.gdshader, gate_led.gdshader, ghost_holo.gdshader
│   ├── Textures/     # 21 seamless 1024x1024 PBR PNGs (VRAM BC7/S3TC + mipmaps)
│   └── Themes/       # BmwMotorsportTheme.tres
├── Scenes/
│   ├── Main.tscn, Drone/DroneRig.tscn, Maps/BandoFactory.tscn, Maps/StadiumArena.tscn
│   └── Tests/MapClearanceVerify.tscn, HeadlessSimTest.tscn
└── Scripts/
    ├── Audio/PropAudioEngine.cs
    ├── Builder/TrackBuilderController.cs, TrackMaterialLibrary.cs
    ├── Camera/FpvCameraRig.cs
    ├── Input/GodotInputBridge.cs
    ├── Maps/AtmosphereController.cs, BandoMapColliders.cs, StadiumArenaController.cs
    ├── Race/GateVisual.cs, GhostVisual.cs, RaceCourseManager.cs
    ├── Simulation/DroneRig.cs
    ├── Tests/MapClearanceVerify.cs, HeadlessSimTest.cs
    └── UI/           # MainController.cs, BmwMotorsportStyle.cs, MainMenu.cs, PauseMenu.cs, SettingsPanel.cs, TuningPanel.cs, CalibrationWizard.cs, TrackBuilderHud.cs, BetaflightOsd.cs, ArtificialHorizonControl.cs, StickOverlay.cs, RaceSummary.cs

docs/
├── index.html, tokens.css, styles.css, app.js, .nojekyll   # GitHub Pages showcase site (Hallmark sloplint 0 FAIL)
├── screenshots/                                            # v2_* and v3_* live GPU PNG captures
├── PUBLISHING_STEAM_EPIC.md
├── HANDOFF_OPENCODE.md                                     # This file
└── superpowers/{specs,plans}/                              # All v1, v2, v3 specs & plans
```

---

## 4. QUEUED NEXT MILESTONE — User's Exact Requests (`v3.1` / `v4.0`)

The user just requested **three concrete upgrades** right before potentially switching to OpenCode. **Start here!**

### Request A — Authentic Analog FPV Goggle UI / HUD ("gözlük arayüzü böyle olsun analogda")
- **IMPORTANT FIRST QUESTION TO ASK USER:** In the user's Turkish message (`"gözlük arayüzü böyle olsun analogda"`), **no reference image was attached**. Before finalizing the exact pixel layout, ask the user to **paste/attach their reference analog goggle OSD screenshot** (or confirm whether they want classic FatShark/Skyzone 4:3 analog Betaflight MAX7456 style)!
- **Target Implementation (`BetaflightOsd.cs`, `fpv_lens.gdshader`, `FpvCameraRig.cs`, `OsdFormatter.cs`):**
  - When `VideoFeedMode == AnalogVtx`, render an authentic **Analog FPV Goggle HUD** instead of the generic digital overlay:
    - Classic crisp **Betaflight MAX7456 pixel-grid OSD aesthetic** (bold outlined white retro-blocky telemetry, authentic placement: top-left callsign/craft name + armed timer, top-right VTX `R:1:600` + `RSSI 98%` + `LQ 2:100`, center clean crosshair & pitch ticks, bottom-left pack/cell voltage `24.7V` / `4.12V` + `mAh` drawn + Amps, bottom-right `ACRO` / `ANGL` + `THR %` + optional `REC ●` DVR blink indicator!).
    - Optional toggleable **4:3 Analog Goggle Frame / Subtle Vignette Bezel** (subtle rounded CRT goggle edge mask so it genuinely feels like looking through analog goggles, while keeping `DigitalHd` & `Clean` full 16:9 widescreen!).
    - Keep `F1` OSD cycle (`Full` / `Minimal` / `Off`) and clean readability over both bright sky and dark concrete.

### Request B — Further Outdoor & World Visual Polish ("ayrıca etrafı biraz daha güzelleştir")
- **Target Implementation (`tools/blender/build_assets.py`, `godot/Scenes/Maps/BandoFactory.tscn`, `godot/Assets/Shaders/`):**
  - Make the outdoor Bando Yard & Stadium surroundings feel richer, more alive, and less bare around the edges:
    - Add rich industrial storytelling props outside the factory (e.g., abandoned rusted flatbed truck/trailer or forklift parked near the loading dock, concrete parking/lane markings & weathered oil stains, overhead sagging power cables strung between light poles, perimeter concrete curb + grass/weed clusters along fence lines, rusted corrugated perimeter sheds, faded industrial warning signs / weathered stencil decals on concrete walls).
    - Add **subtle volumetric-feel sunlit light-shaft planes (god-ray dust beams)** slanting down through the two Mega-Factory roof skylights in `GoldenHour`!
    - Enrich `bando_horizon_ring.glb` with layered treeline silhouettes around the perimeter fence so the transition from yard concrete → valley hills looks seamless and organic.
  - **Hard Constraints:**
    - Merge repeated small props by material / use `MultiMeshInstance3D` & `VisibilityRangeEnd` LOD culling so draw calls stay **`<= 320`** and Radeon Vega 8 `High` stays **`>= 60 FPS`**!
    - Run `MapClearanceVerify.tscn` after every map edit so ALL 14 Bando race gates & `r = 1.2m` corridors stay **100% unobstructed**.

### Request C — Complete UI Restoration: Cleaner, More Readable, Simpler Navigation ("ardından ui daha okunur daha basit navigasyonu olsun her şeyi bir yere koymaya çalışma yani bir ui restorasyonu yapcaz")
- **Core Problem to Solve:** Currently several UI screens try to pack too many controls into a single flat panel (`MainMenu` crams Map + Time of Day + Drone Card + 7 buttons into one left column; `SettingsPanel` crams Graphics + FSR + Time of Day + Wind + VTX + Fisheye + VSync + 4 Audio sliders + Mouse controls onto one screen; `CalibrationWizard` stacks Steps 1–4 all at once; `TrackBuilderHud` keeps both full left & right docks open continuously).
- **Restoration Blueprint (Keep BMW M Motorsport Dark Precision Identity, Dramatically Increase Simplicity, Typography Scale & Whitespace):**
  1. **Clean Hierarchical Main Menu (`MainMenu.cs` + new `PlaySetupPanel.cs`):**
     - Main Menu shows ONLY **5 spacious, high-contrast primary actions** over the live 3D orbiting drone: **`FLY`**, **`TRACK BUILDER`**, **`GARAGE`**, **`SETTINGS`**, **`QUIT`** — plus a sleek minimal bottom bar showing active quad & controller.
     - Clicking **`FLY`** opens a clean, dedicated **Flight Launch Panel** with clear visual cards for **Map** (`Bando Factory` | `Stadium Arena`), **Mode** (`Free Flight` | `3-Lap Race` | `Rolling Hotlap`), and **Time of Day** (`Golden Hour` | `Overcast Wet` | `Night Neon`) + one big **`LAUNCH`** button!
  2. **Tabbed Settings Panel (`SettingsPanel.cs`):**
     - Replace the crowded 2-column wall of controls with a **clean left-rail tab navigation** (`DISPLAY & QUALITY`, `GOGGLE & VIDEO`, `WORLD & WIND`, `AUDIO`, `CONTROLS`)!
     - Each tab shows only **3–5 spacious, generously padded settings** with larger readable labels (`15–16px`), crisp helper descriptions, and zero visual clutter!
  3. **Step-by-Step Calibration Wizard (`CalibrationWizard.cs`):**
     - Present **one clear step per page** (`Step 1: Controller & Mode` → `Step 2: Center & Sweep Sticks` → `Step 3: Assign Channels` → `Step 4: Optional AUX Switches` → `Step 5: Live Stick Test & Save`) with `BACK` / `NEXT` buttons and a persistent live stick preview!
  4. **Cleaner Garage / Tuning Panel (`TuningPanel.cs`):**
     - More breathing room, clearer active tab underline, larger readable numeric readouts, and tidy preset actions.
  5. **Cleaner Track Builder HUD (`TrackBuilderHud.cs`):**
     - Compact top action bar + collapsible/tabbed single side drawer (`BUILD` | `PAINT` | `GROUND`) so **85%+ of the screen is open 3D Stadium viewport** instead of squeezed between two wide docks!
  6. **Mandatory Visual & Functional Verification:**
     - Extend `--verify-visual` to capture EVERY restored screen at `1280×720` (`MainMenu`, `FlightLaunch`, `Settings` tabs, `AnalogGoggleOSD`, `TrackBuilder`, `Garage`) and visually inspect every PNG via `read_file`!
     - Keep all `HeadlessSimTest.tscn` (13+ checks) and `dotnet test` (182+ tests) 100% passing.
     - Keep `ProcessMode` pause isolation & `BmwMotorsportStyle.SetFullRect(this)` intact across every restored screen!

---

## 5. Known Minor Items (Optional Polish During Next Milestone)
From v3.0.0 review ledger (none blocking, easy wins while touching those files):
1. `FpvCameraRig.cs`: Add defensive `_camera.IsPositionBehind(sunWorldPoint)` guard before `UnprojectPosition`, remove unused `_currentSunScreenUv` field, avoid re-assigning `_sunRayQuery.Exclude` every tick.
2. `SettingsPanel.cs`: Align `"FPV FISHEYE LENS"` toggle label accurately (or add separate `"SUN LENS GLARE"` toggle inside the new `GOGGLE & VIDEO` tab!).
3. `AtmosphereController.cs`: Honor explicit `RenderScaleMode.Native100` even if user picks `Low` quality preset.
4. `PropAudioEngine.cs`: Raise `MaxFramesPerFill` from `2048` to `4096` to fill the full 80ms generator buffer in one `PushBuffer` call even at low FPS.
5. `TrackBuilderHud.cs`: Sync `TrackName` on `TextChanged` before `RACE TRACK` is clicked; show Stadium PB instead of Bando PB when Stadium is selected on `MainMenu`.

---

## 6. Recommended First Turn for OpenCode
1. Read `AGENTS.md` and this `docs/HANDOFF_OPENCODE.md`.
2. Ask the user (in Turkish) to share their **Analog FPV Goggle UI reference screenshot** (for Request A: `"gözlük arayüzü böyle olsun analogda"`) if they have one handy, and confirm starting with **Branch 1 (UI Restoration)** → **Branch 2 (Analog Goggle HUD)** → **Branch 3 (World Polish)** → **Branch 4 (QA, Export & v4.0.0 Release)**.
3. Verify the baseline before editing by running `powershell -ExecutionPolicy Bypass -File tools/scripts/verify.ps1`.
