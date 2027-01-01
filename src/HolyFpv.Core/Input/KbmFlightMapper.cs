using HolyFpv.Core.Physics;

namespace HolyFpv.Core.Input;

/// <summary>
/// Maps keyboard throttle/yaw keys and relative mouse pitch/roll deltas into a smooth,
/// exponentially auto-centering <see cref="StickCommand"/> for controller-free FPV flight.
/// </summary>
public sealed class KbmFlightMapper
{
    private const float ZeroSnapEpsilon = 1e-4f;

    private float _throttle;
    private float _yaw;
    private float _roll;
    private float _pitch;

    public float MouseSensitivity { get; set; } = 0.0028f;
    public float AutoCenterRate { get; set; } = 3.8f;
    public float ThrottleRatePerSec { get; set; } = 0.95f;
    public float YawRatePerSec { get; set; } = 4.5f;
    public bool InvertMousePitch { get; set; }

    public StickCommand Update(
        bool throttleUp,
        bool throttleDown,
        bool boost,
        bool cutThrottle,
        bool yawLeft,
        bool yawRight,
        float mouseDeltaX,
        float mouseDeltaY,
        float dt,
        bool armSwitch = true,
        bool turtleSwitch = false,
        bool resetTriggered = false,
        FlightMode? requestedMode = null)
    {
        float safeDt = float.IsFinite(dt) && dt > 0f ? dt : 0f;
        float dx = float.IsFinite(mouseDeltaX) ? mouseDeltaX : 0f;
        float dy = float.IsFinite(mouseDeltaY) ? mouseDeltaY : 0f;
        float sens = float.IsFinite(MouseSensitivity) && MouseSensitivity > 0f ? MouseSensitivity : 0f;
        float centerRate = float.IsFinite(AutoCenterRate) && AutoCenterRate > 0f ? AutoCenterRate : 0f;
        float throttleRate = float.IsFinite(ThrottleRatePerSec) && ThrottleRatePerSec > 0f ? ThrottleRatePerSec : 0f;
        float yawRate = float.IsFinite(YawRatePerSec) && YawRatePerSec > 0f ? YawRatePerSec : 0f;

        if (cutThrottle)
        {
            _throttle = 0f;
        }
        else
        {
            int throttleDir = (throttleUp ? 1 : 0) - (throttleDown ? 1 : 0);
            if (throttleDir != 0)
            {
                _throttle = Math.Clamp(_throttle + (throttleDir * throttleRate * safeDt), 0f, 1f);
            }
        }

        float outputThrottle = cutThrottle ? 0f : (boost ? 1f : _throttle);

        int yawDir = (yawRight ? 1 : 0) - (yawLeft ? 1 : 0);
        if (yawDir != 0)
        {
            _yaw = Math.Clamp(_yaw + (yawDir * yawRate * safeDt), -1f, 1f);
        }
        else if (safeDt > 0f && _yaw != 0f)
        {
            float yawStep = yawRate * safeDt;
            _yaw = MathF.Abs(_yaw) <= yawStep ? 0f : _yaw - (MathF.Sign(_yaw) * yawStep);
        }

        float decay = safeDt > 0f ? MathF.Exp(-centerRate * safeDt) : 1f;
        float pitchSign = InvertMousePitch ? -1f : 1f;

        _roll = Math.Clamp((_roll * decay) + (dx * sens), -1f, 1f);
        _pitch = Math.Clamp((_pitch * decay) + (dy * sens * pitchSign), -1f, 1f);

        if (dx == 0f && MathF.Abs(_roll) < ZeroSnapEpsilon)
        {
            _roll = 0f;
        }

        if (dy == 0f && MathF.Abs(_pitch) < ZeroSnapEpsilon)
        {
            _pitch = 0f;
        }

        return new StickCommand(
            Throttle: outputThrottle,
            Roll: _roll == 0f ? 0f : _roll,
            Pitch: _pitch == 0f ? 0f : _pitch,
            Yaw: _yaw == 0f ? 0f : _yaw,
            ArmSwitch: armSwitch,
            TurtleSwitch: turtleSwitch,
            ResetTriggered: resetTriggered,
            RequestedFlightMode: requestedMode);
    }

    public void ResetMouseStick()
    {
        _roll = 0f;
        _pitch = 0f;
    }

    public void ResetAll()
    {
        _throttle = 0f;
        _yaw = 0f;
        _roll = 0f;
        _pitch = 0f;
    }
}
