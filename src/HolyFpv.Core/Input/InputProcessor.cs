using HolyFpv.Core.Physics;

namespace HolyFpv.Core.Input;

/// <summary>
/// Normalizes raw controller frames (FPV USB HID radios and DualShock/DualSense/Xbox gamepads)
/// into <see cref="StickCommand"/> values obeying the HOLY FPV axis sign contract.
/// </summary>
public sealed class InputProcessor
{
    private const float MinCalibrationSpan = 1e-4f;
    private const float MaxDeadzone = 0.3f;

    private static readonly string[] FpvRadioKeywords =
    [
        "RadioMaster",
        "EdgeTX",
        "OpenTX",
        "TBS",
        "Tango",
        "Mambo",
        "BetaFPV",
        "FrSky",
        "Jumper",
        "Radiolink",
        "FlySky",
        "ELRS",
        "TX16",
        "Boxer",
        "Pocket",
    ];

    private static readonly string[] GamepadKeywords =
    [
        "DualSense",
        "DualShock",
        "PS4",
        "PS5",
        "Sony",
        "Xbox",
        "Gamepad",
    ];

    public ControllerProfile DetectDefaultProfile(string? deviceName)
    {
        string safeName = deviceName?.Trim() ?? string.Empty;

        if (ContainsAnyKeyword(safeName, FpvRadioKeywords))
        {
            return CreateFpvRadioProfile(safeName);
        }

        if (ContainsAnyKeyword(safeName, GamepadKeywords))
        {
            return CreateDualShockProfile(safeName);
        }

        return CreateDualShockProfile(string.IsNullOrEmpty(safeName) ? "Generic Gamepad" : safeName);
    }

    public float NormalizeAxis(float raw, AxisCalibration? cal)
    {
        if (cal is null || !float.IsFinite(raw) || !IsValidCalibration(cal))
        {
            return 0f;
        }

        float clampedRaw = Math.Clamp(raw, cal.Min, cal.Max);
        float normalized = clampedRaw >= cal.Center
            ? (clampedRaw - cal.Center) / (cal.Max - cal.Center)
            : (clampedRaw - cal.Center) / (cal.Center - cal.Min);

        if (cal.Inverted)
        {
            normalized = -normalized;
        }

        float deadzone = float.IsFinite(cal.Deadzone) ? Math.Clamp(cal.Deadzone, 0f, MaxDeadzone) : 0f;
        if (deadzone > 0f)
        {
            float absVal = MathF.Abs(normalized);
            if (absVal <= deadzone)
            {
                return 0f;
            }

            normalized = MathF.CopySign((absVal - deadzone) / (1f - deadzone), normalized);
        }

        normalized = Math.Clamp(normalized, -1f, 1f);
        return normalized == 0f ? 0f : normalized;
    }

    public StickCommand Process(RawInputFrame? frame, ControllerProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);

        if (frame is null)
        {
            return StickCommand.Neutral;
        }

        float throttle = ComputeThrottle(frame, profile.ThrottleAxis, profile.ThrottleMode);
        float roll = ComputeAxis(frame, profile.RollAxis);
        float pitch = ComputeAxis(frame, profile.PitchAxis);
        float yaw = ComputeAxis(frame, profile.YawAxis);

        AuxBindings aux = profile.Aux ?? new AuxBindings();
        bool arm = aux.Arm?.Evaluate(frame) ?? false;
        bool turtle = aux.Turtle?.Evaluate(frame) ?? false;
        bool reset = aux.Reset?.Evaluate(frame) ?? false;

        FlightMode? requestedMode = DecodeFlightMode(frame, aux);

        return new StickCommand(
            Throttle: throttle,
            Roll: roll,
            Pitch: pitch,
            Yaw: yaw,
            ArmSwitch: arm,
            TurtleSwitch: turtle,
            ResetTriggered: reset,
            RequestedFlightMode: requestedMode);
    }

    private float ComputeThrottle(RawInputFrame frame, AxisCalibration? cal, ThrottleMode throttleMode)
    {
        if (cal is null || !IsValidCalibration(cal) || !TryReadRawAxis(frame, cal.AxisIndex, out float raw))
        {
            return 0f;
        }

        if (!float.IsFinite(raw))
        {
            return 0f;
        }

        float normalized = NormalizeAxis(raw, cal);
        float throttle = throttleMode switch
        {
            ThrottleMode.SpringCenterZero => Math.Clamp(normalized, 0f, 1f),
            ThrottleMode.FullRange => Math.Clamp((normalized + 1f) * 0.5f, 0f, 1f),
            _ => 0f,
        };

        return throttle == 0f ? 0f : throttle;
    }

    private float ComputeAxis(RawInputFrame frame, AxisCalibration? cal)
    {
        if (cal is null || !TryReadRawAxis(frame, cal.AxisIndex, out float raw))
        {
            return 0f;
        }

        return NormalizeAxis(raw, cal);
    }

    private static FlightMode? DecodeFlightMode(RawInputFrame frame, AuxBindings aux)
    {
        bool mode3DEnabled = aux.Mode3D?.IsEnabled == true;
        bool angleEnabled = aux.ModeAngle?.IsEnabled == true;
        bool horizonEnabled = aux.ModeHorizon?.IsEnabled == true;
        bool acroTrainerEnabled = aux.ModeAcroTrainer?.IsEnabled == true;

        if (!mode3DEnabled && !angleEnabled && !horizonEnabled && !acroTrainerEnabled)
        {
            return null;
        }

        if (aux.Mode3D?.Evaluate(frame) == true)
        {
            return FlightMode.Inverted3D;
        }

        if (aux.ModeAngle?.Evaluate(frame) == true)
        {
            return FlightMode.Angle;
        }

        if (aux.ModeHorizon?.Evaluate(frame) == true)
        {
            return FlightMode.Horizon;
        }

        if (aux.ModeAcroTrainer?.Evaluate(frame) == true)
        {
            return FlightMode.AcroTrainer;
        }

        return FlightMode.Acro;
    }

    private static bool TryReadRawAxis(RawInputFrame frame, int index, out float value)
    {
        float[]? axes = frame.Axes;
        if (axes is null || index < 0 || index >= axes.Length)
        {
            value = 0f;
            return false;
        }

        value = axes[index];
        return true;
    }

    private static bool IsValidCalibration(AxisCalibration cal)
    {
        if (!float.IsFinite(cal.Min) || !float.IsFinite(cal.Center) || !float.IsFinite(cal.Max))
        {
            return false;
        }

        if (MathF.Abs(cal.Max - cal.Min) < MinCalibrationSpan)
        {
            return false;
        }

        float posSpan = cal.Max - cal.Center;
        float negSpan = cal.Center - cal.Min;
        return posSpan >= MinCalibrationSpan && negSpan >= MinCalibrationSpan;
    }

    private static bool ContainsAnyKeyword(string input, string[] keywords)
    {
        if (string.IsNullOrEmpty(input))
        {
            return false;
        }

        foreach (string keyword in keywords)
        {
            if (input.Contains(keyword, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static ControllerProfile CreateFpvRadioProfile(string deviceName)
    {
        // Standard EdgeTX / OpenTX AETR USB HID joystick mapping (Mode 2):
        // Ch1 (0) = Roll (Ail), Ch2 (1) = Pitch (Ele, inverted so pull-back -> nose UP +1),
        // Ch3 (2) = Throttle (FullRange -1..+1 -> 0..1), Ch4 (3) = Yaw (Rud),
        // Ch5 (4) = AUX1 Arm, Ch6 (5) = AUX2 optional Mode switch (disabled by default so unmapped/neutral CH6 stays pure Acro),
        // Ch7 (6) = AUX3 Turtle, Ch8 (7) = AUX4 Reset, Ch9 (8) = AUX5 optional 3D Mode (disabled by default).
        return new ControllerProfile
        {
            ProfileName = string.IsNullOrEmpty(deviceName) ? "FPV Radio (USB HID)" : deviceName,
            DeviceNamePattern = deviceName,
            Kind = ControllerKind.FpvRadioHid,
            RadioMode = RadioMode.Mode2,
            ThrottleMode = ThrottleMode.FullRange,
            RollAxis = new AxisCalibration { AxisIndex = 0, Min = -1f, Center = 0f, Max = 1f, Inverted = false, Deadzone = 0f },
            PitchAxis = new AxisCalibration { AxisIndex = 1, Min = -1f, Center = 0f, Max = 1f, Inverted = true, Deadzone = 0f },
            ThrottleAxis = new AxisCalibration { AxisIndex = 2, Min = -1f, Center = 0f, Max = 1f, Inverted = false, Deadzone = 0f },
            YawAxis = new AxisCalibration { AxisIndex = 3, Min = -1f, Center = 0f, Max = 1f, Inverted = false, Deadzone = 0f },
            Aux = new AuxBindings
            {
                Arm = new AuxSwitchBinding { IsEnabled = true, IsAnalogAxis = true, Index = 4, RangeMin = 0.35f, RangeMax = 1.0f },
                ModeAngle = new AuxSwitchBinding { IsEnabled = false, IsAnalogAxis = true, Index = 5, RangeMin = 0.35f, RangeMax = 1.0f },
                ModeHorizon = new AuxSwitchBinding { IsEnabled = false, IsAnalogAxis = true, Index = 5, RangeMin = -0.35f, RangeMax = 0.35f },
                ModeAcroTrainer = new AuxSwitchBinding { IsEnabled = false, IsAnalogAxis = true, Index = 5, RangeMin = -1.0f, RangeMax = -0.35f },
                Mode3D = new AuxSwitchBinding { IsEnabled = false, IsAnalogAxis = true, Index = 8, RangeMin = 0.35f, RangeMax = 1.0f },
                Turtle = new AuxSwitchBinding { IsEnabled = true, IsAnalogAxis = true, Index = 6, RangeMin = 0.35f, RangeMax = 1.0f },
                Reset = new AuxSwitchBinding { IsEnabled = true, IsAnalogAxis = true, Index = 7, RangeMin = 0.35f, RangeMax = 1.0f },
            },
        };
    }

    private static ControllerProfile CreateDualShockProfile(string deviceName)
    {
        // Standard SDL2 / Godot gamepad stick mapping (Mode 2):
        // Axis 0 = Left X (Yaw), Axis 1 = Left Y (Throttle, SDL2 up = -1 -> Inverted=true, SpringCenterZero),
        // Axis 2 = Right X (Roll), Axis 3 = Right Y (Pitch, SDL2 down/pull-back = +1 -> nose UP +1).
        return new ControllerProfile
        {
            ProfileName = string.IsNullOrEmpty(deviceName) ? "Gamepad (DualShock/DualSense)" : deviceName,
            DeviceNamePattern = deviceName,
            Kind = ControllerKind.DualShockGamepad,
            RadioMode = RadioMode.Mode2,
            ThrottleMode = ThrottleMode.SpringCenterZero,
            YawAxis = new AxisCalibration { AxisIndex = 0, Min = -1f, Center = 0f, Max = 1f, Inverted = false, Deadzone = 0.05f },
            ThrottleAxis = new AxisCalibration { AxisIndex = 1, Min = -1f, Center = 0f, Max = 1f, Inverted = true, Deadzone = 0.05f },
            RollAxis = new AxisCalibration { AxisIndex = 2, Min = -1f, Center = 0f, Max = 1f, Inverted = false, Deadzone = 0.05f },
            PitchAxis = new AxisCalibration { AxisIndex = 3, Min = -1f, Center = 0f, Max = 1f, Inverted = false, Deadzone = 0.05f },
            Aux = new AuxBindings
            {
                Arm = new AuxSwitchBinding { IsEnabled = true, IsAnalogAxis = false, Index = 9 },
                Turtle = new AuxSwitchBinding { IsEnabled = true, IsAnalogAxis = false, Index = 3 },
                Reset = new AuxSwitchBinding { IsEnabled = true, IsAnalogAxis = false, Index = 2 },
                ModeAngle = new AuxSwitchBinding { IsEnabled = false, IsAnalogAxis = false, Index = 10 },
                ModeHorizon = new AuxSwitchBinding { IsEnabled = false, IsAnalogAxis = false, Index = 4 },
                ModeAcroTrainer = new AuxSwitchBinding { IsEnabled = false, IsAnalogAxis = false, Index = 5 },
                Mode3D = new AuxSwitchBinding { IsEnabled = false, IsAnalogAxis = false, Index = 6 },
            },
        };
    }
}
