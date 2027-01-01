# HOLY FPV — Freestyle & Racing Simulator Design Document

**Date:** 2027-01-01  
**Status:** Draft (Pending User Approval)  
**Target Platform:** Windows 10/11 Desktop (64-bit), Steam / Epic Games / itch.io distribution-ready  
**Engine & Language:** Godot 4 (.NET / C#)  

---

## 1. Intent & Why

We are building **HOLY FPV**, a realistic, high-framerate FPV Freestyle and Racing simulator inspired by **Uncrashed** (atmospheric bando freestyle, fluid flow, instant reset) and **Velocidrone** (crisp, authentic quadcopter physics, Betaflight-accurate tuning, competitive time trial feel).

The simulator is engineered specifically to feel extraordinary on realistic hardware—**both** on a modern integrated-GPU laptop (**AMD Ryzen 7 7730U + Radeon Vega 8 iGPU, 16 GB RAM**) at a locked **60–120 FPS** and on higher-end desktop rigs—while supporting:
1. **Dedicated FPV Radio Transmitters** via USB HID (EdgeTX / OpenTX: RadioMaster, TBS, BetaFPV, etc., Modes 1–4).
2. **Standard Gamepads** (DualShock 4, DualSense 5, Xbox) including dedicated spring-centered throttle ergonomics.
3. **Keyboard + Mouse Flight Mode** with a live virtual stick visualizer so the simulator is genuinely flyable, enjoyable, and testable immediately without a physical controller attached.

---

## 2. Goals, Non-Goals & Anti-Goals

### Goals (MVP v1.0)
- **Authentic FPV Flight Physics (480 Hz effective loop):** 4-motor thrust/torque model with RPM spin-up/down lag, anisotropic aerodynamic drag, propwash turbulence heuristic, battery voltage sag (4S/6S), **Betaflight / Actual / Raceflight** rate curves, PID controller with Airmode, and **Acro / Angle / Horizon** flight modes.
- **Universal Input & Calibration:** Auto-detection + interactive calibration wizard for USB HID FPV radios (Mode 1–4), DualShock 4 / DualSense 5 (full-range vs. spring-centered throttle options), and smooth Keyboard+Mouse testing controls.
- **3 Tuned Drone Presets + Live Tuning:**
  1. `5" Freestyle 6S` (default balanced quad — ~650g AUW, punchy yet floaty)
  2. `5" Race 6S` (ultra-agile, high thrust-to-weight — ~500g AUW, sharp snap)
  3. `3.5" Cinewhoop 4S` (ducted, controlled speed, tight-gap stability — ~320g AUW)
  - Live tuning panel for Rates, PIDs, Camera Uptilt (0°–60°), FOV (90°–140°), Weight/Thrust scaling, and Damage toggle.
- **Flagship Map — Abandoned Factory (Bando) + Open Yard:** Multi-level concrete industrial structure with interior gaps, broken window portals, roof drops, pillar slaloms, crane/chimney dive tower, shipping containers, and an open surrounding yard. Built with Blender 5.3 (via Blender MCP) + optimized PBR materials for 60–120 FPS on Radeon iGPU.
- **Dual Game Modes on the Same Map:**
  - **Freestyle (Free Flight):** Unrestricted exploration, instant reset (`R` / switch), Turtle Mode (`F` / switch), optional race gate visibility toggle.
  - **Time Trial (Race):** 14 illuminated directional FPV gates arranged in a **closed high-speed loop** (Gate 14 feeds cleanly back into Gate 1, with the launchpad positioned behind Gate 1) weaving through the yard and factory interior. Supports **3-Lap Race** (default) and **Rolling Hotlap** (continuous laps saving best single lap). Features start countdown, strict sequential plane-crossing gate detection, split times, **per-drone-preset** personal best persistence (stock presets ranked; custom weight/thrust edits timed as `UNRANKED`), and **Ghost Replay** recording/playback. Pressing `R` during Time Trial cleanly restarts the run from the launchpad countdown to keep PB/Ghost integrity intact.
- **Collision & Damage System:** Unbreakable default (Uncrashed style — realistic bounce/slide, Turtle Mode flip, instant `R` reset) plus an optional **Realistic Damage** toggle (high-impulse prop bend causing vibration/thrust asymmetry, motor failure stopping that prop's spin, impact sparks, audio roughness, camera shake, OSD damage alerts, and optional battery drain — kept physics/audio/OSD/prop-spin driven without detachable 3D frame fracture in MVP).
- **Dynamic Procedural FPV Audio:** Real-time 4-motor synthesized brushless whine + blade-pass harmonics + propwash rumble + airspeed wind rush + impact thuds driven directly by live RPM and physics state.
- **Motorsport UI & Authentic Betaflight OSD:** Dark precision motorsport menu aesthetic grounded in the **BMW M Design System** (`#000000` canvas, `#1a1a1a`/`#262626` cards, `#3c3c3c` 1px hairlines, zero-radius geometry, `#0066b1`/`#1c69d4`/`#e22718` tricolor accent) paired with a crisp monospaced **Betaflight OSD** (pack & per-cell voltage, throttle %, flight timer, flight mode, speed, artificial horizon, virtual sticks, FPS/frametime, alerts).
- **Distribution & Quality Readiness:** Clean Windows `.exe` export pipeline, platform service abstraction (`IPlatformServices`) ready for Steamworks (`GodotSteam`) and Epic Online Services (`EOS`), and full automated verification (pure C# unit tests + headless Godot smoke/integration tests + live visual/performance verification).

### Non-Goals (Out of Scope for MVP v1.0)
- Online multiplayer / netcode synchronization.
- In-game 3D map editor / Steam Workshop map uploader.
- VR headset rendering or stereoscopic FPV goggle HDMI output.
- Console (PS5/Xbox/Switch) or mobile (Android/iOS) ports.
- Direct store publishing execution (uploading binaries to Steamworks/Epic requires the user's publisher account credentials; we deliver the packaged build and store-ready hooks).

### Anti-Goals (Failure Conditions)
- **Arcade "camera-on-rails" physics:** Fake direct velocity steering or missing gravity/inertia/propwash that feels nothing like Betaflight.
- **Stuttery iGPU performance:** Dropping below 60 FPS on Ryzen 7 7730U Radeon Vega 8 at default settings.
- **Unusable controller edge cases:** Inverted axes without easy fix, uncalibrated deadzones, or unusable spring-centered DualSense/DS4 throttle.
- **Unflyable KBM experience:** Impossible-to-control keyboard test mode before the user plugs in a physical controller.
- **Default engine UI or silent flight:** Unstyled Godot gray boxes or missing/flat looping audio.

---

## 3. Target Hardware & Environment Constraints

| Component | Detected Spec | Engineering Implication |
| :--- | :--- | :--- |
| **CPU** | AMD Ryzen 7 7730U (8C / 16T) | Ample CPU budget for 480 Hz C# physics + procedural 4-motor audio synthesis. |
| **GPU** | AMD Radeon Integrated (Vega 8 iGPU, no dGPU) | Must optimize fillrate & draw calls: target < 350 draw calls, baked/low-cost shadows, no heavy volumetric fog/SSGI by default, 3 graphic presets (Low / Medium / High; default Medium = 60–120 FPS at 1080p/720p). |
| **RAM / Disk** | ~16 GB RAM, 110 GB free on C: | Portable Godot 4 .NET (~120 MB) + clean git repo with `.glb`/PBR assets (< 500 MB total). |
| **Toolchains** | `.NET 11.0.101` SDK, Blender 5.3 (+ Blender MCP), Git, Python, Rust, Node | C# core builds cleanly via `dotnet`; 3D assets authored/optimized in Blender 5.3 via Blender MCP. |

---

## 4. Approaches Considered & Selected

| Approach | Summary | Trade-offs | Status |
| :--- | :--- | :--- | :--- |
| **Godot 4 + C# (.NET)** | Lightweight (~120 MB) open-source engine with Mobile/Forward+ Vulkan renderer, C# core physics library (`HolyFpv.Core`), text-based `.tscn`/`.tres` scenes, MIT license (0% royalty). | Smaller built-in asset store than Unity (mitigated by Blender 5.3 MCP + CC0 PBR textures). | **Selected (User Choice)** |
| **Godot 4 + GDScript** | Fastest setup, zero .NET build step. | Lower raw throughput for tight 480 Hz physics + procedural DSP audio loops compared to C#. | Rejected |
| **Unity (URP) + C#** | Industry standard used by Velocidrone/Liftoff; mature Input System & Steamworks ecosystem. | 10–15 GB install + Unity Hub login, heavier editor on iGPU, binary/complex YAML scene diffs harder for parallel sub-agents & CLI headless testing. | Rejected |
| **Rust + Bevy** | Ultra-lightweight, pure code, Rust already installed. | Lacks mature visual scene/lighting/UI editor; slower path to Uncrashed-grade visual atmosphere. | Rejected |

---

## 5. System Architecture

The repository is split cleanly into a **zero-dependency pure C# simulation library** (fast unit testing via `dotnet test`) and the **Godot 4 (.NET) application** (rendering, collisions, audio playback, UI, input capture):

```text
Holy freestyle_fpv simulater/
├── docs/superpowers/specs/          # Design specifications & plans
├── src/
│   ├── HolyFpv.Core/                # Pure .NET class library (NO Godot dependency)
│   │   ├── Physics/                 # Quad dynamics, 4-motor model, aero drag, propwash, PID, rates, battery
│   │   ├── Input/                   # Axis normalization, calibration, Mode 1-4, DS4/DS5 & KBM mappers
│   │   ├── Presets/                 # Drone presets (5" Freestyle, 5" Race, 3.5" Cinewhoop) + JSON store
│   │   ├── Race/                    # Gate plane-crossing, lap/split timing, Ghost recorder/interpolator
│   │   ├── Damage/                  # Optional prop/motor/arm damage model
│   │   └── Platform/                # IPlatformServices + LocalPlatformServices (Steam/EOS ready)
│   └── HolyFpv.Core.Tests/          # xUnit test suite verifying physics, rates, PID, input, race, ghost
├── godot/                           # Godot 4 .NET project
│   ├── project.godot
│   ├── HolyFpv.Godot.csproj         # References ../src/HolyFpv.Core/HolyFpv.Core.csproj
│   ├── Assets/
│   │   ├── Models/                  # Blender-exported .glb (drones, factory modules, gates, props)
│   │   ├── Textures/                # Optimized CC0 / procedural PBR textures (concrete, rust, carbon)
│   │   ├── Shaders/                 # FPV fisheye/lens distortion, emissive gate shader, ghost hologram
│   │   └── Fonts/                   # Geometric uppercase sans + crisp Betaflight monospace
│   ├── Scenes/
│   │   ├── Main.tscn                # Root game state manager & scene host
│   │   ├── Drone/DroneRig.tscn      # Physics body, visual drone mesh, spinning props, FPV/LOS cameras
│   │   ├── Maps/BandoFactory.tscn   # Abandoned Factory + Open Yard + 14-gate race course
│   │   └── UI/                      # MainMenu, HUD_OSD, PauseMenu, TuningPanel, CalibrationWizard, RaceSummary
│   └── Scripts/
│       ├── Simulation/              # DroneRig.cs (240Hz Godot RigidBody3D + 2x internal substeps = 480Hz)
│       ├── Input/                   # GodotInputBridge.cs (SDL2 joypad, VID/PID auto-detect, KBM flight)
│       ├── Audio/                   # PropAudioEngine.cs (AudioStreamGenerator 4-motor DSP + wind + impacts)
│       ├── Camera/                  # FpvCameraRig.cs (uptilt, FOV, fisheye shader, vibration, LOS cam)
│       ├── Race/                    # RaceCourseManager.cs, GateTrigger.cs, GhostVisual.cs
│       └── UI/                      # MenuController.cs, BetaflightOsd.cs, StickOverlay.cs, CalibrationUI.cs
└── tools/                           # Local scripts & gitignored portable Godot binary
```

### 5.1 Flight Physics Core (`HolyFpv.Core.Physics`)
- **Tick Rate:** Godot physics runs at **240 Hz** (`physics_ticks_per_second = 240`), and each Godot physics step executes **2 internal C# substeps** (`dt = 1/480 s ≈ 2.083 ms`) for motor RPM, PID, and aero integration before applying net force & torque to the `RigidBody3D`.
- **Coordinate Convention:** Right-handed Y-up (matching Godot 3D: `-Z` forward, `+Y` up, `+X` right). Pure math uses `System.Numerics.Vector3` and `Quaternion` so `HolyFpv.Core` stays engine-agnostic.
- **4-Motor Propulsion Model (Quad-X, Props-In/Props-Out configurable):**
  - Each motor $i \in \{0..3\}$ tracks actual angular velocity $\omega_i$ with asymmetric 1st-order response ($\tau_{\text{up}} \approx 0.022\text{s}$, $\tau_{\text{down}} \approx 0.035\text{s}$ — realistic brushless spin-up vs. active braking).
  - Thrust per motor: $T_i = k_T \cdot \omega_i^2 \cdot \eta_{\text{volt}} \cdot \eta_{\text{damage},i} \cdot \eta_{\text{inflow}}$, where $\eta_{\text{inflow}}$ reduces effective thrust slightly at high forward/vertical airspeed (inflow/vortex-ring effect) so punch-outs and dives feel authentic.
  - Reaction yaw torque per motor: $\tau_{\text{yaw},i} = s_i \cdot (k_Q \cdot \omega_i^2 + I_{\text{prop}} \cdot \dot{\omega}_i)$, capturing both steady drag torque and angular acceleration snap.
- **Aerodynamic Drag & Propwash:**
  - Quadratic frame drag in body-local axes: $\mathbf{F}_{\text{drag}} = -\frac{1}{2}\rho \cdot \mathbf{C}_d \odot |\mathbf{v}_{\text{local}}| \mathbf{v}_{\text{local}}$, with higher vertical drag ($C_{d,y}$) than frontal ($C_{d,z}$) to model the flat silhouette and spinning prop disk area.
  - **Propwash Turbulence Heuristic:** When descending rapidly into the quad's own downwash ($v_{\text{local},y} < -2\text{ m/s}$ while motor throttle rises during catch-out), injects subtle high-frequency attitude perturbation and audible low-mid rumble—just like real 5" freestyle quads when pulling out of a split-S or dive.
- **Rate Curves & Flight Controller:**
  - **Actual Rates** (default, Betaflight 4.3+ standard: Center Sensitivity, Max Rate deg/s, Expo) + **Betaflight Rates** (RC Rate, Super Rate, RC Expo) switchable in Tuning.
  - **PID Controller** on body angular rates (Roll, Pitch, Yaw): proportional, anti-windup clamped integral, derivative on measurement (avoids derivative kick) with low-pass filter, plus **Airmode** (preserves full attitude authority at 0% throttle by dynamically boosting motor floor).
  - **Flight Modes:**
    - **Acro:** Direct angular rate control (default for freestyle/racing).
    - **Angle:** Self-leveling with configurable max tilt angle (default 55°).
    - **Horizon:** Self-leveling near stick center, smoothly transitions to Acro flips at high stick deflection.
  - **Arming / Disarming Lifecycle:**
    - Defaults to **Auto-Armed on Spawn** (Uncrashed-friendly for instant KBM/gamepad flight) while still allowing mid-air Disarm/Re-arm via `B` or bound Arm switch (enabling bailouts, roof perches, and true Betaflight feel).
    - Includes a **"Require Manual Arm (Betaflight Mode)"** toggle in Settings: spawns disarmed with zero-throttle safety check before motors spin up to AirMode idle.
  - **Turtle Mode (Flip Over After Crash):** When upside down and Turtle Mode is active (`F` or AUX switch), reverses motor thrust direction selectively based on pitch/roll stick to flip the quad upright. In Realistic Arm mode, requires brief disarm/turtle toggle; in Auto-Arm mode, holding `F` or toggling the Turtle switch engages immediately.
- **Battery Model:**
  - 6S LiPo (25.2V full → 21.0V low warning → 19.8V critical) for 5" quads; 4S LiPo (16.8V → 14.0V) for 3.5" Cinewhoop.
  - Voltage sag proportional to instantaneous total current draw ($V_{\text{load}} = V_{\text{ocv}} - I \cdot R_{\text{int}}$).
  - Infinite battery toggle (default ON in Freestyle for uninterrupted practice; optional realistic drain toggle in Settings).

### 5.2 Universal Input & Calibration (`HolyFpv.Core.Input` + `GodotInputBridge.cs`)
- **Controller Auto-Detection & Profiles:**
  1. **USB HID FPV Radio (EdgeTX / OpenTX / RadioMaster / TBS / BetaFPV / FrSky):** Full-throw uncentered throttle (`-1..+1` mapped linearly to `0..1`), supports **Mode 1, Mode 2 (default), Mode 3, Mode 4**, zero artificial deadzone by default (user-configurable 0%–10%), and full **analog AUX channel range bindings (Axes 4–7 with 2- and 3-position thresholds, Betaflight Modes-tab style)** alongside digital HID buttons for Arm, Flight Mode, Turtle Mode, and Reset.
  2. **DualShock 4 / DualSense 5 / Standard Gamepad:** Recognized automatically via Godot's SDL2 joypad names/GUIDs. Offers two throttle modes:
     - **`Spring-Center Zero` (Default for DS4/DS5):** Resting center stick = 0% throttle, pushing up (`0..+1`) maps to `0%..100%` throttle (prevents accidental 50% hover rocket on release!).
     - **`Full-Range (50% Center)`:** Full stick travel `-1..+1` → `0%..100%` for pilots used to rubber-banding or holding stick down.
     - Plus subtle default deadzone (5%) and slight center expo for smooth thumb control.
  3. **Keyboard + Mouse Test Mode (Always Active as Fallback / Explicit Mode):**
     - `W / S`: Throttle up/down (smooth spring or cruise-hold option, `Shift` punch boost, `Space` cut throttle / idle).
     - `A / D`: Yaw left/right.
     - `Mouse X / Y`: Roll / Pitch (smooth rate-mapped virtual right stick with automatic gentle return-to-center + sensitivity slider, mouse captured while flying, `Esc` releases).
     - `R`: Instant Reset to Spawn (restarts countdown in Time Trial), `B`: Arm / Disarm (for perches & bailouts), `F`: Turtle Mode, `Tab`: Cycle Acro/Angle/Horizon, `C`: Cycle FPV / Chase / LOS Camera, `T`: Toggle Time Trial mode, `[` / `]`: Quick Camera Uptilt -/+ 5° in flight.
- **Interactive Calibration Wizard & Switch Mapping:**
  - Step-by-step screen showing live raw axis bars (`Axis 0..7`), "Center all sticks" → "Move all sticks to extremes" → "Wiggle Throttle / Yaw / Pitch / Roll to assign" → optional "Flip AUX switches / press buttons for Arm, Mode, Turtle, Reset" (supporting both analog axis range zones and digital buttons) → live 2D dual-stick preview verifying final output before saving to `user://calibration.json`.
- **Tuning UX & Preset Persistence:**
  - Full Tuning Panel opens as a **paused modal overlay** (`Esc` → Tuning or Main Menu → Garage) so sliders never conflict with active KBM mouse capture; changes apply immediately on Resume. Quick camera uptilt (`[` / `]`) works live in-flight without pausing.
  - Ships with **3 stock drone slots** (`5" Freestyle 6S`, `5" Race 6S`, `3.5" Cinewhoop 4S`) with "Reset to Stock", plus ability to **Save As / Rename / Delete** custom user presets stored as JSON under `user://presets/`.

### 5.3 Flagship Map & 3D Assets (Blender 5.3 MCP + Godot)
- **Map Layout — `BandoFactory.tscn` (~250m × 250m playable arena with distant horizon backdrop):**
  - **Main Abandoned Factory Hall (60m × 35m × 16m):** Multi-story concrete shell with wide broken windows (dive-in/exit gaps), interior support columns (slalom lines), overhead steel catwalk & crane beam, collapsed roof skylight for vertical dives, and interior concrete ramps/debris.
  - **Cooling Chimney / Silo Tower (38m tall):** Classic FPV vertical dive landmark right next to the factory with an adjacent metal truss bridge.
  - **Open Industrial Yard:** Stacked shipping containers (power-loop & trippy-spin targets), concrete pipe tunnels, perimeter trees/poles, launch helipad, and wide open sky for big freestyle combos.
  - **14-Gate Race Track Overlay:** High-visibility LED-rimmed FPV racing gates (blue/cyan active next gate, green passed, dim white upcoming, red/orange start-finish arch) weaving smoothly from the yard through the factory hall, out a second-floor window, around the silo, and back. Toggleable ON/OFF in Freestyle; always active in Time Trial.
- **3D Asset Pipeline:**
  - All primary hero meshes (5" Carbon Freestyle Frame + Motors + Camera + Antenna + Props, 5" Race Frame, 3.5" Ducted Cinewhoop, Modular Factory Pieces, Silo Tower, Containers, LED Race Gates) authored and UV-unwrapped in **Blender 5.3 via Blender MCP**, exported cleanly as `.glb` with collision primitives/LODs.
  - Materials: Lightweight PBR textures (albedo + roughness + normal, 1024px/512px) tuned for crisp contrast and readability at 120 km/h without bloating VRAM on integrated graphics.
- **iGPU Performance Budget:**
  - Renderer: Godot **Mobile** Vulkan backend by default (fastest on AMD Vega 8 iGPU with full PBR, directional shadows, glow/bloom, and sky), switchable to Forward+ or Compatibility if needed.
  - Graphics Presets: `Low` (720p/no shadows/no bloom — 120+ FPS), `Medium` (default — 1080p, crisp directional shadows, subtle bloom, FXAA — target 60–120 FPS), `High` (higher shadow res, MSAA 2x, extra foliage/details).

### 5.4 Procedural Audio & Camera Feel
- **Audio (`PropAudioEngine.cs`):** Real-time 44.1 kHz `AudioStreamGenerator` synthesizing 4 independent motor oscillators (fundamental + 2nd/3rd blade-pass harmonics scaled to each motor's live RPM + slight phase/pitch spread so it sounds rich like a real 5" quad, never a single robotic sine wave), filtered pink-noise propwash modulation, airspeed wind whoosh, and velocity-scaled collision thuds + gate pass chimes.
- **Camera (`FpvCameraRig.cs`):**
  - Configurable uptilt (default 25° Freestyle, 40° Race, 15° Cinewhoop) and FOV (default 115°).
  - Optional subtle FPV barrel-distortion lens shader + speed vignette.
  - Subtle camera shake scaled by propwash intensity, high-G punch, or bent-prop damage.

### 5.5 UI Design System & Betaflight OSD
- **Menu UI Aesthetic (BMW M Design System — `awesome-design-md-main/design-md/bmw-m/DESIGN.md`):**
  - Canvas `#000000`, primary cards `#1a1a1a`, elevated controls `#262626`, soft panels `#0d0d0d`, 1px structural hairlines `#3c3c3c`.
  - Sharp zero-radius (`0px`) buttons and panels with crisp white (`#ffffff`) uppercase headings, `#bbbbbb` technical labels, `#7e7e7e` muted metadata.
  - Signature motorsport tricolor stripe (`#0066b1` → `#1c69d4` → `#e22718`, 3–4px height) used sparingly on the title wordmark, active section headers, and telemetry dividers—never as loud button fills.
  - Semantic accents: `#f4b400` (amber warning), `#0fa336` (valid/armed/PB green), `#e22718` (critical/crash/reset red).
  - Main menu opens directly over a live 3D orbiting camera of the active drone resting on the Bando launchpad (zero dead loading screens!).
- **In-Flight Betaflight OSD:**
  - Crisp monospaced white text with 1px black drop shadow for readability against bright sky or dark concrete.
  - Elements (toggleable Minimal / Full / Off): Pack & Cell Voltage (`24.8V / 4.13V`), Throttle (`42%`), Flight Timer (`01:14`), Flight Mode (`ACRO`), Speed (`86 KM/H`), Artificial Horizon & Pitch Ladder, Live Dual-Stick Visualizer (bottom-center, translucent), Race Gate Counter & Split Delta (`-0.42s`), FPS & Frame Time (`96 FPS / 10.4ms`), Status Alerts (`ARMED`, `TURTLE`, `LOW BATT`, `GATE 4/14`).

### 5.6 Platform Abstraction & Store Distribution Readiness
- `IPlatformServices` in `HolyFpv.Core.Platform` encapsulates user display name, save directory resolution, achievement unlocks, and leaderboard submission.
- MVP ships with `LocalPlatformServices` (saves JSON profiles, PBs, and ghost files under Godot `user://`).
- Export pipeline configures a standalone Windows 64-bit release build (`HOLY_FPV.exe` + `.pck` + `.NET` runtime) ready to drop into SteamPipe (Steam) or Epic BuildPatchTool (Epic Games Store), with a clear adapter seam to plug in `GodotSteam` or `EOS` later.

---

## 6. Sub-Agent Organization & Verification Strategy

Once this design is approved and the implementation plan is written, work will be executed via specialized sub-agents (and sub-sub-agents for parallel independent modules) with strict cross-verification:

1. **Setup & Toolchain Sub-Agent:** Downloads portable Godot 4 .NET, verifies `.NET` SDK build/run/headless CLI pipeline, initializes Git repo and project skeleton.
2. **Physics Core Sub-Agent + Physics Verifier Sub-Agent:** Implements `HolyFpv.Core.Physics`, `Presets`, and `Damage`; verifier writes & runs comprehensive `xUnit` tests (hover thrust equilibrium, gravity free-fall, rate curve accuracy against Betaflight formula, PID step-response stability, propwash/drag monotonicity, battery sag, turtle flip torque).
3. **Input & Calibration Sub-Agent + Input Verifier Sub-Agent:** Implements `HolyFpv.Core.Input`, `GodotInputBridge.cs`, DS4/DS5 & FPV HID profiles, KBM flight mapper, and Calibration Wizard UI; verified with unit tests across all 4 radio modes, DS4 spring-center throttle, deadzones, and simulated axis inputs.
4. **3D Asset & Bando Map Sub-Agent(s) (Blender MCP):** Parallel asset creation in Blender 5.3 (3 drone models, factory hall & tower modules, yard obstacles, LED gates) exported to `.glb` and assembled into `BandoFactory.tscn` with colliders, lighting, and LODs.
5. **Audio, Camera & UI/OSD Sub-Agent:** Implements procedural 4-motor `PropAudioEngine`, `FpvCameraRig` (+ fisheye shader), BMW M styled menus/tuning screens, and Betaflight OSD + live stick overlay.
6. **Race & Ghost Sub-Agent:** Implements 14-gate Time Trial course, plane-crossing gate detector, lap/split timer, PB persistence, and 30 Hz ghost recorder/interpolator + visual ghost quad.
7. **End-to-End QA & Release Verification Sub-Agent:** Runs full `dotnet test`, Godot headless smoke & physics integration tests, launches the real Windows window to verify rendering/FPS on the Ryzen 7 7730U iGPU (capturing live screenshots to inspect visual quality & UI), tests keyboard/mouse flight + mode switching + reset + race timing, and builds & tests the standalone Windows release `.exe`.

---

## 7. Decisions Log

### Decided by User
- **Engine & Language:** Godot 4 + C# (.NET).
- **Focus & Visual Direction:** Balanced Freestyle + Racing (Uncrashed atmosphere + Velocidrone physics precision, optimized for integrated GPU).
- **MVP Map:** Abandoned Factory (Bando) + Open Yard.
- **Drone Roster:** 3 tuned presets (`5" Freestyle 6S`, `5" Race 6S`, `3.5" Cinewhoop 4S`) + full Betaflight tuning.
- **Crash/Damage Behavior:** Unbreakable default (bounce + Turtle Mode + instant `R` reset) with optional Realistic Damage toggle.
- **UI & OSD Style:** Dark Motorsport / Telemetry (BMW M Design System) + authentic Betaflight monospaced OSD.
- **Initial Test Hardware:** Keyboard + Mouse first; DS4/DualSense 5 & USB FPV radio plugged in later.

### Engineering Calls Made by Architect (Confirm or Override)
- **Working Title:** `HOLY FPV` (can be changed anytime).
- **Physics Architecture:** Godot `RigidBody3D` at 240 Hz with 2× internal C# substeps (480 Hz effective flight loop) and a zero-dependency `HolyFpv.Core` library for fast `dotnet test` verification.
- **Audio Approach:** Procedural real-time 4-motor C# synthesis (`AudioStreamGenerator`) instead of static pitch-shifted MP3 loops for authentic multi-motor FPV sound and zero licensing risk.
- **Renderer Default:** Godot `Mobile` (Vulkan) with `Medium` quality preset targeting 60–120 FPS on Radeon Vega 8 iGPU.
- **Race Track Layout & Rules:** 14-gate closed high-speed loop (Gate 14 → Gate 1) integrated into Bando Factory + Yard, toggleable in Freestyle, supporting **3-Lap Race** (default) and **Rolling Hotlap**; `R` restarts run cleanly; PBs & Ghosts stored per stock drone preset (custom physics-tuned quads timed as `UNRANKED`).
- **Arming & FPV AUX Switches:** Auto-Armed on spawn by default with `B`/switch mid-air disarm + optional "Require Manual Arm (Betaflight Mode)" toggle; full support for both analog AUX axes (`-1 / 0 / +1` ranges for EdgeTX/OpenTX Ch5–Ch8) and digital buttons.
- **Damage Scope (MVP):** Physics thrust/vibration loss + stopped broken prop + sparks + audio roughness + OSD alerts (no detachable 3D fractured arm debris in MVP).
- **Tuning UX & Presets:** Paused modal Tuning Panel (instant apply on resume) + live `[` / `]` camera tilt hotkeys; 3 stock slots with Reset to Stock + custom user preset Save/Rename/Delete.
- **Godot Installation:** Portable Godot 4 .NET binary stored locally outside git history (`tools/godot/`, gitignored) rather than modifying global system registries.

### Left to Implementation / Builder
- Exact PID default numerical gains and drag coefficients (tuned iteratively and locked via physics tests + live flight feel).
- Exact Blender polygon counts and PBR texture generation parameters within the < 350 draw call / 60+ FPS iGPU budget.
- Specific Godot C# UI scene node hierarchies and animation timings.
- Optional Godot MCP server wiring if helpful during scene assembly (Godot CLI + text `.tscn` scenes are primary).
