namespace HolyFpv.Core.Input;

public enum ControllerKind
{
    FpvRadioHid = 0,
    DualShockGamepad = 1,
    KeyboardMouse = 2,
}

public enum RadioMode
{
    Mode1 = 1,
    Mode2 = 2,
    Mode3 = 3,
    Mode4 = 4,
}

public enum ThrottleMode
{
    FullRange = 0,
    SpringCenterZero = 1,
}

/// <summary>
/// Calibration and sign configuration for a single physical controller axis.
/// </summary>
public sealed record AxisCalibration
{
    public int AxisIndex { get; init; }
    public float Min { get; init; } = -1f;
    public float Center { get; init; } = 0f;
    public float Max { get; init; } = 1f;
    public bool Inverted { get; init; }
    public float Deadzone { get; init; } = 0f;
}

/// <summary>
/// Full controller mapping profile including stick mode, throttle behavior, axis calibrations, and AUX switches.
/// </summary>
public sealed record ControllerProfile
{
    public string ProfileName { get; init; } = "Default Controller";
    public string DeviceNamePattern { get; init; } = string.Empty;
    public ControllerKind Kind { get; init; } = ControllerKind.DualShockGamepad;
    public RadioMode RadioMode { get; init; } = RadioMode.Mode2;
    public ThrottleMode ThrottleMode { get; init; } = ThrottleMode.SpringCenterZero;

    public AxisCalibration ThrottleAxis { get; init; } = new() { AxisIndex = 1, Inverted = true, Deadzone = 0.05f };
    public AxisCalibration YawAxis { get; init; } = new() { AxisIndex = 0, Deadzone = 0.05f };
    public AxisCalibration PitchAxis { get; init; } = new() { AxisIndex = 3, Deadzone = 0.05f };
    public AxisCalibration RollAxis { get; init; } = new() { AxisIndex = 2, Deadzone = 0.05f };

    public AuxBindings Aux { get; init; } = new();

    /// <summary>
    /// Returns a copy of this profile with physical left/right X/Y stick axes remapped
    /// cleanly for the requested RC radio mode (Mode 1, 2, 3, or 4), preserving physical
    /// gimbal calibrations and vertical stick sign conventions (push up = full throttle / nose down).
    /// </summary>
    public ControllerProfile ApplyRadioMode(RadioMode targetMode)
    {
        if (!Enum.IsDefined(targetMode))
        {
            throw new ArgumentOutOfRangeException(nameof(targetMode), targetMode, "Unsupported radio mode.");
        }

        if (targetMode == RadioMode)
        {
            return this;
        }

        // Extract physical gimbal calibrations in canonical orientation:
        // Vertical axes stored with Inverted meaning "push physical stick UP -> +1".
        // Since Pitch > 0 is pull-stick-back (nose UP), Pitch has opposite Inverted relative to Throttle.
        AxisCalibration throttlePhys = ThrottleAxis ?? new AxisCalibration { AxisIndex = 1, Inverted = true };
        AxisCalibration rawPitch = PitchAxis ?? new AxisCalibration { AxisIndex = 3 };
        AxisCalibration pitchPhys = rawPitch with { Inverted = !rawPitch.Inverted };
        AxisCalibration yawPhys = YawAxis ?? new AxisCalibration { AxisIndex = 0 };
        AxisCalibration rollPhys = RollAxis ?? new AxisCalibration { AxisIndex = 2 };

        (AxisCalibration leftV, AxisCalibration leftH, AxisCalibration rightV, AxisCalibration rightH) = RadioMode switch
        {
            RadioMode.Mode1 => (pitchPhys, yawPhys, throttlePhys, rollPhys),
            RadioMode.Mode2 => (throttlePhys, yawPhys, pitchPhys, rollPhys),
            RadioMode.Mode3 => (pitchPhys, rollPhys, throttlePhys, yawPhys),
            RadioMode.Mode4 => (throttlePhys, rollPhys, pitchPhys, yawPhys),
            _ => throw new ArgumentOutOfRangeException(nameof(RadioMode), RadioMode, "Unsupported radio mode."),
        };

        (AxisCalibration newThrottlePhys, AxisCalibration newYaw, AxisCalibration newPitchPhys, AxisCalibration newRoll) = targetMode switch
        {
            RadioMode.Mode1 => (rightV, leftH, leftV, rightH),
            RadioMode.Mode2 => (leftV, leftH, rightV, rightH),
            RadioMode.Mode3 => (rightV, rightH, leftV, leftH),
            RadioMode.Mode4 => (leftV, rightH, rightV, leftH),
            _ => throw new ArgumentOutOfRangeException(nameof(targetMode), targetMode, "Unsupported radio mode."),
        };

        return this with
        {
            RadioMode = targetMode,
            ThrottleAxis = newThrottlePhys,
            YawAxis = newYaw,
            PitchAxis = newPitchPhys with { Inverted = !newPitchPhys.Inverted },
            RollAxis = newRoll,
        };
    }
}
