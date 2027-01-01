# Changelog

All notable changes to **HOLY FPV** are documented in this file.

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
