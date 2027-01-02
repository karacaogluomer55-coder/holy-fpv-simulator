<div align="center">

<img src="docs/screenshots/v40_01_drone_closeup_hardware.png" alt="HOLY FPV v4.0 — 5-inch Freestyle 6S Modular 3D Drone with Carbon Frame, Visible FC/ESC Stack, Copper Motor Coils, Twisted Props, LiPo Pack & Lollipop VTX" width="100%" />

# HOLY FPV

### 480 Hz FPV Freestyle & Racing Simulator

**True component-level modular 3D drone building (`23` Blender 5.3 hardware parts), an interactive `GARAGE & WORKBENCH` with live physically derived mass/TWR/KV/sag telemetry, a real-world FPV drone audio engine (`7` 44.1 kHz stereo WAV stems + authentic `BLHeli_32` motor-bell beeps), 4 stock quads including the new `7" Long-Range 6S`, 480 Hz Betaflight flight physics with Pure Acro & 5 flight modes, `45 m/s` swept wall anti-tunneling, 84×52×22m Mega-Factory + broad industrial complex, 4:3 Analog FPV Goggle HUD, and an in-game Stadium Track Builder — running at `100.3 FPS` (High Native) on Radeon Vega 8 iGPU with Godot 4.8 (.NET / C#) & Blender 5.3.**

[![Release](https://img.shields.io/badge/Release-v4.0.0-1c69d4?style=flat-square)](https://github.com/karacaogluomer55-coder/holy-fpv-simulator/releases/tag/v4.0.0)
[![Engine](https://img.shields.io/badge/Godot-4.8_.NET_Forward+-0066b1?style=flat-square)](https://godotengine.org/)
[![Physics](https://img.shields.io/badge/Physics-480_Hz_C%23-e22718?style=flat-square)](#480-hz-flight-physics-5-modes--anti-tunneling)
[![Tests](https://img.shields.io/badge/Tests-237_xUnit_%2B_15_Sim-0fa336?style=flat-square)](#verification--architecture)
[![License](https://img.shields.io/badge/License-MIT-3c3c3c?style=flat-square)](LICENSE)

**[Download v4.0.0 (Windows x64 Portable)](https://github.com/karacaogluomer55-coder/holy-fpv-simulator/releases/latest)** · **[Official Showcase Page](https://karacaogluomer55-coder.github.io/holy-fpv-simulator/)** · **[Changelog](CHANGELOG.md)** · **[Audio Licenses](THIRD_PARTY_AUDIO_LICENSES.md)** · **[Steam / Epic Publishing Guide](docs/PUBLISHING_STEAM_EPIC.md)**

</div>

---

> **TR Özet:** **HOLY FPV**, *Uncrashed* atmosferi ile *Velocidrone* fizik hassasiyetini birleştiren; gerçek FPV drone kumandaları (RadioMaster, TBS, EdgeTX/OpenTX), DualShock 4 / DualSense 5 ve Klavye+Fare ile çalışan açık kaynaklı bir FPV Freestyle & Yarış simülatörüdür. **`v4.0.0`** ile **23 Blender 5.3 parçasından oluşan gerçek parça düzeyinde modüler 3B drone mimarisi** (gövde, FC+ESC elektronik yığını, görünür bakır sargılı motorlar, pervaneler, LiPo/Li-Ion pil ve FPV kamera/VTX), canlı fiziksel kütle/TWR/KV/uçuş süresi hesaplayan etkileşimli **`GARAGE & WORKBENCH`** atölyesi, 4. hazır drone olan **`7" Long-Range 6S`** ve gerçek 5"/7" FPV kayıtlarından hazırlanan **7 adet 44.1 kHz stereo WAV katmanlı + gerçekçi `BLHeli_32` motor bip sesli FPV Ses Motoru** eklendi — AMD Radeon Vega 8 iGPU üzerinde `High Native` ayarda **`100.3 FPS`** (`High FSR 80%` ile **`112.8 FPS`**) doğrulandı.

---

## Visual Showcase (`v4.0.0`)

<table>
  <tr>
    <td width="50%">
      <img src="docs/screenshots/v40_01_drone_closeup_hardware.png" alt="HOLY FPV v4.0 — Close-Up of Modular 5-inch Freestyle 6S Carbon Drone Hardware" />
      <p align="center"><b>Modular 5&Prime; Freestyle 6S Hardware</b> — Multi-part carbon frame, visible FC + 4-in-1 ESC stack &amp; yellow XT60, slotted CNC motors with wound copper coils, twisted tri-blade props, LiPo strap &amp; lollipop VTX</p>
    </td>
    <td width="50%">
      <img src="docs/screenshots/v40_02_drone_workbench_ui.png" alt="HOLY FPV v4.0 — Interactive Custom Drone Workbench & Betaflight Tuning UI" />
      <p align="center"><b>Interactive Drone Workbench (<code>GARAGE &amp; WORKBENCH</code>)</b> — Live 6-category hardware swapping across 23 Blender parts with instant <code>AUW</code>, <code>TWR</code>, <code>Hover %</code>, <code>Est. Flight</code>, <code>KV/Prop</code> &amp; compatibility warnings</p>
    </td>
  </tr>
  <tr>
    <td width="50%">
      <img src="docs/screenshots/v40_03_longrange_7in_closeup.png" alt="HOLY FPV v4.0 — New 7-inch Deadcat Long-Range 6S Quad with 2806.5 1300KV Motors and 6S 2600mAh Li-Ion Pack" />
      <p align="center"><b>New 7&Prime; Long-Range 6S Deadcat</b> — 4th stock airframe featuring 7&Prime; Deadcat carbon arms, <code>2806.5 1300KV</code> orange CNC motors, <code>6S 2600 mAh</code> Li-Ion pack, dual VTX antennas &amp; 4K action cam</p>
    </td>
    <td width="50%">
      <img src="docs/screenshots/v40_04_bando_overpass_ground.png" alt="HOLY FPV v4.0 — Broad Industrial Complex with Concrete Overpass and 4-Zone Anti-Tiled Ground" />
      <p align="center"><b>Overpass &amp; 4-Zone Anti-Tiled Ground</b> — 4-tap dual-scale rotated PBR terrain with procedural decals (oil spills, tire skids, helipad, drains), concrete overpass &amp; loading dock ramp</p>
    </td>
  </tr>
  <tr>
    <td width="50%">
      <img src="docs/screenshots/v40_05_bando_water_tower_rally.png" alt="HOLY FPV v4.0 — Steel Water Tower and Twin-Culvert Rally Berm over Anti-Tiled Gravel Ground" />
      <p align="center"><b>Water Tower &amp; Twin-Culvert Rally Berm</b> — Weathered steel water tower, dirt rally berm with twin 2.8m flyable culverts, anti-tiled gravel ground &amp; <code>ACRO · AIR</code> OSD</p>
    </td>
    <td width="50%">
      <img src="docs/screenshots/v40_06_analog_goggle_megafactory.png" alt="HOLY FPV v4.0 — 4:3 Analog FPV Goggle HUD inside 84m Mega-Factory" />
      <p align="center"><b>4:3 Analog Goggle HUD (Mega-Factory)</b> — FatShark-style CRT bezel, MAX7456 OSD (<code>● REC</code>, <code>R:1:600</code>, <code>LQ</code>, <code>mAh</code>), live sticks, gantry crane, twin boilers &amp; skylight god-rays</p>
    </td>
  </tr>
</table>

---

## Core Features

### True Component-Level Modular 3D Drone Architecture & Workbench (`v4.0.0`)
- **23 Dedicated Blender 5.3 Modular Hardware Parts (`build_drone_components.py`):** Every quad is assembled live from 12 visual 3D component mounts instead of a single baked mesh:
  - **4 Carbon Frames:** `5" Freestyle`, `5" Race`, `3.5" Cinewhoop`, and `7" Deadcat Long-Range`.
  - **3 Detailed FC + 4-in-1 ESC Electronic Stacks:** Visible STM32/H7 MCU, gyro IC, USB-C port, gold solder pads, MOSFET banks, low-ESR capacitor, and yellow XT60 lead (`F722 55A 30×30`, `H743 65A Race`, `F405 40A 20×20`).
  - **5 Brushless Motors:** Slotted CNC aluminum bells with visible wound copper stator coils (`2207 1950KV`, `2306 1750KV`, `2207 2450KV`, `1404 3800KV`, `2806.5 1300KV`).
  - **4 Twisted Propellers:** `5.1×4.3×3`, `5.1×4.9×3 Race`, `3.5×2.5×5 Cine`, and `7.0×4.0×3 LR` (mounted with CW/CCW handedness).
  - **4 LiPo / Li-Ion Battery Packs:** Detailed wrapped packs with velcro straps (`6S 1300mAh`, `6S 1100mAh`, `4S 850mAh`, `6S 2600mAh Li-Ion`).
  - **3 FPV Camera & VTX Modules:** `Analog 1200TVL` (Lollipop antenna), `Race Micro Stubby`, and `Digital HD + 4K Action Cam`.
- **Interactive Custom Drone Workbench (`GARAGE & WORKBENCH`):**
  - Live 3D hardware swapping with close-up inspection orbit right over the launchpad.
  - Pure-C# `DroneBuildAssembler` derives exact `MassKg`, inertia tensor, `MaxThrustPerMotorN`, `MotorKv`, prop diameter, battery sag, and PID D-term cutoff directly from the selected parts.
  - Live engineering telemetry bar (`AUW`, `TWR`, `Hover %`, `Est. Flight`, `KV / Prop`), automatic hardware compatibility warnings (e.g., prop clearance or cell/KV mismatch), and persistent JSON custom builds (`Save / Rename / Delete / Reset to Stock`).
- **4 Stock Quads + Unlimited Custom Workbench Builds:**
  | Preset | Mass (AUW) | TWR | Motors / Props | Battery | Camera Tilt / FOV | Role |
  | :--- | :---: | :---: | :---: | :---: | :---: | :--- |
  | **5" Freestyle 6S** | 650 g | 7.2 : 1 | `2207 1950KV` · `5.1"` | 6S 1300 mAh | 25° / 115° | Balanced Bando & flow |
  | **5" Race 6S** | 500 g | 10.2 : 1 | `2207 2450KV` · `5.1"` | 6S 1100 mAh | 40° / 120° | High-speed gate racing |
  | **3.5" Cinewhoop 4S** | 320 g | 5.1 : 1 | `1404 3800KV` · `3.5"` | 4S 850 mAh | 15° / 110° | Tight interior gaps |
  | **7" Long-Range 6S** | 783 g | 7.6 : 1 | `2806.5 1300KV` · `7.0"` | 6S 2600 mAh Li-Ion | 22° / 118° | Long-range mountain / yard cruising |

### Real FPV Drone Audio Engine (`v4.0.0`)
- **Real-World FPV & Quadrotor WAV Stems (`PropAudioEngine.cs`):** Built from real **CC BY 4.0** 5-inch & 7-inch FPV flight recordings (Ralf Saarmets FPV audio dataset) and **CC0 Public Domain** quadrotor/impact samples (Joseph SARDIN / BigSoundBank), processed via `tools/audio/prepare_fpv_audio.py` into **7 seamless 44.1 kHz 16-bit stereo WAV stems**:
  - `fpv_idle_loop.wav`, `fpv_cruise_loop.wav`, `fpv_scream_loop.wav`, `fpv_propwash_loop.wav`, `fpv_impact_carbon.wav`, plus authentic 4-motor-bell **`BLHeli_32` startup/arm (`blheli_arm_beep.wav`) and disarm (`blheli_disarm_beep.wav`) tones**.
- **Dynamic Multi-RPM & Airframe Acoustic Scaling:** Real-time 4-motor RPM crossfading, motor spread propwash modulation, airframe `MotorKv` & `PropDiameterInches` pitch/timbre scaling (deep 7" 1300KV rumble vs. crisp 5" 2450KV scream vs. high-pitched 3.5" 3800KV buzz), and full open-license attribution in [`THIRD_PARTY_AUDIO_LICENSES.md`](THIRD_PARTY_AUDIO_LICENSES.md).

### 480 Hz Flight Physics, 5 Modes & Anti-Tunneling
- **True 4-Motor Quad-X Dynamics:** Godot `RigidBody3D` runs at `240 Hz` with `2×` internal pure-C# substeps (**480 Hz** effective control loop) modeling asymmetric brushless spin-up/braking lag, inflow thrust attenuation, reaction yaw torque, anisotropic body/prop drag, and deterministic **propwash turbulence**.
- **Pure Acro Default + 5 Flight Modes & 5 Handling Presets:**
  - Newly detected FPV radios never auto-bind CH6/Axis 5 to Horizon/Angle, guaranteeing neutral/unmapped AUX channels stay **100% pure Acro**.
  - **5 Modes:** **`Acro`**, **`Acro Trainer`**, **`Horizon`**, **`Angle`**, and **`3D Inverted`**, plus toggleable **`Airmode`** (`F2`) and **`Throttle Mid / Expo`** curve.
  - **5 Handling Presets:** `Freestyle Flow`, `Juicy / SBANG`, `Race Locked`, `Cinematic Smooth`, and `Beginner Trainer` — switchable live via `M` / `Tab`, the Pause quick mode bar, Flight Setup, or the Workbench/Tuning Panel.
- **High-Speed Swept Wall Anti-Tunneling (`45 m/s` Verified):** `BackfaceCollision = true` + hardened `PhysicsMaterial` on all trimesh colliders, thickened `0.26×0.11×0.26m` drone collider, and zero-allocation raycast-broadphase + `CastMotionInto` swept guard verified at `45 m/s` (`162 km/h`).
- **Cheeseman-Bennett Ground Effect & Sheltered 3D Wind:** Up to `+16%` rotor cushion lift within `1.5m` of the ground plus `CALM` / `BREEZE` / `GUSTY` 3D wind attenuated (`90%` sheltered) inside the Mega-Factory roof.

### Broad Industrial Complex, Anti-Tiled Ground & 5.8 GHz Analog VTX
- **Forward+ Vulkan Pipeline & Optimization:** Material-merged 3D geometry (`7` surfaces for the 84×52×22m Mega-Factory), project-wide **Occlusion Culling**, smart distance/shadow LOD culling, **AMD FSR 1.0** render scaling (`Native 100%` / `FSR 80%` / `FSR 67%`), SSR wet puddle reflections, SSAO, Volumetric Fog, and `Ultra` real-time **SDFGI**.
- **54 Blender 5.3 Models & 27 Seamless 1024×1024 PBR Textures:** `31` world/arena assets (Mega-Factory, concrete overpass, steel water tower, loading dock ramp, twin-culvert rally berm, horizon ring, Stadium Arena, builder pieces) + `23` modular drone hardware components, paired with 27 VRAM BC7/S3TC PBR textures across 9 material sets and a 4-tap anti-tiled 4-zone ground shader (`96` GLB colliders / `150` PBR surfaces / `14/14` unobstructed Bando gates).
- **3D-Occluded 5.8 GHz Analog VTX & 4:3 Goggle HUD:** Zero-allocation multi-segment 3D raycasts from pilot launchpad to drone drive live `RSSI %`, `LQ`, RF snow, CRT scanlines, NTSC chroma bleed, and rolling horizontal sync-tear behind concrete walls inside the optional 4:3 FatShark-style goggle bezel (`ANALOG 5.8G` / `DIGITAL HD` / `CLEAN`).
- **Universal Controller Support & Two Maps:** USB HID FPV radios (RadioMaster, EdgeTX, OpenTX, TBS, BetaFPV, FrSky, Jumper, FlySky — Mode 1–4 + CH5–CH8 AUX switches), DualShock 4 / DualSense 5 (`Spring-Center Zero` or `Full Range`), Keyboard+Mouse auto-centering virtual stick, Bando Mega-Factory 14-gate Time Trial + 30 Hz Ghost Replay, and the `180m × 120m` **Empty Stadium Arena + Track & Texture Builder**.

---

## Verified Hardware Performance (Integrated GPU — `v4.0.0`)

Measured live during unbroken 3.0s active 3D flight in the **`v4.0.0` standalone Bando Mega-Factory** (`1280×720`, Forward+ Vulkan, VSync OFF, 2048px soft shadows, skylight god-rays, modular 12-part drone & full industrial complex) on **AMD Ryzen 7 7730U + Radeon Vega 8 iGPU (16 GB RAM, no dedicated GPU)**:

| Forward+ Preset | Avg FPS | 1% Low FPS | GPU Time | Draw Calls | Key Visual Features |
| :--- | :---: | :---: | :---: | :---: | :--- |
| **Medium (Native 100%)** | **130.6 FPS** | 96.0 FPS | 6.36 ms | **389** | 2-Split Shadows, SSAO, ReflectionProbes, Physical Cloud Sky |
| **High *(Default, Native 100%)*** | **100.3 FPS** | 89.8 FPS | 8.56 ms | **389** | **61.7 Min FPS · 0.88 ms Physics** · SSR Wet Puddles, Volumetric Fog, God-Rays, 4:3 Analog HUD |
| **High (AMD FSR 1.0 80%)** | **112.8 FPS** | 91.2 FPS | 7.26 ms | **389** | Full High pipeline + **AMD FSR 1.0** sharpened 80% 3D scaling |
| **Ultra (SDFGI + 2× MSAA)** | **40.1 FPS** | 21.4 FPS | 23.70 ms | **601** | Everything in High + **Real-Time SDFGI** & 2× MSAA |

---

## Quick Start & Controls

### Play the Pre-Built Windows Release
1. Download **`HOLY_FPV_v4.0.0_Windows_x64.zip`** from the [Latest GitHub Release](https://github.com/karacaogluomer55-coder/holy-fpv-simulator/releases/latest).
2. Extract and run **`HOLY_FPV.exe`** (requires Windows 10/11 64-bit with a Vulkan 1.2+ capable GPU).

### Keyboard + Mouse Flight Controls
| Input | Action |
| :--- | :--- |
| `W` / `S` | Throttle Up / Down (`Shift`: Punch Boost, `Space`: Cut Throttle) |
| `A` / `D` | Yaw Left / Right |
| `Mouse X / Y` | Roll / Pitch (smooth auto-centering virtual stick) |
| `R` | Instant Reset to Spawn / Restart Time Trial |
| `B` / `F` | Arm / Disarm (mid-air perch, plays `BLHeli_32` tones) · Turtle Mode (flip upright) |
| `M` / `Tab` | Cycle `ACRO / ACRO TRAINER / HORIZON / ANGLE / 3D` |
| `F2` / `C` | Toggle `AIRMODE` · Cycle `FPV / CHASE / LOS` Camera |
| `[` / `]` | Live Camera Uptilt (`-5° / +5°`) |
| `T` / `G` | Toggle Freestyle ↔ Time Trial · Toggle Race Gates |
| `F1` / `F3` / `Esc` | Cycle OSD (`Full / Minimal / Off`) · Toggle Ghost (Time Trial) · Pause Menu |

### Track Builder Controls
`WASD` move · `Q / E` down/up · `Right-Mouse` look · `Left-Click` place · `R` / `[` `]` rotate · `PageUp / PageDown` height · `+/-` scale · `Del` delete · `Ctrl+Z / Ctrl+Y` undo/redo.

---

## Verification & Architecture

```text
├── src/
│   ├── HolyFpv.Core/            # Pure .NET 10 library (zero Godot dependency: 480 Hz physics, 23-part modular catalog & assembler, 5 modes, input, VTX, race, builder, OSD)
│   └── HolyFpv.Core.Tests/      # 237 xUnit unit tests (0 warnings, 0 errors) verifying every physics, component assembly, mode, preset, input, VTX, race, builder & OSD invariant
├── godot/                       # Godot 4.8 .NET Forward+ project (54 GLBs, 27 PBR textures, 7 real FPV WAV stems, shaders, modular 3D drone assembler, Workbench UI)
├── tools/
│   ├── blender/                 # build_assets.py (31 world/arena GLBs) & build_drone_components.py (23 modular hardware GLBs)
│   ├── audio/                   # prepare_fpv_audio.py (7 seamless 44.1 kHz 16-bit stereo FPV WAV stems + BLHeli_32 tones)
│   ├── textures/                # Deterministic 1024×1024 seamless PBR texture generator (27 PNGs across 9 material sets)
│   └── scripts/verify.ps1       # Full automated verification gate (Debug/Release, 237 xUnit, MapClearance 96 colliders / 150 PBR, 15 Sim checks)
├── THIRD_PARTY_AUDIO_LICENSES.md # Full CC BY 4.0 & CC0 attribution for included real-world FPV drone audio stems
└── docs/                        # GitHub Pages showcase site, specs, plans & Steam/Epic publishing guide
```

### Build & Run Tests from Source
```powershell
git clone https://github.com/karacaogluomer55-coder/holy-fpv-simulator.git
cd holy-fpv-simulator

# Pure-C# unit tests (no Godot required — 237 tests)
dotnet test HolyFpv.sln --verbosity normal

# Full build + unit tests + headless Godot 3D map clearance & 15-check flight/workbench/audio simulation suite
powershell -ExecutionPolicy Bypass -File tools/scripts/verify.ps1
```

---

## Credits & Contributors

- **Ömer Karacaoğlu ([@karacaogluomer55-coder](https://github.com/karacaogluomer55-coder))** — Creator, Game Director, Creative Vision & Project Lead
- **Antigravity AI Multi-Agent Engineering Team (Google DeepMind)** — Architecture, 480 Hz Physics & Aerodynamics Core, Modular 3D Drone Workbench, Real FPV Audio Engine, Universal Input/AUX Engine, 5.8 GHz Analog VTX Simulation, Blender 5.3 Assets & PBR Pipeline, Forward+ Physical Sky & Lens Shaders, Stadium Track Builder, BMW M Motorsport UI & Independent QA Review Pipeline
- **Real-World Audio Attribution:** Incorporates modified real 5-inch and 7-inch FPV drone audio segments from *"Public WAV dataset for FPV drone audio classification and detection"* © 2026 by **Ralf Saarmets** (`CC BY 4.0`) and **CC0 Public Domain** quadrotor/impact field recordings by **Joseph SARDIN** (`BigSoundBank`). See [`THIRD_PARTY_AUDIO_LICENSES.md`](THIRD_PARTY_AUDIO_LICENSES.md) for full links and details.
- **Open-Source Ecosystem:** Built with [Godot Engine 4.8 (.NET)](https://godotengine.org/) (MIT), [Blender 5.3](https://www.blender.org/), [.NET](https://dotnet.microsoft.com/), and [xUnit](https://xunit.net/).

## License

Released under the **[MIT License](LICENSE)** — free to fly, study, modify, and distribute.
