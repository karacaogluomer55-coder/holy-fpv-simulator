namespace HolyFpv.Core.Video;

/// <summary>
/// Pure C# 5.8 GHz FPV analog VTX link &amp; RF degradation model.
/// Models distance falloff, wall/concrete occlusion, deterministic multipath ripple,
/// and crash impact video breakout bursts without engine dependencies.
/// </summary>
public sealed class VtxSignalModel
{
    public const string DefaultChannelLabel = "R1 600mW";
    public const float DefaultMaxCleanRangeMeters = 260f;
    public const float DefaultOccluderLossPerHit = 24f;
    public const float ImpactBreakoutThresholdNs = 3.0f;
    public const float CriticalRssiThreshold = 35f;

    private const float MaxDtSec = 0.1f;
    private const float SmoothingTauSec = 0.08f;
    private const float ImpactBreakoutDurationSec = 0.45f;
    private const float BaselineAnalogStatic = 0.08f;

    private float _smoothedRssi;
    private float _smoothedLinkQuality;
    private float _elapsedTimeSec;
    private float _impactPeak;
    private float _impactRemainingSec;

    public VtxSignalModel()
    {
        Reset();
    }

    public string ChannelLabel { get; set; } = DefaultChannelLabel;

    public float MaxCleanRangeMeters { get; set; } = DefaultMaxCleanRangeMeters;

    public float OccluderLossPerHit { get; set; } = DefaultOccluderLossPerHit;

    public VtxSignalState Current { get; private set; }

    /// <summary>
    /// Resets signal telemetry to clean 99% RSSI and clears any residual static or impact breakout.
    /// </summary>
    public void Reset()
    {
        _smoothedRssi = 99f;
        _smoothedLinkQuality = 99f;
        _elapsedTimeSec = 0f;
        _impactPeak = 0f;
        _impactRemainingSec = 0f;

        Current = new VtxSignalState(
            RssiPercent: 99f,
            LinkQualityPercent: 99f,
            StaticIntensity: 0f,
            RollingGlitch: 0f,
            ChromaBleed: 0f,
            ImpactBreakout: 0f,
            ChannelLabel: GetSanitizedChannelLabel(),
            IsSignalCritical: false);
    }

    /// <summary>
    /// Triggers a brief analog VTX breakout burst on strong physical impacts (&gt;= 3.0 N*s),
    /// scaling into [0.35, 1.0] and decaying rapidly over ~0.45 seconds.
    /// </summary>
    public void TriggerImpactBreakout(float impulseNs)
    {
        if (!float.IsFinite(impulseNs) || impulseNs < ImpactBreakoutThresholdNs)
        {
            return;
        }

        float normalized = Math.Clamp((impulseNs - ImpactBreakoutThresholdNs) / 12.0f, 0f, 1f);
        float burst = 0.35f + (0.65f * normalized);

        float currentActive = ComputeActiveImpactBreakout();
        _impactPeak = Math.Clamp(MathF.Max(currentActive, burst), 0f, 1f);
        _impactRemainingSec = ImpactBreakoutDurationSec;
    }

    /// <summary>
    /// Advances the VTX RF model by <paramref name="dt"/> seconds and returns the updated signal state.
    /// In <see cref="VideoFeedMode.Clean"/> and <see cref="VideoFeedMode.DigitalHd"/>, all analog
    /// artifact intensities (static, rolling glitch, chroma bleed, impact breakout) are strictly 0.
    /// </summary>
    public VtxSignalState Update(
        float distanceMeters,
        int occluderCount,
        VideoFeedMode mode,
        float userStaticScale,
        float dt)
    {
        float safeDistance = float.IsFinite(distanceMeters) && distanceMeters > 0f ? distanceMeters : 0f;
        int safeOccluders = Math.Max(0, occluderCount);
        float safeScale = float.IsFinite(userStaticScale) ? Math.Clamp(userStaticScale, 0f, 2f) : 1f;
        float safeDt = float.IsFinite(dt) && dt > 0f ? MathF.Min(dt, MaxDtSec) : 0f;
        float safeRange = float.IsFinite(MaxCleanRangeMeters) && MaxCleanRangeMeters > 1f
            ? MaxCleanRangeMeters
            : DefaultMaxCleanRangeMeters;
        float safeOccLoss = float.IsFinite(OccluderLossPerHit) && OccluderLossPerHit >= 0f
            ? OccluderLossPerHit
            : DefaultOccluderLossPerHit;

        _elapsedTimeSec += safeDt;

        // Distance path loss + concrete/structure wall occlusion + deterministic multipath ripple.
        float normDist = safeDistance / safeRange;
        float distanceLoss = 55f * MathF.Pow(normDist, 1.35f);
        float occluderLoss = safeOccluders * safeOccLoss;

        float multipathAmp = 0.5f + MathF.Min(2.0f, (safeOccluders * 0.45f) + (normDist * 0.8f));
        float multipathRipple = multipathAmp * (
            (0.65f * MathF.Sin((_elapsedTimeSec * 4.3f) + (safeDistance * 0.17f)))
            + (0.35f * MathF.Sin((_elapsedTimeSec * 11.7f) + (safeOccluders * 1.9f))));

        float targetRssi = Math.Clamp(99f - distanceLoss - occluderLoss + multipathRipple, 0f, 100f);
        float targetLq = targetRssi >= 45f
            ? 85f + (((targetRssi - 45f) / 55f) * 15f)
            : (targetRssi / 45f) * 85f;
        targetLq = Math.Clamp(targetLq, 0f, 100f);

        if (safeDt > 0f)
        {
            float alpha = 1f - MathF.Exp(-safeDt / SmoothingTauSec);
            _smoothedRssi = Math.Clamp(_smoothedRssi + ((targetRssi - _smoothedRssi) * alpha), 0f, 100f);
            _smoothedLinkQuality = Math.Clamp(_smoothedLinkQuality + ((targetLq - _smoothedLinkQuality) * alpha), 0f, 100f);

            if (_impactRemainingSec > 0f)
            {
                _impactRemainingSec = MathF.Max(0f, _impactRemainingSec - safeDt);
                if (_impactRemainingSec <= 0f)
                {
                    _impactPeak = 0f;
                }
            }
        }

        float activeImpact = ComputeActiveImpactBreakout();
        float staticIntensity;
        float rollingGlitch;
        float chromaBleed;
        float impactBreakout;

        if (mode is VideoFeedMode.Clean or VideoFeedMode.DigitalHd)
        {
            staticIntensity = 0f;
            rollingGlitch = 0f;
            chromaBleed = 0f;
            impactBreakout = 0f;
        }
        else
        {
            float cleanDegrade = Math.Clamp((99f - _smoothedRssi) / 24f, 0f, 1f);
            float midDegrade = Math.Clamp((75f - _smoothedRssi) / 30f, 0f, 1f);
            float heavyDegrade = Math.Clamp((45f - _smoothedRssi) / 45f, 0f, 1f);

            float rawStatic = BaselineAnalogStatic
                + (0.06f * cleanDegrade)
                + (0.28f * midDegrade)
                + (0.58f * MathF.Pow(heavyDegrade, 1.15f));

            float rawChroma = 0.04f
                + (0.30f * midDegrade)
                + (0.66f * heavyDegrade);

            float rawGlitch = 0.01f
                + (0.24f * midDegrade * midDegrade)
                + (0.75f * heavyDegrade);

            staticIntensity = Math.Clamp(rawStatic * safeScale, 0f, 1f);
            chromaBleed = Math.Clamp(rawChroma * safeScale, 0f, 1f);
            rollingGlitch = Math.Clamp(rawGlitch * safeScale, 0f, 1f);
            impactBreakout = Math.Clamp(activeImpact, 0f, 1f);
        }

        bool isCritical = _smoothedRssi < CriticalRssiThreshold;

        Current = new VtxSignalState(
            RssiPercent: _smoothedRssi,
            LinkQualityPercent: _smoothedLinkQuality,
            StaticIntensity: staticIntensity,
            RollingGlitch: rollingGlitch,
            ChromaBleed: chromaBleed,
            ImpactBreakout: impactBreakout,
            ChannelLabel: GetSanitizedChannelLabel(),
            IsSignalCritical: isCritical);

        return Current;
    }

    private float ComputeActiveImpactBreakout()
    {
        if (_impactRemainingSec <= 0f || _impactPeak <= 0f)
        {
            return 0f;
        }

        float ratio = Math.Clamp(_impactRemainingSec / ImpactBreakoutDurationSec, 0f, 1f);
        return _impactPeak * MathF.Pow(ratio, 1.5f);
    }

    private string GetSanitizedChannelLabel() =>
        string.IsNullOrWhiteSpace(ChannelLabel) ? DefaultChannelLabel : ChannelLabel.Trim();
}
