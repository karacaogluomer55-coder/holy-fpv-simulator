using System.Numerics;
using HolyFpv.Core.Input;
using HolyFpv.Core.Physics;
using HolyFpv.Core.Presets;
using Xunit;

namespace HolyFpv.Core.Tests.Physics;

public sealed class QuadPhysicsStepperTests
{
    [Fact]
    public void DisarmedQuad_ProducesZeroMotorThrust()
    {
        QuadParameters quad = DronePresetCatalog.Freestyle5In6S;
        var stepper = new QuadPhysicsStepper();
        FlightState state = stepper.Reset(Vector3.Zero, Quaternion.Identity, quad, requireManualArm: true);

        var input = new StickCommand(
            Throttle: 0.85f,
            Roll: 0.5f,
            Pitch: -0.4f,
            Yaw: 0.3f,
            ArmSwitch: false,
            TurtleSwitch: false);

        PhysicsStepOutput output = default!;
        for (int i = 0; i < 60; i++)
        {
            output = stepper.Step(
                state,
                input,
                quad,
                damageEnabled: true,
                infiniteBattery: true,
                requireManualArm: true,
                dt: 1f / 240f,
                substeps: 2);
            state = output.UpdatedState with { LinearVelocity = Vector3.Zero, Position = Vector3.Zero };
        }

        Assert.False(output.UpdatedState.IsArmed);
        Assert.Equal(Vector3.Zero, output.WorldThrustForce);
        Assert.Equal(Vector3.Zero, output.LocalTorque);
        Assert.Equal(Vector3.Zero, output.WorldTorque);
        Assert.All(stepper.Motors.ThrustsN, thrust => Assert.Equal(0f, thrust, precision: 5));
        Assert.All(output.UpdatedState.MotorRpms, rpm => Assert.Equal(0f, rpm, precision: 4));
        Assert.All(output.UpdatedState.MotorNormalized, norm => Assert.Equal(0f, norm, precision: 4));
    }

    [Fact]
    public void HoverThrottle_BalancesGravityWithinTwoPercent()
    {
        QuadParameters quad = DronePresetCatalog.Freestyle5In6S with { ThrottleExpo = 0f };
        var stepper = new QuadPhysicsStepper();
        FlightState state = stepper.Reset(Vector3.Zero, Quaternion.Identity, quad, requireManualArm: false);

        float gravityN = quad.EffectiveMassKg * QuadPhysicsStepper.GravityMps2;
        float hoverThrottle = MathF.Sqrt(gravityN / (4f * quad.EffectiveMaxThrustPerMotorN));
        var input = new StickCommand(Throttle: hoverThrottle);

        // Spin up motors to steady state while holding quad fixed at hover pose (zero airspeed)
        PhysicsStepOutput output = default!;
        for (int i = 0; i < 240; i++)
        {
            output = stepper.Step(
                state,
                input,
                quad,
                damageEnabled: false,
                infiniteBattery: true,
                requireManualArm: false,
                dt: 1f / 240f,
                substeps: 2);

            state = output.UpdatedState with
            {
                Position = Vector3.Zero,
                LinearVelocity = Vector3.Zero,
                Orientation = Quaternion.Identity,
                AngularVelocityLocal = Vector3.Zero,
            };
        }

        float thrustY = output.WorldForce.Y;
        float relativeError = MathF.Abs(thrustY - gravityN) / gravityN;

        Assert.True(
            relativeError <= 0.02f,
            $"Expected hover thrust ({thrustY:F3} N) to match gravity ({gravityN:F3} N) within 2%, actual error={relativeError:P2}.");
        Assert.True(MathF.Abs(output.NetWorldForce.Y) <= gravityN * 0.02f);
        Assert.True(output.LocalTorque.Length() < 1e-4f);
    }

    [Fact]
    public void HighSpeedDescent_WithThrottleCatch_RaisesPropwashLevelAndDrag()
    {
        QuadParameters quad = DronePresetCatalog.Freestyle5In6S;
        var calmStepper = new QuadPhysicsStepper();
        FlightState calmState = calmStepper.Reset(Vector3.Zero, Quaternion.Identity, quad, requireManualArm: false);

        var descentStepper = new QuadPhysicsStepper();
        FlightState descentState = descentStepper.Reset(Vector3.Zero, Quaternion.Identity, quad, requireManualArm: false);

        // Calm upright forward/level hover baseline (v_local.Y == 0)
        var catchInput = new StickCommand(Throttle: 0.65f);
        PhysicsStepOutput calmOut = default!;
        PhysicsStepOutput descentOut = default!;

        for (int i = 0; i < 60; i++)
        {
            // Ramp throttle from low (0.10) to high (0.75) to simulate catching a fast dive
            float throttle = i < 20 ? 0.10f : 0.75f;
            catchInput = new StickCommand(Throttle: throttle);

            calmState = calmState with
            {
                LinearVelocity = Vector3.Zero,
                Orientation = Quaternion.Identity,
                AngularVelocityLocal = Vector3.Zero,
            };
            calmOut = calmStepper.Step(
                calmState,
                catchInput,
                quad,
                damageEnabled: false,
                infiniteBattery: true,
                requireManualArm: false,
                dt: 1f / 240f,
                substeps: 2);
            calmState = calmOut.UpdatedState;

            descentState = descentState with
            {
                LinearVelocity = new Vector3(0f, -12f, 0f),
                Orientation = Quaternion.Identity,
                AngularVelocityLocal = Vector3.Zero,
            };
            descentOut = descentStepper.Step(
                descentState,
                catchInput,
                quad,
                damageEnabled: false,
                infiniteBattery: true,
                requireManualArm: false,
                dt: 1f / 240f,
                substeps: 2);
            descentState = descentOut.UpdatedState;
        }

        Assert.Equal(0f, calmOut.UpdatedState.PropwashLevel, precision: 4);
        Assert.True(
            descentOut.UpdatedState.PropwashLevel > 0.2f,
            $"Expected strong propwash during -12 m/s descent catch, got {descentOut.UpdatedState.PropwashLevel}.");
        // Upward drag + thrust during fast downward descent must exceed calm thrust-only vertical force
        Assert.True(
            descentOut.WorldForce.Y > calmOut.WorldForce.Y + 5f,
            $"Expected turbulent aerodynamic drag to increase upward force during fast descent. descent={descentOut.WorldForce.Y:F2}N, calm={calmOut.WorldForce.Y:F2}N.");
        Assert.True(
            descentOut.CameraShakeIntensity > calmOut.CameraShakeIntensity,
            "Expected propwash to increase camera shake intensity.");
    }

    [Fact]
    public void TurtleMode_WhenInverted_ProducesUprightFlippingTorque()
    {
        QuadParameters quad = DronePresetCatalog.Freestyle5In6S;
        var stepper = new QuadPhysicsStepper();

        // Inverted 180 degrees around Z axis (body +Y points world -Y)
        Quaternion inverted = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI);
        FlightState state = stepper.Reset(Vector3.Zero, inverted, quad, requireManualArm: false);

        var turtleRollRight = new StickCommand(
            Throttle: 0f,
            Roll: 1.0f,
            Pitch: 0f,
            Yaw: 0f,
            ArmSwitch: false,
            TurtleSwitch: true);

        PhysicsStepOutput output = default!;
        for (int i = 0; i < 40; i++)
        {
            output = stepper.Step(
                state,
                turtleRollRight,
                quad,
                damageEnabled: false,
                infiniteBattery: true,
                requireManualArm: false,
                dt: 1f / 240f,
                substeps: 2);
            state = output.UpdatedState with
            {
                Position = Vector3.Zero,
                LinearVelocity = Vector3.Zero,
                Orientation = inverted,
                AngularVelocityLocal = Vector3.Zero,
            };
        }

        Assert.True(output.UpdatedState.IsTurtleActive);
        // Opposite pair spins reversed (negative normalized speed)
        Assert.True(output.UpdatedState.MotorNormalized[1] < -0.2f);
        Assert.True(output.UpdatedState.MotorNormalized[3] < -0.2f);
        Assert.Equal(0f, output.UpdatedState.MotorNormalized[0], precision: 4);
        Assert.Equal(0f, output.UpdatedState.MotorNormalized[2], precision: 4);
        // Produces strong roll flipping torque about Z
        Assert.True(
            output.LocalTorque.Z < -0.3f,
            $"Expected strong flipping roll torque in Turtle Mode, got LocalTorque={output.LocalTorque}.");

        // Now integrate freely from inverted pose and confirm orientation moves toward upright (worldUp.Y increases from -1)
        FlightState freeState = stepper.Reset(Vector3.Zero, inverted, quad, requireManualArm: false);
        float startUpY = Vector3.Transform(Vector3.UnitY, freeState.Orientation).Y;
        for (int i = 0; i < 60; i++)
        {
            freeState = stepper.Step(
                freeState,
                turtleRollRight,
                quad,
                damageEnabled: false,
                infiniteBattery: true,
                requireManualArm: false,
                dt: 1f / 240f,
                substeps: 2).UpdatedState;
        }

        float endUpY = Vector3.Transform(Vector3.UnitY, freeState.Orientation).Y;
        Assert.True(
            endUpY > startUpY + 0.5f,
            $"Expected Turtle Mode to flip quad toward upright: startUpY={startUpY:F3}, endUpY={endUpY:F3}.");
    }

    [Fact]
    public void ExtremeDtAndNaNInputs_AreClamped_AndNeverProduceNaNOutput()
    {
        QuadParameters quad = DronePresetCatalog.Freestyle5In6S;
        var stepper = new QuadPhysicsStepper();
        FlightState corruptedState = new()
        {
            Position = new Vector3(float.NaN, float.PositiveInfinity, float.NegativeInfinity),
            LinearVelocity = new Vector3(float.PositiveInfinity, float.NaN, 10f),
            Orientation = new Quaternion(float.NaN, 0f, float.PositiveInfinity, float.NaN),
            AngularVelocityLocal = new Vector3(float.NaN, float.NegativeInfinity, float.PositiveInfinity),
            IsArmed = true,
            FlightMode = FlightMode.Angle,
        };

        var corruptedCommand = new StickCommand(
            Throttle: float.NaN,
            Roll: float.PositiveInfinity,
            Pitch: float.NegativeInfinity,
            Yaw: float.NaN,
            ArmSwitch: true,
            TurtleSwitch: false);

        // Alt-tab lag spike (dt = 0.5s) and absurd substeps
        PhysicsStepOutput output = stepper.Step(
            corruptedState,
            corruptedCommand,
            quad,
            damageEnabled: true,
            infiniteBattery: false,
            requireManualArm: false,
            dt: 0.5f,
            substeps: 999);

        AssertFinite(output.WorldForce);
        AssertFinite(output.NetWorldForce);
        AssertFinite(output.WorldTorque);
        AssertFinite(output.LocalTorque);
        Assert.True(float.IsFinite(output.CameraShakeIntensity));
        Assert.InRange(output.CameraShakeIntensity, 0f, 1f);

        FlightState next = output.UpdatedState;
        AssertFinite(next.Position);
        AssertFinite(next.LinearVelocity);
        AssertFinite(next.AngularVelocityLocal);
        Assert.True(
            float.IsFinite(next.Orientation.X)
            && float.IsFinite(next.Orientation.Y)
            && float.IsFinite(next.Orientation.Z)
            && float.IsFinite(next.Orientation.W));
        Assert.Equal(1f, next.Orientation.Length(), precision: 3);
        Assert.True(float.IsFinite(next.BatteryVoltage));
        Assert.True(float.IsFinite(next.CellVoltage));
        Assert.True(float.IsFinite(next.CurrentAmps));
        Assert.True(float.IsFinite(next.BatteryPercent));
        Assert.True(float.IsFinite(next.PropwashLevel));
        Assert.True(float.IsFinite(next.VibrationLevel));
        Assert.All(next.MotorRpms, rpm => Assert.True(float.IsFinite(rpm)));
        Assert.All(next.MotorNormalized, m => Assert.True(float.IsFinite(m)));

        // Also verify negative and NaN dt are safely handled
        PhysicsStepOutput nanDtOut = stepper.Step(
            next,
            new StickCommand(Throttle: 0.5f, Roll: 0.5f),
            quad,
            damageEnabled: false,
            infiniteBattery: true,
            requireManualArm: false,
            dt: float.NaN,
            substeps: 0);

        AssertFinite(nanDtOut.WorldForce);
        AssertFinite(nanDtOut.WorldTorque);
        AssertFinite(nanDtOut.LocalTorque);
    }

    [Fact]
    public void AcroRollPitchYaw_ProduceExpectedRightHandedTorqueDirections()
    {
        QuadParameters quad = DronePresetCatalog.Freestyle5In6S;

        // 1. Positive Pitch stick -> nose up -> +X torque (front motors 0,1 > rear motors 2,3)
        PhysicsStepOutput pitchOut = StepWithStick(quad, new StickCommand(Throttle: 0.5f, Pitch: 1.0f));
        Assert.True(pitchOut.LocalTorque.X > 0.2f, $"Expected +X nose-up torque, got {pitchOut.LocalTorque}");
        Assert.True(MathF.Abs(pitchOut.LocalTorque.Y) < 0.05f);
        Assert.True(MathF.Abs(pitchOut.LocalTorque.Z) < 0.05f);
        Assert.True(pitchOut.UpdatedState.MotorNormalized[0] > pitchOut.UpdatedState.MotorNormalized[2]);
        Assert.True(pitchOut.UpdatedState.MotorNormalized[1] > pitchOut.UpdatedState.MotorNormalized[3]);

        // 2. Positive Roll stick (stick right) -> bank right -> -Z torque (left motors 0,2 > right motors 1,3)
        PhysicsStepOutput rollOut = StepWithStick(quad, new StickCommand(Throttle: 0.5f, Roll: 1.0f));
        Assert.True(rollOut.LocalTorque.Z < -0.2f, $"Expected -Z bank-right torque, got {rollOut.LocalTorque}");
        Assert.True(MathF.Abs(rollOut.LocalTorque.X) < 0.05f);
        Assert.True(MathF.Abs(rollOut.LocalTorque.Y) < 0.05f);
        Assert.True(rollOut.UpdatedState.MotorNormalized[0] > rollOut.UpdatedState.MotorNormalized[1]);
        Assert.True(rollOut.UpdatedState.MotorNormalized[2] > rollOut.UpdatedState.MotorNormalized[3]);

        // 3. Positive Yaw stick (stick right) -> yaw right (CW from above) -> -Y torque (CCW motors 1,2 > CW motors 0,3)
        PhysicsStepOutput yawOut = StepWithStick(quad, new StickCommand(Throttle: 0.5f, Yaw: 1.0f));
        Assert.True(yawOut.LocalTorque.Y < -0.02f, $"Expected -Y yaw-right torque, got {yawOut.LocalTorque}");
        Assert.True(MathF.Abs(yawOut.LocalTorque.X) < 0.05f);
        Assert.True(MathF.Abs(yawOut.LocalTorque.Z) < 0.05f);
        Assert.True(yawOut.UpdatedState.MotorNormalized[1] > yawOut.UpdatedState.MotorNormalized[0]);
        Assert.True(yawOut.UpdatedState.MotorNormalized[2] > yawOut.UpdatedState.MotorNormalized[3]);
    }

    [Fact]
    public void AngleMode_RestoresLevelAttitudeWhenSticksCentered()
    {
        QuadParameters quad = DronePresetCatalog.Freestyle5In6S;
        var stepper = new QuadPhysicsStepper();

        // Start tilted 30 degrees pitch nose-up (+X) and 25 degrees bank right (-Z)
        Quaternion tilted =
            Quaternion.CreateFromAxisAngle(Vector3.UnitX, 30f * MathF.PI / 180f)
            * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -25f * MathF.PI / 180f);

        FlightState state = stepper.Reset(Vector3.Zero, tilted, quad, requireManualArm: false);
        state = state with { FlightMode = FlightMode.Angle };

        float gravityN = quad.EffectiveMassKg * QuadPhysicsStepper.GravityMps2;
        float hoverThrottle = MathF.Sqrt(gravityN / (4f * quad.EffectiveMaxThrustPerMotorN));
        var centeredAngleCmd = new StickCommand(
            Throttle: hoverThrottle,
            Roll: 0f,
            Pitch: 0f,
            Yaw: 0f,
            RequestedFlightMode: FlightMode.Angle);

        float initialUpY = Vector3.Transform(Vector3.UnitY, state.Orientation).Y;

        // Run for 1.0 second at 240 Hz (480 Hz internal substeps)
        for (int i = 0; i < 240; i++)
        {
            state = stepper.Step(
                state,
                centeredAngleCmd,
                quad,
                damageEnabled: false,
                infiniteBattery: true,
                requireManualArm: false,
                dt: 1f / 240f,
                substeps: 2).UpdatedState;
        }

        Vector3 finalUp = Vector3.Transform(Vector3.UnitY, state.Orientation);
        float tiltRad = MathF.Acos(Math.Clamp(finalUp.Y, -1f, 1f));
        float tiltDeg = tiltRad * 180f / MathF.PI;

        Assert.True(initialUpY < 0.85f);
        Assert.True(
            tiltDeg < 5f,
            $"Expected Angle mode to self-level to within 5 deg after 1s, actual tilt={tiltDeg:F2} deg (up={finalUp}).");
    }

    [Fact]
    public void HorizonMode_SelfLevelsAtCenter_AndAllowsAcroFlipAtFullDeflection()
    {
        QuadParameters quad = DronePresetCatalog.Freestyle5In6S;
        var stepper = new QuadPhysicsStepper();

        Quaternion tilted = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -25f * MathF.PI / 180f);
        FlightState state = stepper.Reset(Vector3.Zero, tilted, quad, requireManualArm: false);

        float gravityN = quad.EffectiveMassKg * QuadPhysicsStepper.GravityMps2;
        float hoverThrottle = MathF.Sqrt(gravityN / (4f * quad.EffectiveMaxThrustPerMotorN));

        // Centered sticks -> behaves like Angle mode and levels out
        var centeredHorizon = new StickCommand(Throttle: hoverThrottle, RequestedFlightMode: FlightMode.Horizon);
        for (int i = 0; i < 240; i++)
        {
            state = stepper.Step(state, centeredHorizon, quad, false, true, false, 1f / 240f, 2).UpdatedState;
        }

        Vector3 leveledUp = Vector3.Transform(Vector3.UnitY, state.Orientation);
        Assert.True(leveledUp.Y > 0.99f, $"Expected Horizon mode to self-level at center stick, up={leveledUp}.");

        // Full roll stick -> transitions to Acro rate and passes 90 deg bank (beyond MaxAngleDeg = 55)
        var fullRollHorizon = new StickCommand(Throttle: hoverThrottle, Roll: 1.0f, RequestedFlightMode: FlightMode.Horizon);
        float minUpY = 1f;
        for (int i = 0; i < 90; i++)
        {
            state = stepper.Step(state, fullRollHorizon, quad, false, true, false, 1f / 240f, 2).UpdatedState;
            minUpY = MathF.Min(minUpY, Vector3.Transform(Vector3.UnitY, state.Orientation).Y);
        }

        Assert.True(minUpY < 0f, $"Expected Horizon mode at full stick to flip past 90 deg (Acro blend), minUpY={minUpY:F3}.");
    }

    [Fact]
    public void Stepper_ApplyCollisionImpulse_DegradesMotorThrustAndRaisesShakeWhenDamageEnabled()
    {
        QuadParameters quad = DronePresetCatalog.Freestyle5In6S;
        var healthyStepper = new QuadPhysicsStepper();
        FlightState healthyState = healthyStepper.Reset(Vector3.Zero, Quaternion.Identity, quad, requireManualArm: false);

        var damagedStepper = new QuadPhysicsStepper();
        FlightState damagedState = damagedStepper.Reset(Vector3.Zero, Quaternion.Identity, quad, requireManualArm: false);
        damagedStepper.ApplyCollisionImpulse(impulseNs: 8.0f, localHitPoint: new Vector3(-0.1f, 0f, -0.1f), damageEnabled: true);

        var cmd = new StickCommand(Throttle: 0.5f);
        PhysicsStepOutput healthyOut = default!;
        PhysicsStepOutput damagedOut = default!;

        for (int i = 0; i < 60; i++)
        {
            healthyOut = healthyStepper.Step(healthyState, cmd, quad, damageEnabled: true, infiniteBattery: true, requireManualArm: false, dt: 1f / 240f, substeps: 2);
            healthyState = healthyOut.UpdatedState with { LinearVelocity = Vector3.Zero, Orientation = Quaternion.Identity, AngularVelocityLocal = Vector3.Zero };

            damagedOut = damagedStepper.Step(damagedState, cmd, quad, damageEnabled: true, infiniteBattery: true, requireManualArm: false, dt: 1f / 240f, substeps: 2);
            damagedState = damagedOut.UpdatedState with { LinearVelocity = Vector3.Zero, Orientation = Quaternion.Identity, AngularVelocityLocal = Vector3.Zero };
        }

        Assert.True(damagedOut.UpdatedState.PropBent[0]);
        Assert.True(damagedOut.WorldThrustForce.Y < healthyOut.WorldThrustForce.Y);
        Assert.True(damagedOut.CameraShakeIntensity > healthyOut.CameraShakeIntensity);
    }

    [Fact]
    public void PureAcro_ZeroStick_HoldsTiltedAttitudeWithZeroAutoLeveling()
    {
        QuadParameters quad = DronePresetCatalog.Freestyle5In6S;
        var stepper = new QuadPhysicsStepper();

        // Start tilted 45 deg roll right (-Z) & 30 deg pitch nose-up (+X)
        Quaternion initialTilted =
            Quaternion.CreateFromAxisAngle(Vector3.UnitX, 30f * MathF.PI / 180f)
            * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -45f * MathF.PI / 180f);
        FlightState state = stepper.Reset(Vector3.Zero, initialTilted, quad, requireManualArm: false);

        var zeroStickAcro = new StickCommand(
            Throttle: 0.45f,
            Roll: 0f,
            Pitch: 0f,
            Yaw: 0f,
            RequestedFlightMode: FlightMode.Acro);

        // Hold zero stick for 1.0 second at 240 Hz (480 Hz internal substeps)
        for (int i = 0; i < 240; i++)
        {
            state = stepper.Step(
                state,
                zeroStickAcro,
                quad,
                damageEnabled: false,
                infiniteBattery: true,
                requireManualArm: false,
                dt: 1f / 240f,
                substeps: 2).UpdatedState;
        }

        float dot = MathF.Abs(Quaternion.Dot(Quaternion.Normalize(initialTilted), Quaternion.Normalize(state.Orientation)));
        float driftDeg = 2f * MathF.Acos(Math.Clamp(dot, -1f, 1f)) * (180f / MathF.PI);

        Assert.Equal(FlightMode.Acro, state.FlightMode);
        Assert.True(
            driftDeg < 2.0f,
            $"Expected pure Acro to hold exact 45°/30° attitude with < 2 deg drift (zero auto-leveling), actual drift={driftDeg:F2} deg.");
    }

    [Fact]
    public void AcroTrainer_HoldsTiltAtZeroStick_AndClampsFullRollNearMaxAngle()
    {
        QuadParameters quad = DronePresetCatalog.Freestyle5In6S with { MaxAngleDeg = 45f };
        var holdStepper = new QuadPhysicsStepper();

        // 1) Starting tilted 30 deg (< 45 deg limit) with zero stick must NOT self-level back toward 0 deg
        Quaternion tilted30 = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -30f * MathF.PI / 180f);
        FlightState holdState = holdStepper.Reset(Vector3.Zero, tilted30, quad, requireManualArm: false);
        var zeroStickTrainer = new StickCommand(
            Throttle: 0.45f,
            Roll: 0f,
            Pitch: 0f,
            Yaw: 0f,
            RequestedFlightMode: FlightMode.AcroTrainer);

        for (int i = 0; i < 240; i++)
        {
            holdState = holdStepper.Step(
                holdState,
                zeroStickTrainer,
                quad,
                damageEnabled: false,
                infiniteBattery: true,
                requireManualArm: false,
                dt: 1f / 240f,
                substeps: 2).UpdatedState;
        }

        Vector3 holdUp = Vector3.Transform(Vector3.UnitY, holdState.Orientation);
        float holdTiltDeg = MathF.Acos(Math.Clamp(holdUp.Y, -1f, 1f)) * (180f / MathF.PI);
        Assert.Equal(FlightMode.AcroTrainer, holdState.FlightMode);
        Assert.InRange(holdTiltDeg, 28f, 32f);

        // 2) Full roll stick from level must stop cleanly near MaxAngleDeg (45 deg) without flipping over
        var limitStepper = new QuadPhysicsStepper();
        FlightState limitState = limitStepper.Reset(Vector3.Zero, Quaternion.Identity, quad, requireManualArm: false);
        var fullRollTrainer = new StickCommand(
            Throttle: 0.50f,
            Roll: 1.0f,
            Pitch: 0f,
            Yaw: 0f,
            RequestedFlightMode: FlightMode.AcroTrainer);

        float maxObservedTiltDeg = 0f;
        for (int i = 0; i < 240; i++)
        {
            limitState = limitStepper.Step(
                limitState,
                fullRollTrainer,
                quad,
                damageEnabled: false,
                infiniteBattery: true,
                requireManualArm: false,
                dt: 1f / 240f,
                substeps: 2).UpdatedState;

            Vector3 up = Vector3.Transform(Vector3.UnitY, limitState.Orientation);
            float tiltDeg = MathF.Acos(Math.Clamp(up.Y, -1f, 1f)) * (180f / MathF.PI);
            maxObservedTiltDeg = MathF.Max(maxObservedTiltDeg, tiltDeg);
        }

        Vector3 finalUp = Vector3.Transform(Vector3.UnitY, limitState.Orientation);
        float finalTiltDeg = MathF.Acos(Math.Clamp(finalUp.Y, -1f, 1f)) * (180f / MathF.PI);

        Assert.True(finalUp.Y > 0.5f, $"Expected AcroTrainer never to flip inverted, finalUp={finalUp}.");
        Assert.InRange(finalTiltDeg, 40f, 50f);
        Assert.True(maxObservedTiltDeg < 55f, $"Expected minimal overshoot past 45 deg limit, peak={maxObservedTiltDeg:F2} deg.");
    }

    [Fact]
    public void Inverted3D_LowThrottleWhileInverted_ProducesUpwardWorldLiftAndInvertedClimb()
    {
        QuadParameters quad = DronePresetCatalog.Freestyle5In6S;
        float gravityN = quad.EffectiveMassKg * QuadPhysicsStepper.GravityMps2;

        var stepper = new QuadPhysicsStepper();
        Quaternion inverted = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI);
        FlightState state = stepper.Reset(Vector3.Zero, inverted, quad, requireManualArm: false);

        // Throttle < 0.3 while inverted -> negative body thrust -> upward world thrust (+Y)
        var invertedClimbCmd = new StickCommand(
            Throttle: 0.20f,
            Roll: 0f,
            Pitch: 0f,
            Yaw: 0f,
            RequestedFlightMode: FlightMode.Inverted3D);

        PhysicsStepOutput lastOut = default!;
        for (int i = 0; i < 120; i++)
        {
            lastOut = stepper.Step(
                state,
                invertedClimbCmd,
                quad,
                damageEnabled: false,
                infiniteBattery: true,
                requireManualArm: false,
                dt: 1f / 240f,
                substeps: 2);
            state = lastOut.UpdatedState;
        }

        Assert.Equal(FlightMode.Inverted3D, state.FlightMode);
        Assert.All(state.MotorNormalized, m => Assert.True(m < -0.4f, $"Expected reversed motor spin in 3D inverted climb, got {m:F3}."));
        Assert.True(
            lastOut.WorldThrustForce.Y > gravityN,
            $"Expected upward world thrust ({lastOut.WorldThrustForce.Y:F2}N) > gravity ({gravityN:F2}N) while inverted.");
        Assert.True(
            state.LinearVelocity.Y > 1.0f && state.Position.Y > 0.2f,
            $"Expected positive inverted climb: velY={state.LinearVelocity.Y:F2} m/s, posY={state.Position.Y:F2} m.");

        // Center throttle deadband (0.50 +/- 0.04) with zero stick produces ~zero thrust
        var deadbandStepper = new QuadPhysicsStepper();
        FlightState deadbandState = deadbandStepper.Reset(Vector3.Zero, Quaternion.Identity, quad, requireManualArm: false);
        PhysicsStepOutput deadbandOut = deadbandStepper.Step(
            deadbandState,
            new StickCommand(Throttle: 0.50f, RequestedFlightMode: FlightMode.Inverted3D),
            quad,
            damageEnabled: false,
            infiniteBattery: true,
            requireManualArm: false,
            dt: 1f / 240f,
            substeps: 2);
        Assert.Equal(0f, deadbandOut.WorldThrustForce.Y, precision: 4);
    }

    [Fact]
    public void AirmodeToggle_DisabledCutsZeroThrottlePidAuthority_EnabledPreservesFullAuthority()
    {
        QuadParameters quadAirmodeOn = DronePresetCatalog.Freestyle5In6S with { AirmodeEnabled = true };
        QuadParameters quadAirmodeOff = DronePresetCatalog.Freestyle5In6S with { AirmodeEnabled = false };

        var zeroThrottleRoll = new StickCommand(
            Throttle: 0f,
            Roll: 1.0f,
            Pitch: 0f,
            Yaw: 0f,
            RequestedFlightMode: FlightMode.Acro);

        PhysicsStepOutput onOut = StepWithStick(quadAirmodeOn, zeroThrottleRoll);
        PhysicsStepOutput offOut = StepWithStick(quadAirmodeOff, zeroThrottleRoll);

        Assert.True(onOut.UpdatedState.AirmodeEnabled);
        Assert.False(offOut.UpdatedState.AirmodeEnabled);
        Assert.True(
            MathF.Abs(onOut.LocalTorque.Z) > 0.2f,
            $"Expected strong zero-throttle roll torque with Airmode ON, got {onOut.LocalTorque}.");
        Assert.True(
            MathF.Abs(offOut.LocalTorque.Z) < 1e-4f,
            $"Expected zero PID roll authority at 0% throttle with Airmode OFF, got {offOut.LocalTorque}.");
    }

    private static PhysicsStepOutput StepWithStick(QuadParameters quad, StickCommand command)
    {
        var stepper = new QuadPhysicsStepper();
        FlightState state = stepper.Reset(Vector3.Zero, Quaternion.Identity, quad, requireManualArm: false);

        PhysicsStepOutput output = default!;
        for (int i = 0; i < 30; i++)
        {
            output = stepper.Step(
                state,
                command,
                quad,
                damageEnabled: false,
                infiniteBattery: true,
                requireManualArm: false,
                dt: 1f / 240f,
                substeps: 2);
            state = output.UpdatedState with
            {
                Position = Vector3.Zero,
                LinearVelocity = Vector3.Zero,
                Orientation = Quaternion.Identity,
                AngularVelocityLocal = Vector3.Zero,
            };
        }

        return output;
    }

    private static void AssertFinite(Vector3 v)
    {
        Assert.True(
            float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z),
            $"Expected finite Vector3, got {v}.");
    }
}
