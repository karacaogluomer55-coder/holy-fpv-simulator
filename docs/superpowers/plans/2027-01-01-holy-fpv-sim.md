# HOLY FPV — Freestyle & Racing Simulator Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build **HOLY FPV**, a realistic 480 Hz FPV Freestyle & Racing simulator in Godot 4 (.NET / C#) featuring universal controller support (FPV USB HID radios with AUX switches, DualShock 4/DualSense 5, and Keyboard+Mouse), 3 tuned drone presets, an Abandoned Factory (Bando) + Open Yard 14-gate map created with Blender 5.3 MCP, procedural 4-motor audio, BMW M motorsport UI + Betaflight OSD, ghost racing, and a Steam/Epic-ready Windows release build.

**Architecture:** Clean two-layer split: (1) `src/HolyFpv.Core` is a zero-dependency pure .NET library (`System.Numerics`) implementing 480 Hz quadcopter physics, Betaflight/Actual rates, PID, arming/turtle state, damage, input/calibration/AUX mapping, race timing, ghost recording, and platform abstraction—verified instantaneously by `xUnit` via `dotnet test`; (2) `godot/` hosts the Godot 4 .NET (`Mobile` Vulkan) presentation, 240 Hz `RigidBody3D` collision wrapper (2× internal Core substeps), Blender-exported `.glb` assets, procedural `AudioStreamGenerator` DSP, and BMW M + Betaflight OSD UI. Work is organized into 6 logical Git feature branches merged cleanly into `main` and synced to GitHub.

**Tech Stack:** Godot 4 (.NET / C#), .NET SDK (`11.0.101` installed; library targeting compatible TFM verified in Task 1), xUnit, Blender 5.3 (via Blender MCP), GLSL/Godot Shaders, Git + GitHub.

**Spec:** [2027-01-01-holy-fpv-sim-design.md](file:///C:/Users/karac/Desktop/Holy%20freestyle_fpv%20simulater/docs/superpowers/specs/2027-01-01-holy-fpv-sim-design.md)

## Global Constraints

- **Target Hardware & Performance:** Must sustain **60–120 FPS** on AMD Ryzen 7 7730U + Radeon Vega 8 iGPU (16 GB RAM) at default `Medium` quality preset on Godot `Mobile` Vulkan renderer; keep scene draw calls **< 350** and textures `<= 1024px`.
- **Physics Frequency:** Godot physics runs at **240 Hz** (`physics_ticks_per_second = 240`) with **2 internal C# substeps** (`dt = 1/480 s`, effective **480 Hz** loop). Coordinate convention is Godot right-handed Y-up (`-Z` forward, `+Y` up, `+X` right).
- **Zero-Dependency Core:** `src/HolyFpv.Core` MUST NOT reference `GodotSharp`; all math uses `System.Numerics.Vector3` and `System.Numerics.Quaternion`.
- **Portable Engine & Clean Git:** Portable Godot 4 .NET binary lives in `tools/godot/` (gitignored). Each major section lives on its own feature branch (`chore/setup-repo-and-godot`, `feat/physics-core`, `feat/input-and-calibration`, `feat/race-ghost-platform`, `feat/3d-assets-and-bando-map`, `feat/godot-drone-audio-camera-ui`, `chore/qa-and-release-build`), verified before merging to `main` and pushing to GitHub.
- **UI Design Tokens (BMW M Design System):** Canvas `#000000`, card `#1a1a1a`, elevated `#262626`, soft `#0d0d0d`, hairline `#3c3c3c` (1px), zero border radius (`0px`), white `#ffffff` uppercase headings, `#bbbbbb` technical labels, `#7e7e7e` muted text, tricolor brand stripe `#0066b1` → `#1c69d4` → `#e22718` (3–4px accent only, never CTA fill), semantic `#f4b400` warning / `#0fa336` success / `#e22718` critical.
- **Defaults:** Auto-Armed on spawn (with `B`/switch mid-air disarm + optional "Require Manual Arm" setting), Unbreakable collisions by default (with optional Realistic Damage toggle), 3 stock presets (`5" Freestyle 6S`, `5" Race 6S`, `3.5" Cinewhoop 4S`) + custom preset CRUD, 14-gate closed loop (3-Lap Race default + Rolling Hotlap).

## Review Focus

1. **Manual Arm Safety Lock:** In "Require Manual Arm (Betaflight Mode)", flipping Arm while throttle > 5% MUST keep motors disarmed (preventing bench runaway) until throttle returns below 5% and Arm is re-engaged. *(Pinned in Task 2)*
2. **Large Frame Delta / NaN Resilience:** Alt-tabbing or a lag spike (`dt = 0.5s`) or corrupted NaN stick input MUST clamp cleanly (`dt <= 1/120s` per Godot tick, inputs finite `[-1, 1]`) and never explode angular velocity or produce NaN transforms. *(Pinned in Task 3)*
3. **Spring-Centered Gamepad & Degenerate Calibration:** DualShock 4 / DualSense 5 resting centered stick (`raw = 0.0`) in `SpringCenterZero` mode MUST output `0.0` throttle (never 50%), and degenerate calibration (`min == max`) MUST fall back safely without divide-by-zero/NaN. *(Pinned in Task 4)*
4. **High-Speed Gate Tunneling & Wrong-Way Crossing:** Flying at 180 km/h (`50 m/s`) through a thin gate across one physics frame MUST register via segment-plane intersection, while crossing backwards or out-of-order MUST be strictly rejected. *(Pinned in Task 5)*
5. **Pointer Capture / Pause Focus Transitions:** Pressing `Esc` mid-flight in KBM mode MUST immediately release mouse capture and zero stick deflection; resuming MUST cleanly re-capture mouse without a sudden pitch/roll spike. *(Pinned in Task 9)*

---

## File Structure Map

```text
Holy freestyle_fpv simulater/
├── .gitignore
├── HolyFpv.sln
├── docs/
│   ├── PUBLISHING_STEAM_EPIC.md
│   └── superpowers/
│       ├── specs/2027-01-01-holy-fpv-sim-design.md
│       └── plans/2027-01-01-holy-fpv-sim.md
├── src/
│   ├── HolyFpv.Core/
│   │   ├── HolyFpv.Core.csproj
│   │   ├── Presets/
│   │   │   ├── QuadParameters.cs         # Mass, inertia, motor KV/thrust, drag, rates, PID, battery, camera
│   │   │   ├── DronePresetCatalog.cs     # 3 stock presets (5" Freestyle 6S, 5" Race 6S, 3.5" Cinewhoop 4S)
│   │   │   └── PresetStore.cs            # JSON CRUD for custom user presets + Reset-to-Stock
│   │   ├── Physics/
│   │   │   ├── FlightMode.cs             # Acro, Angle, Horizon
│   │   │   ├── RateProfile.cs            # Actual Rates + Betaflight Rates curve math
│   │   │   ├── PidController.cs          # 3-axis PID, D-on-measurement LPF, anti-windup, Airmode
│   │   │   ├── ArmingStateMachine.cs     # Auto-Arm / Manual-Arm safety, mid-air disarm, Turtle Mode
│   │   │   ├── MotorModel.cs             # 4-motor asymmetric RPM lag, thrust, yaw torque, inflow attenuation
│   │   │   ├── AeroDragModel.cs          # Anisotropic body/prop drag + propwash turbulence heuristic
│   │   │   ├── BatteryModel.cs           # 6S/4S LiPo OCV curve, sag under load, infinite-battery toggle
│   │   │   ├── FlightState.cs            # Position, velocity, orientation, angular vel, motor RPMs, telemetry
│   │   │   └── QuadPhysicsStepper.cs     # 480 Hz fixed substep integrator returning net Force, Torque & Telemetry
│   │   ├── Damage/
│   │   │   └── DamageModel.cs            # Optional impulse-threshold prop bend / motor failure state
│   │   ├── Input/
│   │   │   ├── RawInputFrame.cs          # Raw axes (-1..+1), buttons, keyboard/mouse delta
│   │   │   ├── StickCommand.cs           # Normalized Throttle [0..1], Roll/Pitch/Yaw [-1..1] + logical actions
│   │   │   ├── AuxSwitchBinding.cs       # Analog AUX range zones (-1/0/+1) + digital button bindings
│   │   │   ├── ControllerProfile.cs      # FPV HID (Mode 1-4), DS4/DS5 (SpringCenterZero/FullRange), KBM
│   │   │   ├── InputProcessor.cs         # Calibration normalization, deadzone, mode mapping, switch decode
│   │   │   ├── KbmFlightMapper.cs        # Smooth mouse virtual right-stick + W/S throttle + A/D yaw
│   │   │   └── CalibrationStore.cs       # JSON persistence for controller profiles & calibration
│   │   ├── Race/
│   │   │   ├── GateDefinition.cs         # Gate center, forward normal, right/up half-extents, index
│   │   │   ├── RaceCourse.cs             # 14-gate closed loop definition + segment-plane crossing check
│   │   │   ├── RaceSession.cs            # Countdown, 3-Lap & Hotlap state machine, splits, PB validation
│   │   │   ├── GhostTrack.cs             # 30 Hz pose samples + recorder + smooth linear/slerp player
│   │   │   └── RaceRecordStore.cs        # Per-drone PB & ghost JSON storage
│   │   └── Platform/
│   │       ├── IPlatformServices.cs      # User name, save dir, achievements, leaderboard seam (Steam/EOS)
│   │       └── LocalPlatformServices.cs  # Local desktop implementation
│   └── HolyFpv.Core.Tests/
│       ├── HolyFpv.Core.Tests.csproj
│       ├── Physics/                      # RateProfileTests, PidControllerTests, ArmingTests, StepperTests, DamageTests
│       ├── Presets/                      # PresetStoreTests
│       ├── Input/                        # InputProcessorTests, KbmFlightMapperTests, CalibrationStoreTests
│       └── Race/                         # RaceSessionTests, GhostTrackTests
├── godot/
│   ├── project.godot
│   ├── export_presets.cfg
│   ├── HolyFpv.Godot.csproj
│   ├── Assets/
│   │   ├── Models/                       # Blender MCP exported .glb (3 drones, factory hall, silo, yard, gates)
│   │   ├── Textures/                     # Optimized <=1024px PBR textures
│   │   ├── Shaders/                      # fpv_lens.gdshader, gate_led.gdshader, ghost_holo.gdshader
│   │   └── Themes/BmwMotorsportTheme.tres
│   ├── Scenes/
│   │   ├── Main.tscn
│   │   ├── Drone/DroneRig.tscn
│   │   ├── Maps/BandoFactory.tscn
│   │   └── UI/                           # MainMenu, BetaflightOsd, PauseMenu, TuningPanel, CalibrationWizard, SettingsPanel, RaceSummary
│   └── Scripts/
│       ├── Simulation/DroneRig.cs
│       ├── Input/GodotInputBridge.cs
│       ├── Camera/FpvCameraRig.cs
│       ├── Audio/PropAudioEngine.cs
│       ├── Race/                         # RaceCourseManager.cs, GateVisual.cs, GhostVisual.cs
│       ├── UI/                           # MainController.cs, BetaflightOsd.cs, StickOverlay.cs, TuningPanel.cs, CalibrationWizard.cs, SettingsPanel.cs, RaceSummary.cs
│       └── Tests/HeadlessSimTest.cs      # Automated Godot headless smoke/physics/visual-verify runner
└── tools/
    ├── godot/                            # Gitignored portable Godot 4 .NET executable
    └── scripts/                          # Helper build/test/export PowerShell scripts
```

---

## Section 0 — Branch: `chore/setup-repo-and-godot`

### Task 1: Git + GitHub Setup, Portable Godot 4 .NET Install & Solution Scaffold

**Files:**
- Create: `.gitignore`
- Create: `HolyFpv.sln`
- Create: `src/HolyFpv.Core/HolyFpv.Core.csproj`
- Create: `src/HolyFpv.Core.Tests/HolyFpv.Core.Tests.csproj`
- Create: `godot/project.godot`
- Create: `godot/HolyFpv.Godot.csproj`
- Create: `tools/scripts/verify.ps1`

**Interfaces:**
- Consumes: Installed `.NET` SDK (`11.0.101`), `git`, GitHub MCP (`create_repository` or existing repo).
- Produces: Working `HolyFpv.sln` (`dotnet test` green), portable Godot 4 .NET binary at `tools/godot/` (`--headless --quit` exits 0), `main` branch pushed to GitHub, branch `chore/setup-repo-and-godot` merged cleanly.

- [ ] **Step 1: Initialize Git repository, `.gitignore`, and connect GitHub remote**

Create `.gitignore` excluding `tools/godot/`, `**/bin/`, `**/obj/`, `godot/.godot/`, `export/`, `*.user`, `*.tmp`, `.vs/`. Initialize `git init -b main`, commit existing `docs/`, create GitHub repo `holy-fpv-simulator` via `github` MCP (private or matching user account) and add `origin` remote. Create feature branch `git checkout -b chore/setup-repo-and-godot`.

- [ ] **Step 2: Download and verify portable Godot 4 .NET (Windows x64)**

Query latest stable Godot 4 .NET Windows 64-bit release zip (`Godot_v4.*_mono_win64.zip`) from `godotengine/godot` GitHub releases, download into `tools/godot/`, extract, and verify:
Run: `& .\tools\godot\Godot_*_mono_win64_console.exe --version`
Expected: Prints `4.x.stable.mono.official...` and exits 0.

- [ ] **Step 3: Create .NET solution, Core library, xUnit test project, and Godot project skeleton**

Create `src/HolyFpv.Core/HolyFpv.Core.csproj` (TargetFramework compatible with both installed `.NET 11` SDK and Godot 4 .NET `Godot.NET.Sdk`, e.g. `net8.0` or `net9.0` matching the installed Godot 4 mono build), `src/HolyFpv.Core.Tests/HolyFpv.Core.Tests.csproj` (xUnit + `Microsoft.NET.Test.Sdk`), `HolyFpv.sln`, `godot/project.godot` (renderer `mobile`, `physics/common/physics_ticks_per_second=240`, `application/config/name="HOLY FPV"`), and `godot/HolyFpv.Godot.csproj` referencing `../src/HolyFpv.Core/HolyFpv.Core.csproj`. Add a placeholder smoke test in `HolyFpv.Core.Tests/SmokeTests.cs`.

- [ ] **Step 4: Verify `dotnet test`, Godot C# build, and headless Godot boot**

Run: `dotnet test HolyFpv.sln --verbosity minimal` and `& .\tools\godot\Godot_*_mono_win64_console.exe --headless --path godot --quit`
Expected: `dotnet test` reports 1 passed, 0 failed; Godot exits 0 without C# project load errors.

- [ ] **Step 5: Commit, merge to `main`, and push to GitHub**

```bash
git add .gitignore HolyFpv.sln src/ godot/ tools/scripts/
git commit -m "chore: scaffold Godot 4 .NET project, HolyFpv.Core solution, and xUnit harness"
git checkout main && git merge --no-ff chore/setup-repo-and-godot && git push -u origin main
```

---

## Section 1 — Branch: `feat/physics-core`

### Task 2: Drone Presets, Rate Curves, PID Controller & Arming State Machine

**Files:**
- Create: `src/HolyFpv.Core/Presets/QuadParameters.cs`
- Create: `src/HolyFpv.Core/Presets/DronePresetCatalog.cs`
- Create: `src/HolyFpv.Core/Presets/PresetStore.cs`
- Create: `src/HolyFpv.Core/Physics/FlightMode.cs`
- Create: `src/HolyFpv.Core/Physics/RateProfile.cs`
- Create: `src/HolyFpv.Core/Physics/PidController.cs`
- Create: `src/HolyFpv.Core/Physics/ArmingStateMachine.cs`
- Test: `src/HolyFpv.Core.Tests/Physics/RateProfileTests.cs`
- Test: `src/HolyFpv.Core.Tests/Physics/PidControllerTests.cs`
- Test: `src/HolyFpv.Core.Tests/Physics/ArmingStateMachineTests.cs`
- Test: `src/HolyFpv.Core.Tests/Presets/PresetStoreTests.cs`

**Interfaces:**
- Consumes: `System.Numerics`, `System.Text.Json`.
- Produces:
  - `QuadParameters` record/class: `Id`, `Name`, `IsStock`, `MassKg`, `InertiaDiag` (`Vector3`), `ArmLengthM`, `MaxThrustPerMotorN`, `MotorTauUpSec`, `MotorTauDownSec`, `YawTorqueCoeff`, `DragCoeffBody` (`Vector3`), `PropwashIntensity`, `CellCount` (4 or 6), `BatteryCapacityMah`, `InternalResistanceOhm`, `CameraUptiltDeg`, `CameraFovDeg`, `RateProfile`, `PidGains` (`Roll`, `Pitch`, `Yaw`), `MaxAngleDeg`.
  - `DronePresetCatalog`: `Freestyle5In6S`, `Race5In6S`, `Cinewhoop35In4S`, `GetAllStock()`, `GetStockById(string id)`.
  - `PresetStore(string directoryPath)`: `ListAll()`, `SaveCustom(QuadParameters)`, `DeleteCustom(string id)`, `ResetStock(string id)`.
  - `RateProfile`: `RateType` (`Actual`, `Betaflight`), `ComputeDegPerSec(float stickNormalized, Axis axis)`.
  - `PidController`: `Update(Vector3 targetRateRadPerSec, Vector3 measuredRateRadPerSec, float throttle, bool airmodeEnabled, float dt)` -> `Vector3 torqueNormalized`, `Reset()`.
  - `ArmingStateMachine`: `Update(bool armInput, bool turtleInput, float throttle, bool requireManualArm, bool isInverted)` -> `ArmingStatus` (`IsArmed`, `IsTurtleActive`, `PreArmBlockedReason`).

- [ ] **Step 1: Write failing unit tests for Rates, PID, Arming (including Review Focus #1), and PresetStore**

```csharp
// RateProfileTests.cs
[Fact] void ActualRates_ZeroStick_ReturnsZero_AndFullStick_MatchesMaxRate();
[Fact] void ActualRates_IsOddSymmetric_AndMonotonic();
[Fact] void BetaflightRates_ComputesExpectedSuperRateCurve();

// PidControllerTests.cs
[Fact] void PidController_StepError_ConvergesWithoutDivergence();
[Fact] void PidController_Airmode_PreservesAttitudeAuthorityAtZeroThrottle();

// ArmingStateMachineTests.cs (pins Review Focus #1)
[Fact] void ManualArm_RefusesToArm_WhenThrottleAboveFivePercent_UntilLowered();
[Fact] void AutoArm_StartsArmed_AndAllowsMidAirDisarmToggle();
[Fact] void TurtleMode_ActivatesOnlyWhenRequested();

// PresetStoreTests.cs
[Fact] void Catalog_ProvidesThreeTunedStockPresets_FreestyleRaceCinewhoop();
[Fact] void PresetStore_SavesRenamesDeletesCustom_AndResetsStockCleanly();
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test src/HolyFpv.Core.Tests --filter "RateProfile|PidController|ArmingStateMachine|PresetStore"`
Expected: FAIL (compile errors for missing types).

- [ ] **Step 3: Implement `QuadParameters`, `DronePresetCatalog`, `PresetStore`, `RateProfile`, `PidController`, `FlightMode`, and `ArmingStateMachine`**

Implement Actual Rates formula (`centerSens * stick + (maxRate - centerSens) * expoCurve(stick)`) and Betaflight Rates formula; implement 3-axis PID with D-on-measurement 1st-order LPF (`cutoff ~80 Hz`), clamped integral anti-windup, and Airmode scaling; configure realistic stock parameters (`5" Freestyle 6S`: 0.65 kg, 4×11.5 N max thrust ≈ 7.2:1 TWR, 25° tilt; `5" Race 6S`: 0.50 kg, 4×12.5 N ≈ 10.2:1 TWR, 40° tilt; `3.5" Cinewhoop 4S`: 0.32 kg, 4×4.0 N ≈ 5.1:1 TWR, 15° tilt).

- [ ] **Step 4: Run tests to verify all pass**

Run: `dotnet test src/HolyFpv.Core.Tests`
Expected: PASS (all tests green).

- [ ] **Step 5: Commit on `feat/physics-core`**

```bash
git checkout -b feat/physics-core
git add src/HolyFpv.Core/ src/HolyFpv.Core.Tests/
git commit -m "feat(physics): add drone presets, Actual/Betaflight rates, PID, and arming state machine"
```

---

### Task 3: 4-Motor Propulsion, Aero Drag, Propwash, Battery Sag, Damage & 480 Hz Physics Stepper

**Files:**
- Create: `src/HolyFpv.Core/Physics/MotorModel.cs`
- Create: `src/HolyFpv.Core/Physics/AeroDragModel.cs`
- Create: `src/HolyFpv.Core/Physics/BatteryModel.cs`
- Create: `src/HolyFpv.Core/Damage/DamageModel.cs`
- Create: `src/HolyFpv.Core/Physics/FlightState.cs`
- Create: `src/HolyFpv.Core/Physics/QuadPhysicsStepper.cs`
- Test: `src/HolyFpv.Core.Tests/Physics/QuadPhysicsStepperTests.cs`
- Test: `src/HolyFpv.Core.Tests/Physics/DamageAndBatteryTests.cs`

**Interfaces:**
- Consumes: `QuadParameters`, `RateProfile`, `PidController`, `ArmingStateMachine`, `FlightMode` from Task 2.
- Produces:
  - `FlightState`: `Position`, `LinearVelocity`, `Orientation`, `AngularVelocityLocal`, `MotorRpms` (`float[4]`), `MotorNormalized` (`float[4]`), `BatteryVoltage`, `CellVoltage`, `CurrentAmps`, `PropwashLevel`, `IsArmed`, `IsTurtleActive`, `FlightMode`, `DamageState`.
  - `PhysicsStepOutput`: `WorldForce` (`Vector3`), `WorldTorque` (`Vector3`), `UpdatedState` (`FlightState`), `CameraShakeIntensity` (`float`).
  - `QuadPhysicsStepper`: `Step(FlightState current, StickCommand input, QuadParameters quad, bool damageEnabled, bool infiniteBattery, bool requireManualArm, float dt, int substeps = 2)` -> `PhysicsStepOutput`, `ApplyCollisionImpulse(float impulseNs, Vector3 localHitPoint, bool damageEnabled)`, `Reset(Vector3 spawnPos, Quaternion spawnRot, QuadParameters quad)`.
  - `DamageModel`: `MotorEfficiency` (`float[4]`), `PropBent` (`bool[4]`), `MotorBroken` (`bool[4]`), `VibrationLevel`, `ApplyImpact(float impulseNs, Vector3 localHitPoint)`, `Reset()`.

- [ ] **Step 1: Write failing tests for hover equilibrium, free fall, drag, propwash, battery sag, damage, Turtle Mode flip, and Review Focus #2 (dt/NaN clamp)**

```csharp
// QuadPhysicsStepperTests.cs
[Fact] void DisarmedQuad_ProducesZeroMotorThrust();
[Fact] void HoverThrottle_BalancesGravityWithinTwoPercent();
[Fact] void HighSpeedDescent_WithThrottleCatch_RaisesPropwashLevelAndDrag();
[Fact] void TurtleMode_WhenInverted_ProducesUprightFlippingTorque();
[Fact] void ExtremeDtAndNaNInputs_AreClamped_AndNeverProduceNaNOutput(); // pins Review Focus #2

// DamageAndBatteryTests.cs
[Fact] void BatteryModel_VoltageSagsUnderHighThrottle_AndRecoversAtIdle();
[Fact] void DamageModel_HighImpulseNearFrontLeftArm_DegradesMotorZeroAndAddsVibration();
[Fact] void UnbreakableMode_IgnoresHighImpulseDamage();
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test src/HolyFpv.Core.Tests --filter "QuadPhysicsStepper|DamageAndBattery"`
Expected: FAIL (missing types).

- [ ] **Step 3: Implement `MotorModel`, `AeroDragModel`, `BatteryModel`, `DamageModel`, `FlightState`, and `QuadPhysicsStepper`**

Implement Quad-X motor mixer (FL=0, FR=1, RL=2, RR=3) with asymmetric RPM lag ($\tau_{up}$, $\tau_{down}$), airspeed inflow thrust attenuation, anisotropic quadratic body/disk drag ($C_{d,y} > C_{d,z}$), propwash wake heuristic when $v_{\text{local},y} < -2\text{ m/s}$ and thrust climbs, Angle/Horizon tilt-to-rate outer loop, Turtle Mode inverted pitch/roll directional reverse thrust, and hard `dt` / `NaN` guards.

- [ ] **Step 4: Run full Core test suite and verify all pass**

Run: `dotnet test src/HolyFpv.Core.Tests --verbosity normal`
Expected: PASS (100% of physics, rate, PID, arming, battery, damage, and preset tests pass).

- [ ] **Step 5: Commit, merge `feat/physics-core` to `main`, and push**

```bash
git add src/HolyFpv.Core/ src/HolyFpv.Core.Tests/
git commit -m "feat(physics): implement 480Hz 4-motor quad dynamics, propwash, battery sag, and damage model"
git checkout main && git merge --no-ff feat/physics-core && git push origin main
```

---

## Section 2 — Branch: `feat/input-and-calibration`

### Task 4: Universal Controller Processor (FPV USB HID Mode 1–4, DualShock 4/5, AUX Switches & KBM Mapper)

**Files:**
- Create: `src/HolyFpv.Core/Input/RawInputFrame.cs`
- Create: `src/HolyFpv.Core/Input/StickCommand.cs`
- Create: `src/HolyFpv.Core/Input/AuxSwitchBinding.cs`
- Create: `src/HolyFpv.Core/Input/ControllerProfile.cs`
- Create: `src/HolyFpv.Core/Input/InputProcessor.cs`
- Create: `src/HolyFpv.Core/Input/KbmFlightMapper.cs`
- Create: `src/HolyFpv.Core/Input/CalibrationStore.cs`
- Test: `src/HolyFpv.Core.Tests/Input/InputProcessorTests.cs`
- Test: `src/HolyFpv.Core.Tests/Input/KbmFlightMapperTests.cs`
- Test: `src/HolyFpv.Core.Tests/Input/CalibrationStoreTests.cs`

**Interfaces:**
- Consumes: `FlightMode` from Task 2.
- Produces:
  - `RawInputFrame`: `Axes` (`float[]`), `Buttons` (`bool[]`), `DeviceName` (`string`), `DeviceGuid` (`string`).
  - `StickCommand`: `Throttle` (`0..1`), `Roll` (`-1..1`), `Pitch` (`-1..1`), `Yaw` (`-1..1`), `ArmSwitch` (`bool`), `TurtleSwitch` (`bool`), `ResetTriggered` (`bool`), `RequestedFlightMode` (`FlightMode?`).
  - `AuxSwitchBinding`: `IsAnalogAxis`, `Index`, `RangeMin`, `RangeMax` (supports EdgeTX/OpenTX Ch5–Ch8 2-pos & 3-pos analog switches as well as digital HID buttons).
  - `ControllerProfile`: `Kind` (`FpvRadioHid`, `DualShockGamepad`, `KeyboardMouse`), `RadioMode` (`Mode1..Mode4`), `ThrottleMode` (`FullRange`, `SpringCenterZero`), `AxisCalibration[4]` (`AxisIndex`, `Min`, `Center`, `Max`, `Inverted`, `Deadzone`), `AuxBindings` (`Arm`, `Turtle`, `Reset`, `ModeAngleRange`, `ModeHorizonRange`).
  - `InputProcessor`: `DetectDefaultProfile(string deviceName)`, `Process(RawInputFrame frame, ControllerProfile profile)` -> `StickCommand`.
  - `KbmFlightMapper`: `Update(bool throttleUp, bool throttleDown, bool boost, bool cutThrottle, bool yawLeft, bool yawRight, float mouseDeltaX, float mouseDeltaY, float dt)` -> `StickCommand`, `ResetMouseStick()`.
  - `CalibrationStore(string filePath)`: `Load()`, `Save(ControllerProfile)`.

- [ ] **Step 1: Write failing tests covering Mode 1–4, DS4/DS5 `SpringCenterZero`, AUX 3-pos switches, degenerate calibration (Review Focus #3), and KBM mouse stick**

```csharp
// InputProcessorTests.cs
[Fact] void AutoDetect_RecognizesDualSenseDualShock_AndEdgeTxOpenTx();
[Fact] void DualShock_SpringCenterZero_OutputsZeroThrottleAtRest_AndFullAtTop(); // pins Review Focus #3
[Fact] void DegenerateCalibration_MinEqualsMax_DoesNotProduceNaN(); // pins Review Focus #3
[Fact] void FpvRadio_AnalogAuxThreePosAxis_SelectsAcroHorizonAngleCorrectly();
[Fact] void RadioModes_Mode1ThroughMode4_MapSticksConsistently();

// KbmFlightMapperTests.cs
[Fact] void KbmMapper_MouseDeltaDeflectsPitchRoll_AndAutoCentersGradually();
[Fact] void KbmMapper_ResetMouseStick_ImmediatelyZerosPitchRoll();

// CalibrationStoreTests.cs
[Fact] void CalibrationStore_RoundTripsProfileAndAuxRangesToJson();
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test src/HolyFpv.Core.Tests --filter "InputProcessor|KbmFlightMapper|CalibrationStore"`
Expected: FAIL.

- [ ] **Step 3: Implement all Input & Calibration Core classes**

Ensure `DetectDefaultProfile` handles `"DualSense"`, `"DualShock"`, `"PS4"`, `"PS5"`, `"Sony"`, `"RadioMaster"`, `"EdgeTX"`, `"OpenTX"`, `"TBS"`, `"BetaFPV"`, `"FrSky"`, `"Jumper"`, `"Radiolink"`, `"Xbox"`, and generic fallback; ensure `SpringCenterZero` maps `[0..+1] -> [0..1]` and clamps negative stick to `0`.

- [ ] **Step 4: Run tests and verify all pass**

Run: `dotnet test src/HolyFpv.Core.Tests`
Expected: PASS.

- [ ] **Step 5: Commit, merge `feat/input-and-calibration` to `main`, and push**

```bash
git checkout -b feat/input-and-calibration
git add src/HolyFpv.Core/Input/ src/HolyFpv.Core.Tests/Input/
git commit -m "feat(input): add FPV HID, DualShock/DualSense, analog AUX switch, calibration, and KBM flight mappers"
git checkout main && git merge --no-ff feat/input-and-calibration && git push origin main
```

---

## Section 3 — Branch: `feat/race-ghost-platform`

### Task 5: 14-Gate Time Trial Engine, 30 Hz Ghost Recorder/Player & Platform Abstraction

**Files:**
- Create: `src/HolyFpv.Core/Race/GateDefinition.cs`
- Create: `src/HolyFpv.Core/Race/RaceCourse.cs`
- Create: `src/HolyFpv.Core/Race/RaceSession.cs`
- Create: `src/HolyFpv.Core/Race/GhostTrack.cs`
- Create: `src/HolyFpv.Core/Race/RaceRecordStore.cs`
- Create: `src/HolyFpv.Core/Platform/IPlatformServices.cs`
- Create: `src/HolyFpv.Core/Platform/LocalPlatformServices.cs`
- Test: `src/HolyFpv.Core.Tests/Race/RaceSessionTests.cs`
- Test: `src/HolyFpv.Core.Tests/Race/GhostTrackTests.cs`

**Interfaces:**
- Consumes: `System.Numerics`, `System.Text.Json`.
- Produces:
  - `GateDefinition(int Index, Vector3 Center, Vector3 Forward, Vector3 Right, Vector3 Up, float HalfWidth, float HalfHeight, bool IsStartFinish)`.
  - `RaceCourse`: `CourseId`, `Gates` (`IReadOnlyList<GateDefinition>`), `TryDetectCrossing(GateDefinition gate, Vector3 prevPos, Vector3 currPos, out float crossingFraction)` (segment-plane intersection + forward dot > 0 + local rectangle bounds check).
  - `RaceFormat` (`ThreeLapRace`, `RollingHotlap`).
  - `RaceSession`: `Start(RaceCourse course, RaceFormat format, string dronePresetId, bool isStockRanked, float countdownSec = 3f)`, `Update(Vector3 prevPos, Vector3 currPos, Quaternion orientation, float dt)`, `Restart()`, `State` (`Countdown`, `Running`, `Finished`), `CurrentLap`, `NextGateIndex`, `ElapsedSec`, `LastLapSec`, `BestLapSec`, `SplitDeltaSec`, `IsRanked`.
  - `GhostTrack`: `DronePresetId`, `TotalTimeSec`, `SampleIntervalSec` (`1/30f`), `Samples` (`List<GhostSample>`), `SampleAt(float timeSec)` -> `(Vector3 pos, Quaternion rot)`.
  - `RaceRecordStore(string directory)`: `GetPersonalBest(string courseId, string dronePresetId)`, `TrySavePersonalBest(...)`, `SaveGhost(...)`, `LoadGhost(...)`.
  - `IPlatformServices`: `PlatformName`, `PlayerDisplayName`, `SaveRootDirectory`, `UnlockAchievement(string id)`, `SubmitLeaderboardTime(string boardId, double timeSec)`.

- [ ] **Step 1: Write failing tests for gate crossing (Review Focus #4), 3-Lap vs Hotlap, PB/Unranked rules, and Ghost interpolation**

```csharp
// RaceSessionTests.cs
[Fact] void HighSpeedTunnelingCrossing_180KmhSingleFrame_DetectsGatePass(); // pins Review Focus #4
[Fact] void BackwardsCrossing_AndOutOfOrderGate_AreRejected(); // pins Review Focus #4
[Fact] void ThreeLapRace_CompletesAfterThirdLap_AndRecordsStockPersonalBest();
[Fact] void RollingHotlap_RollsOverContinuously_AndSavesBestSingleLap();
[Fact] void CustomPhysicsPreset_MarksRunUnranked_AndDoesNotOverwriteStockPb();
[Fact] void Restart_AbortsInProgressRun_AndReturnsToCountdown();

// GhostTrackTests.cs
[Fact] void GhostTrack_RecordsAt30Hz_InterpolatesSmoothly_AndRoundTripsJson();
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test src/HolyFpv.Core.Tests --filter "RaceSession|GhostTrack"`
Expected: FAIL.

- [ ] **Step 3: Implement `GateDefinition`, `RaceCourse`, `RaceSession`, `GhostTrack`, `RaceRecordStore`, `IPlatformServices`, and `LocalPlatformServices`**

Implement exact ray/segment-to-plane intersection for gate passing: solve $t = \frac{(P_0 - C)\cdot \hat{n}}{(P_0 - P_1)\cdot \hat{n}}$ with $0 \le t \le 1$, require $(P_1 - P_0)\cdot \hat{n} > 0$, project hit point onto `Right` and `Up` within `HalfWidth` / `HalfHeight`.

- [ ] **Step 4: Run tests to verify all pass**

Run: `dotnet test src/HolyFpv.Core.Tests`
Expected: PASS.

- [ ] **Step 5: Commit, merge `feat/race-ghost-platform` to `main`, and push**

```bash
git checkout -b feat/race-ghost-platform
git add src/HolyFpv.Core/Race/ src/HolyFpv.Core/Platform/ src/HolyFpv.Core.Tests/Race/
git commit -m "feat(race): add 14-gate closed-loop race engine, 30Hz ghost replay, and platform abstraction"
git checkout main && git merge --no-ff feat/race-ghost-platform && git push origin main
```

---

## Section 4 — Branch: `feat/3d-assets-and-bando-map`

### Task 6: Blender 5.3 MCP 3D Asset Pipeline (3 Drones, Bando Structures, Yard Props & LED Gates)

**Files:**
- Create: `godot/Assets/Models/drone_freestyle_5in.glb`
- Create: `godot/Assets/Models/drone_race_5in.glb`
- Create: `godot/Assets/Models/drone_cinewhoop_35in.glb`
- Create: `godot/Assets/Models/bando_factory_hall.glb`
- Create: `godot/Assets/Models/bando_silo_tower.glb`
- Create: `godot/Assets/Models/yard_container.glb`
- Create: `godot/Assets/Models/yard_pipe_tunnel.glb`
- Create: `godot/Assets/Models/launchpad.glb`
- Create: `godot/Assets/Models/race_gate.glb`
- Create: `godot/Assets/Models/start_finish_arch.glb`
- Create: `tools/blender/build_assets.py` (reproducible Blender Python builder script)

**Interfaces:**
- Consumes: Blender 5.3 MCP (`execute_blender_code`, `look`) or headless `blender --background --python`.
- Produces: Clean glTF/GLB assets with consistent meter scale (`1 unit = 1m`), Godot `-Z` forward orientation, named prop child nodes (`Prop_FL`, `Prop_FR`, `Prop_RL`, `Prop_RR`) on every drone model, clean vertex/UV/PBR materials, and poly budgets tuned for Radeon iGPU (< 50k total tris across entire map).

- [ ] **Step 1: Author reproducible Blender asset generation script and build all 3 drones via Blender MCP**

Generate `drone_freestyle_5in.glb` (carbon X-frame, standoffs, LiPo top pack, GoPro-style action cam mount, SMA VTX antenna, 4 brushless bells, 4 separate tri-blade prop meshes named `Prop_FL/FR/RL/RR`), `drone_race_5in.glb` (stretched-X low-profile canopy, aggressive camera cage, 4 props), and `drone_cinewhoop_35in.glb` (molded prop ducts, compact top deck, 4 5-blade props). Verify visually via Blender viewport render.

- [ ] **Step 2: Author Bando Factory Hall, Silo Tower, Yard Props, and LED Race Gates in Blender**

Generate `bando_factory_hall.glb` (60×35×16m weathered concrete industrial hall with open ground-floor drive-in bays, wide 2nd-floor broken window portals >= 4m×3m for clean FPV flow, collapsed roof skylight >= 8m×8m for vertical dives, interior concrete columns, steel overhead catwalk & crane beam, interior concrete ramp), `bando_silo_tower.glb` (38m concrete chimney/silo + steel maintenance ladder/truss), `yard_container.glb` (corrugated steel container with pass-through open ends), `yard_pipe_tunnel.glb`, `launchpad.glb` (H-pad with tricolor edge markers), `race_gate.glb` (4.5m×3.5m inner clear opening with dedicated emissive LED rim material slot), and `start_finish_arch.glb` (6m×4.5m clear opening).

- [ ] **Step 3: Validate all GLB imports cleanly in Godot headless mode**

Run: `& .\tools\godot\Godot_*_mono_win64_console.exe --headless --path godot --import --quit`
Expected: Exits 0 with zero missing mesh/material/import errors across all 10 `.glb` files.

- [ ] **Step 4: Commit assets and Blender builder script**

```bash
git checkout -b feat/3d-assets-and-bando-map
git add godot/Assets/Models/ tools/blender/
git commit -m "feat(assets): generate 3 FPV drones, Bando factory structures, and LED gates via Blender 5.3"
```

---

### Task 7: Bando Factory + Open Yard Scene, Lighting, Colliders & 14-Gate Closed-Loop Course

**Files:**
- Create: `godot/Assets/Shaders/gate_led.gdshader`
- Create: `godot/Assets/Shaders/ghost_holo.gdshader`
- Create: `godot/Scenes/Maps/BandoFactory.tscn`
- Create: `godot/Scripts/Race/BandoCourseData.cs`
- Create: `godot/Scripts/Race/GateVisual.cs`
- Create: `godot/Scripts/Race/GhostVisual.cs`
- Create: `godot/Scripts/Race/RaceCourseManager.cs`

**Interfaces:**
- Consumes: `RaceCourse`, `GateDefinition`, `RaceSession`, `GhostTrack`, `RaceRecordStore` (Task 5); `.glb` models (Task 6).
- Produces: `BandoFactory.tscn` with `SpawnPoint` (`Marker3D`), `RaceCourseManager` node exposing `SetGatesVisible(bool)`, `StartTimeTrial(RaceFormat, string dronePresetId, bool isStockRanked)`, `StopTimeTrial()`, `UpdateDronePose(Vector3 pos, Quaternion rot, float dt)`, `GetCourse()`, and signals `GatePassed`, `LapCompleted`, `RaceFinished`.

- [ ] **Step 1: Define the 14-gate closed-loop coordinates in `BandoCourseData.cs` and verify loop geometry in a unit test**

Add `BandoCourseDataTests` verifying: 14 gates indexed `0..13`, Gate 0 is `IsStartFinish = true`, consecutive gate spacing is between `12m` and `65m`, Gate 13 → Gate 0 closes smoothly within `45m`, and launchpad sits `8m` behind Gate 0 facing Gate 0's forward vector.

- [ ] **Step 2: Build `BandoFactory.tscn`, `gate_led.gdshader`, `ghost_holo.gdshader`, `GateVisual.cs`, `GhostVisual.cs`, and `RaceCourseManager.cs`**

Assemble the 250m×250m textured concrete/gravel industrial yard, main Bando Factory Hall, 38m Silo Tower, stacked shipping containers (open & solid), concrete pipe tunnel, perimeter boundary fencing/trees, golden-hour directional sun + `ProceduralSkyMaterial` + `WorldEnvironment` (tuned for Mobile Vulkan iGPU), static trimesh/box colliders for every solid obstacle, and 14 `GateVisual` instances (color states: Cyan = Next Active, Green = Passed, Dim White = Upcoming, Orange/Red = Start/Finish). Add `GhostVisual` translucent cyan hologram drone with subtle trail.

- [ ] **Step 3: Verify scene loads cleanly and all 14 gate centers have unobstructed collision clearance**

Run headless Godot verification check confirming `BandoFactory.tscn` instantiates with 0 errors and sphere-cast clearance at all 14 gate centers passes without intersecting solid geometry.

- [ ] **Step 4: Commit, merge `feat/3d-assets-and-bando-map` to `main`, and push**

```bash
git add godot/Assets/Shaders/ godot/Scenes/Maps/ godot/Scripts/Race/ src/HolyFpv.Core.Tests/
git commit -m "feat(map): assemble Bando Factory + Open Yard scene with 14-gate closed-loop course and ghost visuals"
git checkout main && git merge --no-ff feat/3d-assets-and-bando-map && git push origin main
```

---

## Section 5 — Branch: `feat/godot-drone-audio-camera-ui`

### Task 8: Godot `DroneRig`, `GodotInputBridge`, `FpvCameraRig` & Procedural 4-Motor `PropAudioEngine`

**Files:**
- Create: `godot/Assets/Shaders/fpv_lens.gdshader`
- Create: `godot/Scenes/Drone/DroneRig.tscn`
- Create: `godot/Scripts/Simulation/DroneRig.cs`
- Create: `godot/Scripts/Input/GodotInputBridge.cs`
- Create: `godot/Scripts/Camera/FpvCameraRig.cs`
- Create: `godot/Scripts/Audio/PropAudioEngine.cs`
- Create: `godot/Scripts/Tests/HeadlessSimTest.cs`

**Interfaces:**
- Consumes: `QuadPhysicsStepper`, `QuadParameters`, `FlightState` (Tasks 2–3); `InputProcessor`, `KbmFlightMapper`, `ControllerProfile`, `CalibrationStore` (Task 4); 3 drone `.glb` models (Task 6).
- Produces:
  - `DroneRig` (`RigidBody3D`): `ApplyPreset(QuadParameters)`, `ResetToSpawn(Transform3D)`, `SetDamageEnabled(bool)`, `SetInfiniteBattery(bool)`, `SetRequireManualArm(bool)`, `SetInputPaused(bool)`, `AdjustCameraTilt(float deltaDeg)`, `CycleCameraMode()`, `CurrentTelemetry` (`FlightState`), `CurrentStickCommand` (`StickCommand`), `InputBridge` (`GodotInputBridge`).
  - `PropAudioEngine`: real-time 44.1 kHz 4-motor harmonic + blade-pass + propwash + airspeed wind + collision thud + gate chime synthesizer.

- [ ] **Step 1: Write headless Godot simulation integration test (`HeadlessSimTest.cs`)**

Create a standalone Godot scene/script runner (`--headless --path godot --script Scripts/Tests/HeadlessSimTest.cs` or dedicated test scene `Scenes/Tests/HeadlessSimTest.tscn`) that instantiates `BandoFactory.tscn` + `DroneRig.tscn`, injects synthetic stick commands (hover for 1.5s, pitch/roll acro flip for 0.5s, reset to spawn, switch across all 3 drone presets, toggle damage & simulate impact), and asserts non-NaN transforms, positive climb under 75% throttle, angular rotation during flip, and clean reset.

- [ ] **Step 2: Implement `GodotInputBridge.cs`, `FpvCameraRig.cs`, `PropAudioEngine.cs`, `DroneRig.cs`, and `DroneRig.tscn`**

Wire `RigidBody3D` with `ContactMonitor = true`, `MaxContactsReported = 8`, `ContinuousCd = true` (prevents high-speed wall tunneling), running 2× internal `QuadPhysicsStepper` substeps per 240 Hz physics frame; spin `Prop_FL/FR/RL/RR` proportional to motor RPM (stop broken prop if damaged); emit spark particles on hard impacts; drive `AudioStreamGenerator` in `PropAudioEngine` safely from telemetry; implement `FpvCameraRig` (FPV / Chase / LOS modes + toggleable `fpv_lens.gdshader` barrel distortion + RPM/propwash micro-shake); implement `GodotInputBridge` auto-detecting connected SDL2 joypads + KBM capture/release.

- [ ] **Step 3: Run headless Godot integration test + `dotnet test`**

Run: `dotnet test HolyFpv.sln` and `& .\tools\godot\Godot_*_mono_win64_console.exe --headless --path godot res://Scenes/Tests/HeadlessSimTest.tscn`
Expected: Both exit 0 with `ALL HEADLESS SIM TESTS PASSED`.

- [ ] **Step 4: Commit on `feat/godot-drone-audio-camera-ui`**

```bash
git checkout -b feat/godot-drone-audio-camera-ui
git add godot/Assets/Shaders/fpv_lens.gdshader godot/Scenes/Drone/ godot/Scenes/Tests/ godot/Scripts/Simulation/ godot/Scripts/Input/ godot/Scripts/Camera/ godot/Scripts/Audio/ godot/Scripts/Tests/
git commit -m "feat(sim): wire Godot DroneRig (480Hz), universal input bridge, FPV camera, and procedural 4-motor audio"
```

---

### Task 9: BMW M Motorsport UI, Calibration Wizard, Tuning Panel, Betaflight OSD & Main Flow

**Files:**
- Create: `godot/Assets/Themes/BmwMotorsportTheme.tres`
- Create: `godot/Scenes/Main.tscn`
- Create: `godot/Scenes/UI/MainMenu.tscn`
- Create: `godot/Scenes/UI/BetaflightOsd.tscn`
- Create: `godot/Scenes/UI/PauseMenu.tscn`
- Create: `godot/Scenes/UI/TuningPanel.tscn`
- Create: `godot/Scenes/UI/CalibrationWizard.tscn`
- Create: `godot/Scenes/UI/SettingsPanel.tscn`
- Create: `godot/Scenes/UI/RaceSummary.tscn`
- Create: `godot/Scripts/UI/MainController.cs`
- Create: `godot/Scripts/UI/BetaflightOsd.cs`
- Create: `godot/Scripts/UI/StickOverlay.cs`
- Create: `godot/Scripts/UI/TuningPanel.cs`
- Create: `godot/Scripts/UI/CalibrationWizard.cs`
- Create: `godot/Scripts/UI/SettingsPanel.cs`
- Create: `godot/Scripts/UI/RaceSummary.cs`

**Interfaces:**
- Consumes: `DroneRig`, `GodotInputBridge`, `RaceCourseManager`, `PresetStore`, `CalibrationStore`, `RaceRecordStore`, `IPlatformServices`.
- Produces: Complete playable game loop (`Main.tscn` set as `run/main_scene`):
  - **Main Menu:** Live 3D orbiting camera on the Bando launchpad drone, BMW M dark precision cards + tricolor stripe, Quick Fly (Freestyle), Time Trial (3-Lap / Hotlap selector), Drone Garage & Tuning, Controller Calibration, Settings, Quit.
  - **Betaflight OSD:** Pack/cell voltage, throttle %, flight timer, mode (`ACRO`/`ANGL`/`HRZN`), speed (km/h), artificial horizon & pitch ladder, live 2D dual-stick overlay (`StickOverlay.cs`), gate counter & split delta, FPS/frametime, status alerts (`ARMED`, `DISARMED`, `TURTLE`, `LOW BATT`, `DAMAGED`), OSD verbosity cycle (`F1`: Full / Minimal / Off).
  - **Tuning Panel (Paused Modal):** Switch between 3 stock drones & custom saved presets, Save As / Rename / Delete / Reset to Stock, Rate Type (Actual / Betaflight) + sliders, PID P/I/D sliders, Camera Uptilt & FOV, Weight/Thrust scale, Realistic Damage & Infinite Battery & Require Manual Arm toggles.
  - **Calibration Wizard:** Detected controller display, Radio Mode 1–4 & DS4/DS5 Throttle Mode selector, live raw axis bars (`Axis 0..7`), guided Center → Extremes → Assign Sticks → Optional AUX Switch Range Capture (2-pos/3-pos analog or button), live 2D stick verification preview, Save.
  - **Settings Panel:** Graphics Preset (`Low` / `Medium` / `High` dynamically adjusting shadow atlas, glow, AA, render scale), Master/Motor/Wind/SFX volume sliders, Fisheye lens toggle, KBM mouse sensitivity.
  - **Pause & Focus Safety (pins Review Focus #5):** Pressing `Esc` releases mouse, pauses physics, zeros KBM stick state, opens PauseMenu; resuming cleanly re-captures mouse and resets mouse delta accumulator.

- [ ] **Step 1: Add unit/integration assertions for Pause/Resume focus state and OSD formatting**

Add tests verifying `MainController` state transitions (`MainMenu` ↔ `FlyingFreestyle` ↔ `Paused` ↔ `FlyingTimeTrial` ↔ `RaceSummary`) zero mouse stick delta on pause/resume (Review Focus #5) and Betaflight OSD voltage/timer/split formatters produce crisp strings.

- [ ] **Step 2: Create `BmwMotorsportTheme.tres` and implement all UI scenes and C# controllers**

Apply exact BMW M tokens (`#000000` canvas, `#1a1a1a` cards, `#262626` elevated buttons/inputs, `#3c3c3c` 1px borders, `0px` corner radius, crisp uppercase sans headers, 3px `#0066b1`/`#1c69d4`/`#e22718` tricolor divider bar, `#f4b400`/`#0fa336`/`#e22718` status colors). Wire `project.godot` main scene to `res://Scenes/Main.tscn`.

- [ ] **Step 3: Run headless Godot boot & UI instantiation test**

Run: `dotnet test HolyFpv.sln` and `& .\tools\godot\Godot_*_mono_win64_console.exe --headless --path godot res://Scenes/Tests/HeadlessSimTest.tscn` (extended to load `Main.tscn`, exercise state transitions & preset switching).
Expected: PASS with 0 errors and 0 warnings about missing nodes/signals.

- [ ] **Step 4: Commit, merge `feat/godot-drone-audio-camera-ui` to `main`, and push**

```bash
git add godot/
git commit -m "feat(ui): build BMW M motorsport menus, Betaflight OSD, calibration wizard, and live tuning flow"
git checkout main && git merge --no-ff feat/godot-drone-audio-camera-ui && git push origin main
```

---

## Section 6 — Branch: `chore/qa-and-release-build`

### Task 10: Visual Verification, iGPU Performance Benchmark, Windows Release Export & Publishing Guide

**Files:**
- Create: `godot/export_presets.cfg`
- Create: `docs/PUBLISHING_STEAM_EPIC.md`
- Modify: `godot/Scripts/Tests/HeadlessSimTest.cs` (add `--verify-visual` live GUI screenshot & FPS telemetry harness)

**Interfaces:**
- Consumes: Complete game on `main`.
- Produces: Verified screenshots + real Radeon iGPU FPS benchmark report, standalone Windows 64-bit export (`export/windows/HOLY_FPV.exe`), `docs/PUBLISHING_STEAM_EPIC.md`, and tagged release `v1.0.0-mvp` pushed to GitHub.

- [ ] **Step 1: Run live GUI visual & performance verification on the Ryzen 7 7730U iGPU**

Run Godot in real GPU window mode with `--verify-visual` flag to capture PNG screenshots of:
1. Main Menu (live 3D orbiting drone on Bando launchpad)
2. In-Flight Freestyle with Betaflight OSD + Virtual Stick Overlay
3. Time Trial active gate view with Ghost & Split Delta
4. Tuning Panel (BMW M styling + 3 drone presets)
5. Calibration Wizard (live axis bars + dual-stick preview)

Log average FPS and 1% low frametime over 5 seconds of active flight on `Medium` preset. Visually inspect EVERY captured screenshot with `read_file` to verify lighting, contrast, text legibility, framing, and zero visual glitches. Fix any visual/performance issue found before continuing.

- [ ] **Step 2: Configure Godot Windows Desktop export preset & download export templates if needed**

Create `godot/export_presets.cfg` for Windows Desktop x86_64 (`HOLY_FPV.exe`), ensure matching Godot 4 .NET export templates are installed locally, and run `--export-release "Windows Desktop"`.

- [ ] **Step 3: Smoke-test the exported `HOLY_FPV.exe` and write `docs/PUBLISHING_STEAM_EPIC.md`**

Verify exported `HOLY_FPV.exe` boots cleanly and exits 0 in verification mode. Write concise `docs/PUBLISHING_STEAM_EPIC.md` documenting exact SteamPipe (`app_build.vdf` + `GodotSteam` hook) and Epic Games Store (`BuildPatchTool` + `EOS` hook) upload steps for `IPlatformServices`.

- [ ] **Step 4: Run final full verification suite (`dotnet test` + headless sim + visual check)**

Run: `dotnet test HolyFpv.sln --verbosity normal`
Expected: 100% pass, 0 skipped, 0 warnings/errors.

- [ ] **Step 5: Commit, merge `chore/qa-and-release-build` to `main`, tag `v1.0.0-mvp`, and push everything to GitHub**

```bash
git checkout -b chore/qa-and-release-build
git add godot/export_presets.cfg docs/PUBLISHING_STEAM_EPIC.md godot/Scripts/Tests/
git commit -m "chore(release): add visual/FPS QA harness, Windows export preset, and Steam/Epic publishing guide"
git checkout main && git merge --no-ff chore/qa-and-release-build
git tag -a v1.0.0-mvp -m "HOLY FPV v1.0.0 MVP"
git push origin main --tags
```
