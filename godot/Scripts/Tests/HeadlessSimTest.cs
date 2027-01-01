using System;
using Godot;
using HolyFpv.Core.Input;
using HolyFpv.Core.Physics;
using HolyFpv.Core.Presets;
using HolyFpv.Core.Race;
using HolyFpv.Godot.Camera;
using HolyFpv.Godot.Race;
using HolyFpv.Godot.Simulation;

namespace HolyFpv.Godot.Tests;

/// <summary>
/// Headless 240 Hz Godot integration test exercising DroneRig (480 Hz substepping),
/// GodotInputBridge, FpvCameraRig, PropAudioEngine, preset hot-swapping, collision damage + repair,
/// and RaceCourseManager Gate 0 flight.
/// </summary>
public partial class HeadlessSimTest : Node3D
{
    private const string MapScenePath = "res://Scenes/Maps/BandoFactory.tscn";
    private const string DroneScenePath = "res://Scenes/Drone/DroneRig.tscn";

    private enum TestPhase
    {
        Warmup,
        Climb,
        AcroFlip,
        VerifyReset,
        HotSwapDamageAndCamera,
        FlyThroughGate0,
        Done,
    }

    private Node3D? _mapInstance;
    private RaceCourseManager? _raceManager;
    private DroneRig? _drone;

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

    public override void _Ready()
    {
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
        if (_phase == TestPhase.Done || _drone is null || _raceManager is null)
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
            _phase = TestPhase.Done;
            GD.Print("ALL HEADLESS SIM TESTS PASSED");
            GetTree().Quit(0);
            return;
        }

        if (_phaseElapsedSec > 2.5f)
        {
            Fail($"Check 8 FAILED: Drone did not cross Gate 0 within 2.5s (pos={currPos}, vel={_drone.LinearVelocity}, next={_raceManager.Session.NextGateIndex}).");
        }
    }

    private void Fail(string reason)
    {
        _phase = TestPhase.Done;
        GD.PrintErr($"[FAIL] {reason}");
        GD.PrintErr("HEADLESS SIM TESTS FAILED");
        GetTree().Quit(1);
    }
}
