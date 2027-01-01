namespace HolyFpv.Core.Input;

/// <summary>
/// Hardware-agnostic snapshot of raw HID / gamepad axes and digital buttons for one input poll.
/// </summary>
public sealed record RawInputFrame
{
    public float[] Axes { get; init; } = [];
    public bool[] Buttons { get; init; } = [];
    public string DeviceName { get; init; } = string.Empty;
    public string DeviceGuid { get; init; } = string.Empty;
}
