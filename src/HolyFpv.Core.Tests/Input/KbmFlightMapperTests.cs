using HolyFpv.Core.Input;
using HolyFpv.Core.Physics;
using Xunit;

namespace HolyFpv.Core.Tests.Input;

public sealed class KbmFlightMapperTests
{
    [Fact]
    public void KbmMapper_MouseDeltaDeflectsPitchRoll_AndAutoCentersGradually()
    {
        var mapper = new KbmFlightMapper();

        // Mouse right (+X) -> Roll > 0 (bank right); mouse down/pull back (+Y) -> Pitch > 0 (nose up)
        StickCommand deflected = mapper.Update(
            throttleUp: false,
            throttleDown: false,
            boost: false,
            cutThrottle: false,
            yawLeft: false,
            yawRight: false,
            mouseDeltaX: 120f,
            mouseDeltaY: 90f,
            dt: 0.016f);

        Assert.True(deflected.Roll > 0.2f);
        Assert.True(deflected.Pitch > 0.15f);

        // Next frame with zero mouse delta: decays gradually (still > 0, strictly smaller than peak)
        StickCommand afterOneStep = mapper.Update(
            throttleUp: false,
            throttleDown: false,
            boost: false,
            cutThrottle: false,
            yawLeft: false,
            yawRight: false,
            mouseDeltaX: 0f,
            mouseDeltaY: 0f,
            dt: 0.05f);

        Assert.InRange(afterOneStep.Roll, 0.01f, deflected.Roll - 0.01f);
        Assert.InRange(afterOneStep.Pitch, 0.01f, deflected.Pitch - 0.01f);

        // After ~2.5s of stillness, virtual stick settles back to near zero
        StickCommand settled = afterOneStep;
        for (int i = 0; i < 50; i++)
        {
            settled = mapper.Update(
                throttleUp: false,
                throttleDown: false,
                boost: false,
                cutThrottle: false,
                yawLeft: false,
                yawRight: false,
                mouseDeltaX: 0f,
                mouseDeltaY: 0f,
                dt: 0.05f);
        }

        Assert.Equal(0f, settled.Roll, precision: 3);
        Assert.Equal(0f, settled.Pitch, precision: 3);
    }

    [Fact]
    public void KbmMapper_ResetMouseStick_ImmediatelyZerosPitchRoll()
    {
        var mapper = new KbmFlightMapper();

        StickCommand initial = mapper.Update(
            throttleUp: true,
            throttleDown: false,
            boost: false,
            cutThrottle: false,
            yawLeft: false,
            yawRight: false,
            mouseDeltaX: 200f,
            mouseDeltaY: -150f,
            dt: 0.2f);

        Assert.True(initial.Roll > 0.4f);
        Assert.True(initial.Pitch < -0.3f);
        Assert.True(initial.Throttle > 0.1f);

        mapper.ResetMouseStick();

        StickCommand afterReset = mapper.Update(
            throttleUp: false,
            throttleDown: false,
            boost: false,
            cutThrottle: false,
            yawLeft: false,
            yawRight: false,
            mouseDeltaX: 0f,
            mouseDeltaY: 0f,
            dt: 0.016f);

        Assert.Equal(0f, afterReset.Roll);
        Assert.Equal(0f, afterReset.Pitch);
        Assert.True(afterReset.Throttle > 0.1f);
    }

    [Fact]
    public void KbmMapper_InvertMousePitch_ThrottleBoostCutAndResetAll_WorkCorrectly()
    {
        var mapper = new KbmFlightMapper
        {
            InvertMousePitch = true,
        };

        StickCommand inverted = mapper.Update(
            throttleUp: true,
            throttleDown: false,
            boost: false,
            cutThrottle: false,
            yawLeft: false,
            yawRight: true,
            mouseDeltaX: 50f,
            mouseDeltaY: 100f,
            dt: 0.5f,
            armSwitch: true,
            turtleSwitch: true,
            resetTriggered: true,
            requestedMode: FlightMode.Horizon);

        Assert.True(inverted.Pitch < 0f);
        Assert.True(inverted.Roll > 0f);
        Assert.True(inverted.Yaw > 0f);
        Assert.True(inverted.Throttle > 0.4f);
        Assert.True(inverted.ArmSwitch);
        Assert.True(inverted.TurtleSwitch);
        Assert.True(inverted.ResetTriggered);
        Assert.Equal(FlightMode.Horizon, inverted.RequestedFlightMode);

        // Boost punches to 1.0f without erasing base throttle
        StickCommand boosted = mapper.Update(
            throttleUp: false,
            throttleDown: false,
            boost: true,
            cutThrottle: false,
            yawLeft: false,
            yawRight: false,
            mouseDeltaX: 0f,
            mouseDeltaY: 0f,
            dt: 0.016f);
        Assert.Equal(1.0f, boosted.Throttle, precision: 5);

        // Cut throttle overrides everything to 0
        StickCommand cut = mapper.Update(
            throttleUp: false,
            throttleDown: false,
            boost: true,
            cutThrottle: true,
            yawLeft: false,
            yawRight: false,
            mouseDeltaX: 0f,
            mouseDeltaY: 0f,
            dt: 0.016f);
        Assert.Equal(0f, cut.Throttle, precision: 5);

        mapper.ResetAll();
        StickCommand zeroed = mapper.Update(
            throttleUp: false,
            throttleDown: false,
            boost: false,
            cutThrottle: false,
            yawLeft: false,
            yawRight: false,
            mouseDeltaX: 0f,
            mouseDeltaY: 0f,
            dt: 0.016f);
        Assert.Equal(0f, zeroed.Throttle);
        Assert.Equal(0f, zeroed.Roll);
        Assert.Equal(0f, zeroed.Pitch);
        Assert.Equal(0f, zeroed.Yaw);
    }

    [Fact]
    public void KbmMapper_NonFiniteInputs_NeverProduceNaN()
    {
        var mapper = new KbmFlightMapper();

        StickCommand cmd = mapper.Update(
            throttleUp: true,
            throttleDown: false,
            boost: false,
            cutThrottle: false,
            yawLeft: false,
            yawRight: true,
            mouseDeltaX: float.NaN,
            mouseDeltaY: float.PositiveInfinity,
            dt: float.NaN);

        Assert.True(float.IsFinite(cmd.Throttle));
        Assert.True(float.IsFinite(cmd.Roll));
        Assert.True(float.IsFinite(cmd.Pitch));
        Assert.True(float.IsFinite(cmd.Yaw));
    }
}
