# Contributing to HOLY FPV

Thank you for your interest in contributing to **HOLY FPV**!

## Architecture Overview

The repository is intentionally split into two cleanly separated layers:

1. **`src/HolyFpv.Core/`** — Pure `.NET 10` simulation library with **zero** `GodotSharp` dependencies (`System.Numerics` + `System.Text.Json`). Contains 480 Hz flight physics, rates, PID, arming/damage, universal input & calibration, 5.8 GHz VTX signal modeling, race/ghost timing, Track Builder core, OSD formatting, and `IPlatformServices`.
2. **`godot/`** — Godot 4.8 `.NET` (`Forward+` Vulkan) presentation layer: `DroneRig`, `BandoFactory.tscn`, `StadiumArena.tscn`, `TrackBuilderController`, procedural 4-motor `PropAudioEngine`, `FpvCameraRig` & shaders, and BMW M Motorsport + Betaflight OSD UI.
3. **`tools/`** — Reproducible asset pipelines (`tools/textures/generate_pbr_textures.py` and `tools/blender/build_assets.py`) and end-to-end verification (`tools/scripts/verify.ps1`).

## Prerequisites

- [.NET 10+ SDK](https://dotnet.microsoft.com/download)
- [Godot 4.8 `.NET` (Mono) Windows x64](https://github.com/godotengine/godot/releases) placed in `tools/godot/` (gitignored)
- Optional (for regenerating 3D models / PBR textures): [Blender 5.3+](https://www.blender.org/)

## Development & Verification Workflow

```powershell
# 1. Run pure-C# unit tests (177 tests, runs in < 2 seconds without Godot)
dotnet test HolyFpv.sln --verbosity normal

# 2. Run the full verification pipeline (Debug + Release builds, xUnit, MapClearanceVerify, HeadlessSimTest)
powershell -ExecutionPolicy Bypass -File tools/scripts/verify.ps1
```

## Guidelines

- **Keep `HolyFpv.Core` engine-agnostic:** Never add `GodotSharp` references to `src/HolyFpv.Core`.
- **Follow TDD for Core logic:** Add xUnit tests in `src/HolyFpv.Core.Tests/` before implementing new physics, input, VTX, race, or builder behaviors.
- **Respect the iGPU performance budget:** Target `>= 60 FPS` on integrated graphics (AMD Radeon Vega 8 @ 1280×720, `High` preset) and keep new map obstacles clear of all 14 Bando gate corridors (`MapClearanceVerify.tscn`).
- **Branch per feature:** Open focused pull requests from clean feature branches (`feat/...`, `fix/...`, `docs/...`) targeting `main`.
