namespace HolyFpv.Core.Physics;

public readonly record struct ArmingStatus(
    bool IsArmed,
    bool IsTurtleActive,
    string? PreArmBlockedReason);

/// <summary>
/// Manages quadcopter arming safety (Betaflight-style throttle-high lockout in Manual-Arm mode,
/// spawn-armed toggleable Auto-Arm mode) and Turtle Mode activation.
/// </summary>
public sealed class ArmingStateMachine
{
    public const float MaxSafeArmThrottle = 0.05f;
    public const string ThrottleHighReason = "THROTTLE HIGH";

    private bool _throttleHighLockout;
    private bool _hasAutoArmSample;
    private bool _previousArmInput;

    public ArmingStatus Current { get; private set; } = new(false, false, null);

    public void ResetForSpawn(bool requireManualArm)
    {
        _throttleHighLockout = false;
        _hasAutoArmSample = false;
        _previousArmInput = false;
        Current = new ArmingStatus(
            IsArmed: !requireManualArm,
            IsTurtleActive: false,
            PreArmBlockedReason: null);
    }

    public void ToggleArm()
    {
        bool nextArmed = !Current.IsArmed;
        _throttleHighLockout = false;
        Current = new ArmingStatus(
            IsArmed: nextArmed,
            IsTurtleActive: nextArmed && Current.IsTurtleActive,
            PreArmBlockedReason: null);
    }

    public ArmingStatus Update(
        bool armInput,
        bool turtleInput,
        float throttle,
        bool requireManualArm,
        bool isInverted)
    {
        bool isSafeThrottle = float.IsFinite(throttle) && throttle <= MaxSafeArmThrottle;
        bool canTurtle = turtleInput && isInverted;

        if (!requireManualArm)
        {
            _throttleHighLockout = false;
            bool isArmed = Current.IsArmed;

            if (!_hasAutoArmSample)
            {
                _previousArmInput = armInput;
                _hasAutoArmSample = true;
            }
            else if (armInput != _previousArmInput)
            {
                _previousArmInput = armInput;
                isArmed = !isArmed;
            }

            Current = new ArmingStatus(
                IsArmed: isArmed,
                IsTurtleActive: canTurtle,
                PreArmBlockedReason: null);
            return Current;
        }

        _hasAutoArmSample = false;

        if (Current.IsArmed)
        {
            if (!armInput)
            {
                _throttleHighLockout = false;
                bool turtleOnGround = canTurtle && isSafeThrottle;
                Current = new ArmingStatus(false, turtleOnGround, null);
            }
            else
            {
                Current = new ArmingStatus(true, canTurtle, null);
            }

            return Current;
        }

        // Disarmed in Manual-Arm mode
        if (!armInput)
        {
            _throttleHighLockout = false;
            bool turtleRequestedDisarmed = canTurtle && isSafeThrottle;
            Current = new ArmingStatus(false, turtleRequestedDisarmed, null);
            return Current;
        }

        // armInput == true while disarmed: enforce Betaflight pre-arm throttle lockout
        if (_throttleHighLockout || !isSafeThrottle)
        {
            _throttleHighLockout = true;
            Current = new ArmingStatus(false, false, ThrottleHighReason);
            return Current;
        }

        Current = new ArmingStatus(true, canTurtle, null);
        return Current;
    }
}
