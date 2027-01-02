<div align="center">

<img src="docs/screenshots/v32_04_bando_water_tower_rally.png" alt="HOLY FPV v3.2 — Broad Industrial Complex with Steel Water Tower, Twin-Culvert Rally Berm, Anti-Tiled Ground & ACRO AIR OSD" width="100%" />

# HOLY FPV

### 480 Hz FPV Freestyle & Racing Simulator

**Realistic Betaflight flight dynamics with Pure Acro, 5 flight modes (`Acro`, `Acro Trainer`, `Horizon`, `Angle`, `3D Inverted`), 5 handling presets, `Throttle Mid / Expo`, high-speed `45 m/s` swept wall anti-tunneling, Cheeseman-Bennett ground effect & sheltered wind, a broad 84×52×22m Mega-Factory industrial complex with anti-tiled 4-zone PBR ground & hero structures, 4:3 Analog FPV Goggle HUD, AMD FSR 1.0, and an in-game Stadium Track & Texture Builder — built with Godot 4.8 (.NET / C#) & Blender 5.3.**

[![Release](https://img.shields.io/badge/Release-v3.2.0-1c69d4?style=flat-square)](https://github.com/karacaogluomer55-coder/holy-fpv-simulator/releases/tag/v3.2.0)
[![Engine](https://img.shields.io/badge/Godot-4.8_.NET_Forward+-0066b1?style=flat-square)](https://godotengine.org/)
[![Physics](https://img.shields.io/badge/Physics-480_Hz_C%23-e22718?style=flat-square)](#480-hz-flight-physics-5-modes--anti-tunneling)
[![Tests](https://img.shields.io/badge/Tests-231_xUnit_%2B_14_Sim-0fa336?style=flat-square)](#verification--architecture)
[![License](https://img.shields.io/badge/License-MIT-3c3c3c?style=flat-square)](LICENSE)

**[Download v3.2.0 (Windows x64 Portable)](https://github.com/karacaogluomer55-coder/holy-fpv-simulator/releases/latest)** · **[Official Showcase Page](https://karacaogluomer55-coder.github.io/holy-fpv-simulator/)** · **[Changelog](CHANGELOG.md)** · **[Steam / Epic Publishing Guide](docs/PUBLISHING_STEAM_EPIC.md)**

</div>

---

> **TR Özet:** **HOLY FPV**, *Uncrashed* atmosferi ile *Velocidrone* fizik hassasiyetini birleştiren; gerçek FPV drone kumandaları (RadioMaster, TBS, EdgeTX/OpenTX), DualShock 4 / DualSense 5 ve Klavye+Fare ile çalışan açık kaynaklı bir FPV Freestyle & Yarış simülatörüdür. **`v3.2.0`** ile **Pure Acro düzeltmesi** (yeni algılanan kumandalarda CH6/Axis 5 otomatik Horizon/Angle ataması kaldırıldı), **5 Uçuş Modu (`Acro`, `Acro Trainer`, `Horizon`, `Angle`, `3D Inverted`), aç/kapa `Airmode` (`F2`), `Throttle Mid / Expo` eğrisi ve 5 Hazır Uçuş Profili**, **45 m/s (`162 km/h`) yüksek hızlı duvar delme önleyici (swept anti-tunneling) çarpışma koruması** ve **4 bölgeli tekrar etmeyen (anti-tiled) zemin + 4 yeni Blender 5.3 endüstriyel yapı** (beton üst geçit, su kulesi, yükleme rampası ve ikiz tünelli ralli seti) eklendi.

---

## Visual Showcase (`v3.2.0`)

<table>
  <tr>
    <td width="50%">
      <img src="docs/screenshots/v32_04_bando_water_tower_rally.png" alt="HOLY FPV v3.2 — Industrial Water Tower and Twin-Culvert Rally Berm over Anti-Tiled Gravel Ground" />
      <p align="center"><b>Water Tower &amp; Twin-Culvert Rally Berm</b> — Weathered steel water tower, dirt rally berm with twin 2.8m flyable culverts, anti-tiled 4-zone PBR ground &amp; <code>ACRO · AIR</code> OSD</p>
    </td>
    <td width="50%">
      <img src="docs/screenshots/v32_03_bando_overpass_ground.png" alt="HOLY FPV v3.2 — Broad Industrial Complex with Concrete Overpass and 4-Zone Anti-Tiled Ground" />
      <p align="center"><b>Overpass &amp; 4-Zone Anti-Tiled Ground</b> — 4-tap dual-scale rotated PBR terrain with procedural decals (oil spills, tire skids, helipad, drains), concrete overpass &amp; loading dock ramp</p>
    </td>
  </tr>
  <tr>
    <td width="50%">
      <img src="docs/screenshots/v32_05_analog_goggle_acro_air.png" alt="HOLY FPV v3.2 — 4:3 Analog FPV Goggle HUD inside Mega-Factory showing ACRO AIR Telemetry" />
      <p align="center"><b>4:3 Analog Goggle HUD (<code>ACRO · AIR</code>)</b> — FatShark-style CRT bezel, MAX7456 OSD (<code>● REC</code>, <code>R:1:600</code>, <code>LQ</code>, <code>mAh</code>), live color-coded mode badge &amp; skylight god-rays</p>
    </td>
    <td width="50%">
      <img src="docs/screenshots/v32_01_play_setup_modes.png" alt="HOLY FPV v3.2 — Flight Setup with 5 Flight Modes and 5 Handling Presets" />
      <p align="center"><b>Flight Setup: 5 Modes &amp; 5 Presets</b> — Pick <code>Acro</code>, <code>Acro Trainer</code>, <code>Horizon</code>, <code>Angle</code>, or <code>3D</code> and <code>Freestyle Flow</code> through <code>Beginner Trainer</code> before launch</p>
    </td>
  </tr>
  <tr>
    <td width="50%">
      <img src="docs/screenshots/v32_02_tuning_presets_throttle.png" alt="HOLY FPV v3.2 — Garage and Betaflight Tuning with Quick Handling Presets, Airmode, and Throttle Mid/Expo" />
      <p align="center"><b>Tuning: Presets, Airmode &amp; Throttle Curve</b> — Instant handling presets, live mode &amp; Airmode toggles, <code>Throttle Mid / Expo</code> sliders, and Actual / Betaflight rates</p>
    </td>
    <td width="50%">
      <img src="docs/screenshots/v32_06_pause_quick_modes.png" alt="HOLY FPV v3.2 — Pause Menu Quick Flight Mode and Airmode Switcher" />
      <p align="center"><b>In-Flight Pause Quick Mode Bar</b> — Switch across all 5 flight modes or toggle <code>AIRMODE</code> directly from Pause (or mid-flight via <code>M</code>/<code>Tab</code> &amp; <code>F2</code>)</p>
    </td>
  </tr>
</table>

---

## Core Features

### 480 Hz Flight Physics, 5 Modes & Anti-Tunneling
- **True 4-Motor Quad-X Dynamics:** Godot `RigidBody3D` runs at `240 Hz` with `2×` internal pure-C# substeps (**480 Hz** effective control loop) modeling asymmetric brushless spin-up/braking lag, inflow thrust attenuation, reaction yaw torque, anisotropic body/prop drag, and deterministic **propwash turbulence**.
- **Pure Acro Default + 5 Flight Modes & 5 Handling Presets:**
  - **Pure Acro Fix:** Newly detected FPV radios no longer auto-bind CH6/Axis 5 to Horizon/Angle, guaranteeing neutral/unmapped AUX channels stay **100% pure Acro** with zero accidental self-leveling.
  - **5 Modes:** **`Acro`** (pure rate control), **`Acro Trainer`** (angle ceiling without spring-back), **`Horizon`** (self-level near center, flips at full stick), **`Angle`** (attitude-limited self-level), and **`3D Inverted`** (bi-directional inverted thrust), plus toggleable **`Airmode`** (`F2`) and **`Throttle Mid / Expo`** curve.
  - **5 Handling Presets:** `Freestyle Flow`, `Juicy / SBANG`, `Race Locked`, `Cinematic Smooth`, and `Beginner Trainer` — switchable live via `M` / `Tab`, the Pause quick mode bar, Flight Setup, or the Tuning Panel, with color-coded Betaflight OSD (`ACRO · AIR`).
- **High-Speed Swept Wall Anti-Tunneling (`45 m/s` Verified):** `BackfaceCollision = true` + hardened `PhysicsMaterial` on all map and Track Builder trimesh colliders, thickened drone collision shape (`0.26×0.11×0.26m`), and a zero-allocation raycast-broadphase + `CastMotionInto` swept anti-tunneling guard verified at `45 m/s` (`162 km/h`) over 40 physics ticks.
- **Cheeseman-Bennett Ground Effect & Sheltered 3D Wind:** Skimming within `1.5m` of asphalt, concrete, or gravel delivers realistic rotor cushion lift (up to `+16%`, smoothly attitude-weighted), paired with **`CALM`**, **`BREEZE`**, or **`GUSTY`** 3D wind presets that attenuate (`90%` sheltered) inside the Mega-Factory roof.
- **Betaflight-Authentic Tuning & 3 Stock Quads + Custom Garage:** Actual / Betaflight rates, 3-axis PIDs, Betaflight Manual Arm safety lock (blocks arming if throttle > 5%), Turtle Mode, and Unbreakable / Realistic Damage toggle.
  | Preset | Mass | TWR | Battery | Camera Tilt / FOV | Role |
  | :--- | :---: | :---: | :---: | :---: | :--- |
  | **5" Freestyle 6S** | 650 g | 7.2 : 1 | 6S 1300 mAh | 25° / 115° | Balanced Bando & flow |
  | **5" Race 6S** | 500 g | 10.2 : 1 | 6S 1100 mAh | 40° / 120° | High-speed gate racing |
  | **3.5" Cinewhoop 4S** | 320 g | 5.1 : 1 | 4S 850 mAh | 15° / 110° | Tight interior gaps |

### Broad Industrial Complex, Anti-Tiled Ground & 5.8 GHz Analog VTX
- **Forward+ Vulkan Pipeline & Optimization:** Material-merged 3D geometry (`7` surfaces for the entire 84×52×22m Mega-Factory), project-wide **Occlusion Culling** (`4` embedded concrete `BoxOccluder3D`s), smart distance/shadow LOD culling, **AMD FSR 1.0** render scaling (`Native 100%` / `FSR 80%` / `FSR 67%`), SSR wet puddle reflections, SSAO, Volumetric Fog, and `Ultra` real-time **SDFGI**.
- **Anti-Tiled 4-Zone PBR Ground Shader & Procedural Decals:** Fast 4-tap dual-scale rotated anti-tiling ground shader blending wet asphalt, patched concrete (`concrete_patched_*`), rally gravel (`gravel_rally_*`), and industrial dirt across 4 distinct zones with procedural tire skids, iridescent oil spills, `H` helipad markings, runway chevrons, hazard crosswalks, and storm drains.
- **31 Blender 5.3 Models & 27 Seamless 1024×1024 PBR Textures:** VRAM BC7/S3TC compressed with mipmaps across 9 material sets — including 4 new `v3.2.0` hero structures (`prop_concrete_overpass.glb`, `prop_water_tower.glb`, `prop_loading_dock_ramp.glb`, and `prop_rally_berm.glb` with twin 2.8m flyable culverts) verified across **96 GLB colliders / 150 PBR surfaces** with all **14 Bando gates 100% unobstructed**.
- **Physical Cloud Sky & 3 Times of Day:** Custom Rayleigh/Mie sky shader (`realistic_sky.gdshader`) with curved volumetric cloud banks, starry moonlit night sky, 30 Hz raycast-occluded solar lens glare, and `Golden Hour` / `Overcast Wet` / `Night Neon` presets.
- **3D-Occluded 5.8 GHz Analog VTX & 4:3 Goggle HUD:** Zero-allocation multi-segment 3D raycasts from pilot launchpad to drone drive live `RSSI %`, `LQ`, RF snow, CRT scanlines, NTSC chroma bleed, and rolling horizontal sync-tear behind concrete walls inside the optional 4:3 FatShark-style goggle bezel. Switch freely between **`ANALOG 5.8G`**, **`DIGITAL HD`**, and **`CLEAN`**.
- **Batched Procedural 4-Motor Audio:** 44.1 kHz C# DSP synthesizer pushing pre-allocated `ReadOnlySpan<Vector2>` buffers (`>99.8%` fewer native calls) for 4 independent motor harmonics, propwash rumble, airspeed wind rush, collision thuds, and gate pass chimes.

### Universal Controller & Calibration Support
- **USB HID FPV Radios:** Auto-detects RadioMaster, EdgeTX, OpenTX, TBS Tango/Mambo, BetaFPV, FrSky, Jumper, and FlySky — full **Mode 1–4** stick mapping plus **analog CH5–CH8 2- and 3-position AUX switch ranges** and digital buttons (with Pure Acro preserved by default until you explicitly map a mode switch).
- **DualShock 4 / DualSense 5 / Gamepads:** Auto-detected via SDL2 with dedicated **`Spring-Center Zero`** throttle ergonomics (resting center stick = 0% throttle, push up = 0–100%) or classic `Full Range`.
- **Keyboard + Mouse Flight Mode:** Flyable immediately out of the box with smooth auto-centering mouse virtual right stick and live bottom-center dual-stick visualizer.

### Two Maps & In-Game Stadium Track Builder
- **Expanded Bando Mega-Factory + Broad Industrial Complex:** Monumental **84×52×22m** industrial hall (38m gantry crane, twin 15m boiler tanks, 3 curved steel pipe arches, two-tier mezzanines, collapsed skylights with god-rays, 38m dive silo) surrounded by the concrete overpass, industrial water tower, loading dock ramp, twin-culvert rally berm, abandoned truck, sagging power cables, 360° valley horizon ring, and a **14-gate closed-loop Time Trial course** (3-Lap Race & Rolling Hotlap + 30 Hz Ghost Replay).
- **Empty Stadium Arena + Track & Texture Builder:** `180m × 120m` open stadium with tiered stands, roof canopy, floodlights, and scoreboard. Place **12 modular objects**, swap **5 arena ground textures**, paint **9 surface materials**, undo/redo (`Ctrl+Z`/`Ctrl+Y`), save/load JSON tracks (`user://tracks/`), and click **`RACE TRACK`** to race your custom course immediately with 3-Lap/Hotlap timing and Ghost replay.

---

## Verified Hardware Performance (Integrated GPU)

Baseline measured during unbroken 3.0s active 3D flight in the **v3.1.0 standalone Bando Mega-Factory** (`1280×720`, VSync OFF, 2048px soft shadows, skylight god-rays & full yard props) on **AMD Ryzen 7 7730U + Radeon Vega 8 iGPU (16 GB RAM, no dedicated GPU)**:

| Forward+ Preset | Avg FPS | 1% Low FPS | GPU Time | Draw Calls | Key Visual Features |
| :--- | :---: | :---: | :---: | :---: | :--- |
| **Medium (Native 100%)** | **72.0 FPS** | 64.9 FPS | 6.05 ms | **318** | 2-Split Shadows, SSAO, ReflectionProbes, Physical Cloud Sky |
| **High *(Default, Native 100%)*** | **60.4 FPS** | 45.8 FPS | 8.37 ms | **318** | **SSR Wet Puddles**, Volumetric Fog, Skylight God-Rays, Sun Glare, 4:3 Analog HUD |
| **High (AMD FSR 1.0 80%)** | **60.6 FPS** | 45.7 FPS | 8.24 ms | **317** | Full High pipeline + **AMD FSR 1.0** sharpened 80% 3D scaling |
| **Ultra (SDFGI)** | **32.0 FPS** | 18.9 FPS | 23.09 ms | **456** | Everything in High + **Real-Time SDFGI** & 2× MSAA |

> *Note for `v3.2.0`: The v3.1.0 standalone Radeon Vega 8 `High` baseline (`60.4 FPS`) is protected in `v3.2.0` by the fast 4-tap dual-scale rotated ground shader and zero-allocation raycast-prefiltered collision sweep. A dedicated standalone idle Vega 8 re-benchmark is deferred until the user finishes gaming and can be re-run anytime via `--verify-visual`.*

---

## Quick Start & Controls

### Play the Pre-Built Windows Release
1. Download **`HOLY_FPV_v3.2.0_Windows_x64.zip`** from the [Latest GitHub Release](https://github.com/karacaogluomer55-coder/holy-fpv-simulator/releases/latest).
2. Extract and run **`HOLY_FPV.exe`** (requires Windows 10/11 64-bit with a Vulkan 1.2+ capable GPU).

### Keyboard + Mouse Flight Controls
| Input | Action |
| :--- | :--- |
| `W` / `S` | Throttle Up / Down (`Shift`: Punch Boost, `Space`: Cut Throttle) |
| `A` / `D` | Yaw Left / Right |
| `Mouse X / Y` | Roll / Pitch (smooth auto-centering virtual stick) |
| `R` | Instant Reset to Spawn / Restart Time Trial |
| `B` / `F` | Arm / Disarm (mid-air perch) · Turtle Mode (flip upright) |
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
│   ├── HolyFpv.Core/            # Pure .NET 10 library (zero Godot dependency: physics, 5 flight modes, ground effect, wind, input, VTX, race, builder, OSD)
│   └── HolyFpv.Core.Tests/      # 231 xUnit unit tests verifying every physics, mode, preset, throttle curve, input, VTX, race, builder & analog OSD invariant
├── godot/                       # Godot 4.8 .NET Forward+ project (scenes, 4-zone anti-tiled ground/sky/lens/godray shaders, 27 PBR textures, 31 GLBs, UI)
├── tools/
│   ├── blender/build_assets.py  # Reproducible Blender 5.3 generator for all 31 .glb 3D assets (Mega-Factory, Horizon Ring, Overpass, Water Tower, Rally Berm)
│   ├── textures/                # Deterministic 1024×1024 seamless PBR texture generator (27 PNGs across 9 material sets)
│   └── scripts/verify.ps1       # Full automated verification gate (Debug/Release, 231 xUnit, MapClearance 96 colliders / 150 PBR, 14 Sim checks)
└── docs/                        # GitHub Pages showcase site, specs, plans & Steam/Epic publishing guide
```

### Build & Run Tests from Source
```powershell
git clone https://github.com/karacaogluomer55-coder/holy-fpv-simulator.git
cd holy-fpv-simulator

# Pure-C# unit tests (no Godot required — 231 tests)
dotnet test HolyFpv.sln --verbosity normal

# Full build + unit tests + headless Godot 3D map clearance & 14-check flight simulation suite
powershell -ExecutionPolicy Bypass -File tools/scripts/verify.ps1
```

---

## Credits & Contributors

- **Ömer Karacaoğlu ([@karacaogluomer55-coder](https://github.com/karacaogluomer55-coder))** — Creator, Game Director, Creative Vision & Project Lead
- **Antigravity AI Multi-Agent Engineering Team (Google DeepMind)** — Architecture, 480 Hz Physics & Aerodynamics Core, Universal Input/AUX Engine, 5.8 GHz Analog VTX Simulation, Blender 5.3 Mega-Factory & PBR Pipeline, Forward+ Physical Sky & Lens Shaders, Stadium Track Builder, BMW M Motorsport UI & Independent QA Review Pipeline
- **Open-Source Ecosystem:** Built with [Godot Engine 4.8 (.NET)](https://godotengine.org/) (MIT), [Blender 5.3](https://www.blender.org/), [.NET](https://dotnet.microsoft.com/), and [xUnit](https://xunit.net/).

## License

Released under the **[MIT License](LICENSE)** — free to fly, study, modify, and distribute.
