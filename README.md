<div align="center">

<img src="docs/screenshots/v31_04_analog_goggle_megafactory.png" alt="HOLY FPV v3.1 — 4:3 Analog FPV Goggle HUD inside the 84m Mega-Factory with Skylight God-Rays" width="100%" />

# HOLY FPV

### 480 Hz FPV Freestyle & Racing Simulator

**Realistic Betaflight flight dynamics with Cheeseman-Bennett ground effect & sheltered wind, an expanded 84×52×22m Mega-Factory with sunlit skylight god-rays, an authentic 4:3 Analog FPV Goggle HUD (MAX7456 OSD, `● REC`, `mAh`, `LQ` & 3D wall-occlusion RF static), calm restored multi-tab navigation, Forward+ wet reflections, AMD FSR 1.0, and an in-game Stadium Track & Texture Builder — built with Godot 4.8 (.NET / C#) & Blender 5.3.**

[![Release](https://img.shields.io/badge/Release-v3.1.0-1c69d4?style=flat-square)](https://github.com/karacaogluomer55-coder/holy-fpv-simulator/releases/tag/v3.1.0)
[![Engine](https://img.shields.io/badge/Godot-4.8_.NET_Forward+-0066b1?style=flat-square)](https://godotengine.org/)
[![Physics](https://img.shields.io/badge/Physics-480_Hz_C%23-e22718?style=flat-square)](#480-hz-flight-physics-ground-effect--sheltered-wind)
[![Tests](https://img.shields.io/badge/Tests-207_xUnit_%2B_13_Sim-0fa336?style=flat-square)](#verification--architecture)
[![License](https://img.shields.io/badge/License-MIT-3c3c3c?style=flat-square)](LICENSE)

**[Download v3.1.0 (Windows x64 — 87.2 MB)](https://github.com/karacaogluomer55-coder/holy-fpv-simulator/releases/latest)** · **[Official Showcase Page](https://karacaogluomer55-coder.github.io/holy-fpv-simulator/)** · **[Changelog](CHANGELOG.md)** · **[Steam / Epic Publishing Guide](docs/PUBLISHING_STEAM_EPIC.md)**

</div>

---

> **TR Özet:** **HOLY FPV**, *Uncrashed* atmosferi ile *Velocidrone* fizik hassasiyetini birleştiren; gerçek FPV drone kumandaları (RadioMaster, TBS, EdgeTX/OpenTX), DualShock 4 / DualSense 5 ve Klavye+Fare ile çalışan açık kaynaklı bir FPV Freestyle & Yarış simülatörüdür. **`v3.1.0`** ile **gerçekçi 4:3 Analog FPV Gözlük çerçevesi ve Betaflight MAX7456 OSD (`● REC`, `R:1:600`, `RSSI`, `LQ`, `mAh`)**, **tamamen yenilenmiş sade ve sekmeli UI restorasyonu** (5 butonlu ana menü, ayrı uçuş kurulum ekranı, 5 sekmeli ayarlar, 5 adımlı kalibrasyon sihirbazı, tek çekmeceli stadyum editörü) ve **zenginleştirilmiş dış dünya detayları** (çatı güneş huzmeleri, terk edilmiş kamyon, çevre kulübeleri, sarkan elektrik kabloları ve ot kümeleri) eklendi.

---

## Visual Showcase (`v3.1.0`)

<table>
  <tr>
    <td width="50%">
      <img src="docs/screenshots/v31_04_analog_goggle_megafactory.png" alt="HOLY FPV v3.1 — 4:3 Analog FPV Goggle HUD inside Mega-Factory with Skylight God-Rays" />
      <p align="center"><b>4:3 Analog FPV Goggle HUD &amp; Skylight God-Rays</b> — FatShark-style CRT bezel, MAX7456 OSD (<code>HOLY-5"</code>, <code>● REC</code>, <code>R:1:600</code>, <code>LQ</code>, <code>mAh</code>) &amp; golden skylight shafts inside the 84m Mega-Factory</p>
    </td>
    <td width="50%">
      <img src="docs/screenshots/v31_06_outdoor_world_polish.png" alt="HOLY FPV v3.1 — Enriched Outdoor Bando Yard with Abandoned Truck, Power Cables & Weed Tufts" />
      <p align="center"><b>Enriched Bando Yard &amp; World Polish</b> — Abandoned cargo truck, sagging overhead utility cables, perimeter sheds, industrial weed tufts, treeline &amp; wet SSR puddles</p>
    </td>
  </tr>
  <tr>
    <td width="50%">
      <img src="docs/screenshots/v31_01_main_menu.png" alt="HOLY FPV v3.1 — Restored Minimal 5-Button Motorsport Main Menu" />
      <p align="center"><b>Restored Minimal Main Menu</b> — Calm 5-button navigation over the live 3D launchpad with active quad pill &amp; map-aware PB bar</p>
    </td>
    <td width="50%">
      <img src="docs/screenshots/v31_02_flight_setup.png" alt="HOLY FPV v3.1 — Dedicated Flight Setup Launch Panel" />
      <p align="center"><b>Dedicated Flight Setup</b> — Spacious Arena, Flight Mode, Time of Day &amp; Quad selection before arming</p>
    </td>
  </tr>
  <tr>
    <td width="50%">
      <img src="docs/screenshots/v31_03_settings_tabbed.png" alt="HOLY FPV v3.1 — Calm 5-Tab Left-Rail Settings Panel" />
      <p align="center"><b>5-Tab Left-Rail Settings</b> — Focused tabs (<code>DISPLAY</code>, <code>GOGGLE &amp; VIDEO</code>, <code>WORLD &amp; WIND</code>, <code>AUDIO</code>, <code>CONTROLS</code>) with zero clutter</p>
    </td>
    <td width="50%">
      <img src="docs/screenshots/v31_07_track_builder_drawer.png" alt="HOLY FPV v3.1 — Single Collapsible Drawer Stadium Track Builder" />
      <p align="center"><b>Single-Drawer Stadium Track Builder</b> — Collapsible <code>BUILD / PAINT / GROUND</code> drawer leaving 80%+ open 3D stadium viewport</p>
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

Benchmarked during unbroken 3.0s active 3D flight in the **v3.1.0 Bando Mega-Factory** (`1280×720`, VSync OFF, 2048px soft shadows, skylight god-rays & enriched yard props) on **AMD Ryzen 7 7730U + Radeon Vega 8 iGPU (16 GB RAM, no dedicated GPU)**:

| Forward+ Preset | Avg FPS | 1% Low FPS | GPU Time | Draw Calls | Key Visual Features |
| :--- | :---: | :---: | :---: | :---: | :--- |
| **Medium (Native 100%)** | **72.0 FPS** | 64.9 FPS | 6.05 ms | **318** | 2-Split Shadows, SSAO, ReflectionProbes, Physical Cloud Sky |
| **High *(Default, Native 100%)*** | **60.4 FPS** | 45.8 FPS | 8.37 ms | **318** | **SSR Wet Puddles**, Volumetric Fog, Skylight God-Rays, Sun Glare, 4:3 Analog HUD |
| **High (AMD FSR 1.0 80%)** | **60.6 FPS** | 45.7 FPS | 8.24 ms | **317** | Full High pipeline + **AMD FSR 1.0** sharpened 80% 3D scaling |
| **Ultra (SDFGI)** | **32.0 FPS** | 18.9 FPS | 23.09 ms | **456** | Everything in High + **Real-Time SDFGI** & 2× MSAA |

> *Sustains 60+ FPS on integrated graphics even after expanding the Mega-Factory >2× and adding the 360° valley horizon, skylight sunbeams, abandoned truck, perimeter sheds, weed clusters, overhead cables, and 4:3 analog goggle post-processing.*

---

## Quick Start & Controls

### Play the Pre-Built Windows Release
1. Download **`HOLY_FPV_v3.1.0_Windows_x64.zip`** (`87.2 MB`) from the [Latest GitHub Release](https://github.com/karacaogluomer55-coder/holy-fpv-simulator/releases/latest).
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
│   └── HolyFpv.Core.Tests/      # 207 xUnit unit tests verifying every physics, aero, input, VTX, race, builder & analog OSD invariant
├── godot/                       # Godot 4.8 .NET Forward+ project (scenes, physical sky/lens/godray/wet shaders, PBR textures, 27 GLBs, UI)
├── tools/
│   ├── blender/build_assets.py  # Reproducible Blender 5.3 generator for all 27 .glb 3D assets (Mega-Factory, Horizon Ring & yard props)
│   ├── textures/                # Deterministic 1024×1024 seamless PBR texture generator (21 PNGs)
│   └── scripts/verify.ps1       # Full automated verification gate (Debug/Release, 207 xUnit, MapClearance, 13 Sim checks)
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
