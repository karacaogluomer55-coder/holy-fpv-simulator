using System.Numerics;
using HolyFpv.Core.Input;
using HolyFpv.Core.Physics;
using HolyFpv.Core.Presets;
using Xunit;

namespace HolyFpv.Core.Tests.Physics;

public sealed class GroundEffectAndWindTests
{
    private const float FiveInchPropRadiusM = 0.0635f;

    [Fact]
    public void GroundEffect_AtHighAltitude_ReturnsOne()
    {
        Assert.Equal(1.0f, GroundEffectModel.ComputeThrustMultiplier(2.0f, FiveInchPropRadiusM), precision: 5);
        Assert.Equal(1.0f, GroundEffectModel.ComputeThrustMultiplier(10.0f, FiveInchPropRadiusM), precision: 5);
        Assert.Equal(1.0f, GroundEffectModel.ComputeThrustMultiplier(50.0f, FiveInchPropRadiusM), precision: 5);

        // Smooth blend-out above 0.75m: monotonically decreases from 0.75m down to 1.0f at 1.50m
        float at75cm = GroundEffectModel.ComputeThrustMultiplier(0.75f, FiveInchPropRadiusM);
        float at110cm = GroundEffectModel.ComputeThrustMultiplier(1.10f, FiveInchPropRadiusM);
        float at150cm = GroundEffectModel.ComputeThrustMultiplier(1.50f, FiveInchPropRadiusM);

        Assert.True(at75cm >= at110cm, $"Expected smooth fade-out: 0.75m ({at75cm}) >= 1.10m ({at110cm})");
        Assert.True(at110cm >= at150cm, $"Expected smooth fade-out: 1.10m ({at110cm}) >= 1.50m ({at150cm})");
        Assert.Equal(1.0f, at150cm, precision: 5);
    }

    [Fact]
    public void GroundEffect_NearSurface_BoostsThrustUpToSixteenPercent_AndClampsSafely()
    {
        float atZero = GroundEffectModel.ComputeThrustMultiplier(0.0f, FiveInchPropRadiusM);
        float at3cm = GroundEffectModel.ComputeThrustMultiplier(0.03f, FiveInchPropRadiusM);
        float at6cm = GroundEffectModel.ComputeThrustMultiplier(0.06f, FiveInchPropRadiusM);
        float at15cm = GroundEffectModel.ComputeThrustMultiplier(0.15f, FiveInchPropRadiusM);
        float at40cm = GroundEffectModel.ComputeThrustMultiplier(0.40f, FiveInchPropRadiusM);

        // Cheeseman-Bennett clamped strictly to [1.0f, 1.16f]
        Assert.InRange(atZero, 1.10f, 1.16f);
        Assert.Equal(1.16f, atZero, precision: 4);
        Assert.InRange(at3cm, 1.10f, 1.16f);
        Assert.InRange(at6cm, 1.04f, 1.16f);
        Assert.InRange(at15cm, 1.005f, 1.05f);
        Assert.InRange(at40cm, 1.0f, 1.01f);

        // Strictly non-increasing with altitude
        Assert.True(atZero >= at3cm);
        Assert.True(at3cm >= at6cm);
        Assert.True(at6cm > at15cm);
        Assert.True(at15cm > at40cm);
    }

    [Fact]
    public void GroundEffect_NaNOrInfinity_ReturnsOne()
    {
        Assert.Equal(1.0f, GroundEffectModel.ComputeThrustMultiplier(float.NaN, FiveInchPropRadiusM));
        Assert.Equal(1.0f, GroundEffectModel.ComputeThrustMultiplier(float.PositiveInfinity, FiveInchPropRadiusM));
        Assert.Equal(1.0f, GroundEffectModel.ComputeThrustMultiplier(float.NegativeInfinity, FiveInchPropRadiusM));
        Assert.Equal(1.0f, GroundEffectModel.ComputeThrustMultiplier(-0.15f, FiveInchPropRadiusM));
        Assert.Equal(1.0f, GroundEffectModel.ComputeThrustMultiplier(0.05f, float.NaN));
        Assert.Equal(1.0f, GroundEffectModel.ComputeThrustMultiplier(0.05f, float.PositiveInfinity));
        Assert.Equal(1.0f, GroundEffectModel.ComputeThrustMultiplier(0.05f, 0f));
        Assert.Equal(1.0f, GroundEffectModel.ComputeThrustMultiplier(0.05f, -0.05f));
    }

    [Fact]
    public void WindModel_CalmReturnsZero_LightAndGustyIncreaseWithAltitude_AndShelterDampsWind()
    {
        Vector3 lowPos = new(10f, 2f, -15f);
        Vector3 highPos = new(10f, 38f, -15f);
        const float elapsedSec = 12.5f;

        // Calm returns zero everywhere
        Assert.Equal(Vector3.Zero, WindModel.SampleWindWorld(lowPos, elapsedSec, WindPreset.Calm, shelterFactor: 0f));
        Assert.Equal(Vector3.Zero, WindModel.SampleWindWorld(highPos, elapsedSec, WindPreset.Calm, shelterFactor: 0.9f));

        // Non-finite inputs return zero cleanly
        Assert.Equal(Vector3.Zero, WindModel.SampleWindWorld(new Vector3(float.NaN, 5f, 0f), elapsedSec, WindPreset.Gusty));
        Assert.Equal(Vector3.Zero, WindModel.SampleWindWorld(lowPos, float.PositiveInfinity, WindPreset.LightBreeze));
        Assert.Equal(Vector3.Zero, WindModel.SampleWindWorld(lowPos, elapsedSec, WindPreset.LightBreeze, float.NaN));

        // LightBreeze and Gusty are non-zero, deterministic, and increase with altitude
        Vector3 lightLow = WindModel.SampleWindWorld(lowPos, elapsedSec, WindPreset.LightBreeze, shelterFactor: 0f);
        Vector3 lightHigh = WindModel.SampleWindWorld(highPos, elapsedSec, WindPreset.LightBreeze, shelterFactor: 0f);
        Vector3 gustyLow = WindModel.SampleWindWorld(lowPos, elapsedSec, WindPreset.Gusty, shelterFactor: 0f);
        Vector3 gustyHigh = WindModel.SampleWindWorld(highPos, elapsedSec, WindPreset.Gusty, shelterFactor: 0f);

        Assert.InRange(lightLow.Length(), 1.0f, 4.5f);
        Assert.True(lightHigh.Length() > lightLow.Length() * 1.35f,
            $"Expected altitude shear to boost LightBreeze: high={lightHigh.Length():F2} vs low={lightLow.Length():F2}");

        Assert.True(gustyLow.Length() > lightLow.Length(),
            $"Expected Gusty ({gustyLow.Length():F2}) stronger than LightBreeze ({lightLow.Length():F2})");
        Assert.True(gustyHigh.Length() > gustyLow.Length() * 1.35f,
            $"Expected altitude shear to boost Gusty: high={gustyHigh.Length():F2} vs low={gustyLow.Length():F2}");

        // Determinism check
        Assert.Equal(gustyHigh, WindModel.SampleWindWorld(highPos, elapsedSec, WindPreset.Gusty, shelterFactor: 0f));

        // Indoor shelter damps wind by (1 - clamp(shelterFactor, 0, 0.95))
        Vector3 sheltered90 = WindModel.SampleWindWorld(lowPos, elapsedSec, WindPreset.Gusty, shelterFactor: 0.90f);
        Assert.Equal(gustyLow.Length() * 0.10f, sheltered90.Length(), precision: 3);

        // Shelter clamping at 0.95 max
        Vector3 shelteredMax = WindModel.SampleWindWorld(lowPos, elapsedSec, WindPreset.Gusty, shelterFactor: 1.5f);
        Assert.Equal(gustyLow.Length() * 0.05f, shelteredMax.Length(), precision: 3);
    }

    [Fact]
    public void QuadPhysicsStepper_GroundEffectBoostsHoverLiftNearFloor_AndHeadwindIncreasesAeroDrag()
    {
        QuadParameters quad = DronePresetCatalog.Freestyle5In6S;
        float gravityN = quad.EffectiveMassKg * QuadPhysicsStepper.GravityMps2;
        float hoverThrottle = MathF.Sqrt(gravityN / (4f * quad.EffectiveMaxThrustPerMotorN));
        var hoverInput = new StickCommand(Throttle: hoverThrottle);

        // 1) Compare hover thrust at high altitude vs 0.04m above floor
        var highStepper = new QuadPhysicsStepper();
        FlightState highState = highStepper.Reset(new Vector3(0f, 10f, 0f), Quaternion.Identity, quad, requireManualArm: false);

        var lowStepper = new QuadPhysicsStepper();
        FlightState lowState = lowStepper.Reset(new Vector3(0f, 0.04f, 0f), Quaternion.Identity, quad, requireManualArm: false);

        PhysicsStepOutput highOut = default!;
        PhysicsStepOutput lowOut = default!;
        for (int i = 0; i < 200; i++)
        {
            highOut = highStepper.Step(
                highState,
                hoverInput,
                quad,
                damageEnabled: false,
                infiniteBattery: true,
                requireManualArm: false,
                dt: 1f / 240f,
                substeps: 2,
                heightAboveSurfaceMeters: 10.0f);
            highState = highOut.UpdatedState with
            {
                Position = new Vector3(0f, 10f, 0f),
                LinearVelocity = Vector3.Zero,
                Orientation = Quaternion.Identity,
                AngularVelocityLocal = Vector3.Zero,
            };

            lowOut = lowStepper.Step(
                lowState,
                hoverInput,
                quad,
                damageEnabled: false,
                infiniteBattery: true,
                requireManualArm: false,
                dt: 1f / 240f,
                substeps: 2,
                heightAboveSurfaceMeters: 0.04f);
            lowState = lowOut.UpdatedState with
            {
                Position = new Vector3(0f, 0.04f, 0f),
                LinearVelocity = Vector3.Zero,
                Orientation = Quaternion.Identity,
                AngularVelocityLocal = Vector3.Zero,
            };
        }

        Assert.Equal(1.0f, highOut.UpdatedState.GroundEffectFactor, precision: 4);
        Assert.InRange(lowOut.UpdatedState.GroundEffectFactor, 1.08f, 1.16f);
        Assert.True(lowOut.WorldThrustForce.Y > highOut.WorldThrustForce.Y * 1.08f,
            $"Expected ground effect boost near floor: low={lowOut.WorldThrustForce.Y:F3}N vs high={highOut.WorldThrustForce.Y:F3}N");
        Assert.True(lowOut.WorldThrustForce.Y <= highOut.WorldThrustForce.Y * 1.165f,
            $"Expected ground effect clamped <= 1.16x: low={lowOut.WorldThrustForce.Y:F3}N vs high={highOut.WorldThrustForce.Y:F3}N");

        // 2) Compare forward flight aerodynamic drag in calm air vs headwind (+Z wind opposing -Z flight)
        var calmAeroStepper = new QuadPhysicsStepper();
        FlightState calmAeroState = calmAeroStepper.Reset(Vector3.Zero, Quaternion.Identity, quad, requireManualArm: false) with
        {
            LinearVelocity = new Vector3(0f, 0f, -15f),
        };

        var headwindStepper = new QuadPhysicsStepper();
        FlightState headwindState = headwindStepper.Reset(Vector3.Zero, Quaternion.Identity, quad, requireManualArm: false) with
        {
            LinearVelocity = new Vector3(0f, 0f, -15f),
        };

        Vector3 headwindWorld = new(0f, 0f, 6.0f);
        PhysicsStepOutput calmAeroOut = calmAeroStepper.Step(
            calmAeroState,
            hoverInput,
            quad,
            damageEnabled: false,
            infiniteBattery: true,
            requireManualArm: false,
            dt: 1f / 240f,
            substeps: 2,
            heightAboveSurfaceMeters: 15.0f,
            windVelocityWorld: Vector3.Zero);

        PhysicsStepOutput headwindOut = headwindStepper.Step(
            headwindState,
            hoverInput,
            quad,
            damageEnabled: false,
            infiniteBattery: true,
            requireManualArm: false,
            dt: 1f / 240f,
            substeps: 2,
            heightAboveSurfaceMeters: 15.0f,
            windVelocityWorld: headwindWorld);

        Assert.Equal(Vector3.Zero, calmAeroOut.UpdatedState.AmbientWindWorld);
        Assert.Equal(headwindWorld, headwindOut.UpdatedState.AmbientWindWorld);

        // Both drags oppose -Z motion (so WorldDragForce.Z > 0), and headwind drag is strictly larger (~(21/15)^2 = 1.96x)
        Assert.True(calmAeroOut.WorldDragForce.Z > 0f);
        Assert.True(headwindOut.WorldDragForce.Z > calmAeroOut.WorldDragForce.Z * 1.7f,
            $"Expected headwind drag ({headwindOut.WorldDragForce.Z:F3}N) >> calm drag ({calmAeroOut.WorldDragForce.Z:F3}N)");
    }
}
