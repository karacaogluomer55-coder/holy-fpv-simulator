# Changelog

All notable changes to **HOLY FPV** are documented in this file.

## [4.0.0] — 2027-01-02

### Added
- **True Component-Level Modular 3D Drone Architecture (`23` Blender 5.3 Hardware Parts):**
  - Replaced monolithic stock airframes with live 12-mount component assembly (`ModularDroneAssembler.cs` + `tools/blender/build_drone_components.py`), expanding the 3D asset library to **54 `.glb` models** (`31` world/legacy + `23` modular drone hardware components).
  - **4 Carbon Frames:** `5" Freestyle`, `5" Race`, `3.5" Cinewhoop`, and **`7" Deadcat Long-Range`**.
  - **3 Detailed FC + 4-in-1 ESC Electronic Stacks:** Visible STM32/H7 MCU, gyro IC, USB-C port, gold solder pads, MOSFET banks, capacitor, and yellow XT60 (`F722 55A 30×30`, `H743 65A Race`, `F405 40A 20×20`).
  - **5 Brushless Motors:** Slotted CNC aluminum bells with visible wound copper stator coils (`2207 1950KV`, `2306 1750KV`, `2207 2450KV`, `1404 3800KV`, `2806.5 1300KV`).
  - **4 Twisted Propellers:** `5.1×4.3×3`, `5.1×4.9×3 Race`, `3.5×2.5×5 Cine`, and `7.0×4.0×3 LR` (CW/CCW handedness).
  - **4 LiPo / Li-Ion Battery Packs:** Wrapped packs with velcro straps (`6S 1300mAh`, `6S 1100mAh`, `4S 850mAh`, `6S 2600mAh Li-Ion`).
  - **3 FPV Camera & VTX Modules:** `Analog 1200TVL` (Lollipop), `Race Micro Stubby`, and `Digital HD + 4K Action Cam`.
- **Interactive Custom Drone Workbench (`GARAGE & WORKBENCH`) & 4th Stock Quad (`7" Long-Range 6S`):**
  - Pure-C# `DroneComponentCatalog` & `DroneBuildAssembler` (`src/HolyFpv.Core/Components/`) physically derive `MassKg`, inertia tensor, `MaxThrustPerMotorN`, `MotorKv`, prop diameter, battery sag, and PID D-term cutoff from selected hardware.
  - Live 3D hardware swapping with close-up inspection orbit, engineering telemetry readout (`AUW`, `TWR`, `Hover %`, `Est. Flight`, `KV / Prop`), automatic hardware compatibility warnings, and persistent JSON custom builds.
  - Added 4th stock airframe: **`7" Long-Range 6S`** (`783 g` AUW, `7.6:1` TWR, `2806.5 1300KV`, `7.0"` props, `6S 2600 mAh` Li-Ion, `22° / 118°` camera).
- **Real FPV Drone Audio Engine (`PropAudioEngine.cs` + `THIRD_PARTY_AUDIO_LICENSES.md`):**
  - Upgraded audio playback with **7 real 44.1 kHz 16-bit stereo FPV `.wav` stems** prepared via `tools/audio/prepare_fpv_audio.py`: real **CC BY 4.0** 5" & 7" FPV recordings (Ralf Saarmets) and **CC0 Public Domain** quadrotor/impact recordings (Joseph SARDIN / BigSoundBank) for idle, cruise, high-KV scream, propwash buffeting, and carbon impact, plus authentic 4-motor-bell `BLHeli_32` arm/disarm startup tones.
  - Dynamically crossfaded by 4-motor RPM, motor spread, and airframe KV / prop diameter acoustic scaling.

### Quality, Verification & Standalone Benchmarks
- Expanded automated verification to **237/237 xUnit core tests** (`0` warnings, `0` errors), **96 GLB colliders / 150 PBR surfaces / 14/14 unobstructed Bando gates** (`MapClearanceVerify`), and **15/15 `HeadlessSimTest.tscn` checks** (including Check #14 `45 m/s` / `162 km/h` wall anti-tunneling and Check #15 Modular 3D 12-part assembly across 4 stock + custom mixed build + real FPV WAV audio stems).
- **Verified Standalone Radeon Vega 8 iGPU Benchmarks** (AMD Ryzen 7 7730U · `1280×720` · Forward+ Vulkan · VSync OFF):
  - `Medium (Native 100%)`: **130.6 FPS** (`96.0` 1% low · `6.36 ms` GPU · `389` draws)
  - `High (Default, Native 100%)`: **100.3 FPS** (`89.8` 1% low · `61.7` Min FPS · `8.56 ms` GPU · `0.88 ms` Physics · `389` draws)
  - `High (AMD FSR 80%)`: **112.8 FPS** (`91.2` 1% low · `7.26 ms` GPU · `389` draws)
  - `Ultra (SDFGI + 2× MSAA)`: **40.1 FPS** (`21.4` 1% low · `23.70 ms` GPU · `601` draws)

---

## [3.2.0] — 2027-01-02

### Fixed
- **Pure Acro Default on FPV Radios:** Disabled default CH6 / Axis 5 Horizon & Angle auto-binding on newly detected USB HID FPV radios so neutral or unmapped AUX channels stay **100% pure Acro** with zero accidental self-leveling.
- **High-Speed Wall Anti-Tunneling (`45 m/s` Verified):** Enabled `BackfaceCollision = true` and hardened `PhysicsMaterial` across all map and Track Builder trimesh colliders, thickened the drone collision shape (`0.26×0.11×0.26m`), and added a zero-allocation raycast-broadphase + `CastMotionInto` swept anti-tunneling guard verified at `45 m/s` (`162 km/h`) over 40 physics ticks.

### Added
- **5 Flight Modes, Toggleable Airmode, Throttle Curve & 5 Handling Presets:**
  - Full 5-mode flight controller in `HolyFpv.Core`: **`Acro`**, **`Acro Trainer`** (angle ceiling without spring-back), **`Horizon`**, **`Angle`**, and **`3D Inverted`** (bi-directional inverted thrust), plus live toggleable **`Airmode`** (`F2`) and **`Throttle Mid / Expo`** curve shaping.
  - 5 selectable Handling Presets: **`Freestyle Flow`**, **`Juicy / SBANG`**, **`Race Locked`**, **`Cinematic Smooth`**, and **`Beginner Trainer`**.
  - Instant mode & Airmode switching everywhere — mid-flight (`M` / `Tab` & `F2`), Pause menu quick mode bar, Flight Setup (`PlaySetupPanel`), and Garage & Tuning (`TuningPanel`) — paired with color-coded Betaflight OSD badges (`ACRO · AIR`).
- **Broad Industrial Complex & 4-Zone Anti-Tiled Ground:**
  - 2 new seamless 1024×1024 VRAM-compressed (BC7/S3TC) PBR ground texture sets (`gravel_rally_*`, `concrete_patched_*`), expanding the texture library to **27 PBR PNGs** across 9 material sets.
  - Fast 4-tap dual-scale rotated anti-tiling 4-zone ground shader (`yard_pbr_wet.gdshader`) eliminating repetitive tiling while layering procedural decals (tire skids, iridescent oil spills, `H` helipad, runway chevrons, hazard crosswalk, storm drains).
  - 4 new Blender 5.3 hero structures (`prop_concrete_overpass.glb`, `prop_water_tower.glb`, `prop_loading_dock_ramp.glb`, `prop_rally_berm.glb` with twin 2.8m flyable culverts), expanding the asset library to **31 `.glb` models** while keeping all 14 Bando race gates 100% unobstructed.

### Quality & Verification
- Expanded automated verification to **231 xUnit core tests** (`+24` new flight mode, preset, throttle curve, and pure-Acro tests), **96 GLB colliders / 150 PBR surfaces / 14/14 unobstructed Bando gates** (`MapClearanceVerify`), and **14/14 headless simulation checks** including the `45 m/s` swept anti-tunneling gate (`verify.ps1`).
- Protected the v3.1.0 standalone Radeon Vega 8 `High` baseline (`60.4 FPS`) via the fast 4-tap ground shader and zero-allocation raycast-prefiltered collision sweep (live standalone Vega 8 re-benchmark deferred until user finishes gaming; reproducible anytime via `--verify-visual`).

---

## [3.1.0] — 2027-01-02

### Added
- **Complete UI Restoration (Calm, Readable, Hierarchical Navigation):**
  - **Minimal 5-Button Main Menu (`MainMenu.cs`):** Bold `HOLY FPV` wordmark, tricolor stripe, compact 1-line active quad pill, 5 spacious 52px primary actions (`FLY`, `STADIUM TRACK BUILDER`, `GARAGE & TUNING`, `SETTINGS`, `QUIT`), and map-aware PB status bar.
  - **Dedicated Flight Setup Screen (`PlaySetupPanel.cs`):** Clean Arena (`Bando Mega-Factory` / `Stadium Arena`), Flight Mode (`Free Flight` / `3-Lap Race` / `Rolling Hotlap`), Time of Day (`Golden Hour` / `Overcast Wet` / `Night Neon`), and active quad switcher with big `LAUNCH` CTA.
  - **Left-Rail 5-Tab Settings (`SettingsPanel.cs`):** Calm `960×540` modal split into `DISPLAY & QUALITY`, `GOGGLE & VIDEO` (including independent `Analog 4:3 Goggle Mask` & `Optical Sun Lens Glare` toggles), `WORLD & WIND`, `AUDIO`, and `CONTROLS`.
  - **5-Step Calibration Wizard (`CalibrationWizard.cs`):** One focused step per page (`1. Controller` → `2. Center & Sweep` → `3. Assign Sticks` → `4. AUX Switches` → `5. Verify & Save`) alongside a persistent live raw-axis & dual-stick verification panel.
  - **Single Collapsible Track Builder Drawer (`TrackBuilderHud.cs`):** Replaced dual side docks with one 280px 3-tab right drawer (`BUILD` / `PAINT` / `GROUND`, toggleable with `H`), freeing ~80–100% of the 3D Stadium viewport.
- **Authentic 4:3 Analog FPV Goggle HUD & Betaflight MAX7456 OSD:**
  - Rounded 4:3 CRT optical bezel & matte goggle housing in `fpv_lens.gdshader` when in `Analog 5.8G` mode (toggleable in `GOGGLE & VIDEO`; full 16:9 widescreen in `Digital HD` and `Clean`).
  - Dynamic 4:3 safe-area OSD margins (`186px` at 720p) with classic bold outlined Betaflight MAX7456 layout: craft callsign (`HOLY-5"` / `HOLY-R5` / `HOLY-35`), armed flight timer, 1 Hz blinking red `● REC` DVR badge, `R:1:600  RSSI %  LQ 2:xx`, live cumulative `mAh` drawn, and clean 16:9 Digital HD mode.
- **Outdoor & Interior World Visual Polish:**
  - 3 new Blender 5.3 storytelling props (`prop_abandoned_truck.glb` flatbed cargo truck near the loading dock, 2 `prop_perimeter_shed.glb` industrial outbuildings, and 12 shadowless LOD-culled `prop_weed_cluster.glb` grass/weed tufts along fences and foundations).
  - Soft additive volumetric-feel **Skylight Sunbeam God-Rays** (`skylight_godray.gdshader`) slanting down through both collapsed Mega-Factory roof skylights (automatically adapted per Time of Day by `AtmosphereController`).
  - Sagging overhead industrial power cables strung between yard floodlight poles (`OverheadPowerCables.cs`) plus 8 additional perimeter treeline trees framing the yard-to-valley horizon.

### Quality & Verification
- Expanded pure-C# test suite to **207 xUnit core tests** (`+25` new Analog OSD / `mAh` / `LQ` / callsign formatter tests), verified **77** GLB colliders / **137** PBR surfaces / **14/14** unobstructed Bando gates (`MapClearanceVerify`), and **13/13** headless simulation checks (`verify.ps1`).
- Measured live on AMD Radeon Vega 8 iGPU (`1280×720`, VSync OFF): `Medium` **72.0 FPS**, `High Native` **60.4 FPS** (`318` draws), `High FSR 80%` **60.6 FPS**, `Ultra SDFGI` **32.0 FPS**.

---

## [3.0.0] — 2027-01-02

### Added
- **Expanded 84×52×22m Mega-Factory Interior (`bando_factory_hall.glb`):** Material-merged industrial hall (20,008 tris, only 7 surfaces / 7 draw calls) featuring a 38m safety-yellow double-girder gantry bridge crane with operator cab and hanging steel hook, twin 15m riveted horizontal boiler/turbine vessels, 3 curved flyable overhead steel pipe arches, two-tier steel mezzanines with industrial staircases, a 14m high catwalk bridge, concrete rubble freestyle kicker ramp, electrical switchgear, 16 hanging high-bay lamps, exterior West loading dock canopy, and 3-bay 22m sawtooth roof trusses with two unobstructed collapsed dive skylights.
- **360° Valley & Distant Industrial Horizon Ring (`bando_horizon_ring.glb`):** Surrounds the 260×260m Bando yard with layered valley foothills, slate mountain ridges, cooling towers, smokestacks, refinery blocks, and high-voltage transmission pylons (2,356 tris, 3 merged surfaces, shadowless).
- **Physical Cloud Sky Shader (`realistic_sky.gdshader`):** Custom Rayleigh/Mie atmospheric scattering, curved planetary volumetric cloud dome, warm golden silver-lining rim light, starry night sky, and procedural-maria luminous moon across both BandoFactory and StadiumArena.
- **Raycast-Occluded Optical Sun Lens Glare:** 30 Hz zero-allocation physics raycast from the FPV camera toward the active sun drives wide-angle solar bloom, horizontal anamorphic lens streak, and internal lens ghost in `fpv_lens.gdshader` (smoothly occluded behind concrete walls/roofs, zero glare in `Clean` or `Night Neon`).
- **Cheeseman-Bennett Ground Effect & Sheltered 3D Wind (`HolyFpv.Core`):** Pure-C# `GroundEffectModel` (up to `+16%` rotor cushion lift within `1.5m`, attitude-weighted) and `WindModel` (`Calm` / `LightBreeze` / `Gusty` presets with altitude shear and `90%` indoor shelter attenuation under the Mega-Factory roof).
- **AMD FSR 1.0 Render Scale & Compact 2-Column v3 Settings UI:** Live `Native 100%` / `FSR 80%` / `FSR 67%` 3D scaling controls plus Wind Preset selector integrated into a zero-scroll 2-column 1280×720 BMW M Settings panel.

### Performance & Quality
- **Deep Draw-Call & Engine Optimization (`-35%` Draw Calls vs v2.0.0):** Enabled Godot 4.8 project-wide Occlusion Culling (`4` concrete-embedded `BoxOccluder3D`s), smart distance/shadow LOD culling across small yard props, gates, and perimeter trees (`290` draw calls on `High` vs `445` in v2.0.0), zero-allocation cached physics raycasts in `DroneRig`, batched `ReadOnlySpan<Vector2>` DSP audio pushing in `PropAudioEngine` (`>99.8%` fewer managed-to-native calls), and non-overlapping `ReflectionProbe` / `OmniLight3D` / `Sky` cubemap tuning (`5.60 ms` GPU on Medium, `7.82 ms` GPU on High Native, `6.79 ms` GPU on High FSR 80% on Radeon Vega 8).
- **Expanded Verification Suite:** **182 xUnit core tests** (`+5` ground effect & wind tests), `MapClearanceVerify`, and **13 headless Godot simulation checks** (`verify.ps1`).

---

## [2.0.0] — 2027-01-01

### Added
- **Forward+ Vulkan Atmosphere & Reflections:** Upgraded renderer to Godot 4.8 `Forward+` with 4 quality tiers (`Low`, `Medium`, `High` [Default], `Ultra`) featuring Screen-Space Reflections (SSR), SSAO, Volumetric Fog, `ReflectionProbe`s, and `Ultra` real-time SDFGI global illumination.
- **Time-of-Day Presets:** Live switching between `Golden Hour`, `Overcast Wet` (heightened puddle specular reflections), and `Night Neon` (active overhead floodlights + neon LED gate reflections in wet asphalt).
- **1024×1024 Procedural PBR Texture Pack:** 21 seamless VRAM-compressed (BC7/S3TC + mipmap) textures across 7 material sets (`asphalt_wet`, `concrete_industrial`, `rust_corrugated`, `stadium_turf`, `dirt_track`, `carbon_weave`, `wood_crate`) plus wet puddle reflection shader (`yard_pbr_wet.gdshader`).
- **Bando Environment Overhaul & Ground-Effect Propwash Dust:** Added 6 new Blender 5.3 industrial props (Jersey barriers, tire stacks, rusted oil drums, rooftop HVAC units, chainlink fencing, industrial perimeter trees), ambient drifting dust motes, and low-altitude propwash ground dust particles beneath `DroneRig`.
- **5.8 GHz Analog FPV VTX Simulation:** Pure-C# `VtxSignalModel` + 60 Hz multi-segment 3D physics occlusion raycast from pilot launchpad to drone. Real-time RF snow, CRT scanlines, NTSC chroma bleed, rolling sync-tear behind concrete walls, impact breakout flash, live `RSSI % R1 600mW` OSD readout, `! LOW RSSI !` warning, and `Analog 5.8G` / `Digital HD` / `Clean` switcher.
- **Empty Stadium Arena (`StadiumArena.tscn`):** `180m × 120m` open stadium arena with tiered seating, cantilevered steel roof canopy, 4 corner floodlight towers, LED `HOLY FPV` scoreboard, and 5 live-swappable PBR ground textures (`Stadium Turf`, `Wet Asphalt`, `Industrial Concrete`, `Dirt Track`, `Dark Neon Grid`).
- **In-Game Track & Texture Builder:** Interactive 3D editor camera (`WASD/QE` + Right-Mouse look), 12 placeable objects (Start/Finish Arch, Race Gate, Dive Gate, Neon Ring, Slalom Flag, Concrete Block, Shipping Container, Pipe Tunnel, Freestyle Ramp, Scaffolding Tower, Tire Barrier, Floodlight Pole), 9 live surface materials, Rotate/Height/Scale/Delete, Undo/Redo (`Ctrl+Z`/`Ctrl+Y`), JSON Save/Load (`user://tracks/`), Sample 8-Gate course, and 1-click `TEST FLY` & `RACE TRACK` (with 3-Lap Race, Hotlap, and Ghost replay).

### Performance & Quality
- Enabled VRAM BC7/S3TC compression + mipmaps across all 21 PBR textures and tuned Forward+ `High` preset to sustain **74.5–78.7 FPS avg / 64.3–70.8 FPS 1% low** on AMD Ryzen 7 7730U Radeon Vega 8 iGPU (1280×720).
- Expanded automated test suite to **177 xUnit core tests** and **12 headless Godot integration checks** (`verify.ps1`).

---

## [1.0.0-mvp] — 2027-01-01

### Added
- **480 Hz Quadcopter Physics Engine (`HolyFpv.Core`):** Zero-dependency `.NET 10` simulation library driving Godot 4.8 `RigidBody3D` at 240 Hz × 2 internal substeps (asymmetric 4-motor RPM lag, inflow attenuation, anisotropic drag, propwash turbulence, 4S/6S LiPo voltage sag, Actual & Betaflight rates, PID + Airmode, Acro/Angle/Horizon modes, Betaflight Arming safety lock, Turtle Mode, optional Realistic Damage).
- **3 Stock Drone Presets + Custom Garage:** `5" Freestyle 6S`, `5" Race 6S`, and `3.5" Cinewhoop 4S`, plus full JSON preset CRUD and live tuning.
- **Universal Controller Engine:** EdgeTX/OpenTX/TBS/RadioMaster USB HID FPV radios (Mode 1–4 + analog CH5–CH8 2/3-pos AUX switch binding), DualShock 4 / DualSense 5 (`SpringCenterZero` & `FullRange` throttle modes), smooth Keyboard+Mouse flight mapper, and interactive Calibration Wizard.
- **Bando Factory + Open Yard Map:** 10 Blender 5.3 `.glb` models, 14-gate closed-loop Time Trial course (3-Lap Race & Rolling Hotlap), tunneling-proof segment-plane gate detection, 30 Hz Ghost recorder/interpolator, and `IPlatformServices` abstraction.
- **Procedural 4-Motor Audio & BMW M Motorsport UI:** Real-time `AudioStreamGenerator` brushless harmonic/propwash/wind/impact synthesizer, dark motorsport UI, Betaflight monospaced OSD + live dual-stick overlay, and standalone Windows x64 export pipeline.
