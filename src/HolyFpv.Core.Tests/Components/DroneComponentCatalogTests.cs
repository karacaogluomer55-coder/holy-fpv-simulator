using HolyFpv.Core.Components;
using HolyFpv.Core.Presets;
using Xunit;

namespace HolyFpv.Core.Tests.Components;

public sealed class DroneComponentCatalogTests : IDisposable
{
    private readonly string _tempDir;

    public DroneComponentCatalogTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "holy-fpv-component-tests-" + Guid.NewGuid().ToString("N"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Fact]
    public void Catalog_ContainsAll23UniqueComponents_WithValidDronePartsGlbPaths()
    {
        Assert.Equal(4, DroneComponentCatalog.Frames.Count);
        Assert.Equal(3, DroneComponentCatalog.Stacks.Count);
        Assert.Equal(5, DroneComponentCatalog.Motors.Count);
        Assert.Equal(4, DroneComponentCatalog.Propellers.Count);
        Assert.Equal(4, DroneComponentCatalog.Batteries.Count);
        Assert.Equal(3, DroneComponentCatalog.CamerasVtx.Count);
        Assert.Equal(23, DroneComponentCatalog.TotalComponentCount);

        var allIds = new List<string>();
        var allPaths = new List<string>();

        foreach (var f in DroneComponentCatalog.Frames)
        {
            allIds.Add(f.Id);
            allPaths.Add(f.ModelPath);
            Assert.True(f.MassKg > 0f);
            Assert.True(f.ArmLengthM > 0f);
            Assert.True(f.WheelbaseMm > 0);
        }

        foreach (var s in DroneComponentCatalog.Stacks)
        {
            allIds.Add(s.Id);
            allPaths.Add(s.ModelPath);
            Assert.True(s.MassKg > 0f);
            Assert.True(s.DTermCutoffHz > 0f);
            Assert.True(s.MountSizeMm is 20 or 30);
        }

        foreach (var m in DroneComponentCatalog.Motors)
        {
            allIds.Add(m.Id);
            allPaths.Add(m.ModelPath);
            Assert.True(m.MassPerMotorKg > 0f);
            Assert.True(m.Kv > 0);
            Assert.True(m.MaxRpm6S > m.MaxRpm4S);
        }

        foreach (var p in DroneComponentCatalog.Propellers)
        {
            allIds.Add(p.Id);
            allPaths.Add(p.ModelPath);
            Assert.True(p.SetMassKg > 0f);
            Assert.True(p.DiameterInches > 0f);
            Assert.True(p.BladeCount >= 2);
        }

        foreach (var b in DroneComponentCatalog.Batteries)
        {
            allIds.Add(b.Id);
            allPaths.Add(b.ModelPath);
            Assert.True(b.MassKg > 0f);
            Assert.True(b.CellCount is 4 or 6);
            Assert.True(b.CapacityMah > 0f);
        }

        foreach (var c in DroneComponentCatalog.CamerasVtx)
        {
            allIds.Add(c.Id);
            allPaths.Add(c.ModelPath);
            Assert.True(c.MassKg > 0f);
            Assert.True(c.DefaultFovDeg > 0f);
        }

        Assert.Equal(23, allIds.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(23, allPaths.Distinct(StringComparer.OrdinalIgnoreCase).Count());

        Assert.All(allPaths, path =>
        {
            Assert.StartsWith("res://Assets/Models/DroneParts/part_", path, StringComparison.Ordinal);
            Assert.EndsWith(".glb", path, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void ComputeBuildSummary_SumsComponentMassesAccurately_AndProducesRealisticMetrics()
    {
        var spec = DroneBuildSpec.Freestyle5In6S;
        var summary = DroneBuildAssembler.ComputeBuildSummary(spec);

        var frame = DroneComponentCatalog.GetFrame(spec.FrameId);
        var stack = DroneComponentCatalog.GetStack(spec.StackId);
        var motor = DroneComponentCatalog.GetMotor(spec.MotorId);
        var prop = DroneComponentCatalog.GetPropeller(spec.PropId);
        var battery = DroneComponentCatalog.GetBattery(spec.BatteryId);
        var camVtx = DroneComponentCatalog.GetCameraVtx(spec.CameraVtxId);

        float expectedMass = frame.MassKg + stack.MassKg + (4f * motor.MassPerMotorKg) + prop.SetMassKg + battery.MassKg + camVtx.MassKg;

        Assert.Equal(expectedMass, summary.TotalMassKg, precision: 5);
        Assert.True(summary.TotalThrustN > 25f);
        Assert.True(summary.ThrustToWeightRatio > 5.0f);
        Assert.InRange(summary.EstimatedHoverThrottlePercent, 15f, 55f);
        Assert.InRange(summary.EstimatedFlightMinutes, 3.0f, 15.0f);
        Assert.False(summary.HasCompatibilityWarning);
        Assert.Null(summary.CompatibilityWarning);
    }

    [Fact]
    public void ComputeBuildSummary_AllFourCanonicalStockBuilds_AreCompatibleAndWellBalanced()
    {
        DroneBuildSpec[] canonicalBuilds =
        [
            DroneBuildSpec.Freestyle5In6S,
            DroneBuildSpec.Race5In6S,
            DroneBuildSpec.Cinewhoop35In4S,
            DroneBuildSpec.LongRange7In6S,
        ];

        foreach (DroneBuildSpec build in canonicalBuilds)
        {
            DroneBuildSummary summary = DroneBuildAssembler.ComputeBuildSummary(build);
            Assert.False(summary.HasCompatibilityWarning, $"Unexpected warning for {build.FrameId}: {summary.CompatibilityWarning}");
            Assert.True(summary.TotalMassKg > 0.2f);
            Assert.True(summary.ThrustToWeightRatio > 3.5f);
            Assert.InRange(summary.EstimatedHoverThrottlePercent, 15f, 60f);
            Assert.True(summary.EstimatedFlightMinutes >= 2.5f);
        }

        // Long-range 7" Li-Ion should have significantly longer estimated flight time than 3.5" 4S cinewhoop
        var lrSummary = DroneBuildAssembler.ComputeBuildSummary(DroneBuildSpec.LongRange7In6S);
        var cineSummary = DroneBuildAssembler.ComputeBuildSummary(DroneBuildSpec.Cinewhoop35In4S);
        Assert.True(lrSummary.EstimatedFlightMinutes > cineSummary.EstimatedFlightMinutes * 2.0f);

        // Race 5" should have higher TWR than Cinewhoop
        var raceSummary = DroneBuildAssembler.ComputeBuildSummary(DroneBuildSpec.Race5In6S);
        Assert.True(raceSummary.ThrustToWeightRatio > cineSummary.ThrustToWeightRatio);
    }

    [Fact]
    public void ComputeBuildSummary_FlagsIncompatibleCombinations()
    {
        // 7" prop on 3.5" cinewhoop frame
        var propTooBig = DroneBuildSpec.Cinewhoop35In4S with
        {
            PropId = DroneComponentCatalog.Prop70403BLrId,
        };
        var bigPropSummary = DroneBuildAssembler.ComputeBuildSummary(propTooBig);
        Assert.True(bigPropSummary.HasCompatibilityWarning);
        Assert.Contains("clearance", bigPropSummary.CompatibilityWarning!, StringComparison.OrdinalIgnoreCase);

        // High-KV 4S 3800KV motor on 6S battery pack
        var motorOverVolt = DroneBuildSpec.Cinewhoop35In4S with
        {
            BatteryId = DroneComponentCatalog.Battery6S1300Id,
        };
        var overVoltSummary = DroneBuildAssembler.ComputeBuildSummary(motorOverVolt);
        Assert.True(overVoltSummary.HasCompatibilityWarning);
        Assert.Contains("3800KV", overVoltSummary.CompatibilityWarning!, StringComparison.OrdinalIgnoreCase);

        // Low-C Li-Ion pack on 2450KV race screamer motors
        var liIonOnRace = DroneBuildSpec.Race5In6S with
        {
            BatteryId = DroneComponentCatalog.Battery6S2600LiIonId,
        };
        var sagSummary = DroneBuildAssembler.ComputeBuildSummary(liIonOnRace);
        Assert.True(sagSummary.HasCompatibilityWarning);
        Assert.Contains("Li-Ion", sagSummary.CompatibilityWarning!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ApplyBuildToQuad_UpdatesAllDerivedPhysicsFields_WhenSwappingComponents()
    {
        var baseQuad = DronePresetCatalog.Freestyle5In6S;

        var freestyleAssembled = DroneBuildAssembler.ApplyBuildToQuad(baseQuad, DroneBuildSpec.Freestyle5In6S);
        var longRangeAssembled = DroneBuildAssembler.ApplyBuildToQuad(baseQuad, DroneBuildSpec.LongRange7In6S);
        var raceAssembled = DroneBuildAssembler.ApplyBuildToQuad(baseQuad, DroneBuildSpec.Race5In6S);
        var cineAssembled = DroneBuildAssembler.ApplyBuildToQuad(baseQuad, DroneBuildSpec.Cinewhoop35In4S);

        // Mass & inertia increase significantly on 7" LR vs 5" Freestyle vs 3.5" Cinewhoop
        Assert.True(longRangeAssembled.MassKg > freestyleAssembled.MassKg);
        Assert.True(freestyleAssembled.MassKg > cineAssembled.MassKg);
        Assert.True(longRangeAssembled.InertiaDiag.Y > freestyleAssembled.InertiaDiag.Y * 2.0f);
        Assert.True(freestyleAssembled.InertiaDiag.Y > cineAssembled.InertiaDiag.Y * 1.5f);

        // Arm lengths match selected frames
        Assert.Equal(0.115f, freestyleAssembled.ArmLengthM, precision: 4);
        Assert.Equal(0.110f, raceAssembled.ArmLengthM, precision: 4);
        Assert.Equal(0.075f, cineAssembled.ArmLengthM, precision: 4);
        Assert.Equal(0.162f, longRangeAssembled.ArmLengthM, precision: 4);

        // Thrust increases with race high-KV/high-pitch vs freestyle vs 4S cinewhoop
        Assert.True(raceAssembled.MaxThrustPerMotorN > freestyleAssembled.MaxThrustPerMotorN);
        Assert.True(freestyleAssembled.MaxThrustPerMotorN > cineAssembled.MaxThrustPerMotorN);

        // Cell count, DTermCutoffHz, MotorKv, PropDiameterInches reflect selected components
        Assert.Equal(6, raceAssembled.CellCount);
        Assert.Equal(4, cineAssembled.CellCount);
        Assert.Equal(90f, freestyleAssembled.PidGains.DTermCutoffHz, precision: 2);
        Assert.Equal(110f, raceAssembled.PidGains.DTermCutoffHz, precision: 2);
        Assert.Equal(75f, cineAssembled.PidGains.DTermCutoffHz, precision: 2);
        Assert.Equal(1950f, freestyleAssembled.MotorKv, precision: 1);
        Assert.Equal(2450f, raceAssembled.MotorKv, precision: 1);
        Assert.Equal(3800f, cineAssembled.MotorKv, precision: 1);
        Assert.Equal(1300f, longRangeAssembled.MotorKv, precision: 1);
        Assert.Equal(5.1f, freestyleAssembled.PropDiameterInches, precision: 2);
        Assert.Equal(3.5f, cineAssembled.PropDiameterInches, precision: 2);
        Assert.Equal(7.0f, longRangeAssembled.PropDiameterInches, precision: 2);
        Assert.Equal(DroneBuildSpec.LongRange7In6S, longRangeAssembled.BuildSpec);
    }

    [Fact]
    public void PresetStore_RoundTripsBuildSpecAndComponentMetadataThroughJson()
    {
        var store = new PresetStore(_tempDir);
        var customBuild = new DroneBuildSpec
        {
            FrameId = DroneComponentCatalog.FrameRace5InId,
            StackId = DroneComponentCatalog.StackH765ARaceId,
            MotorId = DroneComponentCatalog.Motor23061750KvId,
            PropId = DroneComponentCatalog.Prop51493BRaceId,
            BatteryId = DroneComponentCatalog.Battery6S1300Id,
            CameraVtxId = DroneComponentCatalog.CamHdActionId,
        };

        var assembled = DroneBuildAssembler.ApplyBuildToQuad(
            DronePresetCatalog.Freestyle5In6S with
            {
                Id = "custom_modular_juicy_racer",
                Name = "Custom Modular Juicy Racer",
                IsStock = false,
            },
            customBuild);

        store.SaveCustom(assembled);

        var reloaded = Assert.Single(
            new PresetStore(_tempDir).ListAll(),
            p => p.Id == "custom_modular_juicy_racer");

        Assert.NotNull(reloaded.BuildSpec);
        Assert.Equal(customBuild, reloaded.BuildSpec);
        Assert.Equal(1750f, reloaded.MotorKv, precision: 1);
        Assert.Equal(5.1f, reloaded.PropDiameterInches, precision: 2);
        Assert.Equal(assembled.MassKg, reloaded.MassKg, precision: 5);
        Assert.Equal(assembled.PidGains.DTermCutoffHz, reloaded.PidGains.DTermCutoffHz, precision: 2);
    }
}
