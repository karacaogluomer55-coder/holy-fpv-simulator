using System;
using System.IO;
using Godot;
using HolyFpv.Core.Builder;
using HolyFpv.Core.Components;
using HolyFpv.Core.Input;
using HolyFpv.Core.Physics;
using HolyFpv.Core.Presets;
using HolyFpv.Core.Race;
using HolyFpv.Core.UI;
using HolyFpv.Core.Video;
using HolyFpv.Godot.Builder;
using HolyFpv.Godot.Camera;
using HolyFpv.Godot.Maps;
using HolyFpv.Godot.Race;
using HolyFpv.Godot.Simulation;
using HolyFpv.Godot.UI;

namespace HolyFpv.Godot.Tests;

/// <summary>
/// Headless 240 Hz Godot integration test exercising DroneRig (480 Hz substepping),
/// GodotInputBridge, FpvCameraRig, PropAudioEngine, preset hot-swapping, collision damage + repair,
/// RaceCourseManager Gate 0 flight, and complete Main.tscn UI &amp; game-flow verification.
/// </summary>
public partial class HeadlessSimTest : Node3D
{
    private const string MapScenePath = "res://Scenes/Maps/BandoFactory.tscn";
    private const string DroneScenePath = "res://Scenes/Drone/DroneRig.tscn";
    private const string MainScenePath = "res://Scenes/Main.tscn";

    private enum TestPhase
    {
        Warmup,
        Climb,
        AcroFlip,
        VerifyReset,
        HotSwapDamageAndCamera,
        FlyThroughGate0,
        VerifyMainSceneBoot,
        VerifyMainFreestyleSpinUp,
        VerifyMainPausedFreeze,
        VerifyMainSceneComplete,
        VerifyV3GroundEffectLow,
        VerifyV3AltitudeAndOutdoorWind,
        VerifyV3ShelteredIndoorWind,
        VerifyHighSpeedWallAntiTunneling,
        VerifyModularDroneAndRealAudio,
        Done,
    }

    private Node3D? _mapInstance;
    private RaceCourseManager? _raceManager;
    private DroneRig? _drone;
    private MainController? _main;
    private int _mainTickCounter;
    private readonly float[] _pausedSnapshotRpms = new float[4];
    private bool _pausedSnapshotArmed;
    private Vector3 _pausedSnapshotPos;

    private TestPhase _phase = TestPhase.Warmup;
    private int _warmupTicks;
    private float _phaseElapsedSec;
    private Transform3D _spawnTransform;
    private float _spawnY;
    private float _idleVoltage;
    private float _minClimbVoltage;
    private float _peakAngVelRadPerSec;
    private float _maxAttitudeDeltaRad;
    private Quaternion _preFlipOrientation;
    private Vector3 _prevGateFlightPos;
    private float _v3LowGroundEffect;
    private float _v3HighGroundEffect;
    private float _v3OutdoorWindSpeed;
    private int _v3OccluderCount;
    private Node3D? _wallTestRoot;
    private int _wallTestTickCounter;
    private int _wallTestImpactCount;
    private float _wallTestMinZ;
    private bool _wallTestLaunched;
    private int _check15TickCounter;
    private readonly Basis[] _check15InitialPropBases = new Basis[4];
    private readonly bool[] _check15PropRotated = new bool[4];
    private float _check15CinePitch;
    private float _check15RacePitch;
    private float _check15FreestylePitch;
    private float _check15LongRangePitch;
    private float _check15CustomMassKg;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        PackedScene? mapPacked = ResourceLoader.Load<PackedScene>(MapScenePath);
        PackedScene? dronePacked = ResourceLoader.Load<PackedScene>(DroneScenePath);

        if (mapPacked is null || dronePacked is null)
        {
            Fail($"Failed to load scenes (map={mapPacked is not null}, drone={dronePacked is not null}).");
            return;
        }

        _mapInstance = mapPacked.Instantiate<Node3D>();
        AddChild(_mapInstance);

        _raceManager = _mapInstance.GetNodeOrNull<RaceCourseManager>("RaceCourseManager");
        if (_raceManager is null)
        {
            Fail("RaceCourseManager missing from BandoFactory.tscn.");
            return;
        }

        _drone = dronePacked.Instantiate<DroneRig>();
        AddChild(_drone);

        _spawnTransform = _raceManager.GetSpawnTransform();
        _drone.ResetToSpawn(_spawnTransform);
        _drone.InputBridge.SetSyntheticOverride(new StickCommand(Throttle: 0f, ArmSwitch: true));
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_phase == TestPhase.Done)
        {
            return;
        }

        if (_phase == TestPhase.VerifyMainSceneBoot)
        {
            RunVerifyMainSceneBootPhase();
            return;
        }

        if (_phase == TestPhase.VerifyMainFreestyleSpinUp)
        {
            RunVerifyMainFreestyleSpinUpPhase();
            return;
        }

        if (_phase == TestPhase.VerifyMainPausedFreeze)
        {
            RunVerifyMainPausedFreezePhase();
            return;
        }

        if (_phase == TestPhase.VerifyMainSceneComplete)
        {
            RunVerifyMainSceneCompletePhase();
            return;
        }

        if (_phase == TestPhase.VerifyV3GroundEffectLow)
        {
            RunVerifyV3GroundEffectLowPhase();
            return;
        }

        if (_phase == TestPhase.VerifyV3AltitudeAndOutdoorWind)
        {
            RunVerifyV3AltitudeAndOutdoorWindPhase();
            return;
        }

        if (_phase == TestPhase.VerifyV3ShelteredIndoorWind)
        {
            RunVerifyV3ShelteredIndoorWindPhase();
            return;
        }

        if (_phase == TestPhase.VerifyHighSpeedWallAntiTunneling)
        {
            RunVerifyHighSpeedWallAntiTunnelingPhase();
            return;
        }

        if (_phase == TestPhase.VerifyModularDroneAndRealAudio)
        {
            RunVerifyModularDroneAndRealAudioPhase();
            return;
        }

        if (_drone is null || _raceManager is null)
        {
            return;
        }

        float dt = (float)delta;

        switch (_phase)
        {
            case TestPhase.Warmup:
                RunWarmupPhase();
                break;

            case TestPhase.Climb:
                RunClimbPhase(dt);
                break;

            case TestPhase.AcroFlip:
                RunAcroFlipPhase(dt);
                break;

            case TestPhase.VerifyReset:
                RunVerifyResetPhase();
                break;

            case TestPhase.HotSwapDamageAndCamera:
                RunHotSwapDamageAndCameraPhase();
                break;

            case TestPhase.FlyThroughGate0:
                RunFlyThroughGate0Phase(dt);
                break;
        }
    }

    private void RunWarmupPhase()
    {
        _warmupTicks++;
        if (_warmupTicks < 3)
        {
            return;
        }

        // Check 1: Spawn, initial preset, 4 prop nodes, gravity & inertia config
        if (!string.Equals(_drone!.ActivePreset.Id, DronePresetCatalog.Freestyle5In6SId, StringComparison.Ordinal))
        {
            Fail($"Expected initial preset '{DronePresetCatalog.Freestyle5In6SId}', got '{_drone.ActivePreset.Id}'.");
            return;
        }

        if (_drone.FoundPropCount != 4)
        {
            Fail($"Expected 4 Prop_* nodes on initial freestyle preset, found {_drone.FoundPropCount}.");
            return;
        }

        float projectGravity = (float)ProjectSettings.GetSetting("physics/3d/default_gravity", 9.8f);
        if (MathF.Abs(projectGravity - 9.81f) > 1e-4f)
        {
            Fail($"Expected physics/3d/default_gravity=9.81, got {projectGravity:F4}.");
            return;
        }

        Vector3 expectedInertia = new(
            _drone.ActivePreset.InertiaDiag.X * _drone.ActivePreset.WeightScale,
            _drone.ActivePreset.InertiaDiag.Y * _drone.ActivePreset.WeightScale,
            _drone.ActivePreset.InertiaDiag.Z * _drone.ActivePreset.WeightScale);
        if (_drone.Inertia.DistanceTo(expectedInertia) > 1e-5f)
        {
            Fail($"DroneRig.Inertia mismatch: got {_drone.Inertia}, expected {expectedInertia}.");
            return;
        }

        GD.Print($"[PASS] Check 1: Spawned '{_drone.ActivePreset.Name}' with 4/4 Prop_* nodes, gravity=9.81, Inertia={_drone.Inertia}.");

        _drone.ResetToSpawn(_spawnTransform);
        _spawnY = _drone.GlobalPosition.Y;
        _idleVoltage = _drone.CurrentTelemetry.BatteryVoltage;
        _minClimbVoltage = _idleVoltage;
        _phaseElapsedSec = 0f;

        _drone.InputBridge.SetSyntheticOverride(new StickCommand(
            Throttle: 0.75f,
            Roll: 0f,
            Pitch: 0f,
            Yaw: 0f,
            ArmSwitch: true,
            RequestedFlightMode: FlightMode.Acro));

        _phase = TestPhase.Climb;
    }

    private void RunClimbPhase(float dt)
    {
        _phaseElapsedSec += dt;
        FlightState tel = _drone!.CurrentTelemetry;

        if (!float.IsFinite(tel.BatteryVoltage) || !float.IsFinite(_drone.GlobalPosition.Y))
        {
            Fail("Non-finite telemetry or position encountered during climb.");
            return;
        }

        if (tel.BatteryVoltage > 0f)
        {
            _minClimbVoltage = MathF.Min(_minClimbVoltage, tel.BatteryVoltage);
        }

        if (_phaseElapsedSec < 1.2f)
        {
            return;
        }

        float climbDeltaY = _drone.GlobalPosition.Y - _spawnY;
        if (climbDeltaY <= 3.0f)
        {
            Fail($"Check 2 FAILED: Expected climb > 3.0m after 1.2s at 75% throttle, got +{climbDeltaY:F2}m (Y={_drone.GlobalPosition.Y:F2}).");
            return;
        }

        for (int i = 0; i < 4; i++)
        {
            float rpm = tel.MotorRpms[i];
            if (!float.IsFinite(rpm) || rpm < 5000f)
            {
                Fail($"Check 2 FAILED: Motor {i} RPM invalid during climb ({rpm:F1}).");
                return;
            }
        }

        float voltageSag = _idleVoltage - _minClimbVoltage;
        if (voltageSag < 0.1f)
        {
            Fail($"Check 2 FAILED: Expected LiPo voltage sag >= 0.1V under 75% throttle, got {voltageSag:F3}V (idle={_idleVoltage:F2}V, min={_minClimbVoltage:F2}V).");
            return;
        }

        GD.Print($"[PASS] Check 2: 75% throttle climb +{climbDeltaY:F2}m in 1.2s, RPMs=[{tel.MotorRpms[0]:F0},{tel.MotorRpms[1]:F0},{tel.MotorRpms[2]:F0},{tel.MotorRpms[3]:F0}], sag=-{voltageSag:F2}V.");

        _preFlipOrientation = _drone.GlobalBasis.Orthonormalized().GetRotationQuaternion();
        _peakAngVelRadPerSec = 0f;
        _maxAttitudeDeltaRad = 0f;
        _phaseElapsedSec = 0f;

        _drone.InputBridge.SetSyntheticOverride(new StickCommand(
            Throttle: 0.55f,
            Roll: 1.0f,
            Pitch: 0.85f,
            Yaw: 0f,
            ArmSwitch: true,
            RequestedFlightMode: FlightMode.Acro));

        _phase = TestPhase.AcroFlip;
    }

    private void RunAcroFlipPhase(float dt)
    {
        _phaseElapsedSec += dt;

        float angSpeed = _drone!.AngularVelocity.Length();
        if (!float.IsFinite(angSpeed))
        {
            Fail("Non-finite angular velocity during Acro flip.");
            return;
        }

        _peakAngVelRadPerSec = MathF.Max(_peakAngVelRadPerSec, angSpeed);

        Quaternion currQuat = _drone.GlobalBasis.Orthonormalized().GetRotationQuaternion();
        float angleDelta = _preFlipOrientation.AngleTo(currQuat);
        _maxAttitudeDeltaRad = MathF.Max(_maxAttitudeDeltaRad, angleDelta);

        if (_phaseElapsedSec < 0.35f)
        {
            return;
        }

        if (_peakAngVelRadPerSec <= 4.0f)
        {
            Fail($"Check 3 FAILED: Expected peak angular velocity > 4.0 rad/s, got {_peakAngVelRadPerSec:F2} rad/s.");
            return;
        }

        if (_maxAttitudeDeltaRad < 0.5f)
        {
            Fail($"Check 3 FAILED: Expected significant attitude change (>= 0.5 rad), got {_maxAttitudeDeltaRad:F2} rad.");
            return;
        }

        GD.Print($"[PASS] Check 3: Acro flip achieved peak {_peakAngVelRadPerSec:F2} rad/s and {Mathf.RadToDeg(_maxAttitudeDeltaRad):F1} deg attitude rotation.");

        _drone.InputBridge.SetSyntheticOverride(new StickCommand(Throttle: 0f, ArmSwitch: true));
        _drone.ResetToSpawn(_spawnTransform);

        float distImmediate = _drone.GlobalPosition.DistanceTo(_spawnTransform.Origin);
        float velImmediate = _drone.LinearVelocity.Length();
        float angImmediate = _drone.AngularVelocity.Length();
        if (distImmediate > 0.05f || velImmediate > 0.01f || angImmediate > 0.01f)
        {
            Fail($"Check 4 FAILED immediately after ResetToSpawn: dist={distImmediate:F4}m, vel={velImmediate:F4}, ang={angImmediate:F4}.");
            return;
        }

        _phase = TestPhase.VerifyReset;
    }

    private void RunVerifyResetPhase()
    {
        float distAfterTick = _drone!.GlobalPosition.DistanceTo(_spawnTransform.Origin);
        if (distAfterTick > 0.05f)
        {
            Fail($"Check 4 FAILED after post-reset physics tick: dist={distAfterTick:F4}m.");
            return;
        }

        GD.Print($"[PASS] Check 4: ResetToSpawn returned cleanly within {distAfterTick:F4}m with zero velocity.");
        _phase = TestPhase.HotSwapDamageAndCamera;
    }

    private void RunHotSwapDamageAndCameraPhase()
    {
        // Check 5: Hot-swap all 3 stock presets
        foreach (QuadParameters preset in DronePresetCatalog.GetAllStock())
        {
            _drone!.ApplyPreset(preset);
            if (!string.Equals(_drone.ActivePreset.Id, preset.Id, StringComparison.Ordinal))
            {
                Fail($"Check 5 FAILED: ActivePreset mismatch for '{preset.Id}'.");
                return;
            }

            if (_drone.FoundPropCount != 4)
            {
                Fail($"Check 5 FAILED: Preset '{preset.Id}' found {_drone.FoundPropCount}/4 Prop_* nodes.");
                return;
            }

            if (MathF.Abs(_drone.Mass - preset.EffectiveMassKg) > 1e-4f)
            {
                Fail($"Check 5 FAILED: Preset '{preset.Id}' mass mismatch ({_drone.Mass} vs {preset.EffectiveMassKg}).");
                return;
            }

            if (MathF.Abs(_drone.CameraRig.UptiltDeg - preset.CameraUptiltDeg) > 0.01f ||
                MathF.Abs(_drone.CameraRig.FovDeg - preset.CameraFovDeg) > 0.01f)
            {
                Fail($"Check 5 FAILED: Preset '{preset.Id}' camera settings not applied.");
                return;
            }
        }

        _drone!.ApplyPreset(DronePresetCatalog.Freestyle5In6S);
        GD.Print("[PASS] Check 5: Hot-swapped all 3 stock presets (Freestyle 5\", Race 5\", Cinewhoop 3.5\") with 4/4 Prop_* nodes each.");

        // Check 6: Damage + Repair
        _drone.DamageEnabled = true;
        _drone.ApplyImpact(15.0f, new Vector3(-0.08f, 0f, -0.08f));

        if (!_drone.CurrentTelemetry.MotorBroken[0] || _drone.CurrentTelemetry.MotorEfficiency[0] > 0.001f)
        {
            Fail($"Check 6 FAILED: Expected MotorBroken[0]==true after 15 N·s FL impact, got broken={_drone.CurrentTelemetry.MotorBroken[0]}, eff={_drone.CurrentTelemetry.MotorEfficiency[0]:F2}.");
            return;
        }

        _drone.ResetToSpawn(_spawnTransform);
        for (int i = 0; i < 4; i++)
        {
            if (_drone.CurrentTelemetry.MotorBroken[i] || _drone.CurrentTelemetry.MotorEfficiency[i] < 0.999f)
            {
                Fail($"Check 6 FAILED: Motor {i} not repaired after ResetToSpawn.");
                return;
            }
        }

        _drone.DamageEnabled = false;
        GD.Print("[PASS] Check 6: 15 N·s FL impact broke Motor 0, and ResetToSpawn restored all 4 motors to 100% health.");

        // Check 7: Camera mode cycling, uptilt adjustment, input pause, and headless audio calls
        if (_drone.CameraRig.ViewMode != CameraViewMode.Fpv)
        {
            Fail($"Check 7 FAILED: Expected initial ViewMode=Fpv, got {_drone.CameraRig.ViewMode}.");
            return;
        }

        CameraViewMode m1 = _drone.CameraRig.CycleViewMode();
        _drone.CameraRig.UpdateCamera(_drone, 0.2f, 12f, 1f / 60f);
        CameraViewMode m2 = _drone.CameraRig.CycleViewMode();
        _drone.CameraRig.UpdateCamera(_drone, 0.2f, 12f, 1f / 60f);
        CameraViewMode m3 = _drone.CameraRig.CycleViewMode();
        _drone.CameraRig.UpdateCamera(_drone, 0.2f, 12f, 1f / 60f);

        if (m1 != CameraViewMode.Chase || m2 != CameraViewMode.LineOfSight || m3 != CameraViewMode.Fpv)
        {
            Fail($"Check 7 FAILED: Camera cycle sequence mismatch: {m1} -> {m2} -> {m3}.");
            return;
        }

        float beforeUptilt = _drone.CameraRig.UptiltDeg;
        _drone.CameraRig.AdjustUptilt(5f);
        if (MathF.Abs(_drone.CameraRig.UptiltDeg - (beforeUptilt + 5f)) > 0.01f)
        {
            Fail($"Check 7 FAILED: AdjustUptilt(+5) expected {beforeUptilt + 5f}, got {_drone.CameraRig.UptiltDeg}.");
            return;
        }

        _drone.SetInputPaused(true);
        if (!_drone.InputBridge.IsFlightInputPaused)
        {
            Fail("Check 7 FAILED: SetInputPaused(true) did not pause InputBridge.");
            return;
        }

        _drone.SetInputPaused(false);
        if (_drone.InputBridge.IsFlightInputPaused)
        {
            Fail("Check 7 FAILED: SetInputPaused(false) did not resume InputBridge.");
            return;
        }

        _drone.AudioEngine.TriggerImpactSound(8f);
        _drone.AudioEngine.TriggerGatePassSound(false);
        _drone.AudioEngine.TriggerGatePassSound(true);

        GD.Print($"[PASS] Check 7: Camera cycled Fpv->Chase->LineOfSight->Fpv, uptilt {beforeUptilt:F0}->{_drone.CameraRig.UptiltDeg:F0} deg, pause/resume & headless audio verified.");

        // Check 8 Setup: Start Time Trial, tick countdown, and fly real physics DroneRig through Gate 0 at (0, 2.5, 12)
        _raceManager!.StartTimeTrial(RaceFormat.ThreeLapRace, DronePresetCatalog.Freestyle5In6SId, isStockRanked: true);
        if (_raceManager.Session.State != RaceState.Countdown)
        {
            Fail($"Check 8 FAILED: Expected Countdown after StartTimeTrial, got {_raceManager.Session.State}.");
            return;
        }

        Vector3 gateApproachPos = new(0f, 2.5f, 14.2f);
        for (int s = 0; s < 31; s++)
        {
            _raceManager.UpdateDronePose(gateApproachPos, gateApproachPos, Quaternion.Identity, 0.1f);
        }

        if (_raceManager.Session.State != RaceState.Running || _raceManager.Session.NextGateIndex != 0)
        {
            Fail($"Check 8 FAILED: Expected Running with NextGateIndex=0 after countdown, got {_raceManager.Session.State}, next={_raceManager.Session.NextGateIndex}.");
            return;
        }

        _drone.ResetToSpawn(new Transform3D(Basis.Identity, gateApproachPos));
        _prevGateFlightPos = _drone.GlobalPosition;
        _phaseElapsedSec = 0f;

        // Angle mode forward pitch (-0.50) + slight hover+ thrust (0.42) flies cleanly along -Z through Gate 0!
        _drone.InputBridge.SetSyntheticOverride(new StickCommand(
            Throttle: 0.42f,
            Roll: 0f,
            Pitch: -0.50f,
            Yaw: 0f,
            ArmSwitch: true,
            RequestedFlightMode: FlightMode.Angle));

        _phase = TestPhase.FlyThroughGate0;
    }

    private void RunFlyThroughGate0Phase(float dt)
    {
        _phaseElapsedSec += dt;

        Vector3 currPos = _drone!.GlobalPosition;
        Quaternion currRot = _drone.GlobalBasis.Orthonormalized().GetRotationQuaternion();
        RaceUpdateResult res = _raceManager!.UpdateDronePose(_prevGateFlightPos, currPos, currRot, dt);
        _prevGateFlightPos = currPos;

        if (res.GatePassed)
        {
            _drone.AudioEngine.TriggerGatePassSound(res.LapCompleted || res.RaceFinished);
        }

        if (_raceManager.Session.NextGateIndex >= 1)
        {
            GD.Print($"[PASS] Check 8: Real-physics DroneRig flew through Gate 0 in {_phaseElapsedSec:F2}s (pos={currPos}, NextGateIndex={_raceManager.Session.NextGateIndex}).");

            // Cleanly tear down standalone test nodes before booting full Main.tscn
            _drone.QueueFree();
            _mapInstance?.QueueFree();
            _drone = null;
            _raceManager = null;
            _mapInstance = null;

            _phase = TestPhase.VerifyMainSceneBoot;
            return;
        }

        if (_phaseElapsedSec > 2.5f)
        {
            Fail($"Check 8 FAILED: Drone did not cross Gate 0 within 2.5s (pos={currPos}, vel={_drone.LinearVelocity}, next={_raceManager.Session.NextGateIndex}).");
        }
    }

    private void RunVerifyMainSceneBootPhase()
    {
        PackedScene? mainPacked = ResourceLoader.Load<PackedScene>(MainScenePath);
        if (mainPacked is null)
        {
            Fail($"Check 9 FAILED: Could not load {MainScenePath}.");
            return;
        }

        _main = mainPacked.Instantiate<MainController>();
        AddChild(_main);

        // 1. Verify clean MainMenu boot, Pausable world/drone, Always InputBridge/UI, CanvasLayer ordering
        if (_main.CurrentState != GameScreenState.MainMenu || !_main.MainMenu.Visible || !GetTree().Paused)
        {
            Fail($"Check 9 FAILED: Main.tscn did not boot into paused MainMenu (state={_main.CurrentState}, visible={_main.MainMenu.Visible}, treePaused={GetTree().Paused}).");
            return;
        }

        if (!_main.Drone.InputBridge.IsFlightInputPaused)
        {
            Fail("Check 9 FAILED: Flight input must be paused while on MainMenu.");
            return;
        }

        var bandoNode = _main.GetNodeOrNull<Node3D>("BandoFactory");
        if (bandoNode is null || bandoNode.ProcessMode != ProcessModeEnum.Pausable)
        {
            Fail($"Check 9 FAILED: Expected BandoFactory.ProcessMode==Pausable, got {bandoNode?.ProcessMode}.");
            return;
        }

        if (_main.Drone.ProcessMode != ProcessModeEnum.Pausable)
        {
            Fail($"Check 9 FAILED: Expected DroneRig.ProcessMode==Pausable, got {_main.Drone.ProcessMode}.");
            return;
        }

        if (_main.Drone.InputBridge.ProcessMode != ProcessModeEnum.Always)
        {
            Fail($"Check 9 FAILED: Expected InputBridge.ProcessMode==Always, got {_main.Drone.InputBridge.ProcessMode}.");
            return;
        }

        var osdLayer = _main.GetNodeOrNull<CanvasLayer>("BetaflightOsdLayer");
        var menuLayer = _main.GetNodeOrNull<CanvasLayer>("MenuLayer");
        if (osdLayer is null || osdLayer.Layer != 5 || menuLayer is null || menuLayer.Layer != 10)
        {
            Fail($"Check 9 FAILED: Expected CanvasLayers OSD=5 & Menu=10, got OSD={osdLayer?.Layer}, Menu={menuLayer?.Layer}.");
            return;
        }

        // 2. MainMenu -> FlyingFreestyle and spin up motors for 15 real physics ticks
        _main.StartFreestyle();
        if (_main.CurrentState != GameScreenState.FlyingFreestyle || _main.Drone.InputBridge.IsFlightInputPaused || GetTree().Paused)
        {
            Fail($"Check 9 FAILED: StartFreestyle state invalid (state={_main.CurrentState}, inputPaused={_main.Drone.InputBridge.IsFlightInputPaused}, treePaused={GetTree().Paused}).");
            return;
        }

        _main.Drone.InputBridge.SetSyntheticOverride(new StickCommand(Throttle: 0.70f, ArmSwitch: true));
        _mainTickCounter = 0;
        _phase = TestPhase.VerifyMainFreestyleSpinUp;
    }

    private void RunVerifyMainFreestyleSpinUpPhase()
    {
        if (_main is null)
        {
            return;
        }

        _mainTickCounter++;
        if (_mainTickCounter < 15)
        {
            return;
        }

        FlightState tel = _main.Drone.CurrentTelemetry;
        if (!tel.IsArmed || tel.MotorRpms[0] < 3000f)
        {
            Fail($"Check 9 FAILED: Drone did not arm/spin up before pause freeze check (armed={tel.IsArmed}, rpm0={tel.MotorRpms[0]:F1}).");
            return;
        }

        // Clear synthetic override and test Review Focus #5 KBM stick zeroing on Pause
        _main.Drone.InputBridge.SetSyntheticOverride(null);
        StickCommand deflected = _main.Drone.InputBridge.KbmMapper.Update(
            throttleUp: false, throttleDown: false, boost: false, cutThrottle: false,
            yawLeft: false, yawRight: false,
            mouseDeltaX: 140f, mouseDeltaY: -110f, dt: 1f / 60f);
        if (MathF.Abs(deflected.Roll) < 0.1f || MathF.Abs(deflected.Pitch) < 0.1f)
        {
            Fail($"Check 9 FAILED: Expected deflected KBM stick before pause, got roll={deflected.Roll:F3}, pitch={deflected.Pitch:F3}.");
            return;
        }

        _main.PauseFlight();
        if (_main.CurrentState != GameScreenState.Paused || !GetTree().Paused || !_main.Drone.InputBridge.IsFlightInputPaused || !_main.PauseMenu.Visible)
        {
            Fail($"Check 9 FAILED: PauseFlight failed (state={_main.CurrentState}, treePaused={GetTree().Paused}, inputPaused={_main.Drone.InputBridge.IsFlightInputPaused}).");
            return;
        }

        // Snapshot live motor RPMs, armed flag, and position right as pause begins
        Array.Copy(_main.Drone.CurrentTelemetry.MotorRpms, _pausedSnapshotRpms, 4);
        _pausedSnapshotArmed = _main.Drone.CurrentTelemetry.IsArmed;
        _pausedSnapshotPos = _main.Drone.GlobalPosition;
        _mainTickCounter = 0;
        _phase = TestPhase.VerifyMainPausedFreeze;
    }

    private void RunVerifyMainPausedFreezePhase()
    {
        if (_main is null)
        {
            return;
        }

        _mainTickCounter++;
        if (_mainTickCounter < 10)
        {
            return;
        }

        // Assert DroneRig stayed 100% frozen across 10 real physics frames while Paused!
        FlightState telAfterPauseTicks = _main.Drone.CurrentTelemetry;
        if (telAfterPauseTicks.IsArmed != _pausedSnapshotArmed)
        {
            Fail($"Check 9 FAILED: DroneRig armed state changed while Paused ({_pausedSnapshotArmed} -> {telAfterPauseTicks.IsArmed}).");
            return;
        }

        for (int i = 0; i < 4; i++)
        {
            if (MathF.Abs(telAfterPauseTicks.MotorRpms[i] - _pausedSnapshotRpms[i]) > 1e-3f)
            {
                Fail($"Check 9 FAILED: DroneRig motor {i} RPM changed while Paused ({_pausedSnapshotRpms[i]:F1} -> {telAfterPauseTicks.MotorRpms[i]:F1}).");
                return;
            }
        }

        if (_main.Drone.GlobalPosition.DistanceTo(_pausedSnapshotPos) > 1e-4f)
        {
            Fail($"Check 9 FAILED: DroneRig moved while Paused ({_pausedSnapshotPos} -> {_main.Drone.GlobalPosition}).");
            return;
        }

        _phase = TestPhase.VerifyMainSceneComplete;
    }

    private void RunVerifyMainSceneCompletePhase()
    {
        if (_main is null)
        {
            return;
        }

        MainController main = _main;

        // Verify KBM stick zeroed on Pause & stays zeroed on Resume (Review Focus #5)
        StickCommand afterPause = main.Drone.InputBridge.KbmMapper.Update(
            throttleUp: false, throttleDown: false, boost: false, cutThrottle: false,
            yawLeft: false, yawRight: false,
            mouseDeltaX: 0f, mouseDeltaY: 0f, dt: 1f / 60f);
        if (afterPause.Roll != 0f || afterPause.Pitch != 0f)
        {
            Fail($"Check 9 FAILED (Review Focus #5): KBM stick not zeroed on Pause (roll={afterPause.Roll}, pitch={afterPause.Pitch}).");
            return;
        }

        main.ResumeFlight();
        if (main.CurrentState != GameScreenState.FlyingFreestyle || GetTree().Paused || main.Drone.InputBridge.IsFlightInputPaused)
        {
            Fail($"Check 9 FAILED: ResumeFlight failed (state={main.CurrentState}, treePaused={GetTree().Paused}, inputPaused={main.Drone.InputBridge.IsFlightInputPaused}).");
            return;
        }

        StickCommand afterResume = main.Drone.InputBridge.KbmMapper.Update(
            throttleUp: false, throttleDown: false, boost: false, cutThrottle: false,
            yawLeft: false, yawRight: false,
            mouseDeltaX: 0f, mouseDeltaY: 0f, dt: 1f / 60f);
        if (afterResume.Roll != 0f || afterResume.Pitch != 0f)
        {
            Fail($"Check 9 FAILED (Review Focus #5): KBM stick non-zero on Resume (roll={afterResume.Roll}, pitch={afterResume.Pitch}).");
            return;
        }

        // Verify Alt-Tab / ApplicationFocusOut pauses cleanly and zeroes mouse stick
        main.Drone.InputBridge.KbmMapper.Update(
            false, false, false, false, false, false,
            mouseDeltaX: 100f, mouseDeltaY: 100f, dt: 1f / 60f);
        main._Notification((int)Node.NotificationApplicationFocusOut);
        if (main.CurrentState != GameScreenState.Paused || !main.Drone.InputBridge.IsFlightInputPaused || !GetTree().Paused)
        {
            Fail("Check 9 FAILED (Review Focus #5): ApplicationFocusOut did not pause flight.");
            return;
        }

        // Verify PauseMenu keyboard shortcut (G) toggles gates while paused
        bool gatesBefore = main.RaceManager.GatesVisible;
        main._Input(new InputEventKey { PhysicalKeycode = Key.G, Pressed = true });
        if (main.RaceManager.GatesVisible == gatesBefore)
        {
            Fail("Check 9 FAILED: Key.G in PauseMenu did not toggle freestyle race gates.");
            return;
        }

        main.ResumeFlight();

        // Direct OpenTuning / OpenCalibration / OpenSettings from active flight MUST pause the SceneTree!
        main.OpenTuning();
        if (main.CurrentState != GameScreenState.Tuning || !main.TuningPanel.Visible || !GetTree().Paused)
        {
            Fail($"Check 9 FAILED: Direct OpenTuning from active flight failed (state={main.CurrentState}, treePaused={GetTree().Paused}).");
            return;
        }

        main.OpenCalibration();
        if (main.CurrentState != GameScreenState.Calibration || !main.CalibrationWizard.Visible || !GetTree().Paused)
        {
            Fail("Check 9 FAILED: OpenCalibration failed.");
            return;
        }

        main.OpenSettings();
        if (main.CurrentState != GameScreenState.Settings || !main.SettingsPanel.Visible || !GetTree().Paused)
        {
            Fail("Check 9 FAILED: OpenSettings failed.");
            return;
        }

        // Switch all 3 stock drone presets via MainController
        foreach (QuadParameters stock in DronePresetCatalog.GetAllStock())
        {
            if (!main.SelectPresetById(stock.Id)
                || !string.Equals(main.Drone.ActivePreset.Id, stock.Id, StringComparison.Ordinal)
                || main.Drone.FoundPropCount != 4)
            {
                Fail($"Check 9 FAILED: MainController preset switch failed for '{stock.Id}'.");
                return;
            }
        }

        main.SelectPresetById(DronePresetCatalog.Freestyle5In6SId);

        // OSD verbosity cycling (Full -> Minimal -> Off -> Full) & Camera view cycling
        OsdVerbosity v1 = main.CycleOsdVerbosity();
        OsdVerbosity v2 = main.CycleOsdVerbosity();
        OsdVerbosity v3 = main.CycleOsdVerbosity();
        if (v1 != OsdVerbosity.Minimal || v2 != OsdVerbosity.Off || v3 != OsdVerbosity.Full)
        {
            Fail($"Check 9 FAILED: OSD verbosity cycle mismatch: {v1} -> {v2} -> {v3}.");
            return;
        }

        CameraViewMode cm1 = main.CycleCameraView();
        CameraViewMode cm2 = main.CycleCameraView();
        CameraViewMode cm3 = main.CycleCameraView();
        if (cm1 != CameraViewMode.Chase || cm2 != CameraViewMode.LineOfSight || cm3 != CameraViewMode.Fpv)
        {
            Fail($"Check 9 FAILED: MainController camera cycle mismatch: {cm1} -> {cm2} -> {cm3}.");
            return;
        }

        // Graphics Quality Preset switching (Low -> High -> Medium)
        main.ApplyGraphicsPreset(GraphicsQualityPreset.Low);
        if (main.SunLight?.ShadowEnabled != false || main.WorldEnv?.Environment?.GlowEnabled != false)
        {
            Fail("Check 9 FAILED: Low graphics preset did not disable shadows & glow.");
            return;
        }

        main.ApplyGraphicsPreset(GraphicsQualityPreset.High);
        if (main.SunLight?.ShadowEnabled != true || main.WorldEnv?.Environment?.GlowEnabled != true)
        {
            Fail("Check 9 FAILED: High graphics preset did not enable shadows & glow.");
            return;
        }

        main.ApplyGraphicsPreset(GraphicsQualityPreset.Medium);
        if (main.SunLight?.ShadowEnabled != true || main.WorldEnv?.Environment?.GlowEnabled != true)
        {
            Fail("Check 9 FAILED: Medium graphics preset did not enable shadows & glow.");
            return;
        }

        // FlyingTimeTrial ranked -> mid-Time-Trial custom physics edit flips Session.IsRanked == false (UNRANKED)!
        main.StartTimeTrial(RaceFormat.ThreeLapRace);
        if (main.CurrentState != GameScreenState.FlyingTimeTrial
            || main.RaceManager.Session.State != RaceState.Countdown
            || !main.RaceManager.Session.IsRanked)
        {
            Fail($"Check 9 FAILED: StartTimeTrial ranked state invalid (state={main.CurrentState}, raceState={main.RaceManager.Session.State}, ranked={main.RaceManager.Session.IsRanked}).");
            return;
        }

        main.OpenTuning();
        QuadParameters customPhysics = DronePresetCatalog.Freestyle5In6S with { WeightScale = 1.25f };
        main.ApplyPreset(customPhysics);
        if (main.RaceManager.Session.IsRanked)
        {
            Fail("Check 9 FAILED: Mid-Time-Trial custom physics change did not flip RaceManager.Session.IsRanked to false.");
            return;
        }

        // Restore stock preset and verify RaceSummary -> MainMenu
        main.SelectPresetById(DronePresetCatalog.Freestyle5In6SId);
        main.ShowRaceSummary(totalTimeSec: 54.12f, bestLapSec: 17.85f, isNewPb: true, isRanked: true);
        if (main.CurrentState != GameScreenState.RaceSummary || !main.RaceSummary.Visible || !GetTree().Paused)
        {
            Fail($"Check 9 FAILED: ShowRaceSummary failed (state={main.CurrentState}, visible={main.RaceSummary.Visible}).");
            return;
        }

        main.ReturnToMainMenu();
        if (main.CurrentState != GameScreenState.MainMenu || !GetTree().Paused || !main.MainMenu.Visible)
        {
            Fail($"Check 9 FAILED: ReturnToMainMenu failed (state={main.CurrentState}, treePaused={GetTree().Paused}).");
            return;
        }

        GD.Print("[PASS] Check 9: Main.tscn boot, Pausable DroneRig/BandoFactory mid-air freeze verified across 10 ticks, Review Focus #5 KBM zeroing & focus-out, PauseMenu shortcuts, direct-flight sub-panel pause, mid-Time-Trial UNRANKED sync, 3 presets, OSD/Cam cycling, and Low/Medium/High graphics verified.");

        // Check 10: Forward+ AtmosphereController (4 quality tiers + 3 TimeOfDay presets)
        //           & 3D concrete wall VTX occlusion RSSI drop + Clean zero-static + ResetToSpawn 99% restore
        if (!RunCheck10AtmosphereAndVtxOcclusion(main))
        {
            return;
        }

        // Check 11: StadiumArena + TrackBuilder (placement, 5 ground textures, material paint,
        //           Undo/Redo, Save/Load JSON, <2-gate guard [Review Focus #3], custom-track race)
        if (!RunCheck11StadiumAndTrackBuilder(main))
        {
            return;
        }

        // Check 12: Switch back to BandoFactory & verify full Focus/Pause/Resume isolation (Review Focus #4)
        if (!RunCheck12ReturnToBandoAndFocusIsolation(main))
        {
            return;
        }

        // Check 13 (Part A): V3 World/Sky/Occluders/Horizon/FSR verification, then live physics ground effect & sheltered wind
        if (!BeginCheck13V3WorldSkyFsrAndPhysics(main))
        {
            return;
        }
    }

    private bool BeginCheck13V3WorldSkyFsrAndPhysics(MainController main)
    {
        // 1. Verify project-wide occlusion culling enabled
        bool occlusionEnabled = (bool)ProjectSettings.GetSetting("rendering/occlusion_culling/use_occlusion_culling", false);
        if (!occlusionEnabled)
        {
            Fail("Check 13 FAILED: rendering/occlusion_culling/use_occlusion_culling must be true in project.godot.");
            return false;
        }

        Node3D? bandoNode = main.GetNodeOrNull<Node3D>("BandoFactory");
        if (bandoNode is null)
        {
            Fail("Check 13 FAILED: BandoFactory node missing.");
            return false;
        }

        // 2. Verify bando_horizon_ring.glb loaded cleanly outside StaticObstacles with CastShadow == Off
        Node? horizonRing = bandoNode.GetNodeOrNull<Node>("BandoHorizonRing");
        if (horizonRing is null)
        {
            Fail("Check 13 FAILED: BandoHorizonRing (bando_horizon_ring.glb) missing from BandoFactory.tscn.");
            return false;
        }

        int horizonMeshes = 0;
        int horizonShadowCasters = 0;
        CountHorizonMeshes(horizonRing, ref horizonMeshes, ref horizonShadowCasters);
        if (horizonMeshes < 1 || horizonShadowCasters > 0)
        {
            Fail($"Check 13 FAILED: BandoHorizonRing expected >=1 mesh with CastShadow==Off, got meshes={horizonMeshes}, shadowCasters={horizonShadowCasters}.");
            return false;
        }

        // 3. Verify OccluderInstance3D nodes present (>= 4)
        _v3OccluderCount = CountNodesOfType<OccluderInstance3D>(bandoNode);
        if (_v3OccluderCount < 4)
        {
            Fail($"Check 13 FAILED: Expected >= 4 OccluderInstance3D nodes in BandoFactory.tscn, got {_v3OccluderCount}.");
            return false;
        }

        // 4. Verify realistic_sky.gdshader active & sun glare intensity reacts to TimeOfDay
        AtmosphereController? atmo = main.Atmosphere;
        if (atmo is null || !atmo.HasPhysicalSkyShader)
        {
            Fail("Check 13 FAILED: BandoFactory WorldEnvironment sky is not using realistic_sky.gdshader.");
            return false;
        }

        main.ApplyTimeOfDay(TimeOfDayPreset.GoldenHour);
        if (atmo.ActiveSunGlareIntensity < 0.5f || atmo.ActiveSunDirection.LengthSquared() < 0.9f)
        {
            Fail($"Check 13 FAILED: GoldenHour sun glare/direction invalid (glare={atmo.ActiveSunGlareIntensity:F2}, dir={atmo.ActiveSunDirection}).");
            return false;
        }

        main.ApplyTimeOfDay(TimeOfDayPreset.NightNeon);
        if (atmo.ActiveSunGlareIntensity != 0f)
        {
            Fail($"Check 13 FAILED: NightNeon must have 0 sun glare intensity, got {atmo.ActiveSunGlareIntensity:F2}.");
            return false;
        }

        main.ApplyTimeOfDay(TimeOfDayPreset.GoldenHour);

        // 5. Verify RenderScaleMode FSR 1.0 switching (Native100 / FsrQuality80 / FsrPerformance67)
        Viewport vp = main.GetViewport();
        main.ApplyGraphicsPreset(GraphicsQualityPreset.High);

        main.ApplyRenderScaleMode(RenderScaleMode.FsrQuality80);
        if (vp.Scaling3DMode != Viewport.Scaling3DModeEnum.Fsr || MathF.Abs(vp.Scaling3DScale - 0.80f) > 0.01f)
        {
            Fail($"Check 13 FAILED: FsrQuality80 expected Fsr @ 0.80, got mode={vp.Scaling3DMode}, scale={vp.Scaling3DScale:F2}.");
            return false;
        }

        main.ApplyRenderScaleMode(RenderScaleMode.FsrPerformance67);
        if (vp.Scaling3DMode != Viewport.Scaling3DModeEnum.Fsr || MathF.Abs(vp.Scaling3DScale - 0.67f) > 0.01f)
        {
            Fail($"Check 13 FAILED: FsrPerformance67 expected Fsr @ 0.67, got mode={vp.Scaling3DMode}, scale={vp.Scaling3DScale:F2}.");
            return false;
        }

        main.ApplyRenderScaleMode(RenderScaleMode.Native100);
        if (MathF.Abs(vp.Scaling3DScale - 1.00f) > 0.01f)
        {
            Fail($"Check 13 FAILED: Native100 expected scale=1.00, got mode={vp.Scaling3DMode}, scale={vp.Scaling3DScale:F2}.");
            return false;
        }

        // 6. Start active freestyle flight with WindPreset.Gusty to test live Ground Effect & Sheltered Wind!
        main.ApplyWindPreset(WindPreset.Gusty);
        if (main.Drone.WindPreset != WindPreset.Gusty)
        {
            Fail($"Check 13 FAILED: ApplyWindPreset(Gusty) did not propagate to DroneRig (got {main.Drone.WindPreset}).");
            return false;
        }

        main.StartFreestyle();
        // Skim right over flat yard asphalt (Y=0.0m; drone half-height=0.04m -> h~0.05m -> Cheeseman-Bennett ~1.11x!)
        main.Drone.ResetToSpawn(new Transform3D(Basis.Identity, new Vector3(12f, 0.05f, 24f)));
        main.Drone.InputBridge.SetSyntheticOverride(new StickCommand(
            Throttle: 0.14f,
            Roll: 0f,
            Pitch: 0f,
            Yaw: 0f,
            ArmSwitch: true,
            RequestedFlightMode: FlightMode.Angle));

        _mainTickCounter = 0;
        _phase = TestPhase.VerifyV3GroundEffectLow;
        return true;
    }

    private void RunVerifyV3GroundEffectLowPhase()
    {
        if (_main is null)
        {
            return;
        }

        _mainTickCounter++;
        if (_mainTickCounter < 12)
        {
            return;
        }

        _v3LowGroundEffect = _main.Drone.CurrentTelemetry.GroundEffectFactor;
        if (_v3LowGroundEffect <= 1.05f)
        {
            Fail($"Check 13 FAILED: Expected GroundEffectFactor > 1.05 near launchpad floor, got {_v3LowGroundEffect:F3} (alt={_main.Drone.CachedAltitudeAboveSurface:F3}m).");
            return;
        }

        // Move drone to open outdoor altitude (Y = 18m) to verify GroundEffect == 1.0 and strong Gusty wind
        _main.Drone.ResetToSpawn(new Transform3D(Basis.Identity, new Vector3(0f, 18.0f, 20f)));
        _mainTickCounter = 0;
        _phase = TestPhase.VerifyV3AltitudeAndOutdoorWind;
    }

    private void RunVerifyV3AltitudeAndOutdoorWindPhase()
    {
        if (_main is null)
        {
            return;
        }

        _mainTickCounter++;
        if (_mainTickCounter < 20)
        {
            return;
        }

        FlightState tel = _main.Drone.CurrentTelemetry;
        _v3HighGroundEffect = tel.GroundEffectFactor;
        if (MathF.Abs(_v3HighGroundEffect - 1.0f) > 0.01f)
        {
            Fail($"Check 13 FAILED: Expected GroundEffectFactor ~= 1.0 at Y=18m altitude, got {_v3HighGroundEffect:F3} (alt={_main.Drone.CachedAltitudeAboveSurface:F3}m).");
            return;
        }

        _v3OutdoorWindSpeed = tel.AmbientWindWorld.Length();
        if (_v3OutdoorWindSpeed < 2.0f)
        {
            Fail($"Check 13 FAILED: Expected strong Gusty outdoor wind (>= 2.0 m/s), got {_v3OutdoorWindSpeed:F2} m/s (shelter={_main.Drone.CachedShelterFactor:F2}).");
            return;
        }

        // Move drone inside the Mega-Factory under the solid Bay 2 roof deck (-2, 8.0, -33; roof at Y~21.1m -> 13.1m < 18m ray)
        _main.Drone.ResetToSpawn(new Transform3D(Basis.Identity, new Vector3(-2f, 8.0f, -33f)));
        _mainTickCounter = 0;
        _phase = TestPhase.VerifyV3ShelteredIndoorWind;
    }

    private void RunVerifyV3ShelteredIndoorWindPhase()
    {
        if (_main is null)
        {
            return;
        }

        _mainTickCounter++;
        if (_mainTickCounter < 24)
        {
            return;
        }

        FlightState tel = _main.Drone.CurrentTelemetry;
        float indoorWindSpeed = tel.AmbientWindWorld.Length();
        float shelterFactor = _main.Drone.CachedShelterFactor;

        if (shelterFactor < 0.5f || indoorWindSpeed >= _v3OutdoorWindSpeed * 0.55f)
        {
            Fail($"Check 13 FAILED: Expected Mega-Factory roof to shelter Gusty wind (shelter={shelterFactor:F2}, indoor={indoorWindSpeed:F2} m/s vs outdoor={_v3OutdoorWindSpeed:F2} m/s).");
            return;
        }

        GD.Print($"[PASS] Check 13: V3 GroundEffect (floor={_v3LowGroundEffect:F3}x vs alt={_v3HighGroundEffect:F3}x), Gusty Wind Shelter (outdoor={_v3OutdoorWindSpeed:F2} m/s vs Mega-Factory indoor={indoorWindSpeed:F2} m/s, shelter={shelterFactor:F2}), BandoHorizonRing (shadowless), {_v3OccluderCount} OccluderInstance3Ds, realistic_sky.gdshader, and FSR 1.0 (100%/80%/67%) verified.");

        // Check 14: High-speed 45 m/s (162 km/h) wall anti-tunneling verification against thin trimesh wall
        BeginCheck14HighSpeedWallAntiTunneling(_main);
    }

    private void BeginCheck14HighSpeedWallAntiTunneling(MainController main)
    {
        main.ApplyWindPreset(WindPreset.Calm);
        main.Drone.DamageEnabled = false;

        _wallTestRoot = new Node3D
        {
            Name = "Check14HighSpeedTestWall",
            Position = new Vector3(0f, 5.0f, -5.0f),
        };

        var wallMesh = new MeshInstance3D
        {
            Name = "WallMesh",
            Mesh = new BoxMesh { Size = new Vector3(16f, 10f, 0.15f) },
        };
        _wallTestRoot.AddChild(wallMesh);
        wallMesh.CreateTrimeshCollision();

        var wallPhysMat = new PhysicsMaterial
        {
            Friction = 0.70f,
            Bounce = 0.20f,
        };
        foreach (Node child in wallMesh.GetChildren())
        {
            if (child is not StaticBody3D body)
            {
                continue;
            }

            body.CollisionLayer = 1;
            body.CollisionMask = 1;
            body.PhysicsMaterialOverride = wallPhysMat;
            foreach (Node shapeChild in body.GetChildren())
            {
                if (shapeChild is CollisionShape3D { Shape: ConcavePolygonShape3D concave })
                {
                    concave.BackfaceCollision = true;
                    concave.Margin = 0.02f;
                }
            }
        }

        main.AddChild(_wallTestRoot);

        _wallTestTickCounter = 0;
        _wallTestImpactCount = 0;
        _wallTestMinZ = float.PositiveInfinity;
        _wallTestLaunched = false;

        main.Drone.ImpactOccurred += OnWallTestImpact;
        main.Drone.ResetToSpawn(new Transform3D(Basis.Identity, new Vector3(0f, 5.0f, -1.5f)));
        main.Drone.InputBridge.SetSyntheticOverride(new StickCommand(Throttle: 0f, ArmSwitch: true));
        _phase = TestPhase.VerifyHighSpeedWallAntiTunneling;
    }

    private void OnWallTestImpact(float impulseNs, Vector3 localHitPoint)
    {
        _wallTestImpactCount++;
    }

    private void RunVerifyHighSpeedWallAntiTunnelingPhase()
    {
        if (_main is null)
        {
            return;
        }

        if (!_wallTestLaunched)
        {
            _wallTestLaunched = true;
            Transform3D launchTf = new(Basis.Identity, new Vector3(0f, 5.0f, -1.5f));
            Vector3 launchVel = new(0f, 0f, -45.0f);

            _main.Drone.ResetToSpawn(launchTf);
            _main.Drone.LinearVelocity = launchVel;
            Rid bodyRid = _main.Drone.GetRid();
            if (bodyRid.IsValid)
            {
                PhysicsServer3D.BodySetState(bodyRid, PhysicsServer3D.BodyState.LinearVelocity, launchVel);
            }

            _main.Drone.InputBridge.SetSyntheticOverride(new StickCommand(
                Throttle: 0.70f,
                Roll: 0f,
                Pitch: -1.0f,
                Yaw: 0f,
                ArmSwitch: true,
                RequestedFlightMode: FlightMode.Angle));

            _wallTestTickCounter = 0;
            return;
        }

        _wallTestTickCounter++;
        float currZ = _main.Drone.GlobalPosition.Z;
        _wallTestMinZ = MathF.Min(_wallTestMinZ, currZ);

        if (currZ <= -5.0f)
        {
            float velZ = _main.Drone.LinearVelocity.Z;
            CleanupCheck14WallTest();
            Fail($"Check 14 FAILED: Drone tunneled behind thin trimesh wall at Z=-5.0m on tick {_wallTestTickCounter} (Z={currZ:F3}m, velZ={velZ:F2} m/s).");
            return;
        }

        if (_wallTestTickCounter < 40)
        {
            return;
        }

        float finalVelZ = _main.Drone.LinearVelocity.Z;
        int impacts = _wallTestImpactCount;
        float minZ = _wallTestMinZ;

        CleanupCheck14WallTest();

        if (impacts <= 0)
        {
            Fail($"Check 14 FAILED: Expected at least 1 impact against test wall at Z=-5.0m, got 0 (minZ={minZ:F3}m, finalVelZ={finalVelZ:F2} m/s).");
            return;
        }

        if (finalVelZ < -2.0f)
        {
            Fail($"Check 14 FAILED: Expected drone velocity to reverse/rebound (velZ >= -2.0 m/s), got {finalVelZ:F2} m/s (minZ={minZ:F3}m, impacts={impacts}).");
            return;
        }

        // Restore defaults cleanly before Check 15
        _main.Drone.InputBridge.SetSyntheticOverride(null);
        _main.ApplyWindPreset(WindPreset.LightBreeze);

        GD.Print($"[PASS] Check 14: High-speed 45 m/s (162 km/h) wall anti-tunneling verified over 40 ticks (minZ={minZ:F3}m > -5.000m, impacts={impacts}, finalVelZ={finalVelZ:F2} m/s).");

        // Check 15: Modular 3D drone assembly across all 4 stock presets + custom mixed build + real FPV audio stems
        BeginCheck15ModularDroneAndRealAudio(_main);
    }

    private void BeginCheck15ModularDroneAndRealAudio(MainController main)
    {
        DroneRig drone = main.Drone;

        // 1. Verify all real FPV WAV audio stems loaded cleanly in Godot
        if (!drone.AudioEngine.UsingRealFpvSamples)
        {
            Fail("Check 15 FAILED: PropAudioEngine.UsingRealFpvSamples is false — expected all 7 real FPV WAV stems to load cleanly.");
            return;
        }

        // 2. Hot-swap all 4 stock presets and verify modular assembly, 4/4 props, mass, and distinct airframe acoustics
        QuadParameters[] stockPresets =
        [
            DronePresetCatalog.Freestyle5In6S,
            DronePresetCatalog.Race5In6S,
            DronePresetCatalog.Cinewhoop35In4S,
            DronePresetCatalog.LongRange7In6S,
        ];

        foreach (QuadParameters preset in stockPresets)
        {
            drone.ApplyPreset(preset);

            if (!drone.IsUsingModularAssembly || drone.AssembledComponentCount < 12)
            {
                Fail($"Check 15 FAILED: Stock preset '{preset.Id}' not using full modular assembly (modular={drone.IsUsingModularAssembly}, parts={drone.AssembledComponentCount}).");
                return;
            }

            if (drone.FoundPropCount != 4)
            {
                Fail($"Check 15 FAILED: Stock preset '{preset.Id}' expected 4/4 Prop_* nodes, got {drone.FoundPropCount}.");
                return;
            }

            if (MathF.Abs(drone.Mass - preset.EffectiveMassKg) > 1e-4f)
            {
                Fail($"Check 15 FAILED: Stock preset '{preset.Id}' mass mismatch ({drone.Mass:F4} vs {preset.EffectiveMassKg:F4}).");
                return;
            }

            float pitchScale = drone.AudioEngine.AirframePitchScale;
            if (string.Equals(preset.Id, DronePresetCatalog.Freestyle5In6SId, StringComparison.Ordinal))
            {
                _check15FreestylePitch = pitchScale;
            }
            else if (string.Equals(preset.Id, DronePresetCatalog.Race5In6SId, StringComparison.Ordinal))
            {
                _check15RacePitch = pitchScale;
            }
            else if (string.Equals(preset.Id, DronePresetCatalog.Cinewhoop35In4SId, StringComparison.Ordinal))
            {
                _check15CinePitch = pitchScale;
            }
            else if (string.Equals(preset.Id, DronePresetCatalog.LongRange7In6SId, StringComparison.Ordinal))
            {
                _check15LongRangePitch = pitchScale;
            }
        }

        if (!(_check15CinePitch > _check15RacePitch
            && _check15RacePitch > _check15FreestylePitch
            && _check15FreestylePitch > _check15LongRangePitch))
        {
            Fail($"Check 15 FAILED: Expected distinct AirframePitchScale ordering Cinewhoop > Race > Freestyle > LongRange, got Cine={_check15CinePitch:F3}, Race={_check15RacePitch:F3}, Freestyle={_check15FreestylePitch:F3}, LongRange={_check15LongRangePitch:F3}.");
            return;
        }

        // 3. Build a custom mixed modular drone via DroneBuildAssembler and verify assembly + 20-tick live flight
        var customSpec = new DroneBuildSpec
        {
            FrameId = DroneComponentCatalog.FrameFreestyle5InId,
            StackId = DroneComponentCatalog.StackH765ARaceId,
            MotorId = DroneComponentCatalog.Motor22072450KvId,
            PropId = DroneComponentCatalog.Prop51493BRaceId,
            BatteryId = DroneComponentCatalog.Battery6S1100Id,
            CameraVtxId = DroneComponentCatalog.CamHdActionId,
        };

        QuadParameters customQuad = DroneBuildAssembler.ApplyBuildToQuad(DronePresetCatalog.Freestyle5In6S, customSpec);
        drone.ApplyPreset(customQuad);

        if (!drone.IsUsingModularAssembly || drone.AssembledComponentCount < 12)
        {
            Fail($"Check 15 FAILED: Custom modular build failed to assemble (modular={drone.IsUsingModularAssembly}, parts={drone.AssembledComponentCount}).");
            return;
        }

        if (drone.FoundPropCount != 4)
        {
            Fail($"Check 15 FAILED: Custom modular build expected 4/4 Prop_* nodes, got {drone.FoundPropCount}.");
            return;
        }

        if (MathF.Abs(drone.Mass - customQuad.EffectiveMassKg) > 1e-4f)
        {
            Fail($"Check 15 FAILED: Custom modular build mass mismatch (drone={drone.Mass:F4} kg vs spec={customQuad.EffectiveMassKg:F4} kg).");
            return;
        }

        _check15CustomMassKg = customQuad.EffectiveMassKg;

        for (int i = 0; i < 4; i++)
        {
            Node3D? propNode = drone.PropNodes[i];
            if (propNode is null || !GodotObject.IsInstanceValid(propNode))
            {
                Fail($"Check 15 FAILED: Custom modular build PropNodes[{i}] is null or invalid.");
                return;
            }

            _check15InitialPropBases[i] = propNode.Basis;
            _check15PropRotated[i] = false;
        }

        main.ApplyWindPreset(WindPreset.Calm);
        drone.DamageEnabled = false;
        drone.ResetToSpawn(new Transform3D(Basis.Identity, new Vector3(0f, 6.0f, 16.0f)));
        drone.InputBridge.SetSyntheticOverride(new StickCommand(
            Throttle: 0.55f,
            Roll: 0f,
            Pitch: 0f,
            Yaw: 0f,
            ArmSwitch: true,
            RequestedFlightMode: FlightMode.Angle));

        _check15TickCounter = 0;
        _phase = TestPhase.VerifyModularDroneAndRealAudio;
    }

    private void RunVerifyModularDroneAndRealAudioPhase()
    {
        if (_main is null)
        {
            return;
        }

        DroneRig drone = _main.Drone;
        _check15TickCounter++;

        if (!float.IsFinite(drone.GlobalPosition.X)
            || !float.IsFinite(drone.GlobalPosition.Y)
            || !float.IsFinite(drone.GlobalPosition.Z)
            || !float.IsFinite(drone.LinearVelocity.LengthSquared())
            || !float.IsFinite(drone.AngularVelocity.LengthSquared()))
        {
            Fail($"Check 15 FAILED: Non-finite pose or velocity on custom modular flight tick {_check15TickCounter}.");
            return;
        }

        for (int i = 0; i < 4; i++)
        {
            Node3D? propNode = drone.PropNodes[i];
            if (propNode is not null && GodotObject.IsInstanceValid(propNode))
            {
                if (propNode.Basis.X.DistanceTo(_check15InitialPropBases[i].X) > 1e-3f)
                {
                    _check15PropRotated[i] = true;
                }
            }
        }

        if (_check15TickCounter < 20)
        {
            return;
        }

        FlightState tel = drone.CurrentTelemetry;
        for (int i = 0; i < 4; i++)
        {
            if (!float.IsFinite(tel.MotorRpms[i]) || tel.MotorRpms[i] < 2000f)
            {
                Fail($"Check 15 FAILED: Custom modular build motor {i} RPM too low after 20 ticks ({tel.MotorRpms[i]:F1}).");
                return;
            }

            if (!_check15PropRotated[i])
            {
                Fail($"Check 15 FAILED: Custom modular build PropNodes[{i}] did not visibly rotate during 20 flight ticks.");
                return;
            }
        }

        if (drone.GlobalBasis.Y.Y < 0.85f)
        {
            Fail($"Check 15 FAILED: Custom modular build unstable during 20-tick Angle hover (up.Y={drone.GlobalBasis.Y.Y:F3}).");
            return;
        }

        // Restore canonical Freestyle5In6S stock preset & defaults cleanly
        drone.InputBridge.SetSyntheticOverride(null);
        drone.ApplyPreset(DronePresetCatalog.Freestyle5In6S);
        _main.ApplyWindPreset(WindPreset.LightBreeze);
        _main.ReturnToMainMenu();

        GD.Print(
            $"[PASS] Check 15: Modular 3D assembly verified across all 4 stock presets (4/4 props, 12 parts, " +
            $"AirframePitchScale Cine={_check15CinePitch:F3} > Race={_check15RacePitch:F3} > Freestyle={_check15FreestylePitch:F3} > LongRange={_check15LongRangePitch:F3}), " +
            $"custom mixed build ({_check15CustomMassKg:F3} kg) flew 20 stable ticks with all 4 props spinning, and PropAudioEngine.UsingRealFpvSamples==true.");

        _main.QueueFree();
        _main = null;
        GetTree().Paused = false;
        _phase = TestPhase.Done;
        GD.Print("ALL HEADLESS SIM TESTS PASSED");
        GetTree().Quit(0);
    }

    private void CleanupCheck14WallTest()
    {
        if (_main is not null && GodotObject.IsInstanceValid(_main))
        {
            _main.Drone.ImpactOccurred -= OnWallTestImpact;
        }

        if (_wallTestRoot is not null && GodotObject.IsInstanceValid(_wallTestRoot))
        {
            _wallTestRoot.QueueFree();
        }

        _wallTestRoot = null;
    }

    private static void CountHorizonMeshes(Node root, ref int meshCount, ref int shadowCasters)
    {
        if (root is MeshInstance3D mi && mi.Mesh is not null)
        {
            meshCount++;
            if (mi.CastShadow != GeometryInstance3D.ShadowCastingSetting.Off)
            {
                shadowCasters++;
            }
        }

        foreach (Node child in root.GetChildren())
        {
            CountHorizonMeshes(child, ref meshCount, ref shadowCasters);
        }
    }

    private static int CountNodesOfType<T>(Node root) where T : Node
    {
        int count = root is T ? 1 : 0;
        foreach (Node child in root.GetChildren())
        {
            count += CountNodesOfType<T>(child);
        }

        return count;
    }

    private bool RunCheck10AtmosphereAndVtxOcclusion(MainController main)
    {
        AtmosphereController? atmo = main.Atmosphere;
        if (atmo is null)
        {
            Fail("Check 10 FAILED: AtmosphereController missing from BandoFactory.tscn.");
            return false;
        }

        if (atmo.DiscoveredReflectionProbeCount < 2 || atmo.DiscoveredNightLightCount < 4)
        {
            Fail($"Check 10 FAILED: Expected >=2 ReflectionProbes and >=4 NightLights, got probes={atmo.DiscoveredReflectionProbeCount}, nightLights={atmo.DiscoveredNightLightCount}.");
            return false;
        }

        // 1. Cycle all 4 GraphicsQualityPreset tiers (Low, Medium, High, Ultra)
        main.ApplyGraphicsPreset(GraphicsQualityPreset.Low);
        if (main.WorldEnv?.Environment is null
            || main.WorldEnv.Environment.SsrEnabled
            || main.WorldEnv.Environment.SsaoEnabled
            || main.WorldEnv.Environment.VolumetricFogEnabled
            || main.WorldEnv.Environment.SdfgiEnabled)
        {
            Fail("Check 10 FAILED: Low quality tier did not disable SSR/SSAO/VolumetricFog/SDFGI.");
            return false;
        }

        main.ApplyGraphicsPreset(GraphicsQualityPreset.Medium);
        if (main.WorldEnv.Environment.SsrEnabled
            || !main.WorldEnv.Environment.SsaoEnabled
            || main.WorldEnv.Environment.VolumetricFogEnabled
            || main.WorldEnv.Environment.SdfgiEnabled)
        {
            Fail("Check 10 FAILED: Medium quality tier flags unexpected.");
            return false;
        }

        main.ApplyGraphicsPreset(GraphicsQualityPreset.High);
        if (!main.WorldEnv.Environment.SsrEnabled
            || !main.WorldEnv.Environment.SsaoEnabled
            || !main.WorldEnv.Environment.VolumetricFogEnabled
            || main.WorldEnv.Environment.SdfgiEnabled)
        {
            Fail("Check 10 FAILED: High quality tier did not enable SSR/SSAO/VolumetricFog (with SDFGI off).");
            return false;
        }

        main.ApplyGraphicsPreset(GraphicsQualityPreset.Ultra);
        if (!main.WorldEnv.Environment.SsrEnabled
            || !main.WorldEnv.Environment.SsaoEnabled
            || !main.WorldEnv.Environment.VolumetricFogEnabled
            || !main.WorldEnv.Environment.SdfgiEnabled)
        {
            Fail("Check 10 FAILED: Ultra quality tier did not enable SSR/SSAO/VolumetricFog/SDFGI.");
            return false;
        }

        // 2. Cycle all 3 TimeOfDayPreset modes (GoldenHour, OvercastWet, NightNeon)
        main.ApplyGraphicsPreset(GraphicsQualityPreset.High);
        main.ApplyTimeOfDay(TimeOfDayPreset.GoldenHour);
        if (atmo.NightLightsEnabled || atmo.ActivePuddleWetness < 0.4f)
        {
            Fail($"Check 10 FAILED: GoldenHour state invalid (nightLights={atmo.NightLightsEnabled}, wetness={atmo.ActivePuddleWetness:F2}).");
            return false;
        }

        main.ApplyTimeOfDay(TimeOfDayPreset.OvercastWet);
        if (atmo.NightLightsEnabled || atmo.ActivePuddleWetness < 0.85f)
        {
            Fail($"Check 10 FAILED: OvercastWet state invalid (nightLights={atmo.NightLightsEnabled}, wetness={atmo.ActivePuddleWetness:F2}).");
            return false;
        }

        main.ApplyTimeOfDay(TimeOfDayPreset.NightNeon);
        if (!atmo.NightLightsEnabled)
        {
            Fail("Check 10 FAILED: NightNeon did not enable NightLights.");
            return false;
        }

        main.ApplyTimeOfDay(TimeOfDayPreset.GoldenHour);

        // 3. 3D Concrete Wall VTX Occlusion RSSI drop + Clean zero-static + Analog 4:3 OSD safe-margin + ResetToSpawn 99% restore
        main.StartFreestyle();
        main.ApplyVideoSettings(VideoFeedMode.AnalogVtx, 1.0f);

        if (main.Osd.VideoMode != VideoFeedMode.AnalogVtx
            || !main.Osd.GoggleMaskEnabled
            || main.Osd.SafeMarginLeft < 100f)
        {
            Fail($"Check 10 FAILED: Expected Analog 4:3 OSD safe margin >= 100px, got mode={main.Osd.VideoMode}, mask={main.Osd.GoggleMaskEnabled}, marginL={main.Osd.SafeMarginLeft:F1}px.");
            return false;
        }

        main.ApplyVideoSettings(VideoFeedMode.DigitalHd, 1.0f);
        if (main.Osd.VideoMode != VideoFeedMode.DigitalHd || main.Osd.SafeMarginLeft > 22f)
        {
            Fail($"Check 10 FAILED: Expected DigitalHd full 16:9 OSD margin <= 22px, got mode={main.Osd.VideoMode}, marginL={main.Osd.SafeMarginLeft:F1}px.");
            return false;
        }

        main.ApplyVideoSettings(VideoFeedMode.AnalogVtx, 1.0f);

        DroneRig drone = main.Drone;
        Transform3D spawnTf = main.RaceManager.GetSpawnTransform();
        drone.ResetToSpawn(spawnTf);

        // Clear line-of-sight on Launchpad
        VtxSignalState clearSig = drone.RefreshVtxSignalNow(0.05f);
        if (drone.LastVtxOccluderCount != 0 || clearSig.RssiPercent < 92f)
        {
            Fail($"Check 10 FAILED: Clear LOS on launchpad expected 0 occluders & RSSI >= 92%, got occ={drone.LastVtxOccluderCount}, rssi={clearSig.RssiPercent:F1}%.");
            return false;
        }

        // Move drone behind the solid Bando Factory Hall South concrete wall pier (X in [-15, -8], Z = -27.5)
        // PilotPosition is at (0, 2.03, 20); ray to (-16, 3.8, -42) crosses Z=-27.5 at X=-12.26, Y=3.39 (solid concrete!)
        drone.GlobalPosition = new Vector3(-16f, 3.8f, -42f);
        VtxSignalState occludedSig = clearSig;
        for (int s = 0; s < 12; s++)
        {
            occludedSig = drone.RefreshVtxSignalNow(0.05f);
        }

        int occludedHitCount = drone.LastVtxOccluderCount;
        if (occludedHitCount < 1 || occludedSig.RssiPercent >= clearSig.RssiPercent - 15f)
        {
            Fail($"Check 10 FAILED: Concrete wall occlusion expected >=1 occluder and RSSI drop >=15% (clear={clearSig.RssiPercent:F1}%, occluded={occludedSig.RssiPercent:F1}%, occ={occludedHitCount}).");
            return false;
        }

        if (occludedSig.StaticIntensity <= 0.10f)
        {
            Fail($"Check 10 FAILED: Expected elevated AnalogVtx static behind wall, got {occludedSig.StaticIntensity:F3}.");
            return false;
        }

        // Clean mode MUST output exact 0f static/glitch/chroma/breakout even while deeply occluded
        main.ApplyVideoSettings(VideoFeedMode.Clean, 1.0f);
        VtxSignalState cleanSig = drone.RefreshVtxSignalNow(0.05f);
        if (cleanSig.StaticIntensity != 0f
            || cleanSig.RollingGlitch != 0f
            || cleanSig.ChromaBleed != 0f
            || cleanSig.ImpactBreakout != 0f)
        {
            Fail($"Check 10 FAILED: Clean video mode must output zero analog artifacts, got static={cleanSig.StaticIntensity}, glitch={cleanSig.RollingGlitch}, chroma={cleanSig.ChromaBleed}, breakout={cleanSig.ImpactBreakout}.");
            return false;
        }

        // Restore AnalogVtx and call ResetToSpawn -> must restore 99% RSSI & 0 occluders immediately!
        main.ApplyVideoSettings(VideoFeedMode.AnalogVtx, 1.0f);
        drone.ResetToSpawn(spawnTf);
        if (drone.LastVtxOccluderCount != 0 || drone.CurrentVtxSignal.RssiPercent < 98.5f)
        {
            Fail($"Check 10 FAILED: ResetToSpawn did not restore 99% RSSI (occ={drone.LastVtxOccluderCount}, rssi={drone.CurrentVtxSignal.RssiPercent:F1}%).");
            return false;
        }

        GD.Print($"[PASS] Check 10: AtmosphereController (Low/Medium/High/Ultra + GoldenHour/OvercastWet/NightNeon, {atmo.DiscoveredReflectionProbeCount} probes, {atmo.DiscoveredNightLightCount} night lights) & 3D wall VTX occlusion (LOS={clearSig.RssiPercent:F1}% -> Wall={occludedSig.RssiPercent:F1}% [{occludedHitCount} occ], Clean=0 static, Reset={drone.CurrentVtxSignal.RssiPercent:F1}%) verified.");
        return true;
    }

    private bool RunCheck11StadiumAndTrackBuilder(MainController main)
    {
        // 1. Switch map to StadiumArena & verify Pausable world + AtmosphereController discovery
        main.ReturnToMainMenu();
        main.SwitchMap(MapId.StadiumArena);

        if (main.ActiveMap != MapId.StadiumArena || main.StadiumArena is null)
        {
            Fail("Check 11 FAILED: SwitchMap(MapId.StadiumArena) did not load StadiumArenaController.");
            return false;
        }

        if (main.StadiumArena.ProcessMode != ProcessModeEnum.Pausable)
        {
            Fail($"Check 11 FAILED: Expected StadiumArena.ProcessMode==Pausable, got {main.StadiumArena.ProcessMode}.");
            return false;
        }

        if (main.Atmosphere is null
            || main.Atmosphere.DiscoveredReflectionProbeCount < 1
            || main.Atmosphere.DiscoveredNightLightCount < 4)
        {
            Fail($"Check 11 FAILED: Stadium AtmosphereController expected >=1 probe and >=4 floodlights, got probes={main.Atmosphere?.DiscoveredReflectionProbeCount ?? 0}, nightLights={main.Atmosphere?.DiscoveredNightLightCount ?? 0}.");
            return false;
        }

        // Verify Stadium floor shader reacts to TimeOfDay (NightNeon enables floodlights & high wetness)
        main.ApplyTimeOfDay(TimeOfDayPreset.NightNeon);
        if (!main.Atmosphere.NightLightsEnabled)
        {
            Fail("Check 11 FAILED: NightNeon did not enable Stadium floodlights.");
            return false;
        }

        main.ApplyTimeOfDay(TimeOfDayPreset.GoldenHour);

        // 2. Enter TrackBuilder & verify Review Focus #4 input/camera/pause isolation
        main.EnterTrackBuilder();
        TrackBuilderController builder = main.TrackBuilder;

        if (main.CurrentState != GameScreenState.TrackBuilder
            || !GetTree().Paused
            || !main.Drone.InputBridge.IsFlightInputPaused
            || !builder.IsBuilderActive
            || !builder.EditorCamera.Current
            || main.Drone.CameraRig.ActiveCamera.Current
            || !main.TrackBuilderHud.Visible)
        {
            Fail($"Check 11 FAILED (Review Focus #4): TrackBuilder isolation invalid (state={main.CurrentState}, paused={GetTree().Paused}, inputPaused={main.Drone.InputBridge.IsFlightInputPaused}, editorCam={builder.EditorCamera.Current}, hudVisible={main.TrackBuilderHud.Visible}).");
            return false;
        }

        // 3. Verify < 2 gates guard (Review Focus #3) with 0 gates and 1 gate
        builder.ClearTrack();
        bool startedWithZero = main.StartStadiumCustomRace(RaceFormat.ThreeLapRace);
        if (startedWithZero
            || main.CurrentState != GameScreenState.TrackBuilder
            || !string.Equals(main.TrackBuilderHud.CurrentToastText, CustomTrackDefinition.InsufficientGatesErrorMessage, StringComparison.Ordinal))
        {
            Fail($"Check 11 FAILED (Review Focus #3): 0-gate race launch should block cleanly with notice, got started={startedWithZero}, state={main.CurrentState}, toast='{main.TrackBuilderHud.CurrentToastText}'.");
            return false;
        }

        PlacedTrackObject gate0 = builder.PlaceObject(TrackObjectType.StartFinishArch, new Vector3(-24f, 2.5f, 12f), yawDeg: 0f);
        bool startedWithOne = main.StartStadiumCustomRace(RaceFormat.ThreeLapRace);
        if (startedWithOne
            || main.CurrentState != GameScreenState.TrackBuilder
            || !string.Equals(main.TrackBuilderHud.CurrentToastText, CustomTrackDefinition.InsufficientGatesErrorMessage, StringComparison.Ordinal))
        {
            Fail($"Check 11 FAILED (Review Focus #3): 1-gate race launch should block cleanly with notice, got started={startedWithOne}, state={main.CurrentState}, toast='{main.TrackBuilderHud.CurrentToastText}'.");
            return false;
        }

        // 4. Place remaining 3 gates (total 4 gates: Arch, RaceGate, DiveGate, NeonRing) + 2 textured obstacles
        PlacedTrackObject gate1 = builder.PlaceObject(TrackObjectType.RaceGate, new Vector3(-24f, 3.0f, -14f), yawDeg: 0f);
        PlacedTrackObject gate2 = builder.PlaceObject(TrackObjectType.DiveGate, new Vector3(16f, 10.0f, -14f), yawDeg: -90f);
        PlacedTrackObject gate3 = builder.PlaceObject(TrackObjectType.NeonRing, new Vector3(16f, 3.5f, 16f), yawDeg: 180f);
        PlacedTrackObject blockObs = builder.PlaceObject(TrackObjectType.ConcreteBlock, new Vector3(0f, 0f, 0f), yawDeg: 30f, scale: 1.2f);
        PlacedTrackObject contObs = builder.PlaceObject(TrackObjectType.ShippingContainer, new Vector3(-6f, 0f, 24f), yawDeg: 15f);

        if (builder.PlacedGateCount != 4 || builder.CurrentTrack.Objects.Count != 6 || builder.SpawnedObjectCount != 6)
        {
            Fail($"Check 11 FAILED: Expected 4 gates / 6 objects / 6 spawned nodes, got gates={builder.PlacedGateCount}, objs={builder.CurrentTrack.Objects.Count}, nodes={builder.SpawnedObjectCount}.");
            return false;
        }

        // 5. Swap ground texture across all 5 GroundTextureId presets
        GroundTextureId[] allGrounds =
        [
            GroundTextureId.StadiumTurf,
            GroundTextureId.WetAsphalt,
            GroundTextureId.IndustrialConcrete,
            GroundTextureId.DirtTrack,
            GroundTextureId.DarkNeonGrid,
        ];
        foreach (GroundTextureId gTex in allGrounds)
        {
            builder.SetGroundTexture(gTex);
            if (main.StadiumArena.ActiveGroundTexture != gTex || builder.CurrentTrack.GroundTexture != gTex)
            {
                Fail($"Check 11 FAILED: Ground texture swap failed for {gTex} (arena={main.StadiumArena.ActiveGroundTexture}, track={builder.CurrentTrack.GroundTexture}).");
                return false;
            }
        }

        // 6. Paint object materials (NeonCyan on NeonRing, CarbonFiber on ConcreteBlock)
        if (!builder.SelectObject(gate3.InstanceId))
        {
            Fail("Check 11 FAILED: SelectObject failed for gate3.");
            return false;
        }

        builder.SetActiveMaterial(TrackMaterialId.NeonCyan, applyToSelected: true);

        if (!builder.SelectObject(blockObs.InstanceId))
        {
            Fail("Check 11 FAILED: SelectObject failed for blockObs.");
            return false;
        }

        builder.SetActiveMaterial(TrackMaterialId.CarbonFiber, applyToSelected: true);

        PlacedTrackObject? paintedRing = builder.CurrentTrack.Objects.Find(o => o.InstanceId == gate3.InstanceId);
        PlacedTrackObject? paintedBlock = builder.CurrentTrack.Objects.Find(o => o.InstanceId == blockObs.InstanceId);
        if (paintedRing?.Material != TrackMaterialId.NeonCyan || paintedBlock?.Material != TrackMaterialId.CarbonFiber)
        {
            Fail($"Check 11 FAILED: Material paint mismatch (ring={paintedRing?.Material}, block={paintedBlock?.Material}).");
            return false;
        }

        // 7. Undo & Redo verification
        if (!builder.Undo())
        {
            Fail("Check 11 FAILED: Undo() returned false.");
            return false;
        }

        PlacedTrackObject? blockAfterUndo = builder.CurrentTrack.Objects.Find(o => o.InstanceId == blockObs.InstanceId);
        if (blockAfterUndo?.Material == TrackMaterialId.CarbonFiber)
        {
            Fail("Check 11 FAILED: Undo did not revert CarbonFiber material paint.");
            return false;
        }

        if (!builder.Redo())
        {
            Fail("Check 11 FAILED: Redo() returned false.");
            return false;
        }

        PlacedTrackObject? blockAfterRedo = builder.CurrentTrack.Objects.Find(o => o.InstanceId == blockObs.InstanceId);
        if (blockAfterRedo?.Material != TrackMaterialId.CarbonFiber)
        {
            Fail("Check 11 FAILED: Redo did not restore CarbonFiber material paint.");
            return false;
        }

        // 8. Save & Reload JSON round-trip via CustomTrackStore (using isolated temp dir so user://tracks stays clean)
        string tempTrackDir = Path.Combine(Path.GetTempPath(), $"holy_fpv_v24_test_{Guid.NewGuid():N}");
        builder.SetTrackStoreDirectory(tempTrackDir);

        const string tempTrackId = "headless_verify_stadium_v24";
        CustomTrackDefinition saved = builder.SaveTrack("Headless Verify GP", tempTrackId);
        builder.ClearTrack();
        if (builder.CurrentTrack.Objects.Count != 0)
        {
            Fail("Check 11 FAILED: ClearTrack did not empty object list.");
            return false;
        }

        if (!builder.LoadTrack(saved.TrackId))
        {
            Fail($"Check 11 FAILED: LoadTrack('{saved.TrackId}') failed.");
            return false;
        }

        if (builder.CurrentTrack.Objects.Count != 6
            || builder.PlacedGateCount != 4
            || builder.CurrentTrack.GroundTexture != GroundTextureId.DarkNeonGrid)
        {
            Fail($"Check 11 FAILED: Reloaded track mismatch (objs={builder.CurrentTrack.Objects.Count}, gates={builder.PlacedGateCount}, ground={builder.CurrentTrack.GroundTexture}).");
            return false;
        }

        // Clean up temporary test JSON file & directory and restore default user://tracks store
        builder.DeleteSavedTrack(tempTrackId);
        if (Directory.Exists(tempTrackDir))
        {
            Directory.Delete(tempTrackDir, recursive: true);
        }

        builder.SetTrackStoreDirectory(ProjectSettings.GlobalizePath("user://tracks"));

        // Suppress unused-variable warnings on gate0/gate1/gate2/contObs while checking presence
        if (builder.CurrentTrack.Objects.Find(o => o.InstanceId == gate0.InstanceId) is null
            || builder.CurrentTrack.Objects.Find(o => o.InstanceId == gate1.InstanceId) is null
            || builder.CurrentTrack.Objects.Find(o => o.InstanceId == gate2.InstanceId) is null
            || builder.CurrentTrack.Objects.Find(o => o.InstanceId == contObs.InstanceId) is null)
        {
            Fail("Check 11 FAILED: Reloaded track missing expected placed instance IDs.");
            return false;
        }

        // 9. Launch RACE THIS TRACK and verify RaceCourseManager activates all 4 custom gates + unpauses flight!
        bool raceStarted = main.StartStadiumCustomRace(RaceFormat.ThreeLapRace);
        if (!raceStarted
            || main.CurrentState != GameScreenState.FlyingTimeTrial
            || GetTree().Paused
            || main.Drone.InputBridge.IsFlightInputPaused
            || main.TrackBuilderHud.Visible
            || builder.EditorCamera.Current
            || !main.Drone.CameraRig.ActiveCamera.Current)
        {
            Fail($"Check 11 FAILED: StartStadiumCustomRace transition invalid (started={raceStarted}, state={main.CurrentState}, paused={GetTree().Paused}, hud={main.TrackBuilderHud.Visible}, droneCam={main.Drone.CameraRig.ActiveCamera.Current}).");
            return false;
        }

        if (main.RaceManager.Course.Gates.Count != 4
            || main.RaceManager.GateVisuals.Count != 4
            || main.RaceManager.Session.State != RaceState.Countdown
            || !main.RaceManager.GatesVisible)
        {
            Fail($"Check 11 FAILED: RaceCourseManager custom course invalid (gates={main.RaceManager.Course.Gates.Count}, visuals={main.RaceManager.GateVisuals.Count}, state={main.RaceManager.Session.State}).");
            return false;
        }

        foreach (GateVisual gv in main.RaceManager.GateVisuals)
        {
            if (gv.LedSurfaceCount <= 0)
            {
                Fail($"Check 11 FAILED: Custom gate '{gv.Name}' failed to bind GateLedMaterial.");
                return false;
            }
        }

        // 10. Regression check: ReturnToMainMenu -> edit gates in TrackBuilder -> StartTimeTrial(RollingHotlap)
        //     MUST recompile edited gate count (5 gates) & suppress builder gate duplicates (zero z-fighting)!
        main.ReturnToMainMenu();
        main.EnterTrackBuilder();
        if (main.RaceManager.HasLoadedCourse || main.RaceManager.GateVisuals.Count != 0)
        {
            Fail($"Check 11 FAILED: EnterTrackBuilder did not clear previous RaceCourseManager course (hasLoaded={main.RaceManager.HasLoadedCourse}, visuals={main.RaceManager.GateVisuals.Count}).");
            return false;
        }

        builder.PlaceObject(TrackObjectType.RaceGate, new Vector3(0f, 3.5f, 28f), yawDeg: 90f);
        main.ReturnToMainMenu();
        main.StartTimeTrial(RaceFormat.RollingHotlap);
        if (main.CurrentState != GameScreenState.FlyingTimeTrial
            || !builder.AreRaceGatesSuppressed
            || main.RaceManager.Course.Gates.Count != 5
            || main.RaceManager.GateVisuals.Count != 5)
        {
            Fail($"Check 11 FAILED (Double-gate/stale course regression): Expected 5 edited gates with builder gates suppressed, got state={main.CurrentState}, suppressed={builder.AreRaceGatesSuppressed}, gates={main.RaceManager.Course.Gates.Count}, visuals={main.RaceManager.GateVisuals.Count}.");
            return false;
        }

        GD.Print("[PASS] Check 11: StadiumArena + TrackBuilder (4 custom gates + 2 obstacles, all 5 ground textures, NeonCyan/CarbonFiber paint, Undo/Redo, Save/Load JSON, <2-gate guard, live custom-track RaceCourseManager launch, and edit->MainMenu->RollingHotlap recompile + gate suppression) verified.");
        return true;
    }

    private bool RunCheck12ReturnToBandoAndFocusIsolation(MainController main)
    {
        // Switch back to BandoFactory & verify 14-gate course + Pausable world restored cleanly
        main.ReturnToMainMenu();
        main.SwitchMap(MapId.BandoFactory);

        if (main.ActiveMap != MapId.BandoFactory
            || main.StadiumArena is not null
            || main.RaceManager.Course.Gates.Count != 14
            || main.RaceManager.GateVisuals.Count != 14)
        {
            Fail($"Check 12 FAILED: Return to BandoFactory invalid (map={main.ActiveMap}, gates={main.RaceManager.Course.Gates.Count}, visuals={main.RaceManager.GateVisuals.Count}).");
            return false;
        }

        Node3D? bandoNode = main.GetNodeOrNull<Node3D>("BandoFactory");
        if (bandoNode is null || bandoNode.ProcessMode != ProcessModeEnum.Pausable)
        {
            Fail($"Check 12 FAILED: Restored BandoFactory ProcessMode expected Pausable, got {bandoNode?.ProcessMode}.");
            return false;
        }

        // Verify Focus / Pause / Resume isolation after map round-trip (Review Focus #4)
        main.StartFreestyle();
        if (main.CurrentState != GameScreenState.FlyingFreestyle
            || GetTree().Paused
            || main.Drone.InputBridge.IsFlightInputPaused
            || !main.Drone.CameraRig.ActiveCamera.Current)
        {
            Fail("Check 12 FAILED: BandoFactory StartFreestyle after Stadium round-trip failed.");
            return false;
        }

        main.Drone.InputBridge.KbmMapper.Update(
            false, false, false, false, false, false,
            mouseDeltaX: 120f, mouseDeltaY: -95f, dt: 1f / 60f);

        // ApplicationFocusOut MUST pause & zero KBM stick
        main._Notification((int)Node.NotificationApplicationFocusOut);
        if (main.CurrentState != GameScreenState.Paused
            || !GetTree().Paused
            || !main.Drone.InputBridge.IsFlightInputPaused)
        {
            Fail("Check 12 FAILED (Review Focus #4): ApplicationFocusOut did not pause Bando flight after Stadium switch.");
            return false;
        }

        StickCommand zeroAfterFocusOut = main.Drone.InputBridge.KbmMapper.Update(
            false, false, false, false, false, false,
            mouseDeltaX: 0f, mouseDeltaY: 0f, dt: 1f / 60f);
        if (zeroAfterFocusOut.Roll != 0f || zeroAfterFocusOut.Pitch != 0f)
        {
            Fail($"Check 12 FAILED (Review Focus #4): KBM stick not zeroed on FocusOut (roll={zeroAfterFocusOut.Roll}, pitch={zeroAfterFocusOut.Pitch}).");
            return false;
        }

        main.ResumeFlight();
        if (main.CurrentState != GameScreenState.FlyingFreestyle
            || GetTree().Paused
            || main.Drone.InputBridge.IsFlightInputPaused)
        {
            Fail("Check 12 FAILED (Review Focus #4): ResumeFlight after FocusOut failed.");
            return false;
        }

        main.ReturnToMainMenu();
        if (main.CurrentState != GameScreenState.MainMenu
            || !GetTree().Paused
            || !main.Drone.InputBridge.IsFlightInputPaused)
        {
            Fail("Check 12 FAILED (Review Focus #4): Final ReturnToMainMenu isolation invalid.");
            return false;
        }

        GD.Print("[PASS] Check 12: Switched back to BandoFactory (14 gates restored) and verified complete Focus/Pause/Resume & KBM stick-zeroing isolation (Review Focus #4).");
        return true;
    }

    private void Fail(string reason)
    {
        _phase = TestPhase.Done;
        GD.PrintErr($"[FAIL] {reason}");
        GD.PrintErr("HEADLESS SIM TESTS FAILED");
        GetTree().Quit(1);
    }
}
