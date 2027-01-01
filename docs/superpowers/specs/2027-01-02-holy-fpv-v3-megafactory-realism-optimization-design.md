# HOLY FPV v3.0.0 — Mega-Factory Interior, Outdoor World Realism, Physics Realism & Deep iGPU Optimization

**Date:** 2027-01-02  
**Baseline:** `v2.0.0` (`main` @ `de751a1`, 177 xUnit tests, 12 headless checks, 78.7 FPS avg on Vega 8 High @ 445 draw calls)  
**Target:** `v3.0.0` — Expanded multi-level Bando Mega-Factory interior, physical atmospheric sky/clouds/sun lens glare, aerodynamic ground effect & outdoor wind realism, and deep CPU/GPU/draw-call optimization.

---

## 1. Expanded Mega-Factory Interior (`bando_factory_hall.glb` — 84m × 52m × 22m)
- Enlarge Bando Factory Hall from `60×35×16m` to **`84m × 52m × 22m`** centered cleanly around `(0, 0.015, -45)` while preserving 100% clearance for all 14 existing `BandoCourseData` race gates (`Z = -27.5` South bay, interior Gates 3–4, East exit Gate 5) and expanding West, North, and vertically to `22m`.
- **Rich Interior Architecture (Merged by Material for Low Draw Calls):**
  - Sawtooth / A-frame steel roof trusses across the 22m ceiling with wide broken skylight bays for vertical dives & dramatic golden sun shafts.
  - Two-tier steel mezzanine walkways with safety railings, industrial stairs, and wide pass-through portals on West/North wings.
  - Overhead yellow/weathered **Gantry Bridge Crane** spanning the main hall (`Y ≈ 15.5m`) with operator cab, trolley rails, and hanging steel hook block (iconic power-loop & gap target).
  - Twin giant steel industrial **boiler/turbine tanks** + curved overhead pipe arches (flyable loops under and over) in the West machinery bay.
  - Electrical switchgear cabinets, concrete rubble piles, interior high-bay hanging lamp fixtures (real lighting during Night Neon), and exterior loading dock awning.
- **360° Outdoor Valley Horizon (`bando_horizon_ring.glb`):** Rolling mountain ridges + distant industrial power-plant cooling towers & smokestacks surrounding the 260m yard so the horizon reads as a genuine outdoor valley from every angle.

## 2. Outdoor World Realism (Physical Sky, Animated Clouds & Occluded Sun Glare)
- **`realistic_sky.gdshader`:** Custom Rayleigh + Mie atmospheric scattering `Sky` shader featuring:
  - Crisp physical solar disc + warm Mie corona scattering (`GoldenHour`), moody overcast storm deck (`OvercastWet`), and deep starry night sky with luminous moon (`NightNeon`).
  - Animated multi-octave layered clouds dynamically shaded by sun elevation and color.
  - Seamless aerial-perspective horizon haze blending distant mountains into the sky dome.
- **Raycast-Occluded Optical Sun Lens Flare:** `FpvCameraRig` projects the active sun direction into screen UV and runs a single raycast to verify line-of-sight; `fpv_lens.gdshader` renders realistic subtle FPV lens glare & warm anamorphic streak when looking toward the unobstructed sun (smoothly fading behind the factory or silo).

## 3. Flight Simulation Realism Upgrades (`HolyFpv.Core` + `DroneRig`)
- **Aerodynamic Ground Effect (`GroundEffectModel`):** Cheeseman-Bennett thrust cushion model boosting effective lift smoothly by up to `+14%` when flying within `0.65m` of the ground, container roof, or mezzanine slab (`h` measured via existing downward raycast).
- **Dynamic Outdoor Wind & Indoor Shelter (`WindModel`):** Configurable `WindPreset` (`Calm`, `LightBreeze` [default `2.5 m/s`], `Gusty` [`6.5 m/s`]) with smooth deterministic spatial/temporal gusts and altitude shear (stronger up near the 38m silo), automatically damped (`shelterFactor`) when flying under the Mega-Factory roof!

## 4. Deep Performance Optimization (CPU + GPU + Draw Calls)
- **Material-Merged Static Geometry:** Merge `bando_factory_hall.glb` & `bando_horizon_ring.glb` meshes by material in Blender to slash draw calls dramatically (target **< 260 draw calls** on `High` vs 445 in v2.0.0!).
- **Godot Occlusion Culling:** Enable `rendering/occlusion_culling/use_occlusion_culling=true` and add `OccluderInstance3D` boxes inside thick factory walls & silo tower.
- **Shadow & Distance Culling:** Disable shadow casting (`cast_shadow = 0`) on distant horizon ring, small decorative interior trim, and ambient dust; apply `VisibilityRangeEnd` LOD culling on small yard props (`110m–160m`).
- **Zero-Allocation C# Hot Paths:**
  - Cache `_selfExcludeArray` in `DroneRig.cs` (zero per-frame `Godot.Collections.Array<Rid>` allocations at 60 Hz VTX & propwash raycasts).
  - Batch `PropAudioEngine.cs` DSP frames into a pre-allocated `Vector2[]` buffer via single `PushBuffer(...)` call per `_Process` (replacing ~88k/sec per-sample managed-to-native `PushFrame` calls).
- **Optional FSR 1.0 Upscaling (`RenderScaleMode`):** Add `Native (100%)` [default], `FSR Quality (80%)`, and `FSR Performance (67%)` in `SettingsPanel` for effortless 100+ FPS on integrated GPUs even on `High`/`Ultra`.

## 5. Release Packaging (`v3.0.0`)
- Full regression suite (`verify.ps1`, `dotnet test`, `MapClearanceVerify`, `HeadlessSimTest` 13 checks), live GPU `--verify-visual` capturing Mega-Factory interior & realistic sky screenshots + Vega 8 FPS/draw-call benchmark, standalone `HOLY_FPV.exe` v3.0.0 + `HOLY_FPV_v3.0.0_Windows_x64.zip`, updated `README.md`, `CHANGELOG.md`, `docs/index.html` (GitHub Pages), and GitHub Release **`v3.0.0`**.
