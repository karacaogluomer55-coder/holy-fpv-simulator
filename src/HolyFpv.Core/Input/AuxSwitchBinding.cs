namespace HolyFpv.Core.Input;

/// <summary>
/// Maps either an analog AUX axis range (e.g., EdgeTX/OpenTX Ch5-Ch8 -1 / 0 / +1)
/// or a digital HID button to a boolean switch state.
/// </summary>
public sealed record AuxSwitchBinding
{
    public bool IsEnabled { get; init; }
    public bool IsAnalogAxis { get; init; }
    public int Index { get; init; }
    public float RangeMin { get; init; } = 0.35f;
    public float RangeMax { get; init; } = 1.0f;

    public bool Evaluate(RawInputFrame? frame)
    {
        if (!IsEnabled || frame is null || Index < 0)
        {
            return false;
        }

        if (IsAnalogAxis)
        {
            float[]? axes = frame.Axes;
            if (axes is null || Index >= axes.Length)
            {
                return false;
            }

            float value = axes[Index];
            if (!float.IsFinite(value) || !float.IsFinite(RangeMin) || !float.IsFinite(RangeMax))
            {
                return false;
            }

            return value >= RangeMin && value <= RangeMax;
        }

        bool[]? buttons = frame.Buttons;
        if (buttons is null || Index >= buttons.Length)
        {
            return false;
        }

        return buttons[Index];
    }
}

/// <summary>
/// Auxiliary switch bindings for arming, turtle mode, reset, and flight mode selection.
/// </summary>
public sealed record AuxBindings
{
    public AuxSwitchBinding Arm { get; init; } = new();
    public AuxSwitchBinding Turtle { get; init; } = new();
    public AuxSwitchBinding Reset { get; init; } = new();
    public AuxSwitchBinding ModeAngle { get; init; } = new();
    public AuxSwitchBinding ModeHorizon { get; init; } = new();
    public AuxSwitchBinding ModeAcroTrainer { get; init; } = new();
    public AuxSwitchBinding Mode3D { get; init; } = new();
}
