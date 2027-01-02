# HOLY FPV — Complete Handoff & Next-Iteration Specification (For OpenCode / Continuing Agents)

**Last Updated:** 2027-01-02  
**Current Released Version:** `v4.0.0` (Latest on GitHub)  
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
| **Current Windows Exports** | `export\windows\HOLY_FPV.exe` (`v4.0.0`), `export\HOLY_FPV_v4.0.0_Windows_x64.zip` |

---

## 2. Everything Completed So Far (`v1.0.0-mvp` → `v2.0.0` → `v3.0.0` → `v3.1.0` → `v3.2.0` → `v4.0.0`)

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

4. **`v3.1.0`** (`feat/v4-analog-goggle-hud`, `feat/v4-ui-restoration`, `feat/v3.1-world-polish-and-release`)
   - **Authentic 4:3 Analog FPV Goggle HUD:** Rounded 4:3 CRT optical bezel in `fpv_lens.gdshader`, toggleable `AnalogGoggleMask`, dynamic 4:3 safe-area Betaflight MAX7456 OSD (`HOLY-5"`, armed timer, 1 Hz blinking red `● REC`, `R:1:600 RSSI % LQ 2:xx`, cumulative `mAh`).
   - **Complete UI Restoration:** Calm 5-button `MainMenu.cs`, dedicated `PlaySetupPanel.cs`, 5-tab left-rail `SettingsPanel.cs`, 5-step `CalibrationWizard.cs`, single collapsible 3-tab right drawer `TrackBuilderHud.cs` (`H` toggle).
   - **Outdoor & Interior World Polish:** Added `prop_abandoned_truck.glb`, `prop_perimeter_shed.glb` (×2), `prop_weed_cluster.glb` (×12 shadowless LOD-culled), `OverheadPowerCables.cs`, 8 perimeter treeline trees, and `skylight_godray.gdshader` sunbeams.

5. **`v3.2.0`** (`feat/v3.2-flight-collision-world`)
   - **Pure Acro Default Fix:** Disabled default CH6 / Axis 5 Horizon/Angle auto-binding on newly detected FPV radios so neutral/unmapped AUX channels stay **100% pure Acro** (zero accidental self-leveling).
   - **5 Flight Modes & 5 Handling Presets:** `Acro`, `Acro Trainer` (angle ceiling without spring-back), `Horizon`, `Angle`, `3D Inverted` (bi-directional thrust) + toggleable `Airmode` (`F2`), `Throttle Mid / Expo` curve, 5 presets (`Freestyle Flow`, `Juicy / SBANG`, `Race Locked`, `Cinematic Smooth`, `Beginner Trainer`), in-flight switching (`M`/`Tab`, Pause bar, Play Setup, Tuning Panel), and color-coded Betaflight OSD (`ACRO · AIR`).
   - **High-Speed Wall Anti-Tunneling:** `BackfaceCollision = true` + hardened `PhysicsMaterial` on all map/builder trimesh colliders, thickened drone collider (`0.26×0.11×0.26m`), and zero-allocation raycast-broadphase + `CastMotionInto` swept anti-tunneling guard verified at `45 m/s` (`162 km/h`) over 40 ticks.
   - **Broad Industrial Complex & Anti-Tiled Ground:** 2 new 1024px VRAM-compressed PBR ground sets (`gravel_rally_*`, `concrete_patched_*` → **27 PBR PNGs**), fast 4-tap dual-scale rotated anti-tiling 4-zone ground shader with procedural decals (tire skids, iridescent oil spills, `H` helipad, runway chevrons, hazard crosswalk, storm drains), plus 4 new Blender 5.3 hero structures (`prop_concrete_overpass.glb`, `prop_water_tower.glb`, `prop_loading_dock_ramp.glb`, `prop_rally_berm.glb` with twin 2.8m flyable culverts → **31 `.glb` models**), keeping all 14 Bando gates 100% unobstructed.

6. **`v4.0.0`** (`feat/v4.0-modular-drone-and-audio`)
   - **True Component-Level Modular 3D Drone Architecture (`23` Blender 5.3 Hardware Parts):** `tools/blender/build_drone_components.py` + `ModularDroneAssembler.cs` assemble 12 live 3D hardware mounts per quad across **4 carbon frames** (`5" Freestyle`, `5" Race`, `3.5" Cinewhoop`, `7" Deadcat Long-Range`), **3 detailed FC + 4-in-1 ESC electronic stacks** (visible STM32/H7 MCU, gyro, USB-C, gold pads, MOSFETs, capacitor, yellow XT60), **5 brushless motors** with slotted CNC bells & visible wound copper stator coils (`2207 1950KV`, `2306 1750KV`, `2207 2450KV`, `1404 3800KV`, `2806.5 1300KV`), **4 twisted propellers**, **4 LiPo/Li-Ion packs** with velcro straps, and **3 FPV Camera/VTX modules** (Lollipop, Race Stubby, Digital HD + 4K Action Cam) — bringing the total 3D library to **54 Blender 5.3 `.glb` models**.
   - **Interactive Custom Drone Workbench (`GARAGE & WORKBENCH`) & 4th Stock Quad (`7" Long-Range 6S`):** Pure-C# `DroneComponentCatalog` & `DroneBuildAssembler` physically derive mass, inertia, thrust, KV, sag, and PID D-term from parts; live 3D hardware swapping with close-up inspection orbit, engineering telemetry (`AUW`, `TWR`, `Hover %`, `Est. Flight`, `KV/Prop`), compatibility warnings, persistent JSON custom builds, and the new **`7" Long-Range 6S`** stock quad (`783 g`, `7.6:1` TWR, `2806.5 1300KV`, `7.0"` props, `6S 2600 mAh` Li-Ion).
   - **Real FPV Drone Audio Engine (`PropAudioEngine.cs` + `THIRD_PARTY_AUDIO_LICENSES.md`):** `tools/audio/prepare_fpv_audio.py` processes real CC BY 4.0 (Ralf Saarmets 5" & 7" FPV dataset) & CC0 (Joseph SARDIN / BigSoundBank) recordings into **7 seamless 44.1 kHz 16-bit stereo WAV stems** (idle, cruise, high-KV scream, propwash, carbon impact) + authentic 4-motor-bell `BLHeli_32` arm/disarm startup tones, dynamically crossfaded by 4-motor RPM, motor spread, and airframe KV/prop diameter acoustic scaling.

### Verified Health (`v4.0.0`)
- **`verify.ps1`:** 100% PASS — Debug & Release builds (`0` warnings, `0` errors), **237/237** xUnit core tests, `MapClearanceVerify.tscn` (**96** GLB colliders, **150** PBR surfaces, **14/14** gates unobstructed), `HeadlessSimTest.tscn` **15/15** checks (including Check #14 `45 m/s` wall anti-tunneling & Check #15 Modular 3D 12-part assembly across 4 stock + custom mixed build + real FPV WAV audio stems).
- **Verified Standalone Radeon Vega 8 iGPU Benchmarks (AMD Ryzen 7 7730U · 1280×720 · Forward+ Vulkan · VSync OFF):**
  - `Medium (Native 100%)`: **130.6 FPS** (`96.0` 1% low · `6.36 ms` GPU · `389` draws)
  - `High (Default, Native 100%)`: **100.3 FPS** (`89.8` 1% low · `61.7` Min FPS · `8.56 ms` GPU · `0.88 ms` Physics · `389` draws)
  - `High (AMD FSR 80%)`: **112.8 FPS** (`91.2` 1% low · `7.26 ms` GPU · `389` draws)
  - `Ultra (SDFGI + 2× MSAA)`: **40.1 FPS** (`21.4` 1% low · `23.70 ms` GPU · `601` draws)

---

## 3. Repository & Key File Map

```text
src/
├── HolyFpv.Core/
│   ├── Builder/      # TrackEnums.cs, CustomTrackDefinition.cs, TrackUndoStack.cs, CustomTrackStore.cs
│   ├── Components/   # DroneComponentSpecs.cs, DroneComponentCatalog.cs, DroneBuildAssembler.cs
│   ├── Damage/       # DamageModel.cs
│   ├── Input/        # StickCommand.cs, RawInputFrame.cs, AuxSwitchBinding.cs, ControllerProfile.cs, InputProcessor.cs, KbmFlightMapper.cs, CalibrationStore.cs
│   ├── Physics/      # FlightMode.cs, RateProfile.cs, PidController.cs, ArmingStateMachine.cs, MotorModel.cs, AeroDragModel.cs, BatteryModel.cs, GroundEffectModel.cs, WindModel.cs, FlightState.cs, PhysicsStepOutput.cs, QuadPhysicsStepper.cs
│   ├── Platform/     # IPlatformServices.cs, LocalPlatformServices.cs
│   ├── Presets/      # QuadParameters.cs, DronePresetCatalog.cs, PresetStore.cs
│   ├── Race/         # GateDefinition.cs, RaceCourse.cs, BandoCourseData.cs, RaceSession.cs, GhostTrack.cs, RaceRecordStore.cs
│   ├── UI/           # OsdFormatter.cs
│   └── Video/        # VideoFeedMode.cs, VtxSignalState.cs, VtxSignalModel.cs
└── HolyFpv.Core.Tests/  # 237 xUnit tests covering every Core subsystem

godot/
├── project.godot, HolyFpv.Godot.csproj, HolyFpv.Godot.sln, export_presets.cfg
├── Assets/
│   ├── Audio/        # 7 real 44.1 kHz 16-bit stereo FPV WAV stems (idle, cruise, scream, propwash, carbon impact, BLHeli_32 arm/disarm)
│   ├── Models/       # 54 Blender 5.3 .glb files (31 world/legacy + 23 modular drone hardware components)
│   ├── Shaders/      # fpv_lens.gdshader, realistic_sky.gdshader, yard_pbr_wet.gdshader, stadium_ground.gdshader, skylight_godray.gdshader, gate_led.gdshader, ghost_holo.gdshader
│   ├── Textures/     # 27 seamless 1024x1024 PBR PNGs across 9 material sets (VRAM BC7/S3TC + mipmaps)
│   └── Themes/       # BmwMotorsportTheme.tres
├── Scenes/
│   ├── Main.tscn, Drone/DroneRig.tscn, Maps/BandoFactory.tscn, Maps/StadiumArena.tscn
│   └── Tests/MapClearanceVerify.tscn, HeadlessSimTest.tscn
└── Scripts/
    ├── Audio/PropAudioEngine.cs
    ├── Builder/TrackBuilderController.cs, TrackMaterialLibrary.cs
    ├── Camera/FpvCameraRig.cs
    ├── Input/GodotInputBridge.cs
    ├── Maps/AtmosphereController.cs, BandoMapColliders.cs, OverheadPowerCables.cs, StadiumArenaController.cs
    ├── Race/GateVisual.cs, GhostVisual.cs, RaceCourseManager.cs
    ├── Simulation/DroneRig.cs, ModularDroneAssembler.cs
    ├── Tests/MapClearanceVerify.cs, HeadlessSimTest.cs
    └── UI/           # MainController.cs, BmwMotorsportStyle.cs, MainMenu.cs, PlaySetupPanel.cs, PauseMenu.cs, SettingsPanel.cs, TuningPanel.cs, CalibrationWizard.cs, TrackBuilderHud.cs, BetaflightOsd.cs, ArtificialHorizonControl.cs, StickOverlay.cs, RaceSummary.cs

THIRD_PARTY_AUDIO_LICENSES.md # CC BY 4.0 (Ralf Saarmets) & CC0 (BigSoundBank) audio attribution
docs/
├── index.html, tokens.css, styles.css, app.js, .nojekyll   # GitHub Pages showcase site (Hallmark sloplint 0 FAIL)
├── screenshots/                                            # v2_*, v3_*, v31_*, v32_*, and v40_* live GPU PNG captures
├── PUBLISHING_STEAM_EPIC.md
├── HANDOFF_OPENCODE.md                                     # This file
└── superpowers/{specs,plans}/                              # All v1–v4 specs & plans
```

---

## 4. NEXT MILESTONE — `v4.1+` Roadmap Ideas

1. **Multiplayer & Ghost / Track Sharing (`v4.1`):**
   - Online Ghost Replay & Custom Track JSON export/import sharing (plus optional LAN / Steam P2P freestyle & race sessions wired into `IPlatformServices`).
   - Online Leaderboards per stock airframe (`5" Freestyle 6S`, `5" Race 6S`, `3.5" Cinewhoop 4S`, `7" Long-Range 6S`) via `GodotSteam` or `EOS`.
2. **Additional Maps & Environments:**
   - **Multi-Story Concrete Parking Garage & Rooftop Dive** (tight spiral ramps, pillar slalom, rooftop drop-ins) or **Alpine Ridge / Mountain Surfing Map** tailored specifically for the new `7" Long-Range 6S` airframe.
   - **Indoor TinyWhoop / Cinewhoop Loft** for the `3.5" Cinewhoop 4S` and micro builds.
3. **Storefront Packaging & Distribution (`docs/PUBLISHING_STEAM_EPIC.md`):**
   - Steamworks / itch.io depot packaging, automated CI release builds, Windows code-signing checklist, and Linux Vulkan x64 build target.
4. **Expanded Workbench & Telemetry Features:**
   - Blackbox CSV/BFL flight log export (Betaflight Blackbox Explorer compatible), custom motor/prop colorways, and per-part durability visuals in Realistic Damage mode.

---

## 5. Quick Start for OpenCode
1. Read `AGENTS.md` and this `docs/HANDOFF_OPENCODE.md`.
2. Run `powershell -ExecutionPolicy Bypass -File tools/scripts/verify.ps1` to confirm the clean `v4.0.0` baseline (`237/237` xUnit + `96` GLB colliders / `150` PBR surfaces + `15/15` headless checks).
3. Ask the user (in Turkish) which `v4.1+` direction to prioritize next (new map for 7" Long-Range / Parking Garage, online ghost & leaderboard sharing, or Steam / itch.io store packaging).
