using System.Numerics;

namespace HolyFpv.Core.Race;

/// <summary>
/// Represents a closed-loop FPV race course and provides tunneling-proof segment-plane gate crossing detection.
/// </summary>
public sealed class RaceCourse
{
    public RaceCourse(
        string CourseId,
        string DisplayName,
        Vector3 SpawnPosition,
        Quaternion SpawnOrientation,
        IReadOnlyList<GateDefinition> Gates)
    {
        if (string.IsNullOrWhiteSpace(CourseId))
        {
            throw new ArgumentException("CourseId must be non-empty.", nameof(CourseId));
        }

        if (string.IsNullOrWhiteSpace(DisplayName))
        {
            throw new ArgumentException("DisplayName must be non-empty.", nameof(DisplayName));
        }

        ArgumentNullException.ThrowIfNull(Gates);
        if (Gates.Count == 0)
        {
            throw new ArgumentException("RaceCourse must contain at least one gate.", nameof(Gates));
        }

        this.CourseId = CourseId;
        this.DisplayName = DisplayName;
        this.SpawnPosition = SpawnPosition;
        this.SpawnOrientation = SpawnOrientation.LengthSquared() > 1e-8f
            ? Quaternion.Normalize(SpawnOrientation)
            : Quaternion.Identity;
        this.Gates = Gates;
    }

    public string CourseId { get; }

    public string DisplayName { get; }

    public Vector3 SpawnPosition { get; }

    public Quaternion SpawnOrientation { get; }

    public IReadOnlyList<GateDefinition> Gates { get; }

    /// <summary>
    /// Detects whether the directed line segment from <paramref name="prevPos"/> to <paramref name="currPos"/>
    /// crosses <paramref name="gate"/> in the forward direction within the gate opening bounds.
    /// Tunneling-proof even at high speeds (e.g. 50 m/s / 180 km/h across a single physics frame).
    /// </summary>
    public bool TryDetectCrossing(GateDefinition gate, Vector3 prevPos, Vector3 currPos, out float crossingFraction)
    {
        ArgumentNullException.ThrowIfNull(gate);
        crossingFraction = 0f;

        if (!IsFinite(prevPos) || !IsFinite(currPos))
        {
            return false;
        }

        Vector3 delta = currPos - prevPos;
        float denom = Vector3.Dot(delta, gate.Forward);

        // Must cross in the positive Forward direction; rejects parallel and backwards movement.
        if (!float.IsFinite(denom) || denom <= 1e-9f)
        {
            return false;
        }

        float t = Vector3.Dot(gate.Center - prevPos, gate.Forward) / denom;
        if (!float.IsFinite(t) || t < 0f || t > 1f)
        {
            return false;
        }

        Vector3 hitPoint = prevPos + (delta * t);
        Vector3 localOffset = hitPoint - gate.Center;
        float rx = Vector3.Dot(localOffset, gate.Right);
        float ry = Vector3.Dot(localOffset, gate.Up);

        if (MathF.Abs(rx) <= gate.HalfWidth && MathF.Abs(ry) <= gate.HalfHeight)
        {
            crossingFraction = t;
            return true;
        }

        return false;
    }

    private static bool IsFinite(Vector3 v) =>
        float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
}
