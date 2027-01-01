using System.Numerics;

namespace HolyFpv.Core.Race;

/// <summary>
/// Immutable definition of a single race gate in right-handed Y-up space (-Z forward, +Y up, +X right).
/// </summary>
public sealed record GateDefinition(
    int Index,
    Vector3 Center,
    Vector3 Forward,
    Vector3 Right,
    Vector3 Up,
    float HalfWidth,
    float HalfHeight,
    bool IsStartFinish = false)
{
    private const float DegToRad = MathF.PI / 180f;

    /// <summary>
    /// Creates a gate with a guaranteed unit orthogonal right-handed basis from yaw (around +Y)
    /// and pitch (around local +X) in degrees. Yaw=0, Pitch=0 faces -Z with Right=+X and Up=+Y.
    /// </summary>
    public static GateDefinition FromYawPitch(
        int index,
        Vector3 center,
        float yawDeg,
        float pitchDeg,
        float halfWidth,
        float halfHeight,
        bool isStartFinish = false)
    {
        if (index < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(index), "Gate index must be non-negative.");
        }

        if (!float.IsFinite(halfWidth) || halfWidth <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(halfWidth), "Gate half-width must be positive and finite.");
        }

        if (!float.IsFinite(halfHeight) || halfHeight <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(halfHeight), "Gate half-height must be positive and finite.");
        }

        if (!float.IsFinite(center.X) || !float.IsFinite(center.Y) || !float.IsFinite(center.Z))
        {
            throw new ArgumentOutOfRangeException(nameof(center), "Gate center coordinates must be finite.");
        }

        if (!float.IsFinite(yawDeg) || !float.IsFinite(pitchDeg))
        {
            throw new ArgumentOutOfRangeException(nameof(yawDeg), "Yaw and pitch angles must be finite.");
        }

        Quaternion rotation = Quaternion.CreateFromYawPitchRoll(yawDeg * DegToRad, pitchDeg * DegToRad, 0f);
        Vector3 forward = Vector3.Normalize(Vector3.Transform(-Vector3.UnitZ, rotation));
        Vector3 right = Vector3.Normalize(Vector3.Transform(Vector3.UnitX, rotation));
        Vector3 up = Vector3.Normalize(Vector3.Transform(Vector3.UnitY, rotation));

        return new GateDefinition(
            Index: index,
            Center: center,
            Forward: forward,
            Right: right,
            Up: up,
            HalfWidth: halfWidth,
            HalfHeight: halfHeight,
            IsStartFinish: isStartFinish);
    }
}
