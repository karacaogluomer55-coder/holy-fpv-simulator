using System.Numerics;
using HolyFpv.Core.Physics;
using Xunit;

namespace HolyFpv.Core.Tests.Physics;

public sealed class PidControllerTests
{
    [Fact]
    public void Update_ProportionalResponse_MapsPitchX_YawY_RollZ()
    {
        var gains = new PidGains(
            Roll: new PidAxisGains(P: 0.30f, I: 0f, D: 0f),
            Pitch: new PidAxisGains(P: 0.10f, I: 0f, D: 0f),
            Yaw: new PidAxisGains(P: 0.20f, I: 0f, D: 0f));

        var pid = new PidController(gains);
        var target = new Vector3(1.0f, 2.0f, 1.5f); // X=Pitch, Y=Yaw, Z=Roll

        Vector3 cmd = pid.Update(target, Vector3.Zero, throttle: 0.5f, airmodeEnabled: true, dt: 1f / 480f);

        Assert.Equal(0.10f, cmd.X, precision: 4); // Pitch
        Assert.Equal(0.40f, cmd.Y, precision: 4); // Yaw
        Assert.Equal(0.45f, cmd.Z, precision: 4); // Roll
    }

    [Fact]
    public void Update_DerivativeOnMeasurement_HasNoDerivativeKickOnTargetStep()
    {
        var gainsNoD = new PidGains(
            Roll: new PidAxisGains(P: 0.10f, I: 0f, D: 0f),
            Pitch: new PidAxisGains(P: 0.10f, I: 0f, D: 0f),
            Yaw: new PidAxisGains(P: 0.10f, I: 0f, D: 0f));

        var gainsWithD = new PidGains(
            Roll: new PidAxisGains(P: 0.10f, I: 0f, D: 0.05f),
            Pitch: new PidAxisGains(P: 0.10f, I: 0f, D: 0.05f),
            Yaw: new PidAxisGains(P: 0.10f, I: 0f, D: 0.05f));

        var pidNoD = new PidController(gainsNoD);
        var pidWithD = new PidController(gainsWithD);
        const float dt = 1f / 480f;

        // Prime initial measurement at 0
        pidNoD.Update(Vector3.Zero, Vector3.Zero, 0.5f, true, dt);
        pidWithD.Update(Vector3.Zero, Vector3.Zero, 0.5f, true, dt);

        // Large target step while measured rate remains 0
        var stepTarget = new Vector3(5f, 3f, -4f);
        Vector3 cmdNoD = pidNoD.Update(stepTarget, Vector3.Zero, 0.5f, true, dt);
        Vector3 cmdWithD = pidWithD.Update(stepTarget, Vector3.Zero, 0.5f, true, dt);

        Assert.Equal(cmdNoD.X, cmdWithD.X, precision: 5);
        Assert.Equal(cmdNoD.Y, cmdWithD.Y, precision: 5);
        Assert.Equal(cmdNoD.Z, cmdWithD.Z, precision: 5);
    }

    [Fact]
    public void Update_DerivativeOnMeasurement_OpposesMeasuredAcceleration()
    {
        var gains = new PidGains(
            Roll: new PidAxisGains(P: 0f, I: 0f, D: 0.02f),
            Pitch: new PidAxisGains(P: 0f, I: 0f, D: 0.02f),
            Yaw: new PidAxisGains(P: 0f, I: 0f, D: 0.02f),
            DTermCutoffHz: 80f);

        var pid = new PidController(gains);
        const float dt = 1f / 480f;

        pid.Update(Vector3.Zero, Vector3.Zero, 0.5f, true, dt);
        Vector3 cmd = pid.Update(Vector3.Zero, new Vector3(0.5f, -0.5f, 0.25f), 0.5f, true, dt);

        Assert.True(cmd.X < 0f, "Positive measured pitch rate increase should produce negative damping torque.");
        Assert.True(cmd.Y > 0f, "Negative measured yaw rate increase should produce positive damping torque.");
        Assert.True(cmd.Z < 0f, "Positive measured roll rate increase should produce negative damping torque.");
    }

    [Fact]
    public void Update_DTermLowPassFilter_AttenuatesHighFrequencyNoise()
    {
        var highCutoff = new PidController(new PidGains(
            Roll: new PidAxisGains(0f, 0f, 0.005f),
            Pitch: new PidAxisGains(0f, 0f, 0.005f),
            Yaw: new PidAxisGains(0f, 0f, 0.005f),
            DTermCutoffHz: 200f));

        var lowCutoff = new PidController(new PidGains(
            Roll: new PidAxisGains(0f, 0f, 0.005f),
            Pitch: new PidAxisGains(0f, 0f, 0.005f),
            Yaw: new PidAxisGains(0f, 0f, 0.005f),
            DTermCutoffHz: 20f));

        const float dt = 1f / 480f;
        float peakHigh = 0f;
        float peakLow = 0f;

        for (int i = 0; i < 40; i++)
        {
            float sign = (i % 2 == 0) ? 1f : -1f;
            var noisyRate = new Vector3(sign * 0.2f, 0f, 0f);
            float outHigh = MathF.Abs(highCutoff.Update(Vector3.Zero, noisyRate, 0.5f, true, dt).X);
            float outLow = MathF.Abs(lowCutoff.Update(Vector3.Zero, noisyRate, 0.5f, true, dt).X);
            if (i >= 10)
            {
                peakHigh = MathF.Max(peakHigh, outHigh);
                peakLow = MathF.Max(peakLow, outLow);
            }
        }

        Assert.True(peakLow < peakHigh * 0.5f, $"Expected 20Hz LPF ({peakLow}) to strongly attenuate Nyquist noise vs 200Hz ({peakHigh}).");
    }

    [Fact]
    public void Update_IntegralAntiWindup_ClampsAtIntegralLimit()
    {
        const float integralLimit = 0.35f;
        var pid = new PidController(new PidGains(
            Roll: new PidAxisGains(0f, I: 2.0f, 0f),
            Pitch: new PidAxisGains(0f, I: 2.0f, 0f),
            Yaw: new PidAxisGains(0f, I: 2.0f, 0f),
            IntegralLimit: integralLimit));

        const float dt = 1f / 480f;
        Vector3 cmd = Vector3.Zero;
        for (int i = 0; i < 500; i++)
        {
            cmd = pid.Update(new Vector3(5f, -5f, 5f), Vector3.Zero, 0.5f, true, dt);
        }

        Assert.Equal(integralLimit, cmd.X, precision: 4);
        Assert.Equal(-integralLimit, cmd.Y, precision: 4);
        Assert.Equal(integralLimit, cmd.Z, precision: 4);
    }

    [Fact]
    public void Update_AirmodeEnabled_KeepsFullAuthorityAtZeroThrottle()
    {
        var gains = new PidGains(
            Roll: new PidAxisGains(0.15f, 0.2f, 0.004f),
            Pitch: new PidAxisGains(0.15f, 0.2f, 0.004f),
            Yaw: new PidAxisGains(0.15f, 0.2f, 0.004f));

        var pidZeroThrottle = new PidController(gains);
        var pidMidThrottle = new PidController(gains);
        const float dt = 1f / 480f;
        var target = new Vector3(2f, -1f, 3f);

        Vector3 cmdZero = pidZeroThrottle.Update(target, Vector3.Zero, throttle: 0f, airmodeEnabled: true, dt);
        Vector3 cmdMid = pidMidThrottle.Update(target, Vector3.Zero, throttle: 0.5f, airmodeEnabled: true, dt);

        Assert.Equal(cmdMid.X, cmdZero.X, precision: 5);
        Assert.Equal(cmdMid.Y, cmdZero.Y, precision: 5);
        Assert.Equal(cmdMid.Z, cmdZero.Z, precision: 5);
    }

    [Fact]
    public void Update_AirmodeDisabled_ScalesAuthorityDownAtLowThrottle()
    {
        var gains = new PidGains(
            Roll: new PidAxisGains(0.20f, 0.10f, 0f),
            Pitch: new PidAxisGains(0.20f, 0.10f, 0f),
            Yaw: new PidAxisGains(0.20f, 0.10f, 0f));

        const float dt = 1f / 480f;
        var target = new Vector3(2f, 2f, 2f);

        var pidZero = new PidController(gains);
        var pidLow = new PidController(gains);
        var pidFull = new PidController(gains);

        Vector3 cmdZero = pidZero.Update(target, Vector3.Zero, throttle: 0.0f, airmodeEnabled: false, dt);
        Vector3 cmdLow = pidLow.Update(target, Vector3.Zero, throttle: 0.05f, airmodeEnabled: false, dt);
        Vector3 cmdFull = pidFull.Update(target, Vector3.Zero, throttle: 0.50f, airmodeEnabled: false, dt);

        Assert.Equal(0f, cmdZero.Length(), precision: 5);
        Assert.True(cmdLow.X > 0f && cmdLow.X < cmdFull.X, $"Expected smooth authority ramp at low throttle: zero={cmdZero.X}, low={cmdLow.X}, full={cmdFull.X}");
    }

    [Fact]
    public void Reset_ClearsIntegralAndFilterState()
    {
        var pid = new PidController(new PidGains(
            Roll: new PidAxisGains(0f, I: 1.0f, D: 0.01f),
            Pitch: new PidAxisGains(0f, I: 1.0f, D: 0.01f),
            Yaw: new PidAxisGains(0f, I: 1.0f, D: 0.01f)));

        const float dt = 1f / 480f;
        for (int i = 0; i < 100; i++)
        {
            pid.Update(new Vector3(3f, 3f, 3f), new Vector3(i * 0.01f, 0f, 0f), 0.5f, true, dt);
        }

        pid.Reset();
        // Zero error (target == measured) with a large jump in measured rate:
        // verifies both accumulated integral and previous-sample derivative filter state were cleared.
        Vector3 afterReset = pid.Update(new Vector3(10f, 0f, 0f), new Vector3(10f, 0f, 0f), 0.5f, true, dt);
        Assert.Equal(Vector3.Zero, afterReset);
    }

    [Fact]
    public void Update_ClampsNormalizedOutputToUnitRange_AndHandlesNonPositiveDt()
    {
        var pid = new PidController(new PidGains(
            Roll: new PidAxisGains(5.0f, 0f, 0f),
            Pitch: new PidAxisGains(5.0f, 0f, 0f),
            Yaw: new PidAxisGains(5.0f, 0f, 0f)));

        Assert.Equal(Vector3.Zero, pid.Update(new Vector3(1f, 1f, 1f), Vector3.Zero, 0.5f, true, dt: 0f));

        Vector3 saturated = pid.Update(new Vector3(10f, -10f, 10f), Vector3.Zero, 0.5f, true, dt: 1f / 480f);
        Assert.Equal(1f, saturated.X, precision: 5);
        Assert.Equal(-1f, saturated.Y, precision: 5);
        Assert.Equal(1f, saturated.Z, precision: 5);
    }
}
