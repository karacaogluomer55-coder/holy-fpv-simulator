<div align="center">

<img src="docs/screenshots/v2_04_bando_night_neon.png" alt="HOLY FPV v2.0 — Night Neon Bando Wet Reflections" width="100%" />

# HOLY FPV

### 480 Hz FPV Freestyle & Racing Simulator

**Realistic Betaflight flight dynamics, Forward+ wet reflections, 3D-occluded 5.8 GHz Analog VTX static, universal radio & gamepad support, and an in-game Stadium Track & Texture Builder — built with Godot 4.8 (.NET / C#) & Blender 5.3.**

[![Release](https://img.shields.io/badge/Release-v2.0.0-1c69d4?style=flat-square)](https://github.com/karacaogluomer55-coder/holy-fpv-simulator/releases/tag/v2.0.0)
[![Engine](https://img.shields.io/badge/Godot-4.8_.NET_Forward+-0066b1?style=flat-square)](https://godotengine.org/)
[![Physics](https://img.shields.io/badge/Physics-480_Hz_C%23-e22718?style=flat-square)](#480-hz-flight-physics)
[![Tests](https://img.shields.io/badge/Tests-177_xUnit_%2B_12_Sim-0fa336?style=flat-square)](#verification--architecture)
[![License](https://img.shields.io/badge/License-MIT-3c3c3c?style=flat-square)](LICENSE)

**[Download v2.0.0 (Windows x64)](https://github.com/karacaogluomer55-coder/holy-fpv-simulator/releases/latest)** · **[Official Showcase Page](https://karacaogluomer55-coder.github.io/holy-fpv-simulator/)** · **[Changelog](CHANGELOG.md)** · **[Steam / Epic Publishing Guide](docs/PUBLISHING_STEAM_EPIC.md)**

</div>

---

> **TR Özet:** **HOLY FPV**, *Uncrashed* atmosferi ile *Velocidrone* fizik hassasiyetini birleştiren; gerçek FPV drone kumandaları (RadioMaster, TBS, EdgeTX/OpenTX), DualShock 4 / DualSense 5 ve Klavye+Fare ile çalışan, entegre ekran kartlarında bile yüksek FPS veren açık kaynaklı bir FPV Freestyle & Yarış simülatörüdür. `v2.0.0` ile Forward+ ıslak zemin yansımaları, 1024×1024 PBR dokular, duvar arkasında gerçekçi statiklenen 5.8 GHz Analog VTX görüntüsü ve kendi dokularınızla parkur kurabileceğiniz Boş Stadyum Editörü eklendi.

---

## Visual Showcase

<table>
  <tr>
    <td width="50%">
      <img src="docs/screenshots/v2_01_main_menu_bando.png" alt="HOLY FPV Main Menu & Live 3D Launchpad" />
      <p align="center"><b>Live 3D Motorsport Main Menu</b> — Map, Time-of-Day & Drone selector over the Bando launchpad</p>
    </td>
    <td width="50%">
      <img src="docs/screenshots/v2_02_bando_freestyle_analog.png" alt="Bando Factory Golden Hour Wet PBR Reflections" />
      <p align="center"><b>Bando Factory (Golden Hour)</b> — Forward+ wet asphalt puddle reflections, PBR concrete & Betaflight OSD</p>
    </td>
  </tr>
  <tr>
    <td width="50%">
      <img src="docs/screenshots/v2_03_bando_wall_occlusion_static.png" alt="5.8GHz Analog VTX Wall Occlusion Static" />
      <p align="center"><b>5.8 GHz Analog VTX Occlusion</b> — Real 3D concrete-wall raycast RSSI drop (34%) with RF snow & sync-tear</p>
    </td>
    <td width="50%">
      <img src="docs/screenshots/v2_05_stadium_empty.png" alt="Empty Stadium Arena Map" />
      <p align="center"><b>Empty Stadium Arena</b> — 180m × 120m open stadium canvas with tiered stands, roof canopy & floodlights</p>
    </td>
  </tr>
  <tr>
    <td width="50%">
      <img src="docs/screenshots/v2_06_stadium_track_builder.png" alt="In-Game Stadium Track & Texture Builder" />
      <p align="center"><b>Stadium Track & Texture Builder</b> — 12 modular pieces, 9 surface materials, 5 ground textures & instant racing</p>
    </td>
    <td width="50%">
      <img src="docs/screenshots/v2_08_settings_v2.png" alt="Forward+ Graphics, Time of Day & Analog VTX Settings" />
      <p align="center"><b>Atmosphere, Video & Audio Controls</b> — 4 Forward+ tiers, 3 Times of Day, Analog/Digital/Clean VTX</p>
    </td>
  </tr>
</table>

---

## Core Features

### 480 Hz Flight Physics
- **True 4-Motor Quad-X Dynamics:** Godot `RigidBody3D` runs at `240 Hz` with `2×` internal pure-C# substeps (**480 Hz** effective control loop) modeling asymmetric brushless spin-up/braking lag, inflow thrust attenuation, reaction yaw torque, anisotropic body/prop drag, and deterministic **propwash turbulence** when descending into your own wake.
- **Betaflight-Authentic Tuning:** Switch between **Actual Rates** and **Betaflight Rates**, tune 3-axis PIDs (D-on-measurement low-pass filter + anti-windup + **Airmode**), fly in **Acro / Angle / Horizon**, enable **Betaflight Manual Arm** safety lock (blocks arming if throttle > 5%), and flip upright with **Turtle Mode**.
- **3 Stock Quads + Custom Garage:**
  | Preset | Mass | TWR | Battery | Camera Tilt / FOV | Role |
  | :--- | :---: | :---: | :---: | :---: | :--- |
  | **5" Freestyle 6S** | 650 g | 7.2 : 1 | 6S 1300 mAh | 25° / 115° | Balanced Bando & flow |
  | **5" Race 6S** | 500 g | 10.2 : 1 | 6S 1100 mAh | 40° / 120° | High-speed gate racing |
  | **3.5" Cinewhoop 4S** | 320 g | 5.1 : 1 | 4S 850 mAh | 15° / 110° | Tight interior gaps |
- **Unbreakable + Realistic Damage Toggle:** Uncrashed-style unbreakable bounce by default (`R` instant reset), or toggle **Realistic Damage** for per-arm prop bend vibration, motor failure, impact sparks, and LiPo battery drain/voltage sag.

### Atmosphere, PBR Reflections & 5.8 GHz Analog VTX
- **Forward+ Vulkan Pipeline:** Screen-Space Reflections (**SSR**) in wet cracked-asphalt puddles, **SSAO**, **Volumetric Fog**, `ReflectionProbe`s, and `Ultra` real-time **SDFGI** global illumination.
- **3 Times of Day:** `Golden Hour`, `Overcast Wet` (heightened glossy puddle reflections), and `Night Neon` (overhead floodlights + neon gate puddle reflections).
- **21 Seamless 1024×1024 PBR Textures:** Procedurally generated Albedo, tangent-space Normal, and Roughness maps (VRAM BC7/S3TC compressed with mipmaps) across wet asphalt, brutalist concrete, rusted corrugated steel, stadium turf, dirt track, twill carbon weave, and wood crate.
- **3D-Occluded 5.8 GHz Analog VTX:** Casts multi-segment 3D rays from pilot launchpad to drone at 60 Hz — flying behind concrete factory walls drops `RSSI %` on the Betaflight OSD and escalates RF snow, CRT scanlines, NTSC chroma bleed, and horizontal rolling sync-tear. Switch freely between **`ANALOG 5.8G`**, **`DIGITAL HD`**, and **`CLEAN`**.
- **Real-Time Procedural 4-Motor Audio:** 44.1 kHz C# DSP synthesizer generating 4 independent motor blade-pass harmonics, propwash rumble, airspeed wind rush, collision thuds, and gate pass chimes.

### Universal Controller & Calibration Support
- **USB HID FPV Radios:** Auto-detects RadioMaster, EdgeTX, OpenTX, TBS Tango/Mambo, BetaFPV, FrSky, Jumper, and FlySky — full **Mode 1–4** stick mapping plus **analog CH5–CH8 2- and 3-position AUX switch ranges** and digital buttons.
- **DualShock 4 / DualSense 5 / Gamepads:** Auto-detected via SDL2 with dedicated **`Spring-Center Zero`** throttle ergonomics (resting center stick = 0% throttle, push up = 0–100%) or classic `Full Range`.
- **Keyboard + Mouse Flight Mode:** Flyable immediately out of the box with smooth auto-centering mouse virtual right stick and live bottom-center dual-stick visualizer.

### Two Maps & In-Game Stadium Track Builder
- **Bando Factory + Open Yard:** 60×35×16m multi-level concrete factory hall (drive-in bays, 2nd-floor portals, collapsed skylight, catwalk, crane), 38m dive silo tower, shipping containers, concrete pipe tunnels, perimeter props, and a **14-gate closed-loop Time Trial course** (3-Lap Race & Rolling Hotlap + 30 Hz Ghost Replay).
- **Empty Stadium Arena + Track & Texture Builder:** `180m × 120m` open stadium with tiered stands, roof canopy, floodlights, and scoreboard. Place **12 modular objects**, swap **5 arena ground textures**, paint **9 surface materials**, undo/redo (`Ctrl+Z`/`Ctrl+Y`), save/load JSON tracks (`user://tracks/`), and click **`RACE TRACK`** to race your custom course immediately with 3-Lap/Hotlap timing and Ghost replay.

---

## Verified Hardware Performance (Integrated GPU)

Benchmarked during unbroken 3.0s active 3D flight in **Bando Factory** (`1280×720`, VSync OFF) on **AMD Ryzen 7 7730U + Radeon Vega 8 iGPU (16 GB RAM, no dedicated GPU)**:

| Forward+ Preset | Avg FPS | 1% Low FPS | Avg Frame Time | Key Visual Features |
| :--- | :---: | :---: | :---: | :--- |
| **Medium** | **94.3 FPS** | 71.1 FPS | 10.6 ms | Soft shadows, light SSAO, ReflectionProbes, Bloom |
| **High *(Default)*** | **78.7 FPS** | 70.8 FPS | 12.7 ms | **SSR Wet Puddle Reflections**, SSAO, Volumetric Fog, 2-Split Shadows |
| **Ultra** | **41.7 FPS** | 24.0 FPS | 23.9 ms | Everything in High + **Real-Time SDFGI Global Illumination** & 2× MSAA |

---

## Quick Start & Controls

### Play the Pre-Built Windows Release
1. Download **`HOLY_FPV_v2.0.0_Windows_x64.zip`** from the [Latest GitHub Release](https://github.com/karacaogluomer55-coder/holy-fpv-simulator/releases/latest).
2. Extract and run **`HOLY_FPV.exe`** (requires Windows 10/11 64-bit with a Vulkan 1.2+ capable GPU).

### Keyboard + Mouse Flight Controls
| Input | Action |
| :--- | :--- |
| `W` / `S` | Throttle Up / Down (`Shift`: Punch Boost, `Space`: Cut Throttle) |
| `A` / `D` | Yaw Left / Right |
| `Mouse X / Y` | Roll / Pitch (smooth auto-centering virtual stick) |
| `R` | Instant Reset to Spawn / Restart Time Trial |
| `B` / `F` | Arm / Disarm (mid-air perch) · Turtle Mode (flip upright) |
| `Tab` / `C` | Cycle `ACRO / ANGLE / HORIZON` · Cycle `FPV / CHASE / LOS` Camera |
| `[` / `]` | Live Camera Uptilt (`-5° / +5°`) |
| `T` / `G` | Toggle Freestyle ↔ Time Trial · Toggle Race Gates |
| `F1` / `F2` / `Esc` | Cycle OSD (`Full / Minimal / Off`) · Toggle Ghost · Pause Menu |

### Track Builder Controls
`WASD` move · `Q / E` down/up · `Right-Mouse` look · `Left-Click` place · `R` / `[` `]` rotate · `PageUp / PageDown` height · `+/-` scale · `Del` delete · `Ctrl+Z / Ctrl+Y` undo/redo.

---

## Verification & Architecture

```text
├── src/
│   ├── HolyFpv.Core/            # Pure .NET 10 library (zero Godot dependency: physics, input, VTX, race, builder, OSD)
│   └── HolyFpv.Core.Tests/      # 177 xUnit unit tests verifying every physics, input, VTX, race & builder invariant
├── godot/                       # Godot 4.8 .NET Forward+ project (scenes, shaders, PBR textures, GLB assets, UI)
├── tools/
│   ├── blender/build_assets.py  # Reproducible Blender 5.3 generator for all 23 .glb 3D assets
│   ├── textures/                # Deterministic 1024×1024 seamless PBR texture generator (21 PNGs)
│   └── scripts/verify.ps1       # Full automated verification gate (Debug/Release, 177 xUnit, MapClearance, 12 Sim checks)
└── docs/                        # GitHub Pages showcase site, specs, plans & Steam/Epic publishing guide
```

### Build & Run Tests from Source
```powershell
git clone https://github.com/karacaogluomer55-coder/holy-fpv-simulator.git
cd holy-fpv-simulator

# Pure-C# unit tests (no Godot required)
dotnet test HolyFpv.sln --verbosity normal

# Full build + unit tests + headless Godot 3D map clearance & 12-check flight simulation suite
powershell -ExecutionPolicy Bypass -File tools/scripts/verify.ps1
```

---

## Credits & Contributors

- **Ömer Karacaoğlu ([@karacaogluomer55-coder](https://github.com/karacaogluomer55-coder))** — Creator, Game Director, Creative Vision & Project Lead
- **Antigravity AI Multi-Agent Engineering Team (Google DeepMind)** — Architecture, 480 Hz Physics Core, Universal Input/AUX Engine, 5.8 GHz Analog VTX Simulation, Blender 5.3 Asset & PBR Texture Pipeline, Forward+ Shaders, Stadium Track Builder, BMW M Motorsport UI & Independent QA Review Pipeline
- **Open-Source Ecosystem:** Built with [Godot Engine 4.8 (.NET)](https://godotengine.org/) (MIT), [Blender 5.3](https://www.blender.org/), [.NET](https://dotnet.microsoft.com/), and [xUnit](https://xunit.net/).

## License

Released under the **[MIT License](LICENSE)** — free to fly, study, modify, and distribute.
