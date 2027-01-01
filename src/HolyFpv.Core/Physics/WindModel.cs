using System.Numerics;

namespace HolyFpv.Core.Physics;

/// <summary>
/// Atmospheric wind intensity presets for outdoor and sheltered indoor/outdoor arenas.
/// </summary>
public enum WindPreset
{
    Calm = 0,
    LightBreeze = 1,
    Gusty = 2,
}

/// <summary>
/// Deterministic spatially- and temporally-varying 3D wind field with altitude shear and
/// indoor shelter attenuation (for example, calmer air inside the Mega-Factory hall than
/// above the 38m rooftop silos).
/// </summary>
public static class WindModel
{
    private const float AltitudeShearScaleMeters = 45f;
    private const float MaxAltitudeShearBoost = 0.65f;
    private const float MaxShelterFactor = 0.95f;

    // Unit prevailing horizontal wind direction (crosswind from SW toward NE)
    private static readonly Vector3 PrevailingDir = new(0.8f, 0f, -0.6f);
    private static readonly Vector3 CrossDir = new(0.6f, 0f, 0.8f);

    /// <summary>
    /// Samples the world-space wind velocity vector (m/s) at <paramref name="worldPos"/> and
    /// <paramref name="elapsedSec"/> for the selected <paramref name="preset"/>, attenuated by
    /// <paramref name="shelterFactor"/> in [0, 0.95]. Non-finite inputs return <see cref="Vector3.Zero"/>.
    /// </summary>
    public static Vector3 SampleWindWorld(
        Vector3 worldPos,
        float elapsedSec,
        WindPreset preset,
        float shelterFactor = 0f)
    {
        if (preset == WindPreset.Calm)
        {
            return Vector3.Zero;
        }

        if (!float.IsFinite(worldPos.X)
            || !float.IsFinite(worldPos.Y)
            || !float.IsFinite(worldPos.Z)
            || !float.IsFinite(elapsedSec)
            || !float.IsFinite(shelterFactor))
        {
            return Vector3.Zero;
        }

        float altitudeShear = 1f + Math.Clamp(worldPos.Y / AltitudeShearScaleMeters, 0f, MaxAltitudeShearBoost);
        float exposure = 1f - Math.Clamp(shelterFactor, 0f, MaxShelterFactor);

        // Coherent deterministic multi-frequency gusts shared across presets so Gusty is strictly stronger
        float g1 = MathF.Sin((0.41f * elapsedSec) + (0.015f * worldPos.X));
        float g2 = MathF.Sin((0.93f * elapsedSec) + (0.023f * worldPos.Z) + 0.7f);
        float c1 = MathF.Sin((0.53f * elapsedSec) + (0.019f * worldPos.Z) + 1.2f);
        float c2 = MathF.Sin((1.27f * elapsedSec) + (0.027f * worldPos.X) + 2.1f);
        float v1 = MathF.Sin((0.47f * elapsedSec) + (0.013f * (worldPos.X - worldPos.Z)) + 0.4f);
        float v2 = MathF.Sin((1.19f * elapsedSec) + (0.021f * (worldPos.X + worldPos.Z)) + 1.7f);

        float alongMps;
        float crossMps;
        float verticalMps;

        switch (preset)
        {
            case WindPreset.LightBreeze:
                alongMps = 2.4f + (0.75f * g1) + (0.35f * g2);
                crossMps = 0.45f * c1;
                verticalMps = 0.12f * v1;
                break;

            case WindPreset.Gusty:
                alongMps = 5.8f + (1.85f * g1) + (0.95f * g2);
                crossMps = (1.35f * c1) + (0.55f * c2);
                verticalMps = (0.65f * v1) + (0.30f * v2);
                break;

            default:
                return Vector3.Zero;
        }

        Vector3 rawWind = (PrevailingDir * alongMps)
            + (CrossDir * crossMps)
            + new Vector3(0f, verticalMps, 0f);

        return rawWind * (altitudeShear * exposure);
    }
}
