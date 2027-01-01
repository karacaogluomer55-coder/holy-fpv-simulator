using HolyFpv.Core.Input;
using HolyFpv.Core.Physics;
using Xunit;

namespace HolyFpv.Core.Tests.Physics;

public sealed class ArmingStateMachineTests
{
    [Fact]
    public void ResetForSpawn_AutoArm_SpawnsArmed()
    {
        var sm = new ArmingStateMachine();
        sm.ResetForSpawn(requireManualArm: false);

        Assert.True(sm.Current.IsArmed);
        Assert.False(sm.Current.IsTurtleActive);
        Assert.Null(sm.Current.PreArmBlockedReason);
    }

    [Fact]
    public void ResetForSpawn_ManualArm_SpawnsDisarmed()
    {
        var sm = new ArmingStateMachine();
        sm.ResetForSpawn(requireManualArm: true);

        Assert.False(sm.Current.IsArmed);
        Assert.False(sm.Current.IsTurtleActive);
        Assert.Null(sm.Current.PreArmBlockedReason);
    }

    [Fact]
    public void ManualArm_ArmsCleanly_WhenThrottleAtOrBelowFivePercent()
    {
        var sm = new ArmingStateMachine();
        sm.ResetForSpawn(requireManualArm: true);

        var status = sm.Update(
            armInput: true,
            turtleInput: false,
            throttle: 0.05f,
            requireManualArm: true,
            isInverted: false);

        Assert.True(status.IsArmed);
        Assert.False(status.IsTurtleActive);
        Assert.Null(status.PreArmBlockedReason);
    }

    [Fact]
    public void ManualArm_RefusesToArm_WhenThrottleAboveFivePercent_UntilLowered()
    {
        var sm = new ArmingStateMachine();
        sm.ResetForSpawn(requireManualArm: true);

        // Pilot flips arm switch while throttle is high (> 5%)
        var blocked = sm.Update(
            armInput: true,
            turtleInput: false,
            throttle: 0.25f,
            requireManualArm: true,
            isInverted: false);

        Assert.False(blocked.IsArmed);
        Assert.Equal("THROTTLE HIGH", blocked.PreArmBlockedReason);

        // Simply lowering throttle while arm switch remains held must NOT unexpectedly spin props (Betaflight pre-arm lockout)
        var stillLocked = sm.Update(
            armInput: true,
            turtleInput: false,
            throttle: 0.0f,
            requireManualArm: true,
            isInverted: false);

        Assert.False(stillLocked.IsArmed);
        Assert.Equal("THROTTLE HIGH", stillLocked.PreArmBlockedReason);

        // Disarming with throttle low clears the lockout
        var cleared = sm.Update(
            armInput: false,
            turtleInput: false,
            throttle: 0.0f,
            requireManualArm: true,
            isInverted: false);

        Assert.False(cleared.IsArmed);
        Assert.Null(cleared.PreArmBlockedReason);

        // Clean re-arm with throttle <= 5% now succeeds
        var armed = sm.Update(
            armInput: true,
            turtleInput: false,
            throttle: 0.02f,
            requireManualArm: true,
            isInverted: false);

        Assert.True(armed.IsArmed);
        Assert.Null(armed.PreArmBlockedReason);
    }

    [Fact]
    public void ManualArm_DisarmsImmediately_WhenArmInputReleased()
    {
        var sm = new ArmingStateMachine();
        sm.ResetForSpawn(requireManualArm: true);

        sm.Update(armInput: true, turtleInput: false, throttle: 0.0f, requireManualArm: true, isInverted: false);
        Assert.True(sm.Current.IsArmed);

        var disarmed = sm.Update(armInput: false, turtleInput: false, throttle: 0.6f, requireManualArm: true, isInverted: false);
        Assert.False(disarmed.IsArmed);
        Assert.False(disarmed.IsTurtleActive);
        Assert.Null(disarmed.PreArmBlockedReason);
    }

    [Fact]
    public void AutoArm_StaysArmedInitially_AndTogglingArmAllowsMidAirDisarmAndRearm()
    {
        var sm = new ArmingStateMachine();
        sm.ResetForSpawn(requireManualArm: false);

        // Initial update with armInput=false must stay armed in Auto-Arm mode
        var frame1 = sm.Update(armInput: false, turtleInput: false, throttle: 0.4f, requireManualArm: false, isInverted: false);
        Assert.True(frame1.IsArmed);

        // Toggling arm switch disarms mid-air (perch/bailout)
        var frame2 = sm.Update(armInput: true, turtleInput: false, throttle: 0.4f, requireManualArm: false, isInverted: false);
        Assert.False(frame2.IsArmed);

        // Toggling back re-arms
        var frame3 = sm.Update(armInput: false, turtleInput: false, throttle: 0.4f, requireManualArm: false, isInverted: false);
        Assert.True(frame3.IsArmed);
    }

    [Fact]
    public void AutoArm_ToggleArmMethod_DisarmsAndRearms()
    {
        var sm = new ArmingStateMachine();
        sm.ResetForSpawn(requireManualArm: false);
        Assert.True(sm.Current.IsArmed);

        sm.ToggleArm();
        Assert.False(sm.Current.IsArmed);

        sm.ToggleArm();
        Assert.True(sm.Current.IsArmed);
    }

    [Fact]
    public void TurtleMode_EngagesInAutoArmAndManualArm_RespectsThrottleLockout()
    {
        var autoSm = new ArmingStateMachine();
        autoSm.ResetForSpawn(requireManualArm: false);
        var autoTurtle = autoSm.Update(armInput: false, turtleInput: true, throttle: 0f, requireManualArm: false, isInverted: true);
        Assert.True(autoTurtle.IsTurtleActive);

        var manualSm = new ArmingStateMachine();
        manualSm.ResetForSpawn(requireManualArm: true);

        // Requested while disarmed on ground (low throttle, inverted) -> engages
        var manualGroundTurtle = manualSm.Update(armInput: false, turtleInput: true, throttle: 0f, requireManualArm: true, isInverted: true);
        Assert.True(manualGroundTurtle.IsTurtleActive);

        // When arm is blocked by high throttle, turtle must NOT spin up
        var manualBlockedTurtle = manualSm.Update(armInput: true, turtleInput: true, throttle: 0.30f, requireManualArm: true, isInverted: true);
        Assert.False(manualBlockedTurtle.IsArmed);
        Assert.False(manualBlockedTurtle.IsTurtleActive);
        Assert.Equal("THROTTLE HIGH", manualBlockedTurtle.PreArmBlockedReason);
    }

    [Fact]
    public void StickCommand_ContractMatchesTask2Specification()
    {
        var cmd = new StickCommand(
            Throttle: 0.42f,
            Roll: -0.5f,
            Pitch: 0.25f,
            Yaw: 0.75f,
            ArmSwitch: true,
            TurtleSwitch: false,
            ResetTriggered: true,
            RequestedFlightMode: FlightMode.Horizon);

        Assert.Equal(0.42f, cmd.Throttle);
        Assert.Equal(-0.5f, cmd.Roll);
        Assert.Equal(0.25f, cmd.Pitch);
        Assert.Equal(0.75f, cmd.Yaw);
        Assert.True(cmd.ArmSwitch);
        Assert.False(cmd.TurtleSwitch);
        Assert.True(cmd.ResetTriggered);
        Assert.Equal(FlightMode.Horizon, cmd.RequestedFlightMode);
    }

    [Fact]
    public void ManualArm_RefusesToArm_WhenThrottleIsNaNOrInfinite()
    {
        var sm = new ArmingStateMachine();
        sm.ResetForSpawn(requireManualArm: true);

        var nanAttempt = sm.Update(
            armInput: true,
            turtleInput: false,
            throttle: float.NaN,
            requireManualArm: true,
            isInverted: false);

        Assert.False(nanAttempt.IsArmed);
        Assert.Equal("THROTTLE HIGH", nanAttempt.PreArmBlockedReason);

        // Also blocks disarmed turtle mode when throttle is NaN
        var nanTurtle = sm.Update(
            armInput: false,
            turtleInput: true,
            throttle: float.NaN,
            requireManualArm: true,
            isInverted: true);

        Assert.False(nanTurtle.IsArmed);
        Assert.False(nanTurtle.IsTurtleActive);

        // Clean safe re-arm after releasing switch and lowering throttle to finite <= 5%
        var armed = sm.Update(
            armInput: true,
            turtleInput: false,
            throttle: 0.0f,
            requireManualArm: true,
            isInverted: false);

        Assert.True(armed.IsArmed);
        Assert.Null(armed.PreArmBlockedReason);
    }

    [Fact]
    public void TurtleMode_IgnoredWhileUpright_AndActiveWhileInverted()
    {
        // Auto-Arm mode: bumping turtle switch while upright must NOT engage turtle mode
        var autoSm = new ArmingStateMachine();
        autoSm.ResetForSpawn(requireManualArm: false);

        var autoUpright = autoSm.Update(armInput: false, turtleInput: true, throttle: 0.4f, requireManualArm: false, isInverted: false);
        Assert.True(autoUpright.IsArmed);
        Assert.False(autoUpright.IsTurtleActive);

        var autoInverted = autoSm.Update(armInput: false, turtleInput: true, throttle: 0.0f, requireManualArm: false, isInverted: true);
        Assert.True(autoInverted.IsTurtleActive);

        // Manual-Arm mode (armed and disarmed): upright ignores turtle, inverted engages
        var manualSm = new ArmingStateMachine();
        manualSm.ResetForSpawn(requireManualArm: true);

        var manualDisarmedUpright = manualSm.Update(armInput: false, turtleInput: true, throttle: 0.0f, requireManualArm: true, isInverted: false);
        Assert.False(manualDisarmedUpright.IsTurtleActive);

        var manualArmedUpright = manualSm.Update(armInput: true, turtleInput: true, throttle: 0.0f, requireManualArm: true, isInverted: false);
        Assert.True(manualArmedUpright.IsArmed);
        Assert.False(manualArmedUpright.IsTurtleActive);

        var manualArmedInverted = manualSm.Update(armInput: true, turtleInput: true, throttle: 0.0f, requireManualArm: true, isInverted: true);
        Assert.True(manualArmedInverted.IsArmed);
        Assert.True(manualArmedInverted.IsTurtleActive);
    }
}
