using HolyFpv.Core.Input;
using Xunit;

namespace HolyFpv.Core.Tests.Input;

public sealed class CalibrationStoreTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _filePath;

    public CalibrationStoreTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "holy-fpv-cal-tests-" + Guid.NewGuid().ToString("N"));
        _filePath = Path.Combine(_tempDir, "controller_calibration.json");
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Fact]
    public void CalibrationStore_RoundTripsProfileAndAuxRangesToJson()
    {
        var store = new CalibrationStore(_filePath);
        var profile = new ControllerProfile
        {
            ProfileName = "RadioMaster Boxer Mode 1",
            DeviceNamePattern = "RadioMaster Boxer",
            Kind = ControllerKind.FpvRadioHid,
            RadioMode = RadioMode.Mode1,
            ThrottleMode = ThrottleMode.FullRange,
            ThrottleAxis = new AxisCalibration { AxisIndex = 1, Min = -0.95f, Center = 0.02f, Max = 0.98f, Inverted = false, Deadzone = 0.01f },
            YawAxis = new AxisCalibration { AxisIndex = 3, Min = -0.98f, Center = -0.01f, Max = 0.99f, Inverted = false, Deadzone = 0.02f },
            PitchAxis = new AxisCalibration { AxisIndex = 2, Min = -0.97f, Center = 0.01f, Max = 0.96f, Inverted = true, Deadzone = 0.01f },
            RollAxis = new AxisCalibration { AxisIndex = 0, Min = -1.0f, Center = 0.0f, Max = 1.0f, Inverted = false, Deadzone = 0.0f },
            Aux = new AuxBindings
            {
                Arm = new AuxSwitchBinding { IsEnabled = true, IsAnalogAxis = true, Index = 4, RangeMin = 0.35f, RangeMax = 1.0f },
                ModeAngle = new AuxSwitchBinding { IsEnabled = true, IsAnalogAxis = true, Index = 5, RangeMin = 0.40f, RangeMax = 1.0f },
                ModeHorizon = new AuxSwitchBinding { IsEnabled = true, IsAnalogAxis = true, Index = 5, RangeMin = -0.30f, RangeMax = 0.30f },
                Turtle = new AuxSwitchBinding { IsEnabled = true, IsAnalogAxis = true, Index = 6, RangeMin = 0.50f, RangeMax = 1.0f },
                Reset = new AuxSwitchBinding { IsEnabled = true, IsAnalogAxis = false, Index = 2, RangeMin = 0.35f, RangeMax = 1.0f },
            },
        };

        store.Save(profile);

        var reloadedStore = new CalibrationStore(_filePath);
        ControllerProfile? loaded = reloadedStore.Load();

        Assert.NotNull(loaded);
        Assert.Equal(profile.ProfileName, loaded.ProfileName);
        Assert.Equal(profile.DeviceNamePattern, loaded.DeviceNamePattern);
        Assert.Equal(ControllerKind.FpvRadioHid, loaded.Kind);
        Assert.Equal(RadioMode.Mode1, loaded.RadioMode);
        Assert.Equal(ThrottleMode.FullRange, loaded.ThrottleMode);

        Assert.Equal(1, loaded.ThrottleAxis.AxisIndex);
        Assert.Equal(-0.95f, loaded.ThrottleAxis.Min, precision: 4);
        Assert.Equal(0.02f, loaded.ThrottleAxis.Center, precision: 4);
        Assert.Equal(0.98f, loaded.ThrottleAxis.Max, precision: 4);
        Assert.Equal(0.01f, loaded.ThrottleAxis.Deadzone, precision: 4);

        Assert.True(loaded.PitchAxis.Inverted);
        Assert.True(loaded.Aux.Arm.IsEnabled);
        Assert.True(loaded.Aux.Arm.IsAnalogAxis);
        Assert.Equal(4, loaded.Aux.Arm.Index);
        Assert.Equal(0.35f, loaded.Aux.Arm.RangeMin, precision: 4);
        Assert.Equal(1.0f, loaded.Aux.Arm.RangeMax, precision: 4);

        Assert.Equal(-0.30f, loaded.Aux.ModeHorizon.RangeMin, precision: 4);
        Assert.Equal(0.30f, loaded.Aux.ModeHorizon.RangeMax, precision: 4);
        Assert.False(loaded.Aux.Reset.IsAnalogAxis);
        Assert.Equal(2, loaded.Aux.Reset.Index);
    }

    [Fact]
    public void CalibrationStore_CorruptJson_ReturnsNullWithoutThrowing()
    {
        Directory.CreateDirectory(_tempDir);
        File.WriteAllText(_filePath, "{ \"ProfileName\": \"Broken\", \"Kind\": ");

        var store = new CalibrationStore(_filePath);
        ControllerProfile? loaded = store.Load();

        Assert.Null(loaded);
    }

    [Fact]
    public void CalibrationStore_MissingFile_ReturnsNullWithoutThrowing()
    {
        var store = new CalibrationStore(_filePath);
        ControllerProfile? loaded = store.Load();

        Assert.Null(loaded);
    }
}
