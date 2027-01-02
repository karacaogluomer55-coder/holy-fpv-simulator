using System.Numerics;
using HolyFpv.Core.Physics;
using HolyFpv.Core.Presets;
using Xunit;

namespace HolyFpv.Core.Tests.Presets;

public sealed class PresetStoreTests : IDisposable
{
    private readonly string _tempDir;

    public PresetStoreTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "holy-fpv-preset-tests-" + Guid.NewGuid().ToString("N"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Fact]
    public void Catalog_ExposesExactFourStockPresets_WithSpecifiedSpecs()
    {
        var all = DronePresetCatalog.GetAllStock();
        Assert.Equal(4, all.Count);

        var freestyle = DronePresetCatalog.GetStockById("freestyle_5in_6s");
        Assert.NotNull(freestyle);
        Assert.Equal("5\" Freestyle 6S", freestyle.Name);
        Assert.True(freestyle.IsStock);
        Assert.Equal(0.65f, freestyle.MassKg, precision: 4);
        Assert.Equal(11.5f, freestyle.MaxThrustPerMotorN, precision: 4);
        Assert.Equal(0.115f, freestyle.ArmLengthM, precision: 4);
        Assert.Equal(0.022f, freestyle.MotorTauUpSec, precision: 4);
        Assert.Equal(0.035f, freestyle.MotorTauDownSec, precision: 4);
        Assert.Equal(6, freestyle.CellCount);
        Assert.Equal(1300f, freestyle.BatteryCapacityMah, precision: 2);
        Assert.Equal(0.018f, freestyle.InternalResistanceOhm, precision: 4);
        Assert.Equal(25f, freestyle.CameraUptiltDeg, precision: 2);
        Assert.Equal(115f, freestyle.CameraFovDeg, precision: 2);
        Assert.InRange(freestyle.ThrustToWeightRatio, 7.1f, 7.3f);

        var race = DronePresetCatalog.GetStockById("race_5in_6s");
        Assert.NotNull(race);
        Assert.Equal("5\" Race 6S", race.Name);
        Assert.True(race.IsStock);
        Assert.Equal(0.50f, race.MassKg, precision: 4);
        Assert.Equal(12.5f, race.MaxThrustPerMotorN, precision: 4);
        Assert.Equal(0.110f, race.ArmLengthM, precision: 4);
        Assert.Equal(0.018f, race.MotorTauUpSec, precision: 4);
        Assert.Equal(0.030f, race.MotorTauDownSec, precision: 4);
        Assert.Equal(6, race.CellCount);
        Assert.Equal(1100f, race.BatteryCapacityMah, precision: 2);
        Assert.Equal(0.015f, race.InternalResistanceOhm, precision: 4);
        Assert.Equal(40f, race.CameraUptiltDeg, precision: 2);
        Assert.Equal(120f, race.CameraFovDeg, precision: 2);
        Assert.InRange(race.ThrustToWeightRatio, 10.1f, 10.3f);

        var cinewhoop = DronePresetCatalog.GetStockById("cinewhoop_35in_4s");
        Assert.NotNull(cinewhoop);
        Assert.Equal("3.5\" Cinewhoop 4S", cinewhoop.Name);
        Assert.True(cinewhoop.IsStock);
        Assert.Equal(0.32f, cinewhoop.MassKg, precision: 4);
        Assert.Equal(4.0f, cinewhoop.MaxThrustPerMotorN, precision: 4);
        Assert.Equal(0.075f, cinewhoop.ArmLengthM, precision: 4);
        Assert.Equal(0.026f, cinewhoop.MotorTauUpSec, precision: 4);
        Assert.Equal(0.040f, cinewhoop.MotorTauDownSec, precision: 4);
        Assert.Equal(4, cinewhoop.CellCount);
        Assert.Equal(850f, cinewhoop.BatteryCapacityMah, precision: 2);
        Assert.Equal(0.024f, cinewhoop.InternalResistanceOhm, precision: 4);
        Assert.Equal(15f, cinewhoop.CameraUptiltDeg, precision: 2);
        Assert.Equal(110f, cinewhoop.CameraFovDeg, precision: 2);
        Assert.InRange(cinewhoop.ThrustToWeightRatio, 5.0f, 5.2f);
        Assert.NotNull(cinewhoop.BuildSpec);

        var longRange = DronePresetCatalog.GetStockById("longrange_7in_6s");
        Assert.NotNull(longRange);
        Assert.Equal("7\" Long-Range 6S", longRange.Name);
        Assert.True(longRange.IsStock);
        Assert.Equal(0.783f, longRange.MassKg, precision: 4);
        Assert.Equal(14.5f, longRange.MaxThrustPerMotorN, precision: 4);
        Assert.Equal(0.162f, longRange.ArmLengthM, precision: 4);
        Assert.Equal(6, longRange.CellCount);
        Assert.Equal(2600f, longRange.BatteryCapacityMah, precision: 2);
        Assert.Equal(1300f, longRange.MotorKv, precision: 1);
        Assert.Equal(7.0f, longRange.PropDiameterInches, precision: 2);
        Assert.InRange(longRange.ThrustToWeightRatio, 7.2f, 7.8f);
        Assert.NotNull(longRange.BuildSpec);
    }

    [Fact]
    public void ListAll_WhenDirectoryDoesNotExist_ReturnsFourStockPresets()
    {
        var store = new PresetStore(_tempDir);
        var presets = store.ListAll();

        Assert.Equal(4, presets.Count);
        Assert.All(presets, p => Assert.True(p.IsStock));
    }

    [Fact]
    public void SaveCustom_RoundTripsAllFieldsIncludingVector3InertiaAndDrag()
    {
        var store = new PresetStore(_tempDir);
        var custom = DronePresetCatalog.Freestyle5In6S with
        {
            Id = "my_bando_basher",
            Name = "My Bando Basher",
            IsStock = false,
            MassKg = 0.72f,
            InertiaDiag = new Vector3(0.0031f, 0.0054f, 0.0029f),
            DragCoeffBody = new Vector3(0.071f, 0.155f, 0.064f),
            CameraUptiltDeg = 32f,
            WeightScale = 1.08f,
            ThrustScale = 0.95f,
            RateProfile = new RateProfile
            {
                Type = RateType.Betaflight,
                BetaflightRoll = new BetaflightAxisRates(1.15f, 0.72f, 0.12f),
                BetaflightPitch = new BetaflightAxisRates(1.10f, 0.70f, 0.10f),
                BetaflightYaw = new BetaflightAxisRates(1.05f, 0.65f, 0.05f),
            },
            PidGains = new PidGains(
                Roll: new PidAxisGains(0.11f, 0.18f, 0.0035f),
                Pitch: new PidAxisGains(0.12f, 0.19f, 0.0038f),
                Yaw: new PidAxisGains(0.14f, 0.22f, 0.0010f),
                DTermCutoffHz: 75f,
                IntegralLimit: 0.30f),
        };

        store.SaveCustom(custom);

        // Reload via fresh store instance to prove disk JSON persistence
        var reloadedStore = new PresetStore(_tempDir);
        var all = reloadedStore.ListAll();
        Assert.Equal(5, all.Count);

        var loaded = Assert.Single(all, p => p.Id == "my_bando_basher");
        Assert.Equal("My Bando Basher", loaded.Name);
        Assert.False(loaded.IsStock);
        Assert.Equal(0.72f, loaded.MassKg, precision: 5);
        Assert.Equal(0.0031f, loaded.InertiaDiag.X, precision: 6);
        Assert.Equal(0.0054f, loaded.InertiaDiag.Y, precision: 6);
        Assert.Equal(0.0029f, loaded.InertiaDiag.Z, precision: 6);
        Assert.Equal(0.071f, loaded.DragCoeffBody.X, precision: 6);
        Assert.Equal(0.155f, loaded.DragCoeffBody.Y, precision: 6);
        Assert.Equal(0.064f, loaded.DragCoeffBody.Z, precision: 6);
        Assert.Equal(32f, loaded.CameraUptiltDeg, precision: 4);
        Assert.Equal(1.08f, loaded.WeightScale, precision: 4);
        Assert.Equal(0.95f, loaded.ThrustScale, precision: 4);
        Assert.Equal(RateType.Betaflight, loaded.RateProfile.Type);
        Assert.Equal(1.15f, loaded.RateProfile.BetaflightRoll.RcRate, precision: 4);
        Assert.Equal(75f, loaded.PidGains.DTermCutoffHz, precision: 4);
        Assert.Equal(0.30f, loaded.PidGains.IntegralLimit, precision: 4);
    }

    [Fact]
    public void RenameCustom_UpdatesNameAndRejectsStock()
    {
        var store = new PresetStore(_tempDir);
        store.SaveCustom(DronePresetCatalog.Race5In6S with
        {
            Id = "custom_racer",
            Name = "Old Name",
            IsStock = false,
        });

        store.RenameCustom("custom_racer", "Weekend Racer");

        var reloaded = Assert.Single(new PresetStore(_tempDir).ListAll(), p => p.Id == "custom_racer");
        Assert.Equal("Weekend Racer", reloaded.Name);

        Assert.Throws<InvalidOperationException>(() => store.RenameCustom("race_5in_6s", "Hacked"));
    }

    [Fact]
    public void DeleteCustom_DeletesCustomAndRefusesStock()
    {
        var store = new PresetStore(_tempDir);
        store.SaveCustom(DronePresetCatalog.Cinewhoop35In4S with
        {
            Id = "custom_whoop",
            Name = "Indoor Whoop",
            IsStock = false,
        });

        Assert.Throws<InvalidOperationException>(() => store.DeleteCustom("freestyle_5in_6s"));

        store.DeleteCustom("custom_whoop");
        Assert.DoesNotContain(new PresetStore(_tempDir).ListAll(), p => p.Id == "custom_whoop");
    }

    [Fact]
    public void SaveAndResetStock_PersistsOverrideAndRestoresFactoryDefaults()
    {
        var store = new PresetStore(_tempDir);
        var modifiedStock = DronePresetCatalog.Freestyle5In6S with
        {
            CameraUptiltDeg = 35f,
            WeightScale = 1.15f,
        };

        store.SaveCustom(modifiedStock);

        var overridden = Assert.Single(new PresetStore(_tempDir).ListAll(), p => p.Id == "freestyle_5in_6s");
        Assert.True(overridden.IsStock);
        Assert.Equal(35f, overridden.CameraUptiltDeg, precision: 3);
        Assert.Equal(1.15f, overridden.WeightScale, precision: 3);

        store.ResetStock("freestyle_5in_6s");

        var restored = Assert.Single(new PresetStore(_tempDir).ListAll(), p => p.Id == "freestyle_5in_6s");
        Assert.Equal(25f, restored.CameraUptiltDeg, precision: 3);
        Assert.Equal(1.0f, restored.WeightScale, precision: 3);
    }

    [Fact]
    public void HasCustomPhysicsModifications_FlagsPhysicsChangesOnly()
    {
        var stock = DronePresetCatalog.Freestyle5In6S;

        var ergonomicOnly = stock with
        {
            Name = "My Tuned 5in",
            CameraUptiltDeg = 30f,
            CameraFovDeg = 122f,
            MaxAngleDeg = 60f,
            RateProfile = stock.RateProfile with { Type = RateType.Betaflight },
        };
        Assert.False(ergonomicOnly.HasCustomPhysicsModifications(stock));

        var heavier = stock with { WeightScale = 1.05f };
        Assert.True(heavier.HasCustomPhysicsModifications(stock));

        var moreThrust = stock with { ThrustScale = 1.10f };
        Assert.True(moreThrust.HasCustomPhysicsModifications(stock));

        var tweakedDrag = stock with { DragCoeffBody = stock.DragCoeffBody * 0.9f };
        Assert.True(tweakedDrag.HasCustomPhysicsModifications(stock));
    }

    [Fact]
    public void Store_RejectsPathTraversalIds_AndNonStockReset()
    {
        var store = new PresetStore(_tempDir);

        Assert.Throws<ArgumentException>(() => store.SaveCustom(DronePresetCatalog.Freestyle5In6S with
        {
            Id = "../escape",
            IsStock = false,
        }));

        Assert.Throws<ArgumentException>(() => store.ResetStock("not_a_stock_preset"));
    }

    [Fact]
    public void SaveAndResetStock_WithUppercaseStockId_NormalizesCanonicalIdAndResetsCleanly()
    {
        var store = new PresetStore(_tempDir);
        var upperModified = DronePresetCatalog.Freestyle5In6S with
        {
            Id = "FREESTYLE_5IN_6S",
            CameraUptiltDeg = 33f,
        };

        var saved = store.SaveCustom(upperModified);
        Assert.Equal("freestyle_5in_6s", saved.Id);
        Assert.True(saved.IsStock);

        var loaded = Assert.Single(new PresetStore(_tempDir).ListAll(), p => p.Id == "freestyle_5in_6s");
        Assert.Equal(33f, loaded.CameraUptiltDeg, precision: 3);

        var restored = store.ResetStock("FREESTYLE_5IN_6S");
        Assert.Equal("freestyle_5in_6s", restored.Id);
        Assert.Equal(25f, restored.CameraUptiltDeg, precision: 3);

        var afterReset = Assert.Single(new PresetStore(_tempDir).ListAll(), p => p.Id == "freestyle_5in_6s");
        Assert.Equal(25f, afterReset.CameraUptiltDeg, precision: 3);
    }

    [Fact]
    public void ListAll_SkipsCorruptJsonFile_AndStillReturnsStockAndValidCustomPresets()
    {
        var store = new PresetStore(_tempDir);
        store.SaveCustom(DronePresetCatalog.Race5In6S with
        {
            Id = "valid_custom",
            Name = "Valid Custom",
            IsStock = false,
        });

        File.WriteAllText(Path.Combine(_tempDir, "corrupt_preset.json"), "{ \"Id\": \"broken\", \"MassKg\": ");

        var all = new PresetStore(_tempDir).ListAll();
        Assert.Equal(5, all.Count);
        Assert.Contains(all, p => p.Id == "freestyle_5in_6s" && p.IsStock);
        Assert.Contains(all, p => p.Id == "race_5in_6s" && p.IsStock);
        Assert.Contains(all, p => p.Id == "cinewhoop_35in_4s" && p.IsStock);
        Assert.Contains(all, p => p.Id == "longrange_7in_6s" && p.IsStock);
        Assert.Contains(all, p => p.Id == "valid_custom" && !p.IsStock);
    }
}
