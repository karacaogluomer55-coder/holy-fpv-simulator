using HolyFpv.Core.Presets;

namespace HolyFpv.Core.Physics;

/// <summary>
/// Cheeseman-Bennett aerodynamic ground effect model for multirotor propellers operating close
/// to a solid surface. Boosts effective thrust near the surface and smoothly blends out above
/// <see cref="FadeStartMeters"/> to 1.0x in free air.
/// </summary>
public static class GroundEffectModel
{
    public const float MaxThrustMultiplier = 1.16f;
    public const float FadeStartMeters = 0.75f;
    public const float FadeEndMeters = 1.50f;
    public const float MinHeightRatioOfRadius = 0.55f;
    public const float DefaultPropRadiusMeters = 0.0635f;

    /// <summary>
    /// Computes the Cheeseman-Bennett thrust multiplier for a rotor of radius
    /// <paramref name="propRadiusMeters"/> hovering <paramref name="heightAboveSurfaceMeters"/>
    /// above a flat surface. Always returns a finite value strictly in [1.0, 1.16].
    /// </summary>
    public static float ComputeThrustMultiplier(float heightAboveSurfaceMeters, float propRadiusMeters)
    {
        if (!float.IsFinite(heightAboveSurfaceMeters) || heightAboveSurfaceMeters < 0f)
        {
            return 1.0f;
        }

        if (!float.IsFinite(propRadiusMeters) || propRadiusMeters <= 0f)
        {
            return 1.0f;
        }

        if (heightAboveSurfaceMeters >= FadeEndMeters)
        {
            return 1.0f;
        }

        float effectiveHeight = MathF.Max(heightAboveSurfaceMeters, propRadiusMeters * MinHeightRatioOfRadius);
        float ratio = propRadiusMeters / (4f * effectiveHeight);
        float denom = 1f - (ratio * ratio);
        float rawFactor = denom > 1e-4f ? (1f / denom) : MaxThrustMultiplier;
        float clampedFactor = Math.Clamp(rawFactor, 1.0f, MaxThrustMultiplier);

        if (heightAboveSurfaceMeters > FadeStartMeters)
        {
            float t = (heightAboveSurfaceMeters - FadeStartMeters) / (FadeEndMeters - FadeStartMeters);
            float smoothFade = 1f - (t * t * (3f - (2f * t)));
            clampedFactor = 1.0f + ((clampedFactor - 1.0f) * smoothFade);
        }

        return Math.Clamp(clampedFactor, 1.0f, MaxThrustMultiplier);
    }

    /// <summary>
    /// Estimates propeller radius in meters from a quadcopter's arm length
    /// (5" freestyle/race ~ 0.0635m, 3.5" cinewhoop ~ 0.042m).
    /// </summary>
    public static float EstimatePropRadiusMeters(QuadParameters? quad)
    {
        if (quad is null || !float.IsFinite(quad.ArmLengthM) || quad.ArmLengthM <= 0f)
        {
            return DefaultPropRadiusMeters;
        }

        return Math.Clamp(quad.ArmLengthM * 0.56f, 0.03f, 0.15f);
    }
}
