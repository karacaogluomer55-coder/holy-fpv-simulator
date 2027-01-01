namespace HolyFpv.Core.Video;

/// <summary>
/// Immutable snapshot of the 5.8 GHz VTX RF telemetry and analog video artifact intensities.
/// </summary>
public readonly record struct VtxSignalState(
    float RssiPercent,
    float LinkQualityPercent,
    float StaticIntensity,
    float RollingGlitch,
    float ChromaBleed,
    float ImpactBreakout,
    string ChannelLabel,
    bool IsSignalCritical);
