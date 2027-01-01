<div align="center">

<img src="docs/screenshots/v3_01_megafactory_interior.png" alt="HOLY FPV v3.0 — 84x52x22m Mega-Factory Interior with Gantry Crane, Twin Boilers & Skylight Sunbeams" width="100%" />

# HOLY FPV

### 480 Hz FPV Freestyle & Racing Simulator

**Realistic Betaflight flight dynamics with Cheeseman-Bennett ground effect & sheltered wind, an expanded 84×52×22m Mega-Factory interior, physical Rayleigh/Mie cloud sky & raycast-occluded sun lens glare, Forward+ wet reflections, 3D-occluded 5.8 GHz Analog VTX static, AMD FSR 1.0 render scaling, and an in-game Stadium Track & Texture Builder — built with Godot 4.8 (.NET / C#) & Blender 5.3.**

[![Release](https://img.shields.io/badge/Release-v3.0.0-1c69d4?style=flat-square)](https://github.com/karacaogluomer55-coder/holy-fpv-simulator/releases/tag/v3.0.0)
[![Engine](https://img.shields.io/badge/Godot-4.8_.NET_Forward+-0066b1?style=flat-square)](https://godotengine.org/)
[![Physics](https://img.shields.io/badge/Physics-480_Hz_C%23-e22718?style=flat-square)](#480-hz-flight-physics)
[![Tests](https://img.shields.io/badge/Tests-182_xUnit_%2B_13_Sim-0fa336?style=flat-square)](#verification--architecture)
[![License](https://img.shields.io/badge/License-MIT-3c3c3c?style=flat-square)](LICENSE)

**[Download v3.0.0 (Windows x64 — 87.1 MB)](https://github.com/karacaogluomer55-coder/holy-fpv-simulator/releases/latest)** · **[Official Showcase Page](https://karacaogluomer55-coder.github.io/holy-fpv-simulator/)** · **[Changelog](CHANGELOG.md)** · **[Steam / Epic Publishing Guide](docs/PUBLISHING_STEAM_EPIC.md)**

</div>

---

> **TR Özet:** **HOLY FPV**, *Uncrashed* atmosferi ile *Velocidrone* fizik hassasiyetini birleştiren; gerçek FPV drone kumandaları (RadioMaster, TBS, EdgeTX/OpenTX), DualShock 4 / DualSense 5 ve Klavye+Fare ile çalışan açık kaynaklı bir FPV Freestyle & Yarış simülatörüdür. `v3.0.0` ile **84×52×22m dev Mega-Fabrika iç mekanı** (sarı köprülü vinç, ikiz kazan tankları, içinden uçulabilir kavisli çelik boru kemerleri, iki katlı asma katlar ve çökük çatı pencereleri), **360° vadi & dağ ufuk halkası**, fiziksel bulutlu gökyüzü ve duvar arkasında gerçekçi kesilen güneş parlaması, **Cheeseman-Bennett yer etkisi**, kapalı alan korumalı rüzgar fiziği, **AMD FSR 1.0** ve %35 daha düşük çizim çağrısı (290 DrawCalls) eklendi.

---

## Visual Showcase (`v3.0.0`)

<table>
  <tr>
    <td width="50%">
      <img src="docs/screenshots/v3_01_megafactory_interior.png" alt="HOLY FPV v3.0 — 84x52x22m Mega-Factory Interior" />
      <p align="center"><b>84×52×22m Mega-Factory Interior</b> — Safety-yellow gantry crane, twin boilers, curved flyable steel pipe arches, two-tier mezzanines &amp; skylight sunbeams</p>
    </td>
    <td width="50%">
      <img src="docs/screenshots/v3_02_bando_cloud_sky_sun.png" alt="Physical Cloud Sky, Raycast-Occluded Sun Glare & 360-Degree Valley Horizon" />
      <p align="center"><b>Physical Cloud Sky &amp; Optical Sun Glare</b> — Rayleigh/Mie sunset clouds, raycast-occluded FPV lens flare, 38m Silo, 360° valley mountains &amp; wet SSR reflections</p>
    </td>
  </tr>
  <tr>
    <td width="50%">
      <img src="docs/screenshots/v3_03_bando_wall_occlusion.png" alt="5.8GHz Analog VTX Wall Occlusion Static" />
      <p align="center"><b>5.8 GHz Analog VTX Occlusion</b> — 3D concrete raycast dropping live link to 35% RSSI with <code>! LOW RSSI !</code> alert, RF snow, NTSC chroma bleed &amp; sync-tear</p>
    </td>
    <td width="50%">
      <img src="docs/screenshots/v3_04_bando_night_neon.png" alt="Night Neon Mega-Factory, Glowing Gates & Starry Moonlit Sky" />
      <p align="center"><b>Night Neon Mega-Factory</b> — Starry sky &amp; silver-blue moon, floodlit factory bays, and neon race gates reflecting in wet asphalt puddles</p>
    </td>
  </tr>
  <tr>
    <td width="50%">
      <img src="docs/screenshots/v3_05_stadium_track_builder.png" alt="In-Game Stadium Track & Texture Builder under Physical Cloud Sky" />
      <p align="center"><b>Stadium Track &amp; Texture Builder</b> — 12 modular pieces, 9 PBR materials, 5 arena grounds &amp; instant 3-Lap/Hotlap racing under the new cloud sky</p>
    </td>
    <td width="50%">
      <img src="docs/screenshots/v3_06_settings_v3.png" alt="HOLY FPV v3.0 Two-Column Settings Panel" />
      <p align="center"><b>v3.0 Graphics, FSR 1.0, Wind &amp; VTX Controls</b> — Compact 2-column layout with 4 Forward+ tiers, AMD FSR 1.0 scaling, 3 Times of Day, Wind presets &amp; 3 Video modes</p>
    </td>
  </tr>
</table>

---

## Core Features

### 480 Hz Flight Physics, Ground Effect & Sheltered Wind
- **True 4-Motor Quad-X Dynamics:** Godot `RigidBody3D` runs at `240 Hz` with `2×` internal pure-C# substeps (**480 Hz** effective control loop) modeling asymmetric brushless spin-up/braking lag, inflow thrust attenuation, reaction yaw torque, anisotropic body/prop drag, and deterministic **propwash turbulence**.
- **Cheeseman-Bennett Ground Effect:** Skimming within `1.5m` of asphalt, concrete floors, or mezzanines delivers realistic rotor cushion lift (up to `+16%`, smoothly attitude-weighted) sensed via zero-allocation downward raycasts.
- **Altitude-Sheared & Sheltered 3D Wind:** Choose **`CALM`**, **`BREEZE`**, or **`GUSTY`** wind presets with realistic gusts that scale with altitude outdoors and smoothly attenuate (`90%` sheltered) when diving inside the Mega-Factory roof.
- **Betaflight-Authentic Tuning:** Switch between **Actual Rates** and **Betaflight Rates**, tune 3-axis PIDs (D-on-measurement low-pass filter + anti-windup + **Airmode**), fly in **Acro / Angle / Horizon**, enable **Betaflight Manual Arm** safety lock (blocks arming if throttle > 5%), and flip upright with **Turtle Mode**.
- **3 Stock Quads + Custom Garage:**
  | Preset | Mass | TWR | Battery | Camera Tilt / FOV | Role |
  | :--- | :---: | :---: | :---: | :---: | :--- |
  | **5" Freestyle 6S** | 650 g | 7.2 : 1 | 6S 1300 mAh | 25° / 115° | Balanced Bando & flow |
  | **5" Race 6S** | 500 g | 10.2 : 1 | 6S 1100 mAh | 40° / 120° | High-speed gate racing |
  | **3.5" Cinewhoop 4S** | 320 g | 5.1 : 1 | 4S 850 mAh | 15° / 110° | Tight interior gaps |
- **Unbreakable + Realistic Damage Toggle:** Uncrashed-style unbreakable bounce by default (`R` instant reset), or toggle **Realistic Damage** for per-arm prop bend vibration, motor failure, impact sparks, and LiPo battery drain/voltage sag.

### Physical Cloud Sky, Mega-Factory Interior & 5.8 GHz Analog VTX
- **Forward+ Vulkan Pipeline & Optimization:** Material-merged 3D geometry (`7` surfaces for the entire 84×52×22m Mega-Factory), project-wide **Occlusion Culling** (`4` embedded concrete `BoxOccluder3D`s), smart distance/shadow LOD culling (**290 draw calls**, down **35%** from 445 in v2.0.0), **AMD FSR 1.0** render scaling (`Native 100%` / `FSR 80%` / `FSR 67%`), SSR wet puddle reflections, SSAO, Volumetric Fog, and `Ultra` real-time **SDFGI**.
- **Physical Cloud Sky & Raycast-Occluded Sun Glare:** Custom Rayleigh/Mie sky shader (`realistic_sky.gdshader`) with curved volumetric cloud banks, starry night sky & silver-blue moon, plus 30 Hz raycast-occluded wide-angle optical solar bloom & horizontal anamorphic lens streak that smoothly fades behind concrete walls or roof trusses.
- **3 Times of Day:** `Golden Hour`, `Overcast Wet` (heightened glossy puddle reflections), and `Night Neon` (active floodlights, moonlit starry sky, and neon gate reflections).
- **24 Blender 5.3 Models & 21 Seamless 1024×1024 PBR Textures:** VRAM BC7/S3TC compressed with mipmaps across wet asphalt, brutalist concrete, rusted corrugated steel, industrial piping, stadium turf, dirt track, twill carbon weave, and wood crate.
- **3D-Occluded 5.8 GHz Analog VTX:** Zero-allocation multi-segment 3D raycasts from pilot launchpad to drone drive live `RSSI %`, RF snow, CRT scanlines, NTSC chroma bleed, and rolling horizontal sync-tear behind concrete walls. Switch freely between **`ANALOG 5.8G`**, **`DIGITAL HD`**, and **`CLEAN`**.
- **Batched Procedural 4-Motor Audio:** 44.1 kHz C# DSP synthesizer pushing pre-allocated `ReadOnlySpan<Vector2>` buffers (`>99.8%` fewer native calls) for 4 independent motor harmonics, propwash rumble, airspeed wind rush, collision thuds, and gate pass chimes.

### Universal Controller & Calibration Support
- **USB HID FPV Radios:** Auto-detects RadioMaster, EdgeTX, OpenTX, TBS Tango/Mambo, BetaFPV, FrSky, Jumper, and FlySky — full **Mode 1–4** stick mapping plus **analog CH5–CH8 2- and 3-position AUX switch ranges** and digital buttons.
- **DualShock 4 / DualSense 5 / Gamepads:** Auto-detected via SDL2 with dedicated **`Spring-Center Zero`** throttle ergonomics (resting center stick = 0% throttle, push up = 0–100%) or classic `Full Range`.
- **Keyboard + Mouse Flight Mode:** Flyable immediately out of the box with smooth auto-centering mouse virtual right stick and live bottom-center dual-stick visualizer.

### Two Maps & In-Game Stadium Track Builder
- **Expanded Bando Mega-Factory + 360° Valley Horizon:** Monumental **84×52×22m** industrial hall featuring a 38m safety-yellow double-girder gantry bridge crane (with operator cab & hanging steel hook), twin 15m riveted boiler tanks, 3 curved flyable steel pipe arches, two-tier steel mezzanines, industrial staircases, high catwalk bridge, collapsed sawtooth skylights, exterior loading dock, 38m dive silo, **360° valley & mountain horizon ring**, and a **14-gate closed-loop Time Trial course** (3-Lap Race & Rolling Hotlap + 30 Hz Ghost Replay).
- **Empty Stadium Arena + Track & Texture Builder:** `180m × 120m` open stadium with tiered stands, roof canopy, floodlights, and scoreboard. Place **12 modular objects**, swap **5 arena ground textures**, paint **9 surface materials**, undo/redo (`Ctrl+Z`/`Ctrl+Y`), save/load JSON tracks (`user://tracks/`), and click **`RACE TRACK`** to race your custom course immediately with 3-Lap/Hotlap timing and Ghost replay.

---

## Verified Hardware Performance (Integrated GPU)

Benchmarked during unbroken 3.0s active 3D flight in the expanded **v3.0.0 Bando Mega-Factory** (`1280×720`, VSync OFF, 2048px soft shadows) on **AMD Ryzen 7 7730U + Radeon Vega 8 iGPU (16 GB RAM, no dedicated GPU)**:

| Forward+ Preset | Avg FPS | 1% Low FPS | GPU Time | Draw Calls | Key Visual Features |
| :--- | :---: | :---: | :---: | :---: | :--- |
| **Medium (Native 100%)** | **77.3 FPS** | 71.9 FPS | 5.60 ms | **291** | 2-Split Shadows, SSAO, ReflectionProbes, Physical Cloud Sky |
| **High *(Default, Native 100%)*** | **64.8 FPS** | 53.1 FPS | 7.82 ms | **290** | **SSR Wet Puddles**, Volumetric Fog, SSAO, Physical Sky & Sun Glare |
| **High (AMD FSR 1.0 80%)** | **68.2 FPS** | 58.6 FPS | 6.79 ms | **290** | Full High pipeline + **AMD FSR 1.0** sharpened 80% 3D scaling |
| **Ultra (SDFGI)** | **33.3 FPS** | 20.4 FPS | 22.23 ms | **415** | Everything in High + **Real-Time SDFGI** & 2× MSAA |

> *Draw calls dropped **35%** from `445` (v2.0.0) to **`290`** (v3.0.0) despite expanding the Bando Factory interior by >2× and adding the 360° valley horizon ring, physical cloud sky, and occlusion culling.*

---

## Quick Start & Controls

### Play the Pre-Built Windows Release
1. Download **`HOLY_FPV_v3.0.0_Windows_x64.zip`** (`87.1 MB`) from the [Latest GitHub Release](https://github.com/karacaogluomer55-coder/holy-fpv-simulator/releases/latest).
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
│   ├── HolyFpv.Core/            # Pure .NET 10 library (zero Godot dependency: physics, ground effect, wind, input, VTX, race, builder, OSD)
│   └── HolyFpv.Core.Tests/      # 182 xUnit unit tests verifying every physics, aero, input, VTX, race & builder invariant
├── godot/                       # Godot 4.8 .NET Forward+ project (scenes, physical sky/lens/wet shaders, PBR textures, 24 GLBs, UI)
├── tools/
│   ├── blender/build_assets.py  # Reproducible Blender 5.3 generator for all 24 .glb 3D assets (material-merged Mega-Factory & Horizon Ring)
│   ├── textures/                # Deterministic 1024×1024 seamless PBR texture generator (21 PNGs)
│   └── scripts/verify.ps1       # Full automated verification gate (Debug/Release, 182 xUnit, MapClearance, 13 Sim checks)
└── docs/                        # GitHub Pages showcase site, specs, plans & Steam/Epic publishing guide
```

### Build & Run Tests from Source
```powershell
git clone https://github.com/karacaogluomer55-coder/holy-fpv-simulator.git
cd holy-fpv-simulator

# Pure-C# unit tests (no Godot required)
dotnet test HolyFpv.sln --verbosity normal

# Full build + unit tests + headless Godot 3D map clearance & 13-check flight simulation suite
powershell -ExecutionPolicy Bypass -File tools/scripts/verify.ps1
```

---

## Credits & Contributors

- **Ömer Karacaoğlu ([@karacaogluomer55-coder](https://github.com/karacaogluomer55-coder))** — Creator, Game Director, Creative Vision & Project Lead
- **Antigravity AI Multi-Agent Engineering Team (Google DeepMind)** — Architecture, 480 Hz Physics & Aerodynamics Core, Universal Input/AUX Engine, 5.8 GHz Analog VTX Simulation, Blender 5.3 Mega-Factory & PBR Pipeline, Forward+ Physical Sky & Lens Shaders, Stadium Track Builder, BMW M Motorsport UI & Independent QA Review Pipeline
- **Open-Source Ecosystem:** Built with [Godot Engine 4.8 (.NET)](https://godotengine.org/) (MIT), [Blender 5.3](https://www.blender.org/), [.NET](https://dotnet.microsoft.com/), and [xUnit](https://xunit.net/).

## License

Released under the **[MIT License](LICENSE)** — free to fly, study, modify, and distribute.
