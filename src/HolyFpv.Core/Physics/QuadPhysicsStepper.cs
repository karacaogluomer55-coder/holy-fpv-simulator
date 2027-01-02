using System.Numerics;
using HolyFpv.Core.Damage;
using HolyFpv.Core.Input;
using HolyFpv.Core.Presets;

namespace HolyFpv.Core.Physics;

/// <summary>
/// Core 480 Hz substepped quadcopter physics stepper integrating arming safety, Acro/AcroTrainer/
/// Horizon/Angle/Inverted3D control loops, 3-axis rate PID with Airmode &amp; throttle curve,
/// Quad-X Props-In motor mixer, Turtle Mode flip logic, 4-motor propulsion, anisotropic
/// aerodynamic drag + propwash, LiPo battery sag, and per-arm damage.
///
/// Coordinate &amp; Sign Conventions (Right-handed Y-up: -Z forward, +Y up, +X right):
///   - Pitch stick (+1) -> nose UP   -> +X body rate / +X torque (front motors 0,1 increase; rear 2,3 decrease)
///   - Roll  stick (+1) -> bank RIGHT -> -Z body rate / -Z torque (left motors 0,2 increase; right 1,3 decrease)
///   - Yaw   stick (+1) -> yaw RIGHT (CW from above) -> -Y body rate / -Y torque (CCW motors 1,2 increase; CW 0,3 decrease)
/// </summary>
public sealed class QuadPhysicsStepper
{
    public const float GravityMps2 = 9.81f;
    public const float MaxOuterDtSec = 1f / 120f;
    public const int MinSubsteps = 1;
    public const int MaxSubsteps = 8;

    private const float ArmedIdleMotorFloor = 0.05f;
    private const float InvertedUpThreshold = -0.2f;
    private const float AngleLevelGainRadPerSecPerRad = 5.5f;
    private const float AcroTrainerLimitGainRadPerSecPerRad = 8.0f;
    private const float AcroTrainerRecoveryGainRadPerSecPerRad = 6.0f;
    private const float AcroTrainerMaxRecoveryRateRadPerSec = 3.0f;
    private const float HorizonFullAcroDeflection = 0.85f;
    private const float ThreeDThrottleDeadband = 0.04f;
    private const float TurtleDeadzone = 0.05f;
    private const float TurtleMaxReverseSpeed = 0.85f;
    private const float MaxAngularVelocityRadPerSec = 80f;
    private const float DegToRad = MathF.PI / 180f;

    private static readonly float[] HealthyMotorEfficiency = [1f, 1f, 1f, 1f];

    private readonly MotorModel _motors = new();
    private readonly AeroDragModel _aero = new();
    private readonly BatteryModel _battery = new();
    private readonly DamageModel _damage = new();
    private readonly ArmingStateMachine _arming = new();
    private PidController? _pid;
    private bool _initialized;

    public MotorModel Motors => _motors;
    public BatteryModel Battery => _battery;
    public DamageModel Damage => _damage;
    public ArmingStateMachine Arming => _arming;

    public FlightState Reset(
        Vector3 spawnPos,
        Quaternion spawnRot,
        QuadParameters quad,
        bool requireManualArm = false)
    {
        ArgumentNullException.ThrowIfNull(quad);

        Vector3 safePos = SanitizeVector(spawnPos);
        Quaternion safeRot = SanitizeQuaternion(spawnRot);

        _motors.Reset();
        _aero.Reset();
        _battery.Reset(quad);
        _damage.Reset();
        _arming.ResetForSpawn(requireManualArm);
        EnsurePid(quad);
        _pid!.Reset();
        _initialized = true;

        return BuildFlightState(
            safePos,
            Vector3.Zero,
            safeRot,
            Vector3.Zero,
            propwashLevel: 0f,
            flightMode: FlightMode.Acro,
            airmodeEnabled: quad.AirmodeEnabled);
    }

    public void ApplyCollisionImpulse(float impulseNs, Vector3 localHitPoint, bool damageEnabled)
    {
        _damage.ApplyImpact(impulseNs, localHitPoint, damageEnabled);
    }

    public PhysicsStepOutput Step(
        FlightState current,
        StickCommand input,
        QuadParameters quad,
        bool damageEnabled,
        bool infiniteBattery,
        bool requireManualArm,
        float dt,
        int substeps = 2,
        float heightAboveSurfaceMeters = float.PositiveInfinity,
        Vector3 windVelocityWorld = default)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(quad);

        EnsurePid(quad);
        if (!_initialized)
        {
            _battery.Reset(quad);
            _arming.ResetForSpawn(requireManualArm);
            _initialized = true;
        }

        Vector3 pos = SanitizeVector(current.Position);
        Vector3 vel = SanitizeVector(current.LinearVelocity);
        Quaternion ori = SanitizeQuaternion(current.Orientation);
        Vector3 angVelLocal = SanitizeVector(current.AngularVelocityLocal);
        Vector3 safeWindWorld = SanitizeVector(windVelocityWorld);

        float propRadiusM = GroundEffectModel.EstimatePropRadiusMeters(quad);
        float baseGroundEffect = GroundEffectModel.ComputeThrustMultiplier(heightAboveSurfaceMeters, propRadiusM);

        FlightMode activeMode = input.RequestedFlightMode ?? current.FlightMode;

        float massKg = MathF.Max(0.05f, float.IsFinite(quad.EffectiveMassKg) ? quad.EffectiveMassKg : 0.65f);
        Vector3 inertia = new(
            MathF.Max(1e-5f, float.IsFinite(quad.InertiaDiag.X) ? quad.InertiaDiag.X : 0.0028f),
            MathF.Max(1e-5f, float.IsFinite(quad.InertiaDiag.Y) ? quad.InertiaDiag.Y : 0.0048f),
            MathF.Max(1e-5f, float.IsFinite(quad.InertiaDiag.Z) ? quad.InertiaDiag.Z : 0.0026f));
        Vector3 gravityWorld = new(0f, -massKg * GravityMps2, 0f);

        bool isInverted = Vector3.Transform(Vector3.UnitY, ori).Y < InvertedUpThreshold;

        // Pass raw input.Throttle so NaN/Inf safely trips Betaflight pre-arm THROTTLE HIGH lockout
        float armingThrottle = activeMode == FlightMode.Inverted3D && float.IsFinite(input.Throttle)
            ? MathF.Abs(ComputeSigned3DThrottle(Math.Clamp(input.Throttle, 0f, 1f)))
            : input.Throttle;

        ArmingStatus armStatus = _arming.Update(
            input.ArmSwitch,
            input.TurtleSwitch,
            armingThrottle,
            requireManualArm,
            isInverted);

        if (!float.IsFinite(dt) || dt <= 0f)
        {
            FlightState unchanged = BuildFlightState(
                pos,
                vel,
                ori,
                angVelLocal,
                propwashLevel: 0f,
                activeMode,
                damageEnabled,
                groundEffectFactor: baseGroundEffect,
                ambientWindWorld: safeWindWorld,
                airmodeEnabled: quad.AirmodeEnabled);
            return new PhysicsStepOutput(
                WorldForce: Vector3.Zero,
                GravityForceWorld: gravityWorld,
                NetWorldForce: gravityWorld,
                WorldTorque: Vector3.Zero,
                LocalTorque: Vector3.Zero,
                UpdatedState: unchanged,
                CameraShakeIntensity: 0f);
        }

        float clampedDt = Math.Clamp(dt, 0f, MaxOuterDtSec);
        int clampedSubsteps = Math.Clamp(substeps, MinSubsteps, MaxSubsteps);
        float subDt = clampedDt / clampedSubsteps;

        float rawThrottle = SanitizeClamped(input.Throttle, 0f, 1f);
        float curvedThrottle = activeMode == FlightMode.Inverted3D
            ? 0f
            : RateProfile.ApplyThrottleCurve(rawThrottle, quad.ThrottleMid, quad.ThrottleExpo);
        float signed3DThrottle = activeMode == FlightMode.Inverted3D
            ? ComputeSigned3DThrottle(rawThrottle)
            : 0f;
        float rollStick = SanitizeClamped(input.Roll, -1f, 1f);
        float pitchStick = SanitizeClamped(input.Pitch, -1f, 1f);
        float yawStick = SanitizeClamped(input.Yaw, -1f, 1f);

        Span<float> motorTargets = stackalloc float[MotorModel.MotorCount];

        Vector3 accumWorldForce = Vector3.Zero;
        Vector3 accumWorldThrust = Vector3.Zero;
        Vector3 accumWorldDrag = Vector3.Zero;
        Vector3 accumWorldTorque = Vector3.Zero;
        Vector3 accumLocalTorque = Vector3.Zero;
        float lastPropwash = 0f;
        float lastGroundEffect = 1.0f;

        ReadOnlySpan<float> activeEfficiency = damageEnabled
            ? _damage.MotorEfficiency
            : HealthyMotorEfficiency;

        for (int s = 0; s < clampedSubsteps; s++)
        {
            float uprightCos = Vector3.Transform(Vector3.UnitY, ori).Y;
            bool subInverted = uprightCos < InvertedUpThreshold;
            bool turtleActive = armStatus.IsTurtleActive && subInverted;

            if (turtleActive)
            {
                _pid!.Reset();
                ComputeTurtleTargets(rollStick, pitchStick, motorTargets);
            }
            else if (!armStatus.IsArmed)
            {
                _pid!.Reset();
                motorTargets.Clear();
            }
            else
            {
                Vector3 targetRates = ComputeTargetRatesRadPerSec(
                    activeMode,
                    rollStick,
                    pitchStick,
                    yawStick,
                    ori,
                    quad);

                if (activeMode == FlightMode.Inverted3D)
                {
                    Vector3 pidOutput = _pid!.Update(
                        targetRates,
                        angVelLocal,
                        MathF.Abs(signed3DThrottle),
                        airmodeEnabled: quad.AirmodeEnabled,
                        subDt);

                    MixQuadX3DMotors(signed3DThrottle, pidOutput, motorTargets);
                }
                else
                {
                    Vector3 pidOutput = _pid!.Update(
                        targetRates,
                        angVelLocal,
                        curvedThrottle,
                        airmodeEnabled: quad.AirmodeEnabled,
                        subDt);

                    MixQuadXMotors(curvedThrottle, pidOutput, motorTargets);
                }
            }

            // Update battery sag based on current motor speeds
            float voltageScale = _battery.Update(_motors.NormalizedSpeed, quad, infiniteBattery, subDt);

            Vector3 airVelWorld = SanitizeVector(vel - safeWindWorld);
            Vector3 localAirVel = Vector3.Transform(airVelWorld, Quaternion.Conjugate(ori));
            MotorStepResult motorResult = _motors.Update(
                motorTargets,
                quad,
                voltageScale,
                activeEfficiency,
                localAirVel.Y,
                subDt);

            float avgMotorOut = 0.25f * (
                MathF.Abs(_motors.NormalizedSpeed[0])
                + MathF.Abs(_motors.NormalizedSpeed[1])
                + MathF.Abs(_motors.NormalizedSpeed[2])
                + MathF.Abs(_motors.NormalizedSpeed[3]));

            AeroDragResult aeroResult = _aero.Compute(airVelWorld, ori, quad, avgMotorOut, subDt);
            lastPropwash = aeroResult.PropwashLevel;

            float effectiveGroundEffect = (uprightCos > 0f && motorResult.LocalForce.Y > 0f)
                ? 1.0f + ((baseGroundEffect - 1.0f) * uprightCos)
                : 1.0f;
            lastGroundEffect = effectiveGroundEffect;

            Vector3 localThrustWithGroundEffect = new(
                motorResult.LocalForce.X,
                motorResult.LocalForce.Y * effectiveGroundEffect,
                motorResult.LocalForce.Z);

            Vector3 subLocalTorque = SanitizeVector(motorResult.LocalTorque + aeroResult.LocalPerturbationTorque);
            Vector3 subWorldThrust = SanitizeVector(Vector3.Transform(localThrustWithGroundEffect, ori));
            Vector3 subWorldDrag = SanitizeVector(aeroResult.WorldDragForce);
            Vector3 subWorldForce = SanitizeVector(subWorldThrust + subWorldDrag);
            Vector3 subWorldTorque = SanitizeVector(Vector3.Transform(subLocalTorque, ori));

            accumWorldForce += subWorldForce;
            accumWorldThrust += subWorldThrust;
            accumWorldDrag += subWorldDrag;
            accumWorldTorque += subWorldTorque;
            accumLocalTorque += subLocalTorque;

            // Semi-implicit Euler kinematic advance for standalone simulation & substep gyro fidelity
            Vector3 subNetForce = subWorldForce + gravityWorld;
            vel = SanitizeVector(vel + ((subNetForce / massKg) * subDt));
            pos = SanitizeVector(pos + (vel * subDt));

            Vector3 iOmega = new(inertia.X * angVelLocal.X, inertia.Y * angVelLocal.Y, inertia.Z * angVelLocal.Z);
            Vector3 gyroTerm = Vector3.Cross(angVelLocal, iOmega);
            Vector3 netTorqueMinusGyro = subLocalTorque - gyroTerm;
            Vector3 alpha = new(
                netTorqueMinusGyro.X / inertia.X,
                netTorqueMinusGyro.Y / inertia.Y,
                netTorqueMinusGyro.Z / inertia.Z);

            angVelLocal = ClampVector(
                SanitizeVector(angVelLocal + (alpha * subDt)),
                -MaxAngularVelocityRadPerSec,
                MaxAngularVelocityRadPerSec);

            Quaternion omegaQuat = new(angVelLocal.X, angVelLocal.Y, angVelLocal.Z, 0f);
            Quaternion dq = ori * omegaQuat;
            ori = SanitizeQuaternion(new Quaternion(
                ori.X + (0.5f * dq.X * subDt),
                ori.Y + (0.5f * dq.Y * subDt),
                ori.Z + (0.5f * dq.Z * subDt),
                ori.W + (0.5f * dq.W * subDt)));
        }

        float invSubsteps = 1f / clampedSubsteps;
        Vector3 avgWorldForce = SanitizeVector(accumWorldForce * invSubsteps);
        Vector3 avgWorldThrust = SanitizeVector(accumWorldThrust * invSubsteps);
        Vector3 avgWorldDrag = SanitizeVector(accumWorldDrag * invSubsteps);
        Vector3 avgWorldTorque = SanitizeVector(accumWorldTorque * invSubsteps);
        Vector3 avgLocalTorque = SanitizeVector(accumLocalTorque * invSubsteps);
        Vector3 netWorldForce = SanitizeVector(avgWorldForce + gravityWorld);

        float avgMotorSpin = 0.25f * (
            MathF.Abs(_motors.NormalizedSpeed[0])
            + MathF.Abs(_motors.NormalizedSpeed[1])
            + MathF.Abs(_motors.NormalizedSpeed[2])
            + MathF.Abs(_motors.NormalizedSpeed[3]));

        float effectiveVibration = damageEnabled ? _damage.VibrationLevel : 0f;
        float gLoad = (avgWorldForce.Length() / massKg) / GravityMps2;
        float punchShake = Math.Clamp((gLoad - 2.5f) / 6.0f, 0f, 1f) * 0.25f;
        float cameraShake = Math.Clamp(
            (lastPropwash * 0.45f) + (effectiveVibration * 0.45f * avgMotorSpin) + punchShake,
            0f,
            1f);

        FlightState updatedState = BuildFlightState(
            pos,
            vel,
            ori,
            angVelLocal,
            lastPropwash,
            activeMode,
            damageEnabled,
            groundEffectFactor: lastGroundEffect,
            ambientWindWorld: safeWindWorld,
            airmodeEnabled: quad.AirmodeEnabled);

        return new PhysicsStepOutput(
            WorldForce: avgWorldForce,
            GravityForceWorld: gravityWorld,
            NetWorldForce: netWorldForce,
            WorldTorque: avgWorldTorque,
            LocalTorque: avgLocalTorque,
            UpdatedState: updatedState,
            CameraShakeIntensity: cameraShake,
            WorldThrustForce: avgWorldThrust,
            WorldDragForce: avgWorldDrag);
    }

    private static Vector3 ComputeTargetRatesRadPerSec(
        FlightMode mode,
        float rollStick,
        float pitchStick,
        float yawStick,
        Quaternion orientation,
        QuadParameters quad)
    {
        RateProfile rates = quad.RateProfile;
        // Right-handed Y-up:
        //   +Pitch stick -> +X (nose up)
        //   +Yaw stick (right) -> -Y (CW from above)
        //   +Roll stick (right) -> -Z (bank right)
        float acroPitch = rates.ComputeRadPerSec(pitchStick, ControlAxis.Pitch);
        float acroYaw = -rates.ComputeRadPerSec(yawStick, ControlAxis.Yaw);
        float acroRollZ = -rates.ComputeRadPerSec(rollStick, ControlAxis.Roll);

        if (mode == FlightMode.Acro || mode == FlightMode.Inverted3D)
        {
            return new Vector3(acroPitch, acroYaw, acroRollZ);
        }

        // World up (+Y) expressed in body-local frame
        Vector3 worldUpInBody = Vector3.Transform(Vector3.UnitY, Quaternion.Conjugate(orientation));
        float maxAngleRad = Math.Clamp(quad.MaxAngleDeg, 5f, 85f) * DegToRad;

        if (mode == FlightMode.AcroTrainer)
        {
            float sinTilt = MathF.Sqrt((worldUpInBody.X * worldUpInBody.X) + (worldUpInBody.Z * worldUpInBody.Z));
            if (sinTilt > 1e-4f)
            {
                float totalTiltRad = MathF.Acos(Math.Clamp(worldUpInBody.Y, -1f, 1f));
                float marginRad = maxAngleRad - totalTiltRad;

                // Instantaneous outward tilt rate in (pitch_X, roll_Z) rate space:
                // d(worldUpInBody.Y)/dt = omega_x * u_z - omega_z * u_x
                // => d(tilt)/dt = (-u_z * omega_x + u_x * omega_z) / sin(tilt)
                float gx = -worldUpInBody.Z / sinTilt;
                float gz = worldUpInBody.X / sinTilt;
                float outwardRate = (acroPitch * gx) + (acroRollZ * gz);

                // Never self-level toward 0° when within maxAngleRad; only clamp outward rate
                // approaching the ceiling (and softly recover back to maxAngleRad if inertia overshoots).
                float maxOutwardRate = marginRad >= 0f
                    ? marginRad * AcroTrainerLimitGainRadPerSecPerRad
                    : MathF.Max(-AcroTrainerMaxRecoveryRateRadPerSec, marginRad * AcroTrainerRecoveryGainRadPerSecPerRad);

                if (outwardRate > maxOutwardRate)
                {
                    float delta = maxOutwardRate - outwardRate;
                    acroPitch += delta * gx;
                    acroRollZ += delta * gz;
                }
            }

            return new Vector3(acroPitch, acroYaw, acroRollZ);
        }

        float currentPitchRad = MathF.Atan2(-worldUpInBody.Z, worldUpInBody.Y);
        float currentRollZRad = MathF.Atan2(worldUpInBody.X, worldUpInBody.Y);

        float targetPitchRad = pitchStick * maxAngleRad;
        float targetRollZRad = -rollStick * maxAngleRad;

        float maxPitchRate = MathF.Max(1f, MathF.Abs(rates.ComputeRadPerSec(1f, ControlAxis.Pitch)));
        float maxRollRate = MathF.Max(1f, MathF.Abs(rates.ComputeRadPerSec(1f, ControlAxis.Roll)));

        float anglePitchRate = Math.Clamp((targetPitchRad - currentPitchRad) * AngleLevelGainRadPerSecPerRad, -maxPitchRate, maxPitchRate);
        float angleRollZRate = Math.Clamp((targetRollZRad - currentRollZRad) * AngleLevelGainRadPerSecPerRad, -maxRollRate, maxRollRate);

        if (mode == FlightMode.Angle)
        {
            return new Vector3(anglePitchRate, acroYaw, angleRollZRate);
        }

        // Horizon mode: smooth blend from Angle near center to Acro at high stick deflection
        float stickDeflection = MathF.Max(MathF.Abs(rollStick), MathF.Abs(pitchStick));
        float t = Math.Clamp(stickDeflection / HorizonFullAcroDeflection, 0f, 1f);
        float acroBlend = t * t * (3f - (2f * t));

        float horizonPitch = anglePitchRate + ((acroPitch - anglePitchRate) * acroBlend);
        float horizonRollZ = angleRollZRate + ((acroRollZ - angleRollZRate) * acroBlend);
        return new Vector3(horizonPitch, acroYaw, horizonRollZ);
    }

    private static float ComputeSigned3DThrottle(float rawThrottle)
    {
        float delta = rawThrottle - 0.5f;
        float absDelta = MathF.Abs(delta);
        if (absDelta <= ThreeDThrottleDeadband)
        {
            return 0f;
        }

        float span = 0.5f - ThreeDThrottleDeadband;
        float magnitude = Math.Clamp((absDelta - ThreeDThrottleDeadband) / span, 0f, 1f);
        return MathF.CopySign(magnitude, delta);
    }

    private static void MixQuadX3DMotors(float signedThrottle, Vector3 pidCmd, Span<float> targets)
    {
        float baseThrottle = signedThrottle > 0f
            ? Math.Clamp(signedThrottle, ArmedIdleMotorFloor, 1f)
            : signedThrottle < 0f
                ? Math.Clamp(signedThrottle, -1f, -ArmedIdleMotorFloor)
                : 0f;

        // Same orthogonal Quad-X signs work identically across [-1, +1] because signedThrust = m * |m|
        // has strictly positive derivative d(m|m|)/dm = 2|m| >= 0 on both thrust sides.
        float d0 = pidCmd.X - pidCmd.Z + pidCmd.Y;
        float d1 = pidCmd.X + pidCmd.Z - pidCmd.Y;
        float d2 = -pidCmd.X - pidCmd.Z - pidCmd.Y;
        float d3 = -pidCmd.X + pidCmd.Z + pidCmd.Y;

        float minD = MathF.Min(MathF.Min(d0, d1), MathF.Min(d2, d3));
        float maxD = MathF.Max(MathF.Max(d0, d1), MathF.Max(d2, d3));
        float span = maxD - minD;
        const float availableRange = 2f;

        if (span > availableRange && span > 1e-6f)
        {
            float scale = availableRange / span;
            d0 *= scale;
            d1 *= scale;
            d2 *= scale;
            d3 *= scale;
        }

        targets[0] = baseThrottle + d0;
        targets[1] = baseThrottle + d1;
        targets[2] = baseThrottle + d2;
        targets[3] = baseThrottle + d3;

        float minM = MathF.Min(MathF.Min(targets[0], targets[1]), MathF.Min(targets[2], targets[3]));
        float maxM = MathF.Max(MathF.Max(targets[0], targets[1]), MathF.Max(targets[2], targets[3]));

        if (maxM > 1f)
        {
            float shift = maxM - 1f;
            for (int i = 0; i < MotorModel.MotorCount; i++)
            {
                targets[i] -= shift;
            }
        }
        else if (minM < -1f)
        {
            float shift = -1f - minM;
            for (int i = 0; i < MotorModel.MotorCount; i++)
            {
                targets[i] += shift;
            }
        }

        for (int i = 0; i < MotorModel.MotorCount; i++)
        {
            targets[i] = Math.Clamp(targets[i], -1f, 1f);
        }
    }

    private static void MixQuadXMotors(float throttle, Vector3 pidCmd, Span<float> targets)
    {
        float baseThrottle = Math.Clamp(throttle, ArmedIdleMotorFloor, 1f);

        // Orthogonal Quad-X Props-In mixer:
        //   0 (FL: -X, -Z, CW,  yaw reaction +Y): +Pitch -RollZ +Yaw
        //   1 (FR: +X, -Z, CCW, yaw reaction -Y): +Pitch +RollZ -Yaw
        //   2 (RL: -X, +Z, CCW, yaw reaction -Y): -Pitch -RollZ -Yaw
        //   3 (RR: +X, +Z, CW,  yaw reaction +Y): -Pitch +RollZ +Yaw
        float d0 = pidCmd.X - pidCmd.Z + pidCmd.Y;
        float d1 = pidCmd.X + pidCmd.Z - pidCmd.Y;
        float d2 = -pidCmd.X - pidCmd.Z - pidCmd.Y;
        float d3 = -pidCmd.X + pidCmd.Z + pidCmd.Y;

        float minD = MathF.Min(MathF.Min(d0, d1), MathF.Min(d2, d3));
        float maxD = MathF.Max(MathF.Max(d0, d1), MathF.Max(d2, d3));
        float span = maxD - minD;
        float availableRange = 1f - ArmedIdleMotorFloor;

        if (span > availableRange && span > 1e-6f)
        {
            float scale = availableRange / span;
            d0 *= scale;
            d1 *= scale;
            d2 *= scale;
            d3 *= scale;
        }

        targets[0] = baseThrottle + d0;
        targets[1] = baseThrottle + d1;
        targets[2] = baseThrottle + d2;
        targets[3] = baseThrottle + d3;

        float minM = MathF.Min(MathF.Min(targets[0], targets[1]), MathF.Min(targets[2], targets[3]));
        float maxM = MathF.Max(MathF.Max(targets[0], targets[1]), MathF.Max(targets[2], targets[3]));

        if (maxM > 1f)
        {
            float shift = maxM - 1f;
            for (int i = 0; i < MotorModel.MotorCount; i++)
            {
                targets[i] -= shift;
            }
        }
        else if (minM < ArmedIdleMotorFloor)
        {
            float shift = ArmedIdleMotorFloor - minM;
            for (int i = 0; i < MotorModel.MotorCount; i++)
            {
                targets[i] += shift;
            }
        }

        for (int i = 0; i < MotorModel.MotorCount; i++)
        {
            targets[i] = Math.Clamp(targets[i], ArmedIdleMotorFloor, 1f);
        }
    }

    private static void ComputeTurtleTargets(float rollStick, float pitchStick, Span<float> targets)
    {
        float rollCmd = MathF.Abs(rollStick) > TurtleDeadzone ? rollStick : 0f;
        float pitchCmd = MathF.Abs(pitchStick) > TurtleDeadzone ? pitchStick : 0f;

        if (rollCmd == 0f && pitchCmd == 0f)
        {
            targets.Clear();
            return;
        }

        // Reversed motor thrust (body -Y = world +Y when inverted) on the selected pair
        // generates upright flipping torque matching right-handed Roll/Pitch conventions:
        //   +Roll stick -> -Z torque -> reverse FR (1) & RR (3)
        //   -Roll stick -> +Z torque -> reverse FL (0) & RL (2)
        //   +Pitch stick -> +X torque -> reverse RL (2) & RR (3)
        //   -Pitch stick -> -X torque -> reverse FL (0) & FR (1)
        float m0 = MathF.Max(0f, -pitchCmd) + MathF.Max(0f, -rollCmd);
        float m1 = MathF.Max(0f, -pitchCmd) + MathF.Max(0f, rollCmd);
        float m2 = MathF.Max(0f, pitchCmd) + MathF.Max(0f, -rollCmd);
        float m3 = MathF.Max(0f, pitchCmd) + MathF.Max(0f, rollCmd);

        targets[0] = -Math.Clamp(m0 * TurtleMaxReverseSpeed, 0f, TurtleMaxReverseSpeed);
        targets[1] = -Math.Clamp(m1 * TurtleMaxReverseSpeed, 0f, TurtleMaxReverseSpeed);
        targets[2] = -Math.Clamp(m2 * TurtleMaxReverseSpeed, 0f, TurtleMaxReverseSpeed);
        targets[3] = -Math.Clamp(m3 * TurtleMaxReverseSpeed, 0f, TurtleMaxReverseSpeed);
    }

    private void EnsurePid(QuadParameters quad)
    {
        if (_pid is null)
        {
            _pid = new PidController(quad.PidGains);
        }
        else if (!ReferenceEquals(_pid.Gains, quad.PidGains))
        {
            _pid.SetGains(quad.PidGains);
        }
    }

    private FlightState BuildFlightState(
        Vector3 pos,
        Vector3 vel,
        Quaternion ori,
        Vector3 angVelLocal,
        float propwashLevel,
        FlightMode flightMode,
        bool damageEnabled = true,
        float groundEffectFactor = 1.0f,
        Vector3 ambientWindWorld = default,
        bool airmodeEnabled = true)
    {
        var rpms = new float[MotorModel.MotorCount];
        var normalized = new float[MotorModel.MotorCount];
        var efficiency = new float[MotorModel.MotorCount];
        var propBent = new bool[MotorModel.MotorCount];
        var motorBroken = new bool[MotorModel.MotorCount];

        Array.Copy(_motors.Rpms, rpms, MotorModel.MotorCount);
        Array.Copy(_motors.NormalizedSpeed, normalized, MotorModel.MotorCount);
        if (damageEnabled)
        {
            Array.Copy(_damage.MotorEfficiency, efficiency, MotorModel.MotorCount);
            Array.Copy(_damage.PropBent, propBent, MotorModel.MotorCount);
            Array.Copy(_damage.MotorBroken, motorBroken, MotorModel.MotorCount);
        }
        else
        {
            Array.Copy(HealthyMotorEfficiency, efficiency, MotorModel.MotorCount);
        }

        return new FlightState
        {
            Position = pos,
            LinearVelocity = vel,
            Orientation = ori,
            AngularVelocityLocal = angVelLocal,
            MotorRpms = rpms,
            MotorNormalized = normalized,
            BatteryVoltage = _battery.Voltage,
            CellVoltage = _battery.CellVoltage,
            CurrentAmps = _battery.CurrentAmps,
            BatteryPercent = _battery.BatteryPercent,
            PropwashLevel = propwashLevel,
            IsArmed = _arming.Current.IsArmed,
            IsTurtleActive = _arming.Current.IsTurtleActive,
            PreArmBlockedReason = _arming.Current.PreArmBlockedReason,
            FlightMode = flightMode,
            AirmodeEnabled = airmodeEnabled,
            MotorEfficiency = efficiency,
            PropBent = propBent,
            MotorBroken = motorBroken,
            VibrationLevel = damageEnabled ? _damage.VibrationLevel : 0f,
            GroundEffectFactor = float.IsFinite(groundEffectFactor) ? groundEffectFactor : 1.0f,
            AmbientWindWorld = SanitizeVector(ambientWindWorld),
        };
    }

    private static float SanitizeClamped(float value, float min, float max) =>
        float.IsFinite(value) ? Math.Clamp(value, min, max) : 0f;

    private static Vector3 SanitizeVector(Vector3 v) => new(
        float.IsFinite(v.X) ? v.X : 0f,
        float.IsFinite(v.Y) ? v.Y : 0f,
        float.IsFinite(v.Z) ? v.Z : 0f);

    private static Vector3 ClampVector(Vector3 v, float min, float max) => new(
        Math.Clamp(v.X, min, max),
        Math.Clamp(v.Y, min, max),
        Math.Clamp(v.Z, min, max));

    private static Quaternion SanitizeQuaternion(Quaternion q)
    {
        if (!float.IsFinite(q.X) || !float.IsFinite(q.Y) || !float.IsFinite(q.Z) || !float.IsFinite(q.W))
        {
            return Quaternion.Identity;
        }

        float lenSq = q.LengthSquared();
        if (!float.IsFinite(lenSq) || lenSq < 1e-12f)
        {
            return Quaternion.Identity;
        }

        return Quaternion.Normalize(q);
    }
}
