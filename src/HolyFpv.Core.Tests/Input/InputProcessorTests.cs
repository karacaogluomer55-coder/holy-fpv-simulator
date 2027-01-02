using HolyFpv.Core.Input;
using HolyFpv.Core.Physics;
using Xunit;

namespace HolyFpv.Core.Tests.Input;

public sealed class InputProcessorTests
{
    private readonly InputProcessor _processor = new();

    [Theory]
    [InlineData("Sony DualSense Wireless Controller", ControllerKind.DualShockGamepad, ThrottleMode.SpringCenterZero)]
    [InlineData("Wireless Controller (DualShock 4)", ControllerKind.DualShockGamepad, ThrottleMode.SpringCenterZero)]
    [InlineData("PS5 Controller", ControllerKind.DualShockGamepad, ThrottleMode.SpringCenterZero)]
    [InlineData("PS4 Gamepad", ControllerKind.DualShockGamepad, ThrottleMode.SpringCenterZero)]
    [InlineData("Xbox Wireless Controller", ControllerKind.DualShockGamepad, ThrottleMode.SpringCenterZero)]
    [InlineData("Generic USB Gamepad", ControllerKind.DualShockGamepad, ThrottleMode.SpringCenterZero)]
    [InlineData("Unknown Mystery Device", ControllerKind.DualShockGamepad, ThrottleMode.SpringCenterZero)]
    [InlineData("", ControllerKind.DualShockGamepad, ThrottleMode.SpringCenterZero)]
    [InlineData("RadioMaster TX16S Joystick", ControllerKind.FpvRadioHid, ThrottleMode.FullRange)]
    [InlineData("RadioMaster Boxer ELRS", ControllerKind.FpvRadioHid, ThrottleMode.FullRange)]
    [InlineData("RadioMaster Pocket", ControllerKind.FpvRadioHid, ThrottleMode.FullRange)]
    [InlineData("EdgeTX USB Joystick", ControllerKind.FpvRadioHid, ThrottleMode.FullRange)]
    [InlineData("OpenTX FrSky Taranis", ControllerKind.FpvRadioHid, ThrottleMode.FullRange)]
    [InlineData("TBS Tango 2 HID", ControllerKind.FpvRadioHid, ThrottleMode.FullRange)]
    [InlineData("TBS Mambo", ControllerKind.FpvRadioHid, ThrottleMode.FullRange)]
    [InlineData("BetaFPV LiteRadio 3", ControllerKind.FpvRadioHid, ThrottleMode.FullRange)]
    [InlineData("Jumper T-Pro", ControllerKind.FpvRadioHid, ThrottleMode.FullRange)]
    [InlineData("Radiolink AT9S", ControllerKind.FpvRadioHid, ThrottleMode.FullRange)]
    [InlineData("FlySky FS-i6X", ControllerKind.FpvRadioHid, ThrottleMode.FullRange)]
    public void AutoDetect_RecognizesDualSenseDualShock_AndEdgeTxOpenTx(
        string deviceName,
        ControllerKind expectedKind,
        ThrottleMode expectedThrottleMode)
    {
        ControllerProfile profile = _processor.DetectDefaultProfile(deviceName);

        Assert.Equal(expectedKind, profile.Kind);
        Assert.Equal(expectedThrottleMode, profile.ThrottleMode);
        Assert.Equal(RadioMode.Mode2, profile.RadioMode);

        if (expectedKind == ControllerKind.DualShockGamepad)
        {
            Assert.Equal(0.05f, profile.ThrottleAxis.Deadzone, precision: 4);
            Assert.Equal(0.05f, profile.YawAxis.Deadzone, precision: 4);
            Assert.Equal(0.05f, profile.PitchAxis.Deadzone, precision: 4);
            Assert.Equal(0.05f, profile.RollAxis.Deadzone, precision: 4);
        }
        else
        {
            Assert.Equal(0f, profile.ThrottleAxis.Deadzone, precision: 4);
            Assert.Equal(0f, profile.YawAxis.Deadzone, precision: 4);
            Assert.Equal(0f, profile.PitchAxis.Deadzone, precision: 4);
            Assert.Equal(0f, profile.RollAxis.Deadzone, precision: 4);
            Assert.True(profile.Aux.Arm.IsEnabled);
            Assert.True(profile.Aux.Arm.IsAnalogAxis);
            Assert.False(profile.Aux.ModeAngle.IsEnabled);
            Assert.False(profile.Aux.ModeHorizon.IsEnabled);
            Assert.False(profile.Aux.ModeAcroTrainer.IsEnabled);
            Assert.False(profile.Aux.Mode3D.IsEnabled);
            Assert.True(profile.Aux.Turtle.IsEnabled);
        }
    }

    [Fact]
    public void DualShock_SpringCenterZero_OutputsZeroThrottleAtRest_AndFullAtTop()
    {
        ControllerProfile profile = _processor.DetectDefaultProfile("Sony DualSense Wireless Controller");
        Assert.Equal(ThrottleMode.SpringCenterZero, profile.ThrottleMode);

        // Resting centered stick -> Throttle MUST be 0.0f (NOT 0.5f)
        var restFrame = new RawInputFrame
        {
            DeviceName = "Sony DualSense Wireless Controller",
            Axes = [0f, 0f, 0f, 0f],
            Buttons = new bool[16],
        };
        StickCommand atRest = _processor.Process(restFrame, profile);
        Assert.Equal(0f, atRest.Throttle, precision: 5);

        // Pushing throttle stick DOWN (negative after inversion -> SDL2 +1.0) clamps to 0.0f
        var downFrame = new RawInputFrame
        {
            Axes = [0f, 1.0f, 0f, 0f],
            Buttons = new bool[16],
        };
        StickCommand atBottom = _processor.Process(downFrame, profile);
        Assert.Equal(0f, atBottom.Throttle, precision: 5);

        // Pushing throttle stick UP to top (SDL2 Left Y = -1.0 -> normalized +1.0) outputs 1.0f
        var topFrame = new RawInputFrame
        {
            Axes = [0f, -1.0f, 0f, 0f],
            Buttons = new bool[16],
        };
        StickCommand atTop = _processor.Process(topFrame, profile);
        Assert.Equal(1.0f, atTop.Throttle, precision: 5);

        // Mid-way up above deadzone outputs linearly between 0 and 1
        var midUpFrame = new RawInputFrame
        {
            Axes = [0f, -0.525f, 0f, 0f],
            Buttons = new bool[16],
        };
        StickCommand atMidUp = _processor.Process(midUpFrame, profile);
        Assert.Equal(0.5f, atMidUp.Throttle, precision: 3);
    }

    [Fact]
    public void DegenerateCalibration_MinEqualsMax_DoesNotProduceNaN()
    {
        var minEqualsMax = new AxisCalibration { AxisIndex = 0, Min = 0.5f, Center = 0.5f, Max = 0.5f };
        var maxLessThanCenter = new AxisCalibration { AxisIndex = 0, Min = -1f, Center = 0.5f, Max = 0.2f };
        var centerLessThanMin = new AxisCalibration { AxisIndex = 0, Min = 0.2f, Center = -0.1f, Max = 1f };
        var maxEqualsCenter = new AxisCalibration { AxisIndex = 0, Min = -1f, Center = 1f, Max = 1f };
        var normal = new AxisCalibration { AxisIndex = 0, Min = -1f, Center = 0f, Max = 1f };

        float r1 = _processor.NormalizeAxis(0.5f, minEqualsMax);
        float r2 = _processor.NormalizeAxis(0.8f, maxLessThanCenter);
        float r3 = _processor.NormalizeAxis(-0.5f, centerLessThanMin);
        float r4 = _processor.NormalizeAxis(0.0f, maxEqualsCenter);
        float rNan = _processor.NormalizeAxis(float.NaN, normal);
        float rPosInf = _processor.NormalizeAxis(float.PositiveInfinity, normal);
        float rNegInf = _processor.NormalizeAxis(float.NegativeInfinity, normal);

        Assert.Equal(0f, r1);
        Assert.Equal(0f, r2);
        Assert.Equal(0f, r3);
        Assert.Equal(0f, r4);
        Assert.Equal(0f, rNan);
        Assert.Equal(0f, rPosInf);
        Assert.Equal(0f, rNegInf);

        // Full Process with degenerate axes on both FullRange and SpringCenterZero never yields NaN
        ControllerProfile brokenProfile = new()
        {
            Kind = ControllerKind.FpvRadioHid,
            ThrottleMode = ThrottleMode.FullRange,
            ThrottleAxis = minEqualsMax with { AxisIndex = 2 },
            YawAxis = maxLessThanCenter with { AxisIndex = 3 },
            PitchAxis = centerLessThanMin with { AxisIndex = 1 },
            RollAxis = maxEqualsCenter with { AxisIndex = 0 },
        };

        StickCommand cmd = _processor.Process(
            new RawInputFrame { Axes = [float.NaN, 0.5f, 0.5f, float.PositiveInfinity] },
            brokenProfile);

        Assert.True(float.IsFinite(cmd.Throttle));
        Assert.True(float.IsFinite(cmd.Roll));
        Assert.True(float.IsFinite(cmd.Pitch));
        Assert.True(float.IsFinite(cmd.Yaw));
        Assert.InRange(cmd.Throttle, 0f, 1f);
        Assert.Equal(0f, cmd.Throttle);
    }

    [Theory]
    [InlineData("RadioMaster Boxer")]
    [InlineData("EdgeTX USB Joystick")]
    [InlineData("TBS Tango 2 HID")]
    public void AutoDetectedFpvRadio_WithNeutralZeroAxes_NeverForcesHorizonOrAngle(string deviceName)
    {
        ControllerProfile profile = _processor.DetectDefaultProfile(deviceName);

        // Neutral / unmapped CH6..CH9 at 0.0 must NEVER silently force Horizon or Angle
        StickCommand neutralCmd = _processor.Process(
            new RawInputFrame { Axes = [0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f] },
            profile);

        Assert.Null(neutralCmd.RequestedFlightMode);
        Assert.False(profile.Aux.ModeAngle.IsEnabled);
        Assert.False(profile.Aux.ModeHorizon.IsEnabled);
        Assert.False(profile.Aux.ModeAcroTrainer.IsEnabled);
        Assert.False(profile.Aux.Mode3D.IsEnabled);
    }

    [Fact]
    public void FpvRadio_AnalogAuxThreePosAxis_SelectsAcroTrainerHorizonAngle3D_WhenExplicitlyEnabled()
    {
        ControllerProfile baseProfile = _processor.DetectDefaultProfile("RadioMaster TX16S EdgeTX");
        ControllerProfile profile = baseProfile with
        {
            Aux = baseProfile.Aux with
            {
                ModeAngle = baseProfile.Aux.ModeAngle with { IsEnabled = true },
                ModeHorizon = baseProfile.Aux.ModeHorizon with { IsEnabled = true },
                ModeAcroTrainer = baseProfile.Aux.ModeAcroTrainer with { IsEnabled = true, Index = 8, RangeMin = 0.35f, RangeMax = 1.0f },
                Mode3D = baseProfile.Aux.Mode3D with { IsEnabled = true, Index = 9, RangeMin = 0.35f, RangeMax = 1.0f },
            },
        };

        // Ch5 (idx 4) = Arm, Ch6 (idx 5) = 3-pos Flight Mode (-1 Acro, 0 Horizon, +1 Angle), Ch7 (idx 6) = Turtle
        StickCommand acroCmd = _processor.Process(
            new RawInputFrame { Axes = [0f, 0f, -1f, 0f, 1f, -1f, -1f, -1f, -1f, -1f] },
            profile);
        Assert.True(acroCmd.ArmSwitch);
        Assert.False(acroCmd.TurtleSwitch);
        Assert.Equal(FlightMode.Acro, acroCmd.RequestedFlightMode);
        Assert.Equal(0f, acroCmd.Throttle, precision: 4);

        StickCommand horizonCmd = _processor.Process(
            new RawInputFrame { Axes = [0f, 0f, -1f, 0f, 1f, 0f, -1f, -1f, -1f, -1f] },
            profile);
        Assert.Equal(FlightMode.Horizon, horizonCmd.RequestedFlightMode);

        StickCommand angleCmd = _processor.Process(
            new RawInputFrame { Axes = [0f, 0f, -1f, 0f, -1f, 1f, 1f, 1f, -1f, -1f] },
            profile);
        Assert.False(angleCmd.ArmSwitch);
        Assert.True(angleCmd.TurtleSwitch);
        Assert.True(angleCmd.ResetTriggered);
        Assert.Equal(FlightMode.Angle, angleCmd.RequestedFlightMode);

        StickCommand trainerCmd = _processor.Process(
            new RawInputFrame { Axes = [0f, 0f, -1f, 0f, 1f, -1f, -1f, -1f, 1f, -1f] },
            profile);
        Assert.Equal(FlightMode.AcroTrainer, trainerCmd.RequestedFlightMode);

        StickCommand mode3DCmd = _processor.Process(
            new RawInputFrame { Axes = [0f, 0f, -1f, 0f, 1f, 1f, -1f, -1f, 1f, 1f] },
            profile);
        Assert.Equal(FlightMode.Inverted3D, mode3DCmd.RequestedFlightMode);
    }

    [Fact]
    public void RadioModes_Mode1ThroughMode4_MapSticksConsistently()
    {
        // Start from EdgeTX Mode 2 profile:
        // Physical axes in Mode 2: LH = idx 3 (Yaw), LV = idx 2 (Throttle), RH = idx 0 (Roll), RV = idx 1 (Pitch)
        // EdgeTX physical sign: UP = +1, DOWN = -1, RIGHT = +1, LEFT = -1
        ControllerProfile mode2 = _processor.DetectDefaultProfile("EdgeTX USB Joystick");
        int lh = mode2.YawAxis.AxisIndex;
        int lv = mode2.ThrottleAxis.AxisIndex;
        int rh = mode2.RollAxis.AxisIndex;
        int rv = mode2.PitchAxis.AxisIndex;

        static RawInputFrame BuildFrame(int idx0, float v0, int idx1, float v1, int idx2, float v2, int idx3, float v3)
        {
            var axes = new float[8];
            axes[idx0] = v0;
            axes[idx1] = v1;
            axes[idx2] = v2;
            axes[idx3] = v3;
            return new RawInputFrame { Axes = axes };
        }

        // Mode 1: LV=Pitch, LH=Yaw, RV=Throttle, RH=Roll
        ControllerProfile mode1 = mode2.ApplyRadioMode(RadioMode.Mode1);
        Assert.Equal(RadioMode.Mode1, mode1.RadioMode);
        Assert.Equal(lv, mode1.PitchAxis.AxisIndex);
        Assert.Equal(lh, mode1.YawAxis.AxisIndex);
        Assert.Equal(rv, mode1.ThrottleAxis.AxisIndex);
        Assert.Equal(rh, mode1.RollAxis.AxisIndex);
        StickCommand cmd1 = _processor.Process(
            BuildFrame(rv, +1f, lv, -1f, rh, +0.6f, lh, +0.4f), // RV up -> full throttle, LV down -> nose up (+1), RH right -> roll +, LH right -> yaw +
            mode1);
        Assert.Equal(1.0f, cmd1.Throttle, precision: 4);
        Assert.Equal(1.0f, cmd1.Pitch, precision: 4);
        Assert.Equal(0.6f, cmd1.Roll, precision: 4);
        Assert.Equal(0.4f, cmd1.Yaw, precision: 4);

        // Mode 2: LV=Throttle, LH=Yaw, RV=Pitch, RH=Roll
        ControllerProfile mode2Back = mode1.ApplyRadioMode(RadioMode.Mode2);
        Assert.Equal(RadioMode.Mode2, mode2Back.RadioMode);
        Assert.Equal(lv, mode2Back.ThrottleAxis.AxisIndex);
        Assert.Equal(lh, mode2Back.YawAxis.AxisIndex);
        Assert.Equal(rv, mode2Back.PitchAxis.AxisIndex);
        Assert.Equal(rh, mode2Back.RollAxis.AxisIndex);
        StickCommand cmd2 = _processor.Process(
            BuildFrame(lv, +1f, rv, -1f, rh, +0.6f, lh, +0.4f),
            mode2Back);
        Assert.Equal(1.0f, cmd2.Throttle, precision: 4);
        Assert.Equal(1.0f, cmd2.Pitch, precision: 4);
        Assert.Equal(0.6f, cmd2.Roll, precision: 4);
        Assert.Equal(0.4f, cmd2.Yaw, precision: 4);

        // Mode 3: LV=Pitch, LH=Roll, RV=Throttle, RH=Yaw
        ControllerProfile mode3 = mode2.ApplyRadioMode(RadioMode.Mode3);
        Assert.Equal(RadioMode.Mode3, mode3.RadioMode);
        Assert.Equal(lv, mode3.PitchAxis.AxisIndex);
        Assert.Equal(lh, mode3.RollAxis.AxisIndex);
        Assert.Equal(rv, mode3.ThrottleAxis.AxisIndex);
        Assert.Equal(rh, mode3.YawAxis.AxisIndex);
        StickCommand cmd3 = _processor.Process(
            BuildFrame(rv, +1f, lv, -1f, lh, +0.6f, rh, +0.4f),
            mode3);
        Assert.Equal(1.0f, cmd3.Throttle, precision: 4);
        Assert.Equal(1.0f, cmd3.Pitch, precision: 4);
        Assert.Equal(0.6f, cmd3.Roll, precision: 4);
        Assert.Equal(0.4f, cmd3.Yaw, precision: 4);

        // Mode 4: LV=Throttle, LH=Roll, RV=Pitch, RH=Yaw
        ControllerProfile mode4 = mode3.ApplyRadioMode(RadioMode.Mode4);
        Assert.Equal(RadioMode.Mode4, mode4.RadioMode);
        Assert.Equal(lv, mode4.ThrottleAxis.AxisIndex);
        Assert.Equal(lh, mode4.RollAxis.AxisIndex);
        Assert.Equal(rv, mode4.PitchAxis.AxisIndex);
        Assert.Equal(rh, mode4.YawAxis.AxisIndex);
        StickCommand cmd4 = _processor.Process(
            BuildFrame(lv, +1f, rv, -1f, lh, +0.6f, rh, +0.4f),
            mode4);
        Assert.Equal(1.0f, cmd4.Throttle, precision: 4);
        Assert.Equal(1.0f, cmd4.Pitch, precision: 4);
        Assert.Equal(0.6f, cmd4.Roll, precision: 4);
        Assert.Equal(0.4f, cmd4.Yaw, precision: 4);
    }

    [Fact]
    public void NormalizeAxis_AsymmetricCalibrationAndDeadzone_RescalesSmoothly()
    {
        var cal = new AxisCalibration
        {
            AxisIndex = 0,
            Min = -0.8f,
            Center = 0.0f,
            Max = 1.0f,
            Inverted = false,
            Deadzone = 0.1f,
        };

        Assert.Equal(0f, _processor.NormalizeAxis(0.05f, cal), precision: 5);
        Assert.Equal(0f, _processor.NormalizeAxis(-0.08f, cal), precision: 5);
        Assert.Equal(1.0f, _processor.NormalizeAxis(1.0f, cal), precision: 5);
        Assert.Equal(-1.0f, _processor.NormalizeAxis(-0.8f, cal), precision: 5);

        // Midpoint of positive active region: 0.55 -> (0.55 - 0.1) / 0.9 = 0.5
        Assert.Equal(0.5f, _processor.NormalizeAxis(0.55f, cal), precision: 4);
        // Midpoint of negative active region: -0.8 * 0.55 = -0.44 -> (-0.55 + 0.1) / 0.9 = -0.5
        Assert.Equal(-0.5f, _processor.NormalizeAxis(-0.44f, cal), precision: 4);
    }

    [Fact]
    public void Process_WhenModeSwitchesDisabled_ReturnsNullRequestedFlightMode_AndToleratesShortArrays()
    {
        ControllerProfile gamepad = _processor.DetectDefaultProfile("Sony DualSense Wireless Controller");

        StickCommand cmd = _processor.Process(
            new RawInputFrame { Axes = [], Buttons = [] },
            gamepad);

        Assert.Null(cmd.RequestedFlightMode);
        Assert.Equal(0f, cmd.Throttle);
        Assert.Equal(0f, cmd.Roll);
        Assert.Equal(0f, cmd.Pitch);
        Assert.Equal(0f, cmd.Yaw);
        Assert.False(cmd.ArmSwitch);
        Assert.False(cmd.TurtleSwitch);
        Assert.False(cmd.ResetTriggered);

        // Also guard NaN in analog AUX switch
        var aux = new AuxSwitchBinding
        {
            IsEnabled = true,
            IsAnalogAxis = true,
            Index = 4,
            RangeMin = 0.35f,
            RangeMax = 1.0f,
        };
        Assert.False(aux.Evaluate(new RawInputFrame { Axes = [0f, 0f, 0f, 0f, float.NaN] }));
        Assert.False(aux.Evaluate(new RawInputFrame { Axes = [0f] }));
    }

    [Fact]
    public void FpvRadio_FullRangeThrottle_MapsMinusOneToZero_ZeroToHalf_PlusOneToOne()
    {
        ControllerProfile fpv = _processor.DetectDefaultProfile("RadioMaster Boxer");

        Assert.Equal(0.0f, _processor.Process(new RawInputFrame { Axes = [0f, 0f, -1f, 0f] }, fpv).Throttle, precision: 5);
        Assert.Equal(0.5f, _processor.Process(new RawInputFrame { Axes = [0f, 0f, 0f, 0f] }, fpv).Throttle, precision: 5);
        Assert.Equal(1.0f, _processor.Process(new RawInputFrame { Axes = [0f, 0f, 1f, 0f] }, fpv).Throttle, precision: 5);
    }

    [Fact]
    public void DualShock_ApplyRadioMode_PreservesSdl2VerticalSignsAcrossModes()
    {
        ControllerProfile mode2 = _processor.DetectDefaultProfile("Sony DualSense Wireless Controller");
        ControllerProfile mode1 = mode2.ApplyRadioMode(RadioMode.Mode1);

        // In Mode 1 on DualSense (SDL2): Right Y (idx 3) is Throttle (up = -1 -> 1.0), Left Y (idx 1) is Pitch (down = +1 -> nose up +1.0)
        StickCommand cmd = _processor.Process(
            new RawInputFrame { Axes = [0f, 1.0f, 0f, -1.0f] },
            mode1);

        Assert.Equal(1.0f, cmd.Throttle, precision: 4);
        Assert.Equal(1.0f, cmd.Pitch, precision: 4);

        // Resting sticks still output 0 throttle in SpringCenterZero
        StickCommand rest = _processor.Process(
            new RawInputFrame { Axes = [0f, 0f, 0f, 0f] },
            mode1);
        Assert.Equal(0.0f, rest.Throttle, precision: 5);
    }
}
