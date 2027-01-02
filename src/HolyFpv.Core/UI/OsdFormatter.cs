using System.Globalization;
using System.Text;
using HolyFpv.Core.Input;
using HolyFpv.Core.Physics;
using HolyFpv.Core.Presets;
using HolyFpv.Core.Race;

namespace HolyFpv.Core.UI;

public enum OsdVerbosity
{
    Full = 0,
    Minimal = 1,
    Off = 2,
}

public enum OsdAlertLevel
{
    Normal = 0,
    Warning = 1,
    Critical = 2,
}

public readonly record struct OsdAlert(string Message, OsdAlertLevel Level);

/// <summary>
/// Locale-independent Betaflight OSD &amp; motorsport telemetry formatters.
/// </summary>
public static class OsdFormatter
{
    public const float LowBatteryWarningCellVolts = 3.60f;
    public const float LowBatteryCriticalCellVolts = 3.45f;
    public const float LowRssiWarningPercent = 60f;
    public const float LowRssiCriticalPercent = 35f;

    public static OsdVerbosity CycleVerbosity(OsdVerbosity current) => current switch
    {
        OsdVerbosity.Full => OsdVerbosity.Minimal,
        OsdVerbosity.Minimal => OsdVerbosity.Off,
        _ => OsdVerbosity.Full,
    };

    public static string FormatVoltage(float packVolts, float cellVolts)
    {
        float safePack = SanitizeNonNegative(packVolts);
        float safeCell = SanitizeNonNegative(cellVolts);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{safePack:0.0}V  {safeCell:0.00}V/C");
    }

    public static OsdAlertLevel GetBatteryAlertLevel(float cellVolts, bool infiniteBattery)
    {
        if (infiniteBattery || !float.IsFinite(cellVolts) || cellVolts <= 0f)
        {
            return OsdAlertLevel.Normal;
        }

        if (cellVolts < LowBatteryCriticalCellVolts)
        {
            return OsdAlertLevel.Critical;
        }

        if (cellVolts < LowBatteryWarningCellVolts)
        {
            return OsdAlertLevel.Warning;
        }

        return OsdAlertLevel.Normal;
    }

    public static string FormatCurrent(float amps)
    {
        float safeAmps = SanitizeNonNegative(amps);
        return string.Create(CultureInfo.InvariantCulture, $"{safeAmps:0.0}A");
    }

    public static string FormatThrottlePercent(float throttle01)
    {
        float clamped = float.IsFinite(throttle01) ? Math.Clamp(throttle01, 0f, 1f) : 0f;
        int pct = (int)MathF.Round(clamped * 100f);
        return string.Create(CultureInfo.InvariantCulture, $"{pct}%");
    }

    public static string FormatTimerMmSsCc(float seconds)
    {
        float safeSec = SanitizeNonNegative(seconds);
        int totalCentiseconds = (int)MathF.Round(safeSec * 100f);
        int centis = totalCentiseconds % 100;
        int totalSeconds = totalCentiseconds / 100;
        int secs = totalSeconds % 60;
        int mins = totalSeconds / 60;
        return string.Create(CultureInfo.InvariantCulture, $"{mins:00}:{secs:00}.{centis:00}");
    }

    public static string FormatFlightClockMmSs(float seconds)
    {
        float safeSec = SanitizeNonNegative(seconds);
        int totalSeconds = (int)MathF.Floor(safeSec);
        int secs = totalSeconds % 60;
        int mins = totalSeconds / 60;
        return string.Create(CultureInfo.InvariantCulture, $"{mins:00}:{secs:00}");
    }

    public static string FormatSplitDelta(float? deltaSec)
    {
        if (!deltaSec.HasValue || !float.IsFinite(deltaSec.Value))
        {
            return string.Empty;
        }

        float value = deltaSec.Value;
        if (MathF.Abs(value) < 0.005f)
        {
            return "+0.00s";
        }

        string sign = value < 0f ? "-" : "+";
        return string.Create(CultureInfo.InvariantCulture, $"{sign}{MathF.Abs(value):0.00}s");
    }

    public static string FormatFlightModeTag(FlightMode mode) => mode switch
    {
        FlightMode.Acro => "ACRO",
        FlightMode.AcroTrainer => "TRNR",
        FlightMode.Horizon => "HRZN",
        FlightMode.Angle => "ANGL",
        FlightMode.Inverted3D => "3D",
        _ => "ACRO",
    };

    public static string FormatFlightModeName(FlightMode mode) => mode switch
    {
        FlightMode.Acro => "ACRO",
        FlightMode.AcroTrainer => "ACRO TRAINER",
        FlightMode.Horizon => "HORIZON",
        FlightMode.Angle => "ANGLE",
        FlightMode.Inverted3D => "3D INVERTED",
        _ => "ACRO",
    };

    public static string FormatControllerTag(ControllerKind kind, bool usingKeyboardMouse, string? deviceName = null)
    {
        if (usingKeyboardMouse || kind == ControllerKind.KeyboardMouse)
        {
            return "KBM";
        }

        if (kind == ControllerKind.FpvRadioHid)
        {
            return "FPV HID";
        }

        string safeName = deviceName ?? string.Empty;
        if (safeName.Contains("DualSense", StringComparison.OrdinalIgnoreCase)
            || safeName.Contains("PS5", StringComparison.OrdinalIgnoreCase))
        {
            return "DS5";
        }

        if (safeName.Contains("DualShock", StringComparison.OrdinalIgnoreCase)
            || safeName.Contains("PS4", StringComparison.OrdinalIgnoreCase))
        {
            return "DS4";
        }

        return "GAMEPAD";
    }

    public static string FormatSpeedKmh(float speedMps)
    {
        float safeSpeed = SanitizeNonNegative(speedMps);
        int kmh = (int)MathF.Round(safeSpeed * 3.6f);
        return string.Create(CultureInfo.InvariantCulture, $"{kmh} KM/H");
    }

    public static string FormatAltitudeM(float altitudeM)
    {
        float safeAlt = float.IsFinite(altitudeM) ? altitudeM : 0f;
        return string.Create(CultureInfo.InvariantCulture, $"{safeAlt:0.0}M");
    }

    public static string FormatCameraTag(string viewModeName, float uptiltDeg)
    {
        if (string.Equals(viewModeName, "Chase", StringComparison.OrdinalIgnoreCase))
        {
            return "CHASE";
        }

        if (string.Equals(viewModeName, "LineOfSight", StringComparison.OrdinalIgnoreCase)
            || string.Equals(viewModeName, "LOS", StringComparison.OrdinalIgnoreCase))
        {
            return "LOS";
        }

        float safeTilt = float.IsFinite(uptiltDeg) ? MathF.Round(uptiltDeg) : 0f;
        return string.Create(CultureInfo.InvariantCulture, $"FPV {safeTilt:0}°");
    }

    public static string FormatGateProgress(int nextGateIndex, int totalGates)
    {
        int safeTotal = Math.Max(1, totalGates);
        int displayGate = Math.Clamp(nextGateIndex + 1, 1, safeTotal);
        return string.Create(CultureInfo.InvariantCulture, $"GATE {displayGate:00}/{safeTotal:00}");
    }

    public static string FormatLapTag(RaceFormat format, int currentLap, int totalLaps)
    {
        int safeLap = Math.Max(1, currentLap);
        if (format == RaceFormat.ThreeLapRace)
        {
            int safeTotal = Math.Max(1, totalLaps);
            int clampedLap = Math.Clamp(safeLap, 1, safeTotal);
            return string.Create(CultureInfo.InvariantCulture, $"LAP {clampedLap}/{safeTotal}");
        }

        return string.Create(CultureInfo.InvariantCulture, $"HOTLAP L{safeLap}");
    }

    public static string FormatCountdownText(float countdownRemainingSec, float goFlashRemainingSec)
    {
        if (float.IsFinite(countdownRemainingSec) && countdownRemainingSec > 0f)
        {
            int count = (int)MathF.Ceiling(countdownRemainingSec);
            return count.ToString(CultureInfo.InvariantCulture);
        }

        if (float.IsFinite(goFlashRemainingSec) && goFlashRemainingSec > 0f)
        {
            return "GO!";
        }

        return string.Empty;
    }

    public static string FormatRssi(float rssiPercent, string channelLabel)
    {
        float safeRssi = float.IsFinite(rssiPercent) ? Math.Clamp(rssiPercent, 0f, 100f) : 0f;
        int pct = (int)MathF.Round(safeRssi);
        string trimmedLabel = string.IsNullOrWhiteSpace(channelLabel) ? string.Empty : channelLabel.Trim();
        return string.IsNullOrEmpty(trimmedLabel)
            ? string.Create(CultureInfo.InvariantCulture, $"RSSI {pct}%")
            : string.Create(CultureInfo.InvariantCulture, $"RSSI {pct}%  {trimmedLabel}");
    }

    public static string FormatMahDrawn(float mahDrawn)
    {
        float safeMah = SanitizeNonNegative(mahDrawn);
        int rounded = (int)MathF.Round(safeMah);
        return string.Create(CultureInfo.InvariantCulture, $"{rounded} MAH");
    }

    public static string FormatAnalogLinkLine(
        float rssiPercent,
        float lqPercent,
        string channelShort = "R:1:600")
    {
        float safeRssi = float.IsFinite(rssiPercent) ? Math.Clamp(rssiPercent, 0f, 100f) : 0f;
        float safeLq = float.IsFinite(lqPercent) ? Math.Clamp(lqPercent, 0f, 100f) : 0f;
        int rssiPct = (int)MathF.Round(safeRssi);
        int lqPct = (int)MathF.Round(safeLq);
        string channel = string.IsNullOrWhiteSpace(channelShort) ? "R:1:600" : channelShort.Trim();
        return string.Create(CultureInfo.InvariantCulture, $"{channel}  RSSI {rssiPct}%  LQ 2:{lqPct}");
    }

    public static string FormatCraftCallsign(string presetId)
    {
        if (string.IsNullOrWhiteSpace(presetId))
        {
            return "HOLY-FPV";
        }

        string trimmed = presetId.Trim();
        if (string.Equals(trimmed, DronePresetCatalog.Freestyle5In6SId, StringComparison.OrdinalIgnoreCase))
        {
            return "HOLY-5\"";
        }

        if (string.Equals(trimmed, DronePresetCatalog.Race5In6SId, StringComparison.OrdinalIgnoreCase))
        {
            return "HOLY-R5";
        }

        if (string.Equals(trimmed, DronePresetCatalog.Cinewhoop35In4SId, StringComparison.OrdinalIgnoreCase))
        {
            return "HOLY-35";
        }

        var sb = new StringBuilder(10);
        bool prevDash = true;
        for (int i = 0; i < trimmed.Length && sb.Length < 10; i++)
        {
            char c = trimmed[i];
            if (char.IsAsciiLetterOrDigit(c))
            {
                sb.Append(char.ToUpperInvariant(c));
                prevDash = false;
            }
            else if ((c == '-' || c == '_' || char.IsWhiteSpace(c)) && !prevDash)
            {
                sb.Append('-');
                prevDash = true;
            }
        }

        while (sb.Length > 0 && sb[^1] == '-')
        {
            sb.Length--;
        }

        return sb.Length > 0 ? sb.ToString() : "HOLY-FPV";
    }

    public static OsdAlertLevel EvaluateRssiSeverity(float rssiPercent)
    {
        float safeRssi = float.IsFinite(rssiPercent) ? Math.Clamp(rssiPercent, 0f, 100f) : 0f;
        if (safeRssi < LowRssiCriticalPercent)
        {
            return OsdAlertLevel.Critical;
        }

        if (safeRssi < LowRssiWarningPercent)
        {
            return OsdAlertLevel.Warning;
        }

        return OsdAlertLevel.Normal;
    }

    public static OsdAlert? GetPrimaryAlert(
        FlightState? state,
        bool infiniteBattery,
        bool damageEnabled,
        bool isRssiCritical = false)
    {
        if (state is null)
        {
            return null;
        }

        if (damageEnabled && state.MotorBroken is not null)
        {
            for (int i = 0; i < state.MotorBroken.Length; i++)
            {
                if (state.MotorBroken[i])
                {
                    return new OsdAlert("MOTOR DAMAGED", OsdAlertLevel.Critical);
                }
            }
        }

        if (damageEnabled && state.PropBent is not null)
        {
            for (int i = 0; i < state.PropBent.Length; i++)
            {
                if (state.PropBent[i])
                {
                    return new OsdAlert("PROP BENT", OsdAlertLevel.Warning);
                }
            }
        }

        if (state.IsTurtleActive)
        {
            return new OsdAlert("TURTLE MODE", OsdAlertLevel.Warning);
        }

        if (!state.IsArmed)
        {
            if (!string.IsNullOrWhiteSpace(state.PreArmBlockedReason))
            {
                string reason = state.PreArmBlockedReason.Trim().ToUpperInvariant();
                if (reason.Contains("THROTTLE", StringComparison.Ordinal))
                {
                    return new OsdAlert("THROTTLE HIGH", OsdAlertLevel.Warning);
                }

                return new OsdAlert(reason, OsdAlertLevel.Warning);
            }

            return new OsdAlert("DISARMED", OsdAlertLevel.Warning);
        }

        OsdAlertLevel batteryAlert = GetBatteryAlertLevel(state.CellVoltage, infiniteBattery);
        if (batteryAlert == OsdAlertLevel.Critical)
        {
            return new OsdAlert("LOW BATTERY", OsdAlertLevel.Critical);
        }

        if (isRssiCritical)
        {
            return new OsdAlert("LOW RSSI", OsdAlertLevel.Critical);
        }

        if (batteryAlert == OsdAlertLevel.Warning)
        {
            return new OsdAlert("LOW BATTERY", OsdAlertLevel.Warning);
        }

        return null;
    }

    private static float SanitizeNonNegative(float value) =>
        float.IsFinite(value) && value > 0f ? value : 0f;
}
