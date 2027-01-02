# AGENTS.md — HOLY FPV Simulator

> Read `docs/HANDOFF_OPENCODE.md` for full project history (`v1.0.0-mvp` → `v4.0.0`), verified benchmarks, and `v4.1+` roadmap.

## Project Identity
- **Name:** HOLY FPV — 480 Hz FPV Freestyle & Racing Simulator
- **Repository:** `https://github.com/karacaogluomer55-coder/holy-fpv-simulator` (Public, MIT License, `main` @ `v4.0.0`)
- **Showcase Site (GitHub Pages):** `https://karacaogluomer55-coder.github.io/holy-fpv-simulator/` (`main` → `/docs`)
- **Engine & Runtime:** Godot `4.8.stable.mono` (`Forward+` Vulkan, `.NET 10` / C#), Blender `5.3`
- **Target Reference Hardware:** Windows 11 · AMD Ryzen 7 7730U (8C/16T) · AMD Radeon Vega 8 iGPU (no dGPU) · 16 GB RAM

## Non-Negotiable Architecture Rules
1. **Zero Godot dependency in `src/HolyFpv.Core/`:** All simulation math, physics, modular drone component catalog & assembler (`Components/`), 5 flight modes, handling presets, throttle curves, input, VTX signal, race/ghost, Track Builder core, and OSD formatting live in pure `.NET 10` (`System.Numerics`, `System.Text.Json`) and are unit-tested via `dotnet test` (`237` xUnit tests). Never reference `GodotSharp` in `src/HolyFpv.Core`.
2. **Coordinate Convention:** Right-handed Y-up (`-Z` forward, `+Y` up, `+X` right). `StickCommand`: `Throttle [0..1]`, `Roll > 0` bank right (`-Z`), `Pitch > 0` nose up (`+X`), `Yaw > 0` yaw right (`-Y`).
3. **Physics Loop & Anti-Tunneling:** Godot `RigidBody3D` runs at `240 Hz` (`physics_ticks_per_second = 240`, `default_gravity = 9.81`) with `2×` internal C# substeps (`480 Hz` effective loop), `BackfaceCollision = true` on all trimesh colliders, thickened `0.26×0.11×0.26m` drone collider, and zero-allocation raycast-broadphase + `CastMotionInto` swept anti-tunneling guard (`45 m/s` verified).
4. **CanvasLayer & Pause Isolation:**
   - Layer ordering: `FpvLensLayer = 1`, `BetaflightOsdLayer = 5`, `MenuLayer = 10`.
   - Every root `Control` under `CanvasLayer` MUST use `BmwMotorsportStyle.SetFullRect(this)` (never bare `SetAnchorsPreset`, which collapses roots to `0×0`!).
   - `BandoFactory`/`StadiumArena` and `DroneRig` MUST remain `ProcessModeEnum.Pausable`; `MainController`, `DroneRig/InputBridge`, `OrbitMenuCamera`, `MenuLayer`, and `TrackBuilderController` stay `ProcessModeEnum.Always`.
5. **Bando 14-Gate Clearance:** Any new obstacle added to `BandoFactory.tscn` or `bando_factory_hall.glb` MUST keep all 14 gate centers & `r = 1.2m` inter-gate flight lines 100% unobstructed (`MapClearanceVerify.tscn`: `96` GLB colliders / `150` PBR surfaces).
6. **Radeon Vega 8 iGPU Performance Floor:** Sustain `>= 60 FPS` on default `High` Forward+ preset (`1280×720`, VSync OFF — currently **`100.3 FPS`** Native / **`112.8 FPS`** FSR 80% / **`130.6 FPS`** Medium in `v4.0.0`) and avoid per-frame sky cubemap re-baking (do NOT use `TIME` in `realistic_sky.gdshader`!).
7. **Audio License Compliance:** Preserve `THIRD_PARTY_AUDIO_LICENSES.md` attribution for the CC BY 4.0 (Ralf Saarmets) and CC0 (BigSoundBank) real FPV WAV stems whenever updating or distributing `godot/Assets/Audio/*.wav`.
8. **Git Workflow:** Develop each feature on a dedicated feature branch (`feat/...`, `fix/...`, `chore/...`), run full verification before merging `--no-ff` into `main`, and keep `tools/godot/`, `export/`, `.superpowers/`, `bin/`, `obj/`, `godot/.godot/` gitignored.

## Essential Commands (PowerShell, Run from Repo Root)
```powershell
# Pure-C# unit tests (237 tests, ~2 seconds)
dotnet test HolyFpv.sln --verbosity normal

# Full automated verification gate (Debug + Release builds, 237 xUnit, MapClearanceVerify, 15 HeadlessSimTest checks)
powershell -ExecutionPolicy Bypass -File tools/scripts/verify.ps1

# Live GPU visual screenshot & Vega 8 FPS benchmark (writes PNGs to .superpowers/sdd/holy-fpv-v40/screenshots/)
& ".\tools\godot\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe" --path godot -- --verify-visual

# Re-import Blender GLBs / PBR textures / WAV stems headlessly
& ".\tools\godot\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe" --headless --path godot --import --quit

# Regenerate all 31 world/arena Blender assets + 23 modular drone hardware components (54 GLBs total)
& "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" --background --python tools/blender/build_assets.py
& "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" --background --python tools/blender/build_drone_components.py

# Regenerate 27 seamless 1024x1024 PBR PNG textures (9 material sets)
& "C:\Program Files\Blender Foundation\Blender 5.3\5.3\python\bin\python.exe" tools/textures/generate_pbr_textures.py

# Regenerate 7 real 44.1 kHz 16-bit stereo FPV WAV audio stems + BLHeli_32 tones
& "C:\Program Files\Blender Foundation\Blender 5.3\5.3\python\bin\python.exe" tools/audio/prepare_fpv_audio.py

# Export standalone Windows x64 release build
& ".\tools\godot\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe" --headless --path godot --export-release "Windows Desktop" "../export/windows/HOLY_FPV.exe"
```
*(Note: Godot 4.8 `.NET` `--export-release` sometimes lingers idle after printing `[ DONE ] savepack`; once `export/windows/HOLY_FPV.exe` & `HOLY_FPV.pck` are flushed, terminate the idle process and smoke-test with `.\export\windows\HOLY_FPV.exe --headless --quit-after 15`.)*
