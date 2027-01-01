using HolyFpv.Core.Video;
using Xunit;

namespace HolyFpv.Core.Tests.Video;

public sealed class VtxSignalModelTests
{
    [Fact]
    public void Reset_Restores99PercentRssiAndClearsAllStaticAndImpactBreakout()
    {
        var model = new VtxSignalModel();

        // Drive heavy occlusion + distance + impact breakout.
        model.TriggerImpactBreakout(12.0f);
        VtxSignalState degraded = model.Current;
        for (int i = 0; i < 30; i++)
        {
            degraded = model.Update(
                distanceMeters: 280f,
                occluderCount: 4,
                mode: VideoFeedMode.AnalogVtx,
                userStaticScale: 1.0f,
                dt: 0.016f);
        }

        Assert.True(degraded.StaticIntensity > 0.5f);
        Assert.True(degraded.IsSignalCritical);

        // R reset must immediately clear static/blackout and restore clean 99% signal.
        model.Reset();
        VtxSignalState resetState = model.Current;

        Assert.Equal(99f, resetState.RssiPercent, precision: 2);
        Assert.Equal(99f, resetState.LinkQualityPercent, precision: 2);
        Assert.Equal(0f, resetState.StaticIntensity, precision: 5);
        Assert.Equal(0f, resetState.RollingGlitch, precision: 5);
        Assert.Equal(0f, resetState.ChromaBleed, precision: 5);
        Assert.Equal(0f, resetState.ImpactBreakout, precision: 5);
        Assert.Equal("R1 600mW", resetState.ChannelLabel);
        Assert.False(resetState.IsSignalCritical);
    }

    [Theory]
    [InlineData(VideoFeedMode.Clean)]
    [InlineData(VideoFeedMode.DigitalHd)]
    public void Update_CleanAndDigitalHdModes_ForceAllAnalogArtifactsToZero(VideoFeedMode mode)
    {
        var model = new VtxSignalModel();
        model.TriggerImpactBreakout(10.0f);

        VtxSignalState state = model.Current;
        for (int i = 0; i < 20; i++)
        {
            state = model.Update(
                distanceMeters: 300f,
                occluderCount: 4,
                mode: mode,
                userStaticScale: 1.0f,
                dt: 0.02f);
        }

        // Physical RSSI still drops behind walls & distance, but analog visual artifacts MUST be 0.
        Assert.True(state.RssiPercent < 35f);
        Assert.True(state.IsSignalCritical);
        Assert.Equal(0f, state.StaticIntensity, precision: 6);
        Assert.Equal(0f, state.RollingGlitch, precision: 6);
        Assert.Equal(0f, state.ChromaBleed, precision: 6);
        Assert.Equal(0f, state.ImpactBreakout, precision: 6);
    }

    [Fact]
    public void Update_AnalogVtxAtCloseRange_HasSubtleBaselineAnalogCharacter()
    {
        var model = new VtxSignalModel();

        VtxSignalState state = model.Current;
        for (int i = 0; i < 20; i++)
        {
            state = model.Update(
                distanceMeters: 2f,
                occluderCount: 0,
                mode: VideoFeedMode.AnalogVtx,
                userStaticScale: 1.0f,
                dt: 0.016f);
        }

        Assert.InRange(state.RssiPercent, 95f, 100f);
        Assert.InRange(state.LinkQualityPercent, 95f, 100f);
        Assert.InRange(state.StaticIntensity, 0.05f, 0.14f);
        Assert.False(state.IsSignalCritical);
        Assert.Equal("R1 600mW", state.ChannelLabel);
    }

    [Fact]
    public void Update_AnalogVtxOccluderProgression_DropsRssiPerWallAndEscalatesStatic()
    {
        VtxSignalState RunSteady(int occluders)
        {
            var m = new VtxSignalModel();
            VtxSignalState s = m.Current;
            for (int i = 0; i < 40; i++)
            {
                s = m.Update(10f, occluders, VideoFeedMode.AnalogVtx, 1.0f, 0.02f);
            }

            return s;
        }

        VtxSignalState clear = RunSteady(0);
        VtxSignalState oneWall = RunSteady(1);
        VtxSignalState twoWalls = RunSteady(2);
        VtxSignalState threeWalls = RunSteady(3);

        // ~24% drop per thick concrete wall.
        Assert.InRange(clear.RssiPercent - oneWall.RssiPercent, 18f, 30f);
        Assert.InRange(clear.RssiPercent - twoWalls.RssiPercent, 42f, 54f);
        Assert.True(threeWalls.RssiPercent < 35f);
        Assert.True(threeWalls.IsSignalCritical);

        // Visual artifacts escalate strictly as occlusion increases.
        Assert.True(oneWall.StaticIntensity > clear.StaticIntensity);
        Assert.True(twoWalls.StaticIntensity > oneWall.StaticIntensity);
        Assert.True(threeWalls.StaticIntensity > twoWalls.StaticIntensity);
        Assert.True(threeWalls.ChromaBleed > oneWall.ChromaBleed);
        Assert.True(threeWalls.RollingGlitch > oneWall.RollingGlitch);
    }

    [Fact]
    public void Update_DistanceFalloff_DegradesSmoothlyAcrossAndBeyondMaxCleanRange()
    {
        VtxSignalState RunAtDistance(float meters)
        {
            var m = new VtxSignalModel();
            VtxSignalState s = m.Current;
            for (int i = 0; i < 40; i++)
            {
                s = m.Update(meters, 0, VideoFeedMode.AnalogVtx, 1.0f, 0.02f);
            }

            return s;
        }

        VtxSignalState near = RunAtDistance(10f);
        VtxSignalState mid = RunAtDistance(130f);
        VtxSignalState edge = RunAtDistance(260f);
        VtxSignalState far = RunAtDistance(400f);

        Assert.True(near.RssiPercent > mid.RssiPercent);
        Assert.True(mid.RssiPercent > edge.RssiPercent);
        Assert.True(edge.RssiPercent > far.RssiPercent);
        Assert.True(far.StaticIntensity > edge.StaticIntensity);
        Assert.True(edge.StaticIntensity > near.StaticIntensity);
    }

    [Fact]
    public void TriggerImpactBreakout_IgnoresSubThresholdImpacts_AndDecaysStrongBurstsOverHalfSecond()
    {
        var model = new VtxSignalModel();

        // Below 3.0 N*s threshold should not trigger breakout.
        model.TriggerImpactBreakout(2.9f);
        VtxSignalState below = model.Update(5f, 0, VideoFeedMode.AnalogVtx, 1.0f, 0.016f);
        Assert.Equal(0f, below.ImpactBreakout, precision: 5);

        // At threshold (3.0 N*s) triggers >= 0.35 burst (checked at dt=0 for exact peak, then decayed).
        model.TriggerImpactBreakout(3.0f);
        VtxSignalState peakMin = model.Update(5f, 0, VideoFeedMode.AnalogVtx, 1.0f, 0f);
        Assert.InRange(peakMin.ImpactBreakout, 0.34f, 0.45f);

        // Heavy crash triggers up to 1.0 burst and decays to zero over ~0.45s.
        model.TriggerImpactBreakout(20.0f);
        VtxSignalState peakMax = model.Update(5f, 0, VideoFeedMode.AnalogVtx, 1.0f, 0f);
        Assert.Equal(1.0f, peakMax.ImpactBreakout, precision: 3);

        VtxSignalState midDecay = model.Update(5f, 0, VideoFeedMode.AnalogVtx, 1.0f, 0.1f);
        Assert.True(midDecay.ImpactBreakout > 0.1f && midDecay.ImpactBreakout < peakMax.ImpactBreakout);

        VtxSignalState settled = midDecay;
        for (int i = 0; i < 10; i++)
        {
            settled = model.Update(5f, 0, VideoFeedMode.AnalogVtx, 1.0f, 0.05f);
        }

        Assert.Equal(0f, settled.ImpactBreakout, precision: 5);
    }

    [Fact]
    public void Update_SanitizesNonFiniteInputsAndClampsDt()
    {
        var model = new VtxSignalModel();
        model.TriggerImpactBreakout(float.NaN);
        model.TriggerImpactBreakout(float.PositiveInfinity);

        VtxSignalState s1 = model.Update(float.NaN, -5, VideoFeedMode.AnalogVtx, float.NaN, float.NaN);
        VtxSignalState s2 = model.Update(float.PositiveInfinity, 100, VideoFeedMode.AnalogVtx, -2f, 999f);
        VtxSignalState s3 = model.Update(-50f, 0, VideoFeedMode.AnalogVtx, float.PositiveInfinity, -1f);

        foreach (VtxSignalState s in new[] { s1, s2, s3 })
        {
            Assert.True(float.IsFinite(s.RssiPercent) && s.RssiPercent is >= 0f and <= 100f);
            Assert.True(float.IsFinite(s.LinkQualityPercent) && s.LinkQualityPercent is >= 0f and <= 100f);
            Assert.True(float.IsFinite(s.StaticIntensity) && s.StaticIntensity is >= 0f and <= 1f);
            Assert.True(float.IsFinite(s.RollingGlitch) && s.RollingGlitch is >= 0f and <= 1f);
            Assert.True(float.IsFinite(s.ChromaBleed) && s.ChromaBleed is >= 0f and <= 1f);
            Assert.True(float.IsFinite(s.ImpactBreakout) && s.ImpactBreakout is >= 0f and <= 1f);
        }
    }

    [Fact]
    public void Update_UserStaticScaleZero_SuppressesAnalogStaticAndIsDeterministic()
    {
        var a = new VtxSignalModel();
        var b = new VtxSignalModel();

        VtxSignalState zeroScale = a.Update(120f, 2, VideoFeedMode.AnalogVtx, userStaticScale: 0f, dt: 0.05f);
        Assert.Equal(0f, zeroScale.StaticIntensity, precision: 6);
        Assert.Equal(0f, zeroScale.ChromaBleed, precision: 6);
        Assert.Equal(0f, zeroScale.RollingGlitch, precision: 6);

        a.Reset();
        b.Reset();

        for (int i = 0; i < 15; i++)
        {
            VtxSignalState sa = a.Update(85f, 1, VideoFeedMode.AnalogVtx, 1.0f, 0.02f);
            VtxSignalState sb = b.Update(85f, 1, VideoFeedMode.AnalogVtx, 1.0f, 0.02f);
            Assert.Equal(sa, sb);
        }
    }
}
