# HOLY FPV v2.0 — Atmosphere, PBR Reflections, Analog VTX & Stadium Track Builder Design

**Date:** 2027-01-01  
**Baseline:** `v1.0.0-mvp` (`main` @ `2de94bd`, 251 FPS on Radeon Vega 8 iGPU, 139/139 unit tests)  
**Target:** `v2.0.0` — Dramatic visual realism upgrade + authentic 5.8 GHz Analog VTX simulation + customizable Empty Stadium Map with In-Game Track & Texture Builder.

---

## 1. Visual & Lighting Architecture (Forward+ Vulkan)

- **Renderer Upgrade:** Switch Godot 4.8 project from `mobile` to **`forward_plus`** (`rendering/renderer/rendering_method="forward_plus"`).
- **4-Tier Graphics Quality System (`Low`, `Medium`, `High` [Default], `Ultra`):**
  - `Low`: Shadows OFF, SSR/SSAO/Volumetric/SDFGI OFF, 0.75× render scale (maximum FPS fallback).
  - `Medium`: Soft directional shadows ON, light SSAO, ACES Bloom ON, ReflectionProbes ON, 1.0× scale (100+ FPS).
  - `High` *(Default for Radeon Vega 8)*: Crisp shadows, **SSR (Screen-Space Reflections)** ON (mirror reflections in wet asphalt puddles & metallic surfaces), **SSAO** ON, **Volumetric Fog + God Rays** ON, **ReflectionProbes** ON, ACES Filmic Tonemapping + subtle Glow (target **60–100+ FPS** at 1280×720 on Vega 8).
  - `Ultra`: Everything in `High` + **SDFGI (Real-Time Signed Distance Field Global Illumination — ray-tracing-like dynamic light bounce)** + MSAA 2× for maximum cinematic fidelity.
- **Time-of-Day Presets (`TimeOfDayPreset`):**
  - `GoldenHour` (default): Low warm sunset sun, long shadows, volumetric golden shafts through factory windows & collapsed skylight.
  - `OvercastWet`: Moody overcast sky, heightened puddle wetness (`puddle_amount = 0.65`) maximizing crisp SSR ground reflections.
  - `NightNeon`: Deep night sky, active overhead industrial/stadium floodlights, vivid neon LED race gates reflecting sharply across wet ground puddles!

## 2. Procedural 1024×1024 PBR Texture Pack & Bando Overhaul

- Deterministic Python-generated seamless **1024×1024 PBR sets (`albedo`, `normal`, `roughness`)** under `godot/Assets/Textures/`:
  1. `asphalt_wet` — cracked industrial asphalt with glossy low-roughness puddle mask & crisp micro-aggregate normal map.
  2. `concrete_industrial` — brutalist poured concrete formwork seams, weathered grime, surface pitting.
  3. `rust_corrugated` — corrugated sheet metal ribs with rust/oxidized metallic roughness contrast.
  4. `stadium_turf` — rich mowed stadium grass alternating bands with micro-blade normal map.
  5. `dirt_track` — compacted outdoor FPV dirt/clay track with ruts and pebbles.
  6. `carbon_weave` — twill carbon fiber pattern for drones & builder blocks.
  7. `wood_crate` — structural timber/plywood planks for ramps & freestyle obstacles.
- **Bando Environment Richness:**
  - `yard_pbr_wet.gdshader`: Multi-layer wet asphalt + specular puddle zones (roughness drops to `0.03` inside puddles for mirror-like SSR/ReflectionProbe reflections of sky, factory, silo, and neon gates).
  - Additional Blender 5.3 environment props: Jersey barriers, tire stacks, rusted oil drums, rooftop HVAC units, chainlink perimeter fencing, stylized industrial trees (all strictly outside the 14-gate flight corridors — verified by `MapClearanceVerify.tscn`).
  - Atmospheric drifting dust motes + **Ground-Effect Propwash Dust** particles emitted beneath `DroneRig` when flying below `2.2m` with throttle > 20%.

## 3. Authentic 5.8 GHz Analog FPV Video & Occlusion Static

- **Pure C# Model (`HolyFpv.Core.Video.VtxSignalModel`):**
  - `VideoFeedMode`: `AnalogVtx` *(Default ON)*, `DigitalHd` (clean crisp HD with subtle lens vignette & high-speed focus feel), `Clean` (zero post-processing).
  - Computes realistic 5.8 GHz link strength from distance to Pilot/Launchpad + **3D physics raycast occluder count** (concrete walls/silo/roof slabs between pilot and drone) + transient impact breakout impulse on hard crashes!
  - Outputs smoothed `RssiPercent` (`0..100`), `LinkQuality` (`0..100`), `StaticIntensity`, `RollingGlitch`, `ChromaBleed`, `ImpactBreakout`, and `IsSignalCritical` (`< 35%`).
- **Shader (`fpv_lens.gdshader`) & OSD (`BetaflightOsd`):**
  - Analog mode layers authentic RF static snow, fine CRT/goggle scanlines, NTSC chroma bleed, rolling horizontal sync-tear when behind concrete walls, and instant impact breakout flash, scaled by user `AnalogStaticIntensity` (`0..1`).
  - OSD displays live `RSSI 94%  R1 600mW` (green/amber/red) and flashes `LOW RSSI` alert when occluded!

## 4. Empty Stadium Arena & In-Game Track / Texture Builder

- **New Map (`StadiumArena.tscn`):** `180m × 120m` open stadium arena built with `stadium_shell.glb` (tiered stands, structural roof canopy, 4 floodlight towers, LED scoreboard) with clean open floor, `ReflectionProbe`, and Time-of-Day lighting.
- **Swappable Arena Ground Textures (`GroundTextureId`):** `StadiumTurf`, `WetAsphalt`, `IndustrialConcrete`, `DirtTrack`, `DarkNeonGrid` — switchable live inside Track Builder!
- **In-Game Track Builder (`TrackBuilderController` + `TrackBuilderHud` + `HolyFpv.Core.Builder`):**
  - Free-fly 3D builder camera (`WASD` move, `Q/E` down/up, Right-Mouse look, cursor raycast placement with translucent preview ghost).
  - **12 Placeable Objects (`TrackObjectType`):** `RaceGate`, `StartFinishArch`, `DiveGate`, `SlalomFlag`, `ConcreteBlock`, `ShippingContainer`, `PipeTunnel`, `FreestyleRamp`, `ScaffoldingTower`, `NeonRing`, `TireBarrier`, `FloodlightPole`.
  - **8 Selectable Object Materials/Textures (`TrackMaterialId`):** `Default`, `WeatheredConcrete`, `RustedSteel`, `CarbonFiber`, `WoodCrate`, `MirrorMetal`, `NeonCyan`, `NeonOrange`, `NeonRed`.
  - Full manipulation: Rotate (`R` / `[` `]`), Height (`PageUp`/`PageDown` or mouse wheel), Scale (`+`/`-`), Delete (`Del`), **Undo / Redo (`Ctrl+Z` / `Ctrl+Y`)**, Clear All, **Save / Load JSON tracks (`user://tracks/*.json`)**.
  - **Instant Play & Race:** 1-click **`TEST FLY`** (Freestyle on your custom stadium) and **`RACE THIS TRACK`** (automatically compiles placed Start/Finish + Race/Dive Gates into a valid `RaceCourse` with 3-Lap Race, Hotlap, and Ghost replay!).

## 5. Git Branch & Verification Strategy

5 clean feature branches (`feat/v2-analog-vtx-and-core`, `feat/v2-pbr-textures-and-assets`, `feat/v2-forward-plus-atmosphere-and-analog`, `feat/v2-stadium-and-track-builder`, `chore/v2-qa-and-release`), each reviewed independently and verified via `dotnet test`, headless Godot tests, and 8 live Forward+ GPU screenshots on the Radeon Vega 8 iGPU before merging to `main`, exporting `HOLY_FPV.exe` v2.0.0, and tagging `v2.0.0` on GitHub.
