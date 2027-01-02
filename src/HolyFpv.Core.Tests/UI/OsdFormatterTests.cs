using HolyFpv.Core.Input;
using HolyFpv.Core.Physics;
using HolyFpv.Core.Race;
using HolyFpv.Core.UI;
using Xunit;

namespace HolyFpv.Core.Tests.UI;

public sealed class OsdFormatterTests
{
    [Fact]
    public void FormatVoltage_UsesInvariantDecimalsAndPerCellReadout()
    {
        string result = OsdFormatter.FormatVoltage(24.82f, 4.136f);
        Assert.Equal("24.8V  4.14V/C", result);
    }

    [Fact]
    public void FormatVoltage_ClampsNegativeAndNonFiniteValues()
    {
        Assert.Equal("0.0V  0.00V/C", OsdFormatter.FormatVoltage(float.NaN, -1.2f));
    }

    [Theory]
    [InlineData(4.15f, false, OsdAlertLevel.Normal)]
    [InlineData(3.60f, false, OsdAlertLevel.Normal)]
    [InlineData(3.55f, false, OsdAlertLevel.Warning)]
    [InlineData(3.45f, false, OsdAlertLevel.Warning)]
    [InlineData(3.44f, false, OsdAlertLevel.Critical)]
    [InlineData(3.20f, true, OsdAlertLevel.Normal)]
    public void GetBatteryAlertLevel_MatchesLipoThresholds(
        float cellVolts,
        bool infiniteBattery,
        OsdAlertLevel expected)
    {
        Assert.Equal(expected, OsdFormatter.GetBatteryAlertLevel(cellVolts, infiniteBattery));
    }

    [Theory]
    [InlineData(0f, "00:00.00")]
    [InlineData(24.314f, "00:24.31")]
    [InlineData(65.089f, "01:05.09")]
    [InlineData(125.999f, "02:06.00")]
    [InlineData(-3.5f, "00:00.00")]
    [InlineData(float.NaN, "00:00.00")]
    public void FormatTimerMmSsCc_FormatsPreciseMotorsportClock(float seconds, string expected)
    {
        Assert.Equal(expected, OsdFormatter.FormatTimerMmSsCc(seconds));
    }

    [Theory]
    [InlineData(0f, "00:00")]
    [InlineData(74.8f, "01:14")]
    [InlineData(-1f, "00:00")]
    public void FormatFlightClockMmSs_FormatsMinutesAndSeconds(float seconds, string expected)
    {
        Assert.Equal(expected, OsdFormatter.FormatFlightClockMmSs(seconds));
    }

    [Theory]
    [InlineData(-0.421f, "-0.42s")]
    [InlineData(0.184f, "+0.18s")]
    [InlineData(0.0f, "+0.00s")]
    [InlineData(null, "")]
    public void FormatSplitDelta_FormatsSignedSeconds(float? deltaSec, string expected)
    {
        Assert.Equal(expected, OsdFormatter.FormatSplitDelta(deltaSec));
    }

    [Theory]
    [InlineData(FlightMode.Acro, "ACRO")]
    [InlineData(FlightMode.AcroTrainer, "TRNR")]
    [InlineData(FlightMode.Horizon, "HRZN")]
    [InlineData(FlightMode.Angle, "ANGL")]
    [InlineData(FlightMode.Inverted3D, "3D")]
    public void FormatFlightModeTag_ReturnsBetaflightFourCharCode(FlightMode mode, string expected)
    {
        Assert.Equal(expected, OsdFormatter.FormatFlightModeTag(mode));
    }

    [Theory]
    [InlineData(FlightMode.Acro, "ACRO")]
    [InlineData(FlightMode.AcroTrainer, "ACRO TRAINER")]
    [InlineData(FlightMode.Horizon, "HORIZON")]
    [InlineData(FlightMode.Angle, "ANGLE")]
    [InlineData(FlightMode.Inverted3D, "3D INVERTED")]
    public void FormatFlightModeName_ReturnsFullDisplayName(FlightMode mode, string expected)
    {
        Assert.Equal(expected, OsdFormatter.FormatFlightModeName(mode));
    }

    [Theory]
    [InlineData(ControllerKind.KeyboardMouse, true, "Keyboard + Mouse", "KBM")]
    [InlineData(ControllerKind.FpvRadioHid, false, "RadioMaster Boxer", "FPV HID")]
    [InlineData(ControllerKind.DualShockGamepad, false, "DualSense Wireless Controller", "DS5")]
    [InlineData(ControllerKind.DualShockGamepad, false, "DualShock 4", "DS4")]
    [InlineData(ControllerKind.DualShockGamepad, false, "Xbox Wireless Controller", "GAMEPAD")]
    public void FormatControllerTag_IdentifiesControllerFamily(
        ControllerKind kind,
        bool usingKbm,
        string deviceName,
        string expected)
    {
        Assert.Equal(expected, OsdFormatter.FormatControllerTag(kind, usingKbm, deviceName));
    }

    [Fact]
    public void FormatTelemetryReadouts_HandleSpeedAltitudeThrottleCurrentAndCamera()
    {
        Assert.Equal("86 KM/H", OsdFormatter.FormatSpeedKmh(23.89f));
        Assert.Equal("14.2M", OsdFormatter.FormatAltitudeM(14.24f));
        Assert.Equal("48%", OsdFormatter.FormatThrottlePercent(0.484f));
        Assert.Equal("42.5A", OsdFormatter.FormatCurrent(42.52f));
        Assert.Equal("FPV 25°", OsdFormatter.FormatCameraTag("Fpv", 25f));
        Assert.Equal("CHASE", OsdFormatter.FormatCameraTag("Chase", 25f));
        Assert.Equal("LOS", OsdFormatter.FormatCameraTag("LineOfSight", 25f));
    }

    [Fact]
    public void FormatRaceReadouts_FormatGatesLapsAndCountdown()
    {
        Assert.Equal("GATE 04/14", OsdFormatter.FormatGateProgress(3, 14));
        Assert.Equal("GATE 01/14", OsdFormatter.FormatGateProgress(0, 14));
        Assert.Equal("LAP 2/3", OsdFormatter.FormatLapTag(RaceFormat.ThreeLapRace, 2, 3));
        Assert.Equal("HOTLAP L2", OsdFormatter.FormatLapTag(RaceFormat.RollingHotlap, 2, 0));
        Assert.Equal("3", OsdFormatter.FormatCountdownText(2.4f, 0f));
        Assert.Equal("1", OsdFormatter.FormatCountdownText(0.2f, 0f));
        Assert.Equal("GO!", OsdFormatter.FormatCountdownText(0f, 0.5f));
        Assert.Equal(string.Empty, OsdFormatter.FormatCountdownText(0f, 0f));
    }

    [Fact]
    public void GetPrimaryAlert_PrioritizesDamageTurtlePreArmDisarmedAndBattery()
    {
        var damaged = new FlightState
        {
            IsArmed = true,
            MotorBroken = [true, false, false, false],
            CellVoltage = 4.1f,
        };
        OsdAlert? alert1 = OsdFormatter.GetPrimaryAlert(damaged, infiniteBattery: true, damageEnabled: true);
        Assert.NotNull(alert1);
        Assert.Equal("MOTOR DAMAGED", alert1!.Value.Message);
        Assert.Equal(OsdAlertLevel.Critical, alert1.Value.Level);

        var throttleHigh = new FlightState
        {
            IsArmed = false,
            PreArmBlockedReason = "THROTTLE HIGH",
            CellVoltage = 4.1f,
        };
        OsdAlert? alert2 = OsdFormatter.GetPrimaryAlert(throttleHigh, infiniteBattery: true, damageEnabled: false);
        Assert.NotNull(alert2);
        Assert.Equal("THROTTLE HIGH", alert2!.Value.Message);
        Assert.Equal(OsdAlertLevel.Warning, alert2.Value.Level);

        var turtle = new FlightState
        {
            IsArmed = true,
            IsTurtleActive = true,
            CellVoltage = 4.1f,
        };
        OsdAlert? alert3 = OsdFormatter.GetPrimaryAlert(turtle, infiniteBattery: true, damageEnabled: false);
        Assert.NotNull(alert3);
        Assert.Equal("TURTLE MODE", alert3!.Value.Message);

        var lowBatt = new FlightState
        {
            IsArmed = true,
            CellVoltage = 3.40f,
        };
        OsdAlert? alert4 = OsdFormatter.GetPrimaryAlert(lowBatt, infiniteBattery: false, damageEnabled: false);
        Assert.NotNull(alert4);
        Assert.Equal("LOW BATTERY", alert4!.Value.Message);
        Assert.Equal(OsdAlertLevel.Critical, alert4.Value.Level);

        var healthy = new FlightState
        {
            IsArmed = true,
            CellVoltage = 4.05f,
        };
        Assert.Null(OsdFormatter.GetPrimaryAlert(healthy, infiniteBattery: false, damageEnabled: true));
    }

    [Fact]
    public void CycleVerbosity_RotatesFullMinimalOff()
    {
        Assert.Equal(OsdVerbosity.Minimal, OsdFormatter.CycleVerbosity(OsdVerbosity.Full));
        Assert.Equal(OsdVerbosity.Off, OsdFormatter.CycleVerbosity(OsdVerbosity.Minimal));
        Assert.Equal(OsdVerbosity.Full, OsdFormatter.CycleVerbosity(OsdVerbosity.Off));
    }

    [Theory]
    [InlineData(94.2f, "R1 600mW", "RSSI 94%  R1 600mW")]
    [InlineData(100f, "R8 25mW", "RSSI 100%  R8 25mW")]
    [InlineData(125f, "R1 600mW", "RSSI 100%  R1 600mW")]
    [InlineData(-12f, "R1 600mW", "RSSI 0%  R1 600mW")]
    [InlineData(float.NaN, "R1 600mW", "RSSI 0%  R1 600mW")]
    [InlineData(82.6f, "", "RSSI 83%")]
    public void FormatRssi_FormatsClampedPercentAndChannelLabel(float rssiPercent, string channelLabel, string expected)
    {
        Assert.Equal(expected, OsdFormatter.FormatRssi(rssiPercent, channelLabel));
    }

    [Theory]
    [InlineData(100f, OsdAlertLevel.Normal)]
    [InlineData(60f, OsdAlertLevel.Normal)]
    [InlineData(59.9f, OsdAlertLevel.Warning)]
    [InlineData(35f, OsdAlertLevel.Warning)]
    [InlineData(34.9f, OsdAlertLevel.Critical)]
    [InlineData(0f, OsdAlertLevel.Critical)]
    [InlineData(float.NaN, OsdAlertLevel.Critical)]
    public void EvaluateRssiSeverity_MatchesSignalThresholds(float rssiPercent, OsdAlertLevel expected)
    {
        Assert.Equal(expected, OsdFormatter.EvaluateRssiSeverity(rssiPercent));
    }

    [Fact]
    public void GetPrimaryAlert_ReportsLowRssiWhenCriticalAndPreservesExistingPriority()
    {
        var armedHealthy = new FlightState
        {
            IsArmed = true,
            CellVoltage = 4.05f,
        };

        OsdAlert? rssiAlert = OsdFormatter.GetPrimaryAlert(
            armedHealthy,
            infiniteBattery: false,
            damageEnabled: true,
            isRssiCritical: true);
        Assert.NotNull(rssiAlert);
        Assert.Equal("LOW RSSI", rssiAlert!.Value.Message);
        Assert.Equal(OsdAlertLevel.Critical, rssiAlert.Value.Level);

        // Critical LOW RSSI outranks Warning LOW BATTERY.
        var warningBattery = new FlightState
        {
            IsArmed = true,
            CellVoltage = 3.55f,
        };
        OsdAlert? outranksWarn = OsdFormatter.GetPrimaryAlert(
            warningBattery,
            infiniteBattery: false,
            damageEnabled: false,
            isRssiCritical: true);
        Assert.NotNull(outranksWarn);
        Assert.Equal("LOW RSSI", outranksWarn!.Value.Message);
        Assert.Equal(OsdAlertLevel.Critical, outranksWarn.Value.Level);

        // Existing 3-argument call site stays source-compatible and returns null when healthy.
        Assert.Null(OsdFormatter.GetPrimaryAlert(armedHealthy, infiniteBattery: false, damageEnabled: true));
    }

    [Theory]
    [InlineData(0f, "0 MAH")]
    [InlineData(311.6f, "312 MAH")]
    [InlineData(1299.4f, "1299 MAH")]
    [InlineData(-42.5f, "0 MAH")]
    [InlineData(float.NaN, "0 MAH")]
    [InlineData(float.PositiveInfinity, "0 MAH")]
    [InlineData(float.NegativeInfinity, "0 MAH")]
    public void FormatMahDrawn_FormatsRoundedNonNegativeMah(float mahDrawn, string expected)
    {
        Assert.Equal(expected, OsdFormatter.FormatMahDrawn(mahDrawn));
    }

    [Theory]
    [InlineData(98.2f, 99.1f, "R:1:600", "R:1:600  RSSI 98%  LQ 2:99")]
    [InlineData(100f, 100f, "R:4:25", "R:4:25  RSSI 100%  LQ 2:100")]
    [InlineData(130f, 145f, "R:1:600", "R:1:600  RSSI 100%  LQ 2:100")]
    [InlineData(-10f, -5f, "R:1:600", "R:1:600  RSSI 0%  LQ 2:0")]
    [InlineData(float.NaN, float.PositiveInfinity, "R:1:600", "R:1:600  RSSI 0%  LQ 2:0")]
    [InlineData(74.6f, 88.4f, "  ", "R:1:600  RSSI 75%  LQ 2:88")]
    public void FormatAnalogLinkLine_FormatsChannelRssiAndElrsLq(
        float rssiPercent,
        float lqPercent,
        string channelShort,
        string expected)
    {
        Assert.Equal(expected, OsdFormatter.FormatAnalogLinkLine(rssiPercent, lqPercent, channelShort));
    }

    [Fact]
    public void FormatAnalogLinkLine_DefaultChannelMatchesRaceband1600Mw()
    {
        Assert.Equal("R:1:600  RSSI 98%  LQ 2:99", OsdFormatter.FormatAnalogLinkLine(98f, 99f));
    }

    [Theory]
    [InlineData("freestyle_5in_6s", "HOLY-5\"")]
    [InlineData("FREESTYLE_5IN_6S", "HOLY-5\"")]
    [InlineData("race_5in_6s", "HOLY-R5")]
    [InlineData("cinewhoop_35in_4s", "HOLY-35")]
    [InlineData("bandit_6s", "BANDIT-6S")]
    [InlineData("my_custom_freestyle_quad", "MY-CUSTOM")]
    [InlineData("  custom   quad!! 7in ", "CUSTOM-QUA")]
    [InlineData("", "HOLY-FPV")]
    [InlineData("   ", "HOLY-FPV")]
    [InlineData("___---___", "HOLY-FPV")]
    public void FormatCraftCallsign_MapsStockAndSanitizesCustomIds(string presetId, string expected)
    {
        string result = OsdFormatter.FormatCraftCallsign(presetId);
        Assert.Equal(expected, result);
        Assert.True(result.Length <= 10, $"Expected callsign length <= 10, got '{result}' ({result.Length}).");
    }

    [Fact]
    public void FormatCraftCallsign_HandlesNullPresetId()
    {
        Assert.Equal("HOLY-FPV", OsdFormatter.FormatCraftCallsign(null!));
    }
}
