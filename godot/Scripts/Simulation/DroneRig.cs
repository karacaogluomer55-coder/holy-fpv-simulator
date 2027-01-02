using System;
using System.Collections.Generic;
using Godot;
using HolyFpv.Core.Components;
using HolyFpv.Core.Input;
using HolyFpv.Core.Physics;
using HolyFpv.Core.Presets;
using HolyFpv.Core.Video;
using HolyFpv.Godot.Audio;
using HolyFpv.Godot.Camera;
using HolyFpv.Godot.Input;
using NumQuat = System.Numerics.Quaternion;
using NumVec3 = System.Numerics.Vector3;

namespace HolyFpv.Godot.Simulation;

/// <summary>
/// Godot <see cref="RigidBody3D"/> quadcopter rig driving the 480 Hz substepped
/// <see cref="QuadPhysicsStepper"/> at Godot's 240 Hz physics tick rate (2 substeps/tick),
/// with preset hot-swapping, per-arm collision damage + sparks, ground-effect propwash dust,
/// 3D raycast-occluded 5.8 GHz VTX signal modeling, prop animation,
/// <see cref="FpvCameraRig"/>, <see cref="GodotInputBridge"/>, and <see cref="PropAudioEngine"/>.
/// </summary>
public partial class DroneRig : RigidBody3D
{
    [Signal]
    public delegate void DroneResetEventHandler();

    [Signal]
    public delegate void ImpactOccurredEventHandler(float impulseNs, Vector3 localHitPoint);

    [Signal]
    public delegate void PresetAppliedEventHandler(string presetId);

    private const string FreestyleModelPath = "res://Assets/Models/drone_freestyle_5in.glb";
    private const string RaceModelPath = "res://Assets/Models/drone_race_5in.glb";
    private const string CinewhoopModelPath = "res://Assets/Models/drone_cinewhoop_35in.glb";

    private const float ImpactAudioCooldownSec = 0.06f;
    private const float ImpactSparkThresholdNs = 1.5f;
    private const float ImpactAudioThresholdNs = 0.5f;
    private const float DefaultRestitution = 0.22f;
    private const float DefaultFriction = 0.65f;

    private const int VtxRaycastTickInterval = 8; // ~30 Hz at 240 Hz physics
    private const int GroundRaycastTickInterval = 6; // ~40 Hz at 240 Hz physics
    private const int ShelterRaycastTickInterval = 16; // ~15 Hz at 240 Hz physics
    private const int VtxMaxOccluders = 4;
    private const float VtxOccluderStepPastM = 0.85f;
    private const float PropwashMaxAltitudeM = 2.2f;
    private const float PropwashMinThrottle = 0.20f;
    private const float ShelterRaycastHeightM = 18.0f;
    private const float IndoorShelterFactor = 0.90f;
    private const float ShelterSmoothTauSec = 0.25f;

    private const float SweepMinSpeedSq = 100.0f; // > 10 m/s (at <=10 m/s, 240 Hz step <=4.1 cm < half 11 cm collider)
    private const float SweepLookaheadScale = 1.35f;
    private const float SweepClosingSpeedThresholdMps = 0.5f;
    private const float SweepSafeBackoffFraction = 0.02f;
    private const float SweepSurfaceClearanceM = 0.015f;
    private const float SweepTangentDamping = 0.88f;
    private const float SweepAngularDamping = 0.75f;
    private const float SweepMarginM = 0.01f;
    private const float SweepRadius5InM = 0.105f;
    private const float SweepRadiusCinewhoopM = 0.085f;
    private const float SweepRadius7InM = 0.140f;
    private const float DroneColliderMarginM = 0.015f;
    private const float ContactDeepInwardSpeedThresholdMps = 0.5f;

    private static readonly string[] PropNodeNames = ["Prop_FL", "Prop_FR", "Prop_RL", "Prop_RR"];

    private readonly QuadPhysicsStepper _stepper = new();
    private readonly VtxSignalModel _vtxModel = new();
    private readonly Node3D?[] _propNodes = new Node3D?[4];
    private readonly Basis[] _propBaseBases = [Basis.Identity, Basis.Identity, Basis.Identity, Basis.Identity];
    private readonly float[] _propAngles = new float[4];

    private CollisionShape3D? _collisionShape;
    private Node3D? _visualRoot;
    private Node3D? _activeModelRoot;
    private string? _activeModelPath;
    private string? _activeBuildKey;
    private CpuParticles3D? _impactSparks;
    private CpuParticles3D? _propwashDust;
    private GodotInputBridge? _inputBridge;
    private FpvCameraRig? _cameraRig;
    private PropAudioEngine? _audioEngine;

    private FlightMode _activeFlightMode = FlightMode.Acro;
    private Transform3D _lastSpawnTransform = Transform3D.Identity;
    private Vector3 _pilotPosition = new(0f, 1.90f, 20f);
    private VideoFeedMode _videoMode = VideoFeedMode.AnalogVtx;
    private float _analogStaticScale = 1.0f;
    private int _vtxRaycastTickCounter;
    private int _groundRaycastTickCounter = GroundRaycastTickInterval;
    private int _shelterRaycastTickCounter = ShelterRaycastTickInterval;
    private int _cachedOccluderCount;
    private float _cachedAltitudeAboveSurface = float.PositiveInfinity;
    private bool _hasGroundSurfaceHit;
    private Vector3 _cachedGroundHitPos;
    private float _targetShelterFactor;
    private float _cachedShelterFactor;
    private bool _shelterSampled;
    private float _windClockSec;
    private global::Godot.Collections.Array<Rid>? _selfExcludeArray;
    private PhysicsRayQueryParameters3D? _vtxRayQuery;
    private PhysicsRayQueryParameters3D? _groundRayQuery;
    private PhysicsRayQueryParameters3D? _shelterRayQuery;
    private SphereShape3D? _sweepShape;
    private PhysicsShapeQueryParameters3D? _sweepQuery;
    private PhysicsCastMotionResult3D? _sweepMotionResult;
    private PhysicsGetRestInfoResult3D? _sweepRestResult;
    private PhysicsRayQueryParameters3D? _antiTunnelRayQuery;
    private PhysicsIntersectRayResult3D? _antiTunnelRayResult;
    private float _sweepRadiusM = SweepRadius5InM;
    private bool _hasSpawnTransform;
    private float _lastCameraShake;
    private float _impactCooldownSec;
    private Vector3 _prevLinearVelocity;
    private bool _initialized;

    public QuadParameters ActivePreset { get; private set; } = DronePresetCatalog.Freestyle5In6S;

    public FlightState CurrentTelemetry { get; private set; } = new();

    public StickCommand CurrentStickCommand { get; private set; } = StickCommand.Neutral;

    public VtxSignalState CurrentVtxSignal => _vtxModel.Current;

    public Vector3 PilotPosition
    {
        get => _pilotPosition;
        set => _pilotPosition = value;
    }

    public VideoFeedMode VideoMode => _videoMode;

    public float AnalogStaticScale => _analogStaticScale;

    public int LastVtxOccluderCount => _cachedOccluderCount;

    public GodotInputBridge InputBridge
    {
        get
        {
            EnsureInitialized();
            return _inputBridge!;
        }
    }

    public FpvCameraRig CameraRig
    {
        get
        {
            EnsureInitialized();
            return _cameraRig!;
        }
    }

    public PropAudioEngine AudioEngine
    {
        get
        {
            EnsureInitialized();
            return _audioEngine!;
        }
    }

    public QuadPhysicsStepper Stepper => _stepper;

    public IReadOnlyList<Node3D?> PropNodes => _propNodes;

    public int FoundPropCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < _propNodes.Length; i++)
            {
                if (_propNodes[i] is not null)
                {
                    count++;
                }
            }

            return count;
        }
    }

    public bool IsUsingModularAssembly { get; private set; }

    public int AssembledComponentCount { get; private set; }

    public bool DamageEnabled { get; set; }

    public bool InfiniteBattery { get; set; } = true;

    public bool RequireManualArm { get; set; }

    public bool AutoResetOnTrigger { get; set; } = true;

    public WindPreset WindPreset { get; set; } = WindPreset.LightBreeze;

    public float CachedAltitudeAboveSurface => _cachedAltitudeAboveSurface;

    public float CachedShelterFactor => _cachedShelterFactor;

    public override void _Ready()
    {
        EnsureInitialized();
    }

    public override void _PhysicsProcess(double delta)
    {
        EnsureInitialized();

        float dt = (float)delta;
        if (_impactCooldownSec > 0f)
        {
            _impactCooldownSec = MathF.Max(0f, _impactCooldownSec - dt);
        }

        StickCommand cmd = _inputBridge!.IsFlightInputPaused
            ? StickCommand.Neutral
            : _inputBridge.PollInput(dt);
        CurrentStickCommand = cmd;

        if (cmd.ResetTriggered && AutoResetOnTrigger && _hasSpawnTransform)
        {
            ResetToSpawn(_lastSpawnTransform);
            return;
        }

        EnforceAntiTunnelingSweep(dt);

        Quaternion bodyQuat = GlobalBasis.Orthonormalized().GetRotationQuaternion().Normalized();
        Vector3 localAngVel = bodyQuat.Inverse() * AngularVelocity;

        _windClockSec += dt;
        UpdateEnvironmentSensors(dt);

        NumVec3 windWorld = WindModel.SampleWindWorld(
            ToNumerics(GlobalPosition),
            _windClockSec,
            WindPreset,
            _cachedShelterFactor);

        var currentState = new FlightState
        {
            Position = ToNumerics(GlobalPosition),
            LinearVelocity = ToNumerics(LinearVelocity),
            Orientation = ToNumerics(bodyQuat),
            AngularVelocityLocal = ToNumerics(localAngVel),
            FlightMode = _activeFlightMode,
        };

        PhysicsStepOutput output = _stepper.Step(
            currentState,
            cmd,
            ActivePreset,
            DamageEnabled,
            InfiniteBattery,
            RequireManualArm,
            dt,
            substeps: 2,
            heightAboveSurfaceMeters: _cachedAltitudeAboveSurface,
            windVelocityWorld: windWorld);

        ApplyCentralForce(ToGodot(output.WorldForce));
        ApplyTorque(ToGodot(output.WorldTorque));

        _activeFlightMode = output.UpdatedState.FlightMode;
        CurrentTelemetry = output.UpdatedState;
        _lastCameraShake = output.CameraShakeIntensity;
        _prevLinearVelocity = LinearVelocity;

        UpdateVtxSignalStep(dt);
        SpinPropellers(dt);
    }

    public override void _IntegrateForces(PhysicsDirectBodyState3D state)
    {
        int contactCount = state.GetContactCount();
        if (contactCount <= 0)
        {
            return;
        }

        float maxImpulseNs = 0f;
        Vector3 strongestLocalHit = Vector3.Zero;
        Transform3D invTransform = state.Transform.AffineInverse();
        Vector3 activeVel = state.LinearVelocity;
        bool projectedInwardVel = false;

        for (int i = 0; i < contactCount; i++)
        {
            Vector3 normal = state.GetContactLocalNormal(i);
            Vector3 impulseVec = state.GetContactImpulse(i);
            float impulseMag = impulseVec.Length();

            if (impulseMag < 1e-4f)
            {
                float closingSpeed = MathF.Max(0f, -_prevLinearVelocity.Dot(normal));
                if (closingSpeed > 0.35f)
                {
                    impulseMag = Mass * closingSpeed * (1f + DefaultRestitution);
                }
            }

            if (impulseMag > maxImpulseNs)
            {
                maxImpulseNs = impulseMag;
                Vector3 worldHit = state.GetContactColliderPosition(i);
                strongestLocalHit = invTransform * worldHit;
            }

            // Penetration safety: if sustained high-thrust force keeps velocity pointing
            // strongly into an active contact normal, project out the inward component so
            // the drone slides cleanly instead of forcing through a thin trimesh face.
            if (normal.LengthSquared() > 0.25f)
            {
                Vector3 unitNormal = normal.Normalized();
                float inwardVel = activeVel.Dot(unitNormal);
                if (inwardVel < -ContactDeepInwardSpeedThresholdMps)
                {
                    activeVel -= unitNormal * inwardVel;
                    projectedInwardVel = true;
                }
            }
        }

        if (projectedInwardVel)
        {
            state.LinearVelocity = activeVel;
        }

        if (maxImpulseNs >= ImpactAudioThresholdNs)
        {
            HandleImpact(maxImpulseNs, strongestLocalHit);
        }
    }

    public override void _Process(double delta)
    {
        EnsureInitialized();
        float dt = (float)delta;
        float speedMps = LinearVelocity.Length();
        float airspeedMps = (LinearVelocity - ToGodot(CurrentTelemetry.AmbientWindWorld)).Length();

        _cameraRig!.UpdateCamera(this, _lastCameraShake, speedMps, dt);
        _audioEngine!.UpdateAudio(CurrentTelemetry, airspeedMps, dt);
        UpdatePropwashDust();
    }

    public void SetVideoSettings(VideoFeedMode mode, float analogStaticScale)
    {
        EnsureInitialized();
        _videoMode = mode;
        _analogStaticScale = float.IsFinite(analogStaticScale) ? Math.Clamp(analogStaticScale, 0f, 1.5f) : 1.0f;

        _cameraRig!.VideoMode = _videoMode;
        _cameraRig.AnalogStaticScale = _analogStaticScale;

        float dist = _pilotPosition.DistanceTo(GlobalPosition);
        VtxSignalState state = _vtxModel.Update(dist, _cachedOccluderCount, _videoMode, _analogStaticScale, dt: 0f);
        _cameraRig.ApplyVtxSignal(state);
    }

    /// <summary>
    /// Forces an immediate 3D VTX occlusion raycast and advances the VTX signal model by <paramref name="dt"/>.
    /// Useful for deterministic verification and instant post-teleport updates.
    /// </summary>
    public VtxSignalState RefreshVtxSignalNow(float dt = 0.05f)
    {
        EnsureInitialized();
        _cachedOccluderCount = CountVtxOccluders(_pilotPosition, GlobalPosition);
        _vtxRaycastTickCounter = 0;

        float dist = _pilotPosition.DistanceTo(GlobalPosition);
        VtxSignalState state = _vtxModel.Update(dist, _cachedOccluderCount, _videoMode, _analogStaticScale, dt);
        _cameraRig!.ApplyVtxSignal(state);
        return state;
    }

    public void ApplyPreset(QuadParameters preset)
    {
        ArgumentNullException.ThrowIfNull(preset);
        EnsureInitialized();

        ActivePreset = preset;

        float weightScale = float.IsFinite(preset.WeightScale) && preset.WeightScale > 0f
            ? preset.WeightScale
            : 1f;
        Mass = MathF.Max(0.05f, float.IsFinite(preset.EffectiveMassKg) ? preset.EffectiveMassKg : 0.65f);
        Inertia = new Vector3(
            MathF.Max(1e-5f, (float.IsFinite(preset.InertiaDiag.X) ? preset.InertiaDiag.X : 0.0028f) * weightScale),
            MathF.Max(1e-5f, (float.IsFinite(preset.InertiaDiag.Y) ? preset.InertiaDiag.Y : 0.0048f) * weightScale),
            MathF.Max(1e-5f, (float.IsFinite(preset.InertiaDiag.Z) ? preset.InertiaDiag.Z : 0.0026f) * weightScale));

        UpdateColliderForPreset(preset);
        if (preset.BuildSpec is not null)
        {
            ApplyModularVisualModel(preset.BuildSpec, preset);
        }
        else
        {
            SwapVisualModel(ResolveModelPath(preset));
        }

        _audioEngine!.ConfigureAirframeAcoustics(preset.MotorKv, preset.PropDiameterInches);
        _cameraRig!.ApplyDroneCameraSettings(preset);

        EmitSignal(SignalName.PresetApplied, preset.Id);
    }

    public void ResetToSpawn(Transform3D spawnTransform)
    {
        EnsureInitialized();

        Transform3D cleanSpawn = new(spawnTransform.Basis.Orthonormalized(), spawnTransform.Origin);
        _lastSpawnTransform = cleanSpawn;
        _hasSpawnTransform = true;
        _pilotPosition = cleanSpawn.Origin + new Vector3(0f, 1.65f, 0f);

        GlobalTransform = cleanSpawn;
        LinearVelocity = Vector3.Zero;
        AngularVelocity = Vector3.Zero;
        _prevLinearVelocity = Vector3.Zero;
        _lastCameraShake = 0f;
        _impactCooldownSec = 0f;
        _cachedOccluderCount = 0;
        _vtxRaycastTickCounter = 0;
        _groundRaycastTickCounter = GroundRaycastTickInterval;
        _shelterRaycastTickCounter = ShelterRaycastTickInterval;
        _cachedAltitudeAboveSurface = float.PositiveInfinity;
        _hasGroundSurfaceHit = false;
        _cachedGroundHitPos = Vector3.Zero;
        _targetShelterFactor = 0f;
        _cachedShelterFactor = 0f;
        _shelterSampled = false;
        _windClockSec = 0f;

        if (_propwashDust is not null && GodotObject.IsInstanceValid(_propwashDust))
        {
            _propwashDust.Emitting = false;
        }

        if (IsInsideTree())
        {
            Rid bodyRid = GetRid();
            if (bodyRid.IsValid)
            {
                PhysicsServer3D.BodySetState(bodyRid, PhysicsServer3D.BodyState.Transform, cleanSpawn);
                PhysicsServer3D.BodySetState(bodyRid, PhysicsServer3D.BodyState.LinearVelocity, Vector3.Zero);
                PhysicsServer3D.BodySetState(bodyRid, PhysicsServer3D.BodyState.AngularVelocity, Vector3.Zero);
            }
        }

        _inputBridge!.KbmMapper.ResetAll();

        Quaternion spawnQuat = cleanSpawn.Basis.GetRotationQuaternion().Normalized();
        CurrentTelemetry = _stepper.Reset(
            ToNumerics(cleanSpawn.Origin),
            ToNumerics(spawnQuat),
            ActivePreset,
            RequireManualArm);
        _activeFlightMode = CurrentTelemetry.FlightMode;

        _vtxModel.Reset();
        _cameraRig!.ApplyVtxSignal(_vtxModel.Current);
        _cameraRig.UpdateCamera(this, 0f, 0f, 1f / 60f);
        EmitSignal(SignalName.DroneReset);
    }

    public void SetInputPaused(bool paused)
    {
        EnsureInitialized();
        _inputBridge!.SetFlightInputPaused(paused);
    }

    /// <summary>
    /// Applies a direct collision impulse at a body-local hit point through the exact same
    /// damage, audio, VTX breakout, and spark pipeline used by real RigidBody3D physics contacts.
    /// </summary>
    public void ApplyImpact(float impulseNs, Vector3 localHitPoint)
    {
        EnsureInitialized();
        HandleImpact(impulseNs, localHitPoint, bypassCooldown: true);
    }

    private void EnforceAntiTunnelingSweep(float dt)
    {
        if (!IsInsideTree() || dt <= 0f)
        {
            return;
        }

        Vector3 vel = LinearVelocity;
        float speedSq = vel.LengthSquared();
        if (!float.IsFinite(speedSq) || speedSq <= SweepMinSpeedSq)
        {
            return;
        }

        PhysicsDirectSpaceState3D? spaceState = GetWorld3D()?.DirectSpaceState;
        if (spaceState is null)
        {
            return;
        }

        global::Godot.Collections.Array<Rid> exclude = GetSelfExcludeArray();

        Vector3 startPos = GlobalPosition;
        Basis basis = GlobalBasis;
        Vector3 motion = vel * (dt * SweepLookaheadScale);
        float speed = MathF.Sqrt(speedSq);
        Vector3 velDir = vel / speed;

        // Ultra-fast raycast broadphase pre-filter (~50x cheaper than CastMotion against 96 concave trimeshes).
        // Only escalate to full CastMotionInto when an obstacle actually lies along the upcoming flight vector.
        _antiTunnelRayQuery ??= new PhysicsRayQueryParameters3D
        {
            CollisionMask = 1,
            CollideWithBodies = true,
            CollideWithAreas = false,
            HitFromInside = false,
        };
        _antiTunnelRayResult ??= new PhysicsIntersectRayResult3D();

        float rayLength = (motion.Length() * 1.25f) + _sweepRadiusM + 0.14f;
        _antiTunnelRayQuery.From = startPos;
        _antiTunnelRayQuery.To = startPos + (velDir * rayLength);
        _antiTunnelRayQuery.Exclude = exclude;

        if (!spaceState.IntersectRayInto(_antiTunnelRayQuery, _antiTunnelRayResult))
        {
            return;
        }

        _sweepShape ??= new SphereShape3D { Radius = _sweepRadiusM };
        if (MathF.Abs(_sweepShape.Radius - _sweepRadiusM) > 1e-4f)
        {
            _sweepShape.Radius = _sweepRadiusM;
        }

        _sweepQuery ??= new PhysicsShapeQueryParameters3D
        {
            Shape = _sweepShape,
            CollisionMask = 1,
            CollideWithBodies = true,
            CollideWithAreas = false,
            Margin = SweepMarginM,
        };
        _sweepMotionResult ??= new PhysicsCastMotionResult3D();
        _sweepRestResult ??= new PhysicsGetRestInfoResult3D();

        _sweepQuery.Transform = new Transform3D(basis, startPos);
        _sweepQuery.Motion = motion;
        _sweepQuery.Exclude = exclude;

        bool hasImpact = false;
        bool usedRayFallback = false;
        float safeFraction = 1f;
        Vector3 hitNormal = Vector3.Zero;
        Vector3 hitPoint = startPos + motion;

        if (spaceState.CastMotionInto(_sweepQuery, _sweepMotionResult)
            && _sweepMotionResult.UnsafeFraction < 1.0f)
        {
            safeFraction = Math.Clamp(_sweepMotionResult.SafeFraction, 0f, 1f);
            float unsafeFraction = Math.Clamp(_sweepMotionResult.UnsafeFraction, 0f, 1f);
            float probeFraction = MathF.Min(1.0f, unsafeFraction + 0.002f);

            _sweepQuery.Transform = new Transform3D(basis, startPos + (motion * probeFraction));
            _sweepQuery.Motion = Vector3.Zero;

            if (spaceState.GetRestInfoInto(_sweepQuery, _sweepRestResult))
            {
                Vector3 restNormal = _sweepRestResult.Normal;
                if (restNormal.LengthSquared() > 0.25f)
                {
                    restNormal = restNormal.Normalized();
                    if (-vel.Dot(restNormal) > SweepClosingSpeedThresholdMps)
                    {
                        hitNormal = restNormal;
                        hitPoint = _sweepRestResult.Point;
                        hasImpact = true;
                    }
                }
            }
        }

        // Fallback to the already-computed center ray hit for thin faces or already-overlapping shapes
        if (!hasImpact)
        {
            Vector3 rayNormal = _antiTunnelRayResult.Normal;
            if (rayNormal.LengthSquared() > 0.25f)
            {
                rayNormal = rayNormal.Normalized();
                if (rayNormal.Dot(motion) > 0f)
                {
                    rayNormal = -rayNormal;
                }

                float hitDist = (_antiTunnelRayResult.Position - startPos).Dot(velDir);
                float maxTriggerDist = motion.Length() + _sweepRadiusM + SweepSurfaceClearanceM;
                if (hitDist <= maxTriggerDist && -vel.Dot(rayNormal) > SweepClosingSpeedThresholdMps)
                {
                    hitNormal = rayNormal;
                    hitPoint = _antiTunnelRayResult.Position;
                    hasImpact = true;
                    usedRayFallback = true;
                }
            }
        }

        if (!hasImpact)
        {
            return;
        }

        float closingSpeed = -vel.Dot(hitNormal);
        if (closingSpeed <= SweepClosingSpeedThresholdMps)
        {
            return;
        }

        Vector3 safePos;
        if (!usedRayFallback)
        {
            safePos = startPos
                + (motion * MathF.Max(0f, safeFraction - SweepSafeBackoffFraction))
                + (hitNormal * SweepSurfaceClearanceM);
        }
        else
        {
            float distAlongVel = (hitPoint - startPos).Dot(velDir);
            float clearanceAlongVel = _sweepRadiusM + SweepSurfaceClearanceM;
            safePos = distAlongVel > clearanceAlongVel
                ? startPos + (velDir * (distAlongVel - clearanceAlongVel))
                : hitPoint + (hitNormal * clearanceAlongVel);
        }

        // Reflect normal velocity with carbon-frame restitution & damp tangential slide + spin spike
        Vector3 vNormal = hitNormal * (-closingSpeed);
        Vector3 vTangent = vel - vNormal;
        Vector3 reflectedVel = (vTangent * SweepTangentDamping) - (vNormal * DefaultRestitution);
        Vector3 dampedAngVel = AngularVelocity * SweepAngularDamping;

        GlobalPosition = safePos;
        LinearVelocity = reflectedVel;
        AngularVelocity = dampedAngVel;

        Rid bodyRid = GetRid();
        if (bodyRid.IsValid)
        {
            PhysicsServer3D.BodySetState(bodyRid, PhysicsServer3D.BodyState.Transform, new Transform3D(basis, safePos));
            PhysicsServer3D.BodySetState(bodyRid, PhysicsServer3D.BodyState.LinearVelocity, reflectedVel);
            PhysicsServer3D.BodySetState(bodyRid, PhysicsServer3D.BodyState.AngularVelocity, dampedAngVel);
        }

        float impulseNs = Mass * closingSpeed * (1f + DefaultRestitution);
        if (impulseNs >= ImpactAudioThresholdNs)
        {
            HandleImpact(impulseNs, ToLocal(hitPoint));
        }
    }

    private void UpdateVtxSignalStep(float dt)
    {
        _vtxRaycastTickCounter++;
        if (_vtxRaycastTickCounter >= VtxRaycastTickInterval)
        {
            _vtxRaycastTickCounter = 0;
            _cachedOccluderCount = CountVtxOccluders(_pilotPosition, GlobalPosition);
        }

        float dist = _pilotPosition.DistanceTo(GlobalPosition);
        VtxSignalState state = _vtxModel.Update(dist, _cachedOccluderCount, _videoMode, _analogStaticScale, dt);
        _cameraRig!.ApplyVtxSignal(state);
    }

    private global::Godot.Collections.Array<Rid> GetSelfExcludeArray()
    {
        _selfExcludeArray ??= new global::Godot.Collections.Array<Rid>();

        Rid selfRid = GetRid();
        if (selfRid.IsValid)
        {
            if (_selfExcludeArray.Count == 0)
            {
                _selfExcludeArray.Add(selfRid);
            }
            else if (_selfExcludeArray[0] != selfRid)
            {
                _selfExcludeArray[0] = selfRid;
            }
        }

        return _selfExcludeArray;
    }

    private void UpdateEnvironmentSensors(float dt)
    {
        if (!IsInsideTree())
        {
            _cachedAltitudeAboveSurface = float.PositiveInfinity;
            _hasGroundSurfaceHit = false;
            return;
        }

        PhysicsDirectSpaceState3D? spaceState = GetWorld3D()?.DirectSpaceState;
        if (spaceState is null)
        {
            return;
        }

        global::Godot.Collections.Array<Rid> exclude = GetSelfExcludeArray();

        _groundRaycastTickCounter++;
        if (_groundRaycastTickCounter >= GroundRaycastTickInterval)
        {
            _groundRaycastTickCounter = 0;

            _groundRayQuery ??= new PhysicsRayQueryParameters3D
            {
                CollisionMask = 1,
                CollideWithBodies = true,
                CollideWithAreas = false,
                HitFromInside = false,
            };

            _groundRayQuery.From = GlobalPosition;
            _groundRayQuery.To = GlobalPosition + new Vector3(0f, -(PropwashMaxAltitudeM + 0.25f), 0f);
            _groundRayQuery.Exclude = exclude;

            global::Godot.Collections.Dictionary hit = spaceState.IntersectRay(_groundRayQuery);
            if (hit.Count > 0)
            {
                Vector3 hitPos = (Vector3)hit["position"];
                _cachedAltitudeAboveSurface = MathF.Max(0f, GlobalPosition.Y - hitPos.Y);
                _cachedGroundHitPos = hitPos;
                _hasGroundSurfaceHit = true;
            }
            else
            {
                _cachedAltitudeAboveSurface = float.PositiveInfinity;
                _hasGroundSurfaceHit = false;
            }
        }

        _shelterRaycastTickCounter++;
        if (_shelterRaycastTickCounter >= ShelterRaycastTickInterval)
        {
            _shelterRaycastTickCounter = 0;

            _shelterRayQuery ??= new PhysicsRayQueryParameters3D
            {
                CollisionMask = 1,
                CollideWithBodies = true,
                CollideWithAreas = false,
                HitFromInside = false,
            };

            _shelterRayQuery.From = GlobalPosition;
            _shelterRayQuery.To = GlobalPosition + new Vector3(0f, ShelterRaycastHeightM, 0f);
            _shelterRayQuery.Exclude = exclude;

            global::Godot.Collections.Dictionary roofHit = spaceState.IntersectRay(_shelterRayQuery);
            _targetShelterFactor = roofHit.Count > 0 ? IndoorShelterFactor : 0f;

            if (!_shelterSampled)
            {
                _cachedShelterFactor = _targetShelterFactor;
                _shelterSampled = true;
            }
        }

        if (_shelterSampled && dt > 0f)
        {
            float alpha = 1f - MathF.Exp(-dt / ShelterSmoothTauSec);
            _cachedShelterFactor += (_targetShelterFactor - _cachedShelterFactor) * alpha;
        }
    }

    private int CountVtxOccluders(Vector3 from, Vector3 to)
    {
        if (!IsInsideTree())
        {
            return 0;
        }

        PhysicsDirectSpaceState3D? spaceState = GetWorld3D()?.DirectSpaceState;
        if (spaceState is null)
        {
            return 0;
        }

        Vector3 delta = to - from;
        float totalDist = delta.Length();
        if (!float.IsFinite(totalDist) || totalDist < 0.25f)
        {
            return 0;
        }

        Vector3 dir = delta / totalDist;
        global::Godot.Collections.Array<Rid> exclude = GetSelfExcludeArray();
        _vtxRayQuery ??= new PhysicsRayQueryParameters3D
        {
            CollisionMask = 1,
            CollideWithBodies = true,
            CollideWithAreas = false,
            HitFromInside = false,
        };
        _vtxRayQuery.Exclude = exclude;

        Vector3 cursor = from;
        int occluders = 0;

        for (int i = 0; i < VtxMaxOccluders; i++)
        {
            float remaining = (to - cursor).Dot(dir);
            if (remaining <= 0.15f)
            {
                break;
            }

            _vtxRayQuery.From = cursor;
            _vtxRayQuery.To = to;

            global::Godot.Collections.Dictionary hit = spaceState.IntersectRay(_vtxRayQuery);
            if (hit.Count == 0)
            {
                break;
            }

            occluders++;
            Vector3 hitPos = (Vector3)hit["position"];
            cursor = hitPos + (dir * VtxOccluderStepPastM);
        }

        return occluders;
    }

    private void UpdatePropwashDust()
    {
        if (_propwashDust is null || !GodotObject.IsInstanceValid(_propwashDust))
        {
            return;
        }

        if (!CurrentTelemetry.IsArmed)
        {
            _propwashDust.Emitting = false;
            return;
        }

        float[] motorNorm = CurrentTelemetry.MotorNormalized;
        float avgThrottle = 0f;
        if (motorNorm is not null && motorNorm.Length >= 4)
        {
            avgThrottle = (MathF.Abs(motorNorm[0]) + MathF.Abs(motorNorm[1]) + MathF.Abs(motorNorm[2]) + MathF.Abs(motorNorm[3])) * 0.25f;
        }

        if (avgThrottle <= PropwashMinThrottle || !_hasGroundSurfaceHit)
        {
            _propwashDust.Emitting = false;
            return;
        }

        float altitudeM = _cachedAltitudeAboveSurface;
        if (!float.IsFinite(altitudeM) || altitudeM >= PropwashMaxAltitudeM)
        {
            _propwashDust.Emitting = false;
            return;
        }

        Vector3 dustPos = _cachedGroundHitPos + new Vector3(0f, 0.06f, 0f);
        float proximity = 1f - Math.Clamp(altitudeM / PropwashMaxAltitudeM, 0f, 1f);
        float intensity = Math.Clamp(((avgThrottle - PropwashMinThrottle) / (1f - PropwashMinThrottle)) * proximity, 0.05f, 1f);

        _propwashDust.GlobalPosition = dustPos;
        _propwashDust.InitialVelocityMin = 1.2f + (1.4f * intensity);
        _propwashDust.InitialVelocityMax = 2.4f + (2.6f * intensity);
        _propwashDust.Emitting = true;
    }

    private void HandleImpact(float impulseNs, Vector3 localHitPoint, bool bypassCooldown = false)
    {
        if (!float.IsFinite(impulseNs) || impulseNs <= 0f)
        {
            return;
        }

        _stepper.ApplyCollisionImpulse(impulseNs, ToNumerics(localHitPoint), DamageEnabled);
        RefreshDamageTelemetry();
        _vtxModel.TriggerImpactBreakout(impulseNs);

        if (!bypassCooldown && _impactCooldownSec > 0f)
        {
            return;
        }

        _impactCooldownSec = ImpactAudioCooldownSec;
        _audioEngine!.TriggerImpactSound(impulseNs);

        if (impulseNs >= ImpactSparkThresholdNs && _impactSparks is not null)
        {
            _impactSparks.Position = localHitPoint;
            _impactSparks.Restart();
            _impactSparks.Emitting = true;
        }

        EmitSignal(SignalName.ImpactOccurred, impulseNs, localHitPoint);
    }

    private void RefreshDamageTelemetry()
    {
        var eff = new float[4];
        var bent = new bool[4];
        var broken = new bool[4];

        if (DamageEnabled)
        {
            Array.Copy(_stepper.Damage.MotorEfficiency, eff, 4);
            Array.Copy(_stepper.Damage.PropBent, bent, 4);
            Array.Copy(_stepper.Damage.MotorBroken, broken, 4);
        }
        else
        {
            Array.Fill(eff, 1f);
        }

        CurrentTelemetry = CurrentTelemetry with
        {
            MotorEfficiency = eff,
            PropBent = bent,
            MotorBroken = broken,
            VibrationLevel = DamageEnabled ? _stepper.Damage.VibrationLevel : 0f,
        };
    }

    private void EnsureInitialized()
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;

        ConfigureRigidBodyProperties();
        EnsureChildNodes();

        _inputBridge!.CameraModeCycleRequested += () => _cameraRig!.CycleViewMode();
        _inputBridge.CameraUptiltAdjustRequested += deltaDeg => _cameraRig!.AdjustUptilt(deltaDeg);

        ApplyPreset(ActivePreset);

        _lastSpawnTransform = GlobalTransform;
        _hasSpawnTransform = true;
        _pilotPosition = GlobalPosition + new Vector3(0f, 1.65f, 0f);
        Quaternion initQuat = GlobalBasis.Orthonormalized().GetRotationQuaternion().Normalized();
        CurrentTelemetry = _stepper.Reset(
            ToNumerics(GlobalPosition),
            ToNumerics(initQuat),
            ActivePreset,
            RequireManualArm);
        _activeFlightMode = CurrentTelemetry.FlightMode;

        _vtxModel.Reset();
        _cameraRig!.VideoMode = _videoMode;
        _cameraRig.AnalogStaticScale = _analogStaticScale;
        _cameraRig.ApplyVtxSignal(_vtxModel.Current);
    }

    private void ConfigureRigidBodyProperties()
    {
        ContinuousCd = true;
        ContactMonitor = true;
        MaxContactsReported = 12;
        CanSleep = false;
        GravityScale = 1.0f;
        LinearDampMode = DampMode.Replace;
        LinearDamp = 0f;
        AngularDampMode = DampMode.Replace;
        AngularDamp = 0f;
        CenterOfMassMode = CenterOfMassModeEnum.Custom;
        CenterOfMass = Vector3.Zero;

        PhysicsMaterialOverride ??= new PhysicsMaterial
        {
            Bounce = DefaultRestitution,
            Friction = DefaultFriction,
        };
    }

    private void EnsureChildNodes()
    {
        _collisionShape = GetNodeOrNull<CollisionShape3D>("CollisionShape3D");
        if (_collisionShape is null)
        {
            _collisionShape = new CollisionShape3D
            {
                Name = "CollisionShape3D",
                Shape = new BoxShape3D
                {
                    Size = new Vector3(0.26f, 0.11f, 0.26f),
                    Margin = DroneColliderMarginM,
                },
            };
            AddChild(_collisionShape);
        }

        _visualRoot = GetNodeOrNull<Node3D>("VisualRoot");
        if (_visualRoot is null)
        {
            _visualRoot = new Node3D { Name = "VisualRoot" };
            AddChild(_visualRoot);
        }

        _impactSparks = GetNodeOrNull<CpuParticles3D>("ImpactSparks");
        if (_impactSparks is null)
        {
            _impactSparks = CreateImpactSparksNode();
            AddChild(_impactSparks);
        }

        _propwashDust = GetNodeOrNull<CpuParticles3D>("PropwashDust");
        if (_propwashDust is null)
        {
            _propwashDust = CreatePropwashDustNode();
            AddChild(_propwashDust);
        }

        _inputBridge = GetNodeOrNull<GodotInputBridge>("InputBridge");
        if (_inputBridge is null)
        {
            _inputBridge = new GodotInputBridge { Name = "InputBridge" };
            AddChild(_inputBridge);
        }

        _cameraRig = GetNodeOrNull<FpvCameraRig>("CameraRig");
        if (_cameraRig is null)
        {
            _cameraRig = new FpvCameraRig { Name = "CameraRig" };
            AddChild(_cameraRig);
        }

        _audioEngine = GetNodeOrNull<PropAudioEngine>("AudioEngine");
        if (_audioEngine is null)
        {
            _audioEngine = new PropAudioEngine { Name = "AudioEngine" };
            AddChild(_audioEngine);
        }
    }

    private void UpdateColliderForPreset(QuadParameters preset)
    {
        Vector3 colliderSize;
        if (preset.ArmLengthM < 0.095f)
        {
            // 3.5" Cinewhoop class
            _sweepRadiusM = SweepRadiusCinewhoopM;
            colliderSize = new Vector3(0.19f, 0.09f, 0.19f);
        }
        else if (preset.ArmLengthM > 0.135f)
        {
            // 7" Long-Range class
            _sweepRadiusM = SweepRadius7InM;
            colliderSize = new Vector3(0.36f, 0.13f, 0.36f);
        }
        else
        {
            // 5" Freestyle / Race class
            _sweepRadiusM = SweepRadius5InM;
            colliderSize = new Vector3(0.26f, 0.11f, 0.26f);
        }

        if (_sweepShape is not null)
        {
            _sweepShape.Radius = _sweepRadiusM;
        }

        if (_collisionShape is null)
        {
            return;
        }

        if (_collisionShape.Shape is BoxShape3D box)
        {
            box.Size = colliderSize;
            box.Margin = DroneColliderMarginM;
        }
        else
        {
            _collisionShape.Shape = new BoxShape3D
            {
                Size = colliderSize,
                Margin = DroneColliderMarginM,
            };
        }
    }

    private void ApplyModularVisualModel(DroneBuildSpec buildSpec, QuadParameters preset)
    {
        if (_visualRoot is null)
        {
            return;
        }

        string buildKey = ModularDroneAssembler.BuildKey(buildSpec);
        if (_activeModelRoot is not null && IsInstanceValid(_activeModelRoot)
            && IsUsingModularAssembly
            && string.Equals(_activeBuildKey, buildKey, StringComparison.Ordinal))
        {
            return;
        }

        Node3D? assembled = ModularDroneAssembler.Assemble(buildSpec, out int componentCount);
        if (assembled is null)
        {
            SwapVisualModel(ResolveModelPath(preset));
            return;
        }

        ClearActiveVisualModel();
        _activeModelRoot = assembled;
        _activeBuildKey = buildKey;
        IsUsingModularAssembly = true;
        AssembledComponentCount = componentCount;
        _visualRoot.AddChild(_activeModelRoot);

        LocatePropNodesRecursive(_activeModelRoot);
    }

    private void SwapVisualModel(string modelPath)
    {
        if (_visualRoot is null)
        {
            return;
        }

        if (_activeModelRoot is not null && IsInstanceValid(_activeModelRoot)
            && !IsUsingModularAssembly
            && string.Equals(_activeModelPath, modelPath, StringComparison.Ordinal))
        {
            return;
        }

        ClearActiveVisualModel();

        PackedScene? packed = ResourceLoader.Load<PackedScene>(modelPath);
        if (packed is null)
        {
            GD.PushError($"DroneRig: Failed to load drone model '{modelPath}'.");
            return;
        }

        _activeModelRoot = packed.Instantiate<Node3D>();
        _activeModelRoot.Name = "ActiveDroneModel";
        _visualRoot.AddChild(_activeModelRoot);
        _activeModelPath = modelPath;

        LocatePropNodesRecursive(_activeModelRoot);
    }

    private void ClearActiveVisualModel()
    {
        if (_visualRoot is not null && _activeModelRoot is not null && IsInstanceValid(_activeModelRoot))
        {
            _visualRoot.RemoveChild(_activeModelRoot);
            _activeModelRoot.QueueFree();
            _activeModelRoot = null;
        }

        _activeModelPath = null;
        _activeBuildKey = null;
        IsUsingModularAssembly = false;
        AssembledComponentCount = 0;
        Array.Clear(_propNodes);
        Array.Clear(_propAngles);
        for (int i = 0; i < 4; i++)
        {
            _propBaseBases[i] = Basis.Identity;
        }
    }

    private void LocatePropNodesRecursive(Node node)
    {
        if (node is Node3D node3D)
        {
            string nodeName = node3D.Name.ToString();
            for (int i = 0; i < PropNodeNames.Length; i++)
            {
                if (string.Equals(nodeName, PropNodeNames[i], StringComparison.Ordinal))
                {
                    _propNodes[i] = node3D;
                    _propBaseBases[i] = node3D.Basis;
                    break;
                }
            }
        }

        foreach (Node child in node.GetChildren())
        {
            LocatePropNodesRecursive(child);
        }
    }

    private void SpinPropellers(float dt)
    {
        float[] rpms = CurrentTelemetry.MotorRpms;
        float[] normalized = CurrentTelemetry.MotorNormalized;
        bool[] broken = CurrentTelemetry.MotorBroken;

        for (int i = 0; i < 4; i++)
        {
            Node3D? prop = _propNodes[i];
            if (prop is null || !IsInstanceValid(prop))
            {
                continue;
            }

            if (DamageEnabled && broken is not null && i < broken.Length && broken[i])
            {
                continue;
            }

            float rpm = rpms is not null && i < rpms.Length ? rpms[i] : 0f;
            if (!float.IsFinite(rpm) || rpm <= 1f)
            {
                continue;
            }

            float normDir = normalized is not null && i < normalized.Length && normalized[i] < 0f ? -1f : 1f;
            float spinSign = MotorModel.SpinSigns[i] * normDir;
            float omegaRadPerSec = (rpm / 60f) * MathF.Tau;

            _propAngles[i] = Mathf.PosMod(_propAngles[i] + (omegaRadPerSec * dt * spinSign), Mathf.Tau);
            prop.Basis = _propBaseBases[i] * Basis.FromEuler(new Vector3(0f, _propAngles[i], 0f));
        }
    }

    private static string ResolveModelPath(QuadParameters preset)
    {
        if (preset.Id.Contains("cinewhoop", StringComparison.OrdinalIgnoreCase) || preset.ArmLengthM < 0.095f)
        {
            return CinewhoopModelPath;
        }

        if (preset.Id.Contains("race", StringComparison.OrdinalIgnoreCase))
        {
            return RaceModelPath;
        }

        return FreestyleModelPath;
    }

    private static CpuParticles3D CreateImpactSparksNode()
    {
        var sparkMat = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = new Color(1.0f, 0.78f, 0.28f),
        };

        var sparkMesh = new BoxMesh
        {
            Size = new Vector3(0.014f, 0.014f, 0.045f),
            Material = sparkMat,
        };

        return new CpuParticles3D
        {
            Name = "ImpactSparks",
            Emitting = false,
            OneShot = true,
            Amount = 18,
            Lifetime = 0.32f,
            Explosiveness = 0.92f,
            Direction = Vector3.Up,
            Spread = 120f,
            InitialVelocityMin = 2.5f,
            InitialVelocityMax = 6.5f,
            Gravity = new Vector3(0f, -9.81f, 0f),
            Mesh = sparkMesh,
        };
    }

    private static CpuParticles3D CreatePropwashDustNode()
    {
        var dustMat = new StandardMaterial3D
        {
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            VertexColorUseAsAlbedo = true,
            AlbedoColor = new Color(0.76f, 0.70f, 0.60f, 0.30f),
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
        };

        var dustMesh = new QuadMesh
        {
            Size = new Vector2(0.28f, 0.28f),
            Material = dustMat,
        };

        var fadeGradient = new Gradient();
        fadeGradient.SetOffset(0, 0.0f);
        fadeGradient.SetColor(0, new Color(0.84f, 0.78f, 0.68f, 0.52f));
        fadeGradient.SetOffset(1, 1.0f);
        fadeGradient.SetColor(1, new Color(0.72f, 0.68f, 0.62f, 0.0f));

        return new CpuParticles3D
        {
            Name = "PropwashDust",
            TopLevel = true,
            Emitting = false,
            Amount = 32,
            Lifetime = 0.65f,
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring,
            EmissionRingRadius = 0.24f,
            EmissionRingInnerRadius = 0.08f,
            EmissionRingHeight = 0.04f,
            EmissionRingAxis = Vector3.Up,
            Direction = Vector3.Up,
            Spread = 180f,
            Flatness = 0.92f,
            InitialVelocityMin = 1.6f,
            InitialVelocityMax = 3.6f,
            DampingMin = 2.8f,
            DampingMax = 4.6f,
            Gravity = new Vector3(0f, 0.35f, 0f),
            ScaleAmountMin = 0.65f,
            ScaleAmountMax = 1.75f,
            ColorRamp = fadeGradient,
            Mesh = dustMesh,
        };
    }

    private static NumVec3 ToNumerics(Vector3 v) => new(v.X, v.Y, v.Z);

    private static NumQuat ToNumerics(Quaternion q) => new(q.X, q.Y, q.Z, q.W);

    private static Vector3 ToGodot(NumVec3 v) => new(v.X, v.Y, v.Z);
}
