using System.Numerics;
using HolyFpv.Core.Input;
using HolyFpv.Core.Physics;
using HolyFpv.Core.Presets;
using Xunit;

namespace HolyFpv.Core.Tests.Presets;

public sealed class FlightHandlingPresetCatalogTests
{
    [Fact]
    public void GetAll_ContainsExactFiveHandlingPresets_WithDistinctIdsAndExpectedSpecs()
    {
        IReadOnlyList<FlightHandlingPreset> all = FlightHandlingPresetCatalog.GetAll();
        Assert.Equal(5, all.Count);
        Assert.Equal(5, all.Select(p => p.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count());

        FlightHandlingPreset flow = Assert.IsType<FlightHandlingPreset>(
            FlightHandlingPresetCatalog.GetById(FlightHandlingPresetCatalog.FreestyleFlowId));
        Assert.Equal("Freestyle Flow", flow.Name);
        Assert.Equal(FlightMode.Acro, flow.RecommendedMode);
        Assert.True(flow.AirmodeEnabled);
        Assert.Equal(0.35f, flow.ThrottleMid, precision: 4);
        Assert.Equal(0.25f, flow.ThrottleExpo, precision: 4);
        Assert.Equal(new ActualAxisRates(180f, 670f, 0.55f), flow.RateProfile.ActualRoll);

        FlightHandlingPreset sbang = Assert.IsType<FlightHandlingPreset>(
            FlightHandlingPresetCatalog.GetById(FlightHandlingPresetCatalog.JuicySbangId));
        Assert.Equal("Juicy / SBANG", sbang.Name);
        Assert.Equal(FlightMode.Acro, sbang.RecommendedMode);
        Assert.Equal(0.38f, sbang.ThrottleMid, precision: 4);
        Assert.Equal(0.15f, sbang.ThrottleExpo, precision: 4);
        Assert.Equal(new ActualAxisRates(240f, 920f, 0.45f), sbang.RateProfile.ActualRoll);

        FlightHandlingPreset race = Assert.IsType<FlightHandlingPreset>(
            FlightHandlingPresetCatalog.GetById(FlightHandlingPresetCatalog.RaceLockedId));
        Assert.Equal("Race Locked", race.Name);
        Assert.Equal(FlightMode.Acro, race.RecommendedMode);
        Assert.Equal(0.42f, race.ThrottleMid, precision: 4);
        Assert.Equal(0.10f, race.ThrottleExpo, precision: 4);
        Assert.Equal(new ActualAxisRates(210f, 760f, 0.40f), race.RateProfile.ActualRoll);

        FlightHandlingPreset cine = Assert.IsType<FlightHandlingPreset>(
            FlightHandlingPresetCatalog.GetById(FlightHandlingPresetCatalog.CinematicSmoothId));
        Assert.Equal("Cinematic Smooth", cine.Name);
        Assert.Equal(FlightMode.Acro, cine.RecommendedMode);
        Assert.Equal(0.32f, cine.ThrottleMid, precision: 4);
        Assert.Equal(0.40f, cine.ThrottleExpo, precision: 4);
        Assert.Equal(new ActualAxisRates(100f, 420f, 0.68f), cine.RateProfile.ActualRoll);

        FlightHandlingPreset trainer = Assert.IsType<FlightHandlingPreset>(
            FlightHandlingPresetCatalog.GetById(FlightHandlingPresetCatalog.BeginnerTrainerId));
        Assert.Equal("Beginner Trainer", trainer.Name);
        Assert.Equal(FlightMode.AcroTrainer, trainer.RecommendedMode);
        Assert.Equal(45f, trainer.MaxAngleDeg, precision: 3);
        Assert.Equal(0.35f, trainer.ThrottleMid, precision: 4);
        Assert.Equal(0.35f, trainer.ThrottleExpo, precision: 4);
        Assert.Equal(new ActualAxisRates(120f, 480f, 0.62f), trainer.RateProfile.ActualRoll);
    }

    [Fact]
    public void AllFivePresets_ApplyCleanlyToStockQuad_AndProduceValidFinitePhysics()
    {
        QuadParameters stock = DronePresetCatalog.Freestyle5In6S;

        foreach (FlightHandlingPreset handling in FlightHandlingPresetCatalog.GetAll())
        {
            QuadParameters applied = handling.ApplyTo(stock);

            // Handling presets are pilot ergonomics only — must never alter airframe physical specs
            Assert.False(applied.HasCustomPhysicsModifications(stock));
            Assert.Equal(handling.RateProfile, applied.RateProfile);
            Assert.Equal(handling.ThrottleMid, applied.ThrottleMid, precision: 5);
            Assert.Equal(handling.ThrottleExpo, applied.ThrottleExpo, precision: 5);
            Assert.Equal(handling.AirmodeEnabled, applied.AirmodeEnabled);
            Assert.Equal(handling.MaxAngleDeg, applied.MaxAngleDeg, precision: 4);

            var stepper = new QuadPhysicsStepper();
            FlightState state = stepper.Reset(Vector3.Zero, Quaternion.Identity, applied, requireManualArm: false);

            var cmd = new StickCommand(
                Throttle: 0.55f,
                Roll: 0.45f,
                Pitch: -0.25f,
                Yaw: 0.20f,
                RequestedFlightMode: handling.RecommendedMode);

            PhysicsStepOutput output = default!;
            for (int i = 0; i < 60; i++)
            {
                output = stepper.Step(
                    state,
                    cmd,
                    applied,
                    damageEnabled: false,
                    infiniteBattery: true,
                    requireManualArm: false,
                    dt: 1f / 240f,
                    substeps: 2);
                state = output.UpdatedState;
            }

            Assert.Equal(handling.RecommendedMode, state.FlightMode);
            Assert.Equal(handling.AirmodeEnabled, state.AirmodeEnabled);
            Assert.True(float.IsFinite(output.WorldForce.X) && float.IsFinite(output.WorldForce.Y) && float.IsFinite(output.WorldForce.Z));
            Assert.True(float.IsFinite(output.LocalTorque.X) && float.IsFinite(output.LocalTorque.Y) && float.IsFinite(output.LocalTorque.Z));
            Assert.True(float.IsFinite(state.Position.X) && float.IsFinite(state.Position.Y) && float.IsFinite(state.Position.Z));
            Assert.Equal(1f, state.Orientation.Length(), precision: 3);
            Assert.True(output.WorldThrustForce.Length() > 0f);
        }
    }

    [Fact]
    public void GetById_IsCaseInsensitive_AndReturnsNullForUnknown()
    {
        Assert.NotNull(FlightHandlingPresetCatalog.GetById("FREESTYLE_FLOW"));
        Assert.NotNull(FlightHandlingPresetCatalog.GetById("  beginner_trainer "));
        Assert.Null(FlightHandlingPresetCatalog.GetById("nonexistent_preset"));
        Assert.Null(FlightHandlingPresetCatalog.GetById(null));
    }
}
