using HolyFpv.Core.Physics;
using Xunit;

namespace HolyFpv.Core.Tests.Physics;

public sealed class RateProfileTests
{
    [Fact]
    public void ActualRates_ZeroStick_ReturnsZero()
    {
        var profile = new RateProfile
        {
            Type = RateType.Actual,
            ActualRoll = new ActualAxisRates(180f, 670f, 0.55f),
            ActualPitch = new ActualAxisRates(180f, 670f, 0.55f),
            ActualYaw = new ActualAxisRates(160f, 540f, 0.45f),
        };

        Assert.Equal(0f, profile.ComputeDegPerSec(0f, ControlAxis.Roll), precision: 5);
        Assert.Equal(0f, profile.ComputeDegPerSec(0f, ControlAxis.Pitch), precision: 5);
        Assert.Equal(0f, profile.ComputeDegPerSec(0f, ControlAxis.Yaw), precision: 5);
        Assert.Equal(0f, profile.ComputeRadPerSec(0f, ControlAxis.Roll), precision: 5);
    }

    [Theory]
    [InlineData(ControlAxis.Roll, 670f)]
    [InlineData(ControlAxis.Pitch, 720f)]
    [InlineData(ControlAxis.Yaw, 540f)]
    public void ActualRates_FullStick_MatchesExactMaxRate_PositiveAndNegative(ControlAxis axis, float expectedMaxDegPerSec)
    {
        var profile = new RateProfile
        {
            Type = RateType.Actual,
            ActualRoll = new ActualAxisRates(180f, 670f, 0.55f),
            ActualPitch = new ActualAxisRates(200f, 720f, 0.60f),
            ActualYaw = new ActualAxisRates(160f, 540f, 0.45f),
        };

        Assert.Equal(expectedMaxDegPerSec, profile.ComputeDegPerSec(1f, axis), precision: 3);
        Assert.Equal(-expectedMaxDegPerSec, profile.ComputeDegPerSec(-1f, axis), precision: 3);

        float expectedRad = expectedMaxDegPerSec * (MathF.PI / 180f);
        Assert.Equal(expectedRad, profile.ComputeRadPerSec(1f, axis), precision: 4);
        Assert.Equal(-expectedRad, profile.ComputeRadPerSec(-1f, axis), precision: 4);
    }

    [Fact]
    public void ActualRates_ClampsOutOfRangeStick()
    {
        var profile = new RateProfile
        {
            Type = RateType.Actual,
            ActualRoll = new ActualAxisRates(180f, 670f, 0.55f),
        };

        Assert.Equal(670f, profile.ComputeDegPerSec(1.75f, ControlAxis.Roll), precision: 3);
        Assert.Equal(-670f, profile.ComputeDegPerSec(-2.25f, ControlAxis.Roll), precision: 3);
    }

    [Fact]
    public void ActualRates_IsOddSymmetric_AndStrictlyMonotonic()
    {
        var profile = new RateProfile
        {
            Type = RateType.Actual,
            ActualRoll = new ActualAxisRates(180f, 670f, 0.55f),
        };

        float previous = float.NegativeInfinity;
        for (int i = -10; i <= 10; i++)
        {
            float stick = i / 10f;
            float rate = profile.ComputeDegPerSec(stick, ControlAxis.Roll);
            float negRate = profile.ComputeDegPerSec(-stick, ControlAxis.Roll);

            Assert.Equal(-rate, negRate, precision: 4);
            Assert.True(rate > previous, $"Expected monotonic increase at stick={stick}: {rate} <= {previous}");
            previous = rate;
        }
    }

    [Fact]
    public void ActualRates_HigherExpo_LowersMidStickRateWhilePreservingEndpoints()
    {
        var lowExpo = new RateProfile
        {
            Type = RateType.Actual,
            ActualRoll = new ActualAxisRates(180f, 670f, 0.0f),
        };
        var highExpo = new RateProfile
        {
            Type = RateType.Actual,
            ActualRoll = new ActualAxisRates(180f, 670f, 0.75f),
        };

        float lowMid = lowExpo.ComputeDegPerSec(0.5f, ControlAxis.Roll);
        float highMid = highExpo.ComputeDegPerSec(0.5f, ControlAxis.Roll);

        Assert.True(highMid < lowMid, $"Expected higher expo to soften mid-stick: {highMid} vs {lowMid}");
        Assert.Equal(670f, lowExpo.ComputeDegPerSec(1f, ControlAxis.Roll), precision: 3);
        Assert.Equal(670f, highExpo.ComputeDegPerSec(1f, ControlAxis.Roll), precision: 3);
    }

    [Fact]
    public void ActualRates_CenterSlope_MatchesCenterSensitivity()
    {
        const float centerSens = 210f;
        var profile = new RateProfile
        {
            Type = RateType.Actual,
            ActualPitch = new ActualAxisRates(centerSens, 700f, 0.6f),
        };

        const float eps = 1e-4f;
        float slope = (profile.ComputeDegPerSec(eps, ControlAxis.Pitch) - profile.ComputeDegPerSec(-eps, ControlAxis.Pitch)) / (2f * eps);
        Assert.Equal(centerSens, slope, precision: 1);
    }

    [Fact]
    public void BetaflightRates_ZeroStick_ReturnsZero()
    {
        var profile = new RateProfile
        {
            Type = RateType.Betaflight,
            BetaflightRoll = new BetaflightAxisRates(1.0f, 0.70f, 0.1f),
        };

        Assert.Equal(0f, profile.ComputeDegPerSec(0f, ControlAxis.Roll), precision: 5);
    }

    [Fact]
    public void BetaflightRates_ClassicDefaultCurve_MatchesFormula()
    {
        var profile = new RateProfile
        {
            Type = RateType.Betaflight,
            BetaflightRoll = new BetaflightAxisRates(RcRate: 1.0f, SuperRate: 0.70f, RcExpo: 0.0f),
        };

        // 200 * 1.0 * 1.0 / (1 - 0.70) = 666.6667 deg/s
        float full = profile.ComputeDegPerSec(1.0f, ControlAxis.Roll);
        Assert.Equal(200f / 0.30f, full, precision: 2);
        Assert.Equal(-full, profile.ComputeDegPerSec(-1.0f, ControlAxis.Roll), precision: 3);

        // Mid-stick: 200 * 1.0 * 0.5 / (1 - 0.5 * 0.7) = 100 / 0.65 = 153.846 deg/s
        float mid = profile.ComputeDegPerSec(0.5f, ControlAxis.Roll);
        Assert.Equal(100f / 0.65f, mid, precision: 2);
    }

    [Fact]
    public void BetaflightRates_HigherRcExpo_SoftensCenterWhilePreservingFullStick()
    {
        var zeroExpo = new RateProfile
        {
            Type = RateType.Betaflight,
            BetaflightPitch = new BetaflightAxisRates(1.1f, 0.70f, 0.0f),
        };
        var withExpo = new RateProfile
        {
            Type = RateType.Betaflight,
            BetaflightPitch = new BetaflightAxisRates(1.1f, 0.70f, 0.45f),
        };

        Assert.True(withExpo.ComputeDegPerSec(0.4f, ControlAxis.Pitch) < zeroExpo.ComputeDegPerSec(0.4f, ControlAxis.Pitch));
        Assert.Equal(zeroExpo.ComputeDegPerSec(1f, ControlAxis.Pitch), withExpo.ComputeDegPerSec(1f, ControlAxis.Pitch), precision: 2);
    }

    [Fact]
    public void BetaflightRates_ExtremeSuperRate_IsClampedSafely()
    {
        var profile = new RateProfile
        {
            Type = RateType.Betaflight,
            BetaflightYaw = new BetaflightAxisRates(1.0f, SuperRate: 1.05f, RcExpo: 0.0f),
        };

        float rate = profile.ComputeDegPerSec(1.0f, ControlAxis.Yaw);
        Assert.True(float.IsFinite(rate));
        Assert.True(rate > 0f);
    }

    [Fact]
    public void ActualRates_MaxRateBelowCenterSensitivity_ClampsStickMovementToZero()
    {
        var profile = new RateProfile
        {
            Type = RateType.Actual,
            ActualRoll = new ActualAxisRates(CenterSensitivityDegPerSec: 300f, MaxRateDegPerSec: 200f, Expo: 0.5f),
        };

        // stickMovement = max(0, 200 - 300) = 0, so output = centerMovement = 300 * s
        Assert.Equal(300f, profile.ComputeDegPerSec(1.0f, ControlAxis.Roll), precision: 3);
        Assert.Equal(150f, profile.ComputeDegPerSec(0.5f, ControlAxis.Roll), precision: 3);
    }

    [Theory]
    [InlineData(0.35f, 0.0f)]
    [InlineData(0.35f, 0.25f)]
    [InlineData(0.50f, 0.50f)]
    [InlineData(0.32f, 0.40f)]
    [InlineData(0.0f, 0.60f)]
    [InlineData(1.0f, 0.60f)]
    public void ApplyThrottleCurve_PreservesEndpointsMidpointAndStrictMonotonicity(float mid, float expo)
    {
        Assert.Equal(0f, RateProfile.ApplyThrottleCurve(0f, mid, expo), precision: 5);
        Assert.Equal(1f, RateProfile.ApplyThrottleCurve(1f, mid, expo), precision: 5);
        Assert.Equal(mid, RateProfile.ApplyThrottleCurve(mid, mid, expo), precision: 5);

        float prev = -1f;
        for (int i = 0; i <= 100; i++)
        {
            float raw = i / 100f;
            float curved = RateProfile.ApplyThrottleCurve(raw, mid, expo);
            Assert.InRange(curved, 0f, 1f);
            Assert.True(curved > prev, $"Expected strict monotonicity at raw={raw}: {curved} <= {prev}");
            prev = curved;
        }
    }

    [Fact]
    public void ApplyThrottleCurve_HigherExpo_SoftensSlopeAroundThrottleMid_AndSanitizesBadInputs()
    {
        const float mid = 0.35f;
        const float eps = 0.02f;

        float linearSlope = (RateProfile.ApplyThrottleCurve(mid + eps, mid, 0f)
            - RateProfile.ApplyThrottleCurve(mid - eps, mid, 0f)) / (2f * eps);
        float expoSlope = (RateProfile.ApplyThrottleCurve(mid + eps, mid, 0.45f)
            - RateProfile.ApplyThrottleCurve(mid - eps, mid, 0.45f)) / (2f * eps);

        Assert.Equal(1.0f, linearSlope, precision: 3);
        Assert.True(expoSlope < 0.65f, $"Expected softened slope around ThrottleMid, got {expoSlope:F3}.");

        // Out-of-range and non-finite inputs stay clamped and finite
        Assert.Equal(0f, RateProfile.ApplyThrottleCurve(-0.5f, mid, 0.3f), precision: 5);
        Assert.Equal(1f, RateProfile.ApplyThrottleCurve(1.5f, mid, 0.3f), precision: 5);
        Assert.Equal(0f, RateProfile.ApplyThrottleCurve(float.NaN, mid, 0.3f), precision: 5);
        Assert.Equal(0.5f, RateProfile.ApplyThrottleCurve(0.5f, float.NaN, float.NaN), precision: 5);
    }
}
