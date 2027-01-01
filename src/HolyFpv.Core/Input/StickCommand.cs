using HolyFpv.Core.Physics;

namespace HolyFpv.Core.Input;

/// <summary>
/// Normalized pilot control command consumed by the quadcopter physics and arming pipeline.
/// </summary>
public readonly record struct StickCommand(
    float Throttle = 0f,
    float Roll = 0f,
    float Pitch = 0f,
    float Yaw = 0f,
    bool ArmSwitch = false,
    bool TurtleSwitch = false,
    bool ResetTriggered = false,
    FlightMode? RequestedFlightMode = null)
{
    public static StickCommand Neutral => new();
}
