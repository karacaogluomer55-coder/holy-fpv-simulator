using System.Numerics;
using System.Text.Json.Serialization;
using HolyFpv.Core.Race;

namespace HolyFpv.Core.Builder;

/// <summary>
/// Single placed prop or gate inside a custom Stadium Track Builder layout.
/// Uses right-handed Y-up coordinates (-Z forward, +Y up, +X right).
/// </summary>
public sealed record PlacedTrackObject(
    string InstanceId,
    TrackObjectType Type,
    Vector3 Position,
    float YawDeg,
    float PitchDeg,
    float Scale = 1.0f,
    TrackMaterialId Material = TrackMaterialId.Default,
    int? GateOrder = null);

/// <summary>
/// Result of converting a <see cref="CustomTrackDefinition"/> into a playable <see cref="RaceCourse"/>.
/// </summary>
public sealed record TrackCourseBuildResult(
    bool Success,
    RaceCourse? Course,
    string? ErrorMessage);

/// <summary>
/// Serializable definition of a user-authored Stadium Track Builder layout.
/// </summary>
public sealed record CustomTrackDefinition
{
    public const string InsufficientGatesErrorMessage = "PLACE AT LEAST 2 GATES TO RACE";

    private const float SpawnBackoffMeters = 8.0f;
    private const float MinSpawnAltitudeMeters = 0.35f;
    private const float SpawnGateCenterDropMeters = 2.15f;
    private const float DegToRad = MathF.PI / 180f;

    private readonly List<PlacedTrackObject> _objects = new();

    [JsonConstructor]
    public CustomTrackDefinition()
    {
    }

    public CustomTrackDefinition(
        string TrackId,
        string Name,
        GroundTextureId GroundTexture = GroundTextureId.StadiumTurf,
        List<PlacedTrackObject>? Objects = null,
        DateTime UpdatedUtc = default)
    {
        this.TrackId = TrackId ?? string.Empty;
        this.Name = Name ?? string.Empty;
        this.GroundTexture = GroundTexture;
        _objects = Objects ?? new List<PlacedTrackObject>();
        this.UpdatedUtc = UpdatedUtc == default ? DateTime.UtcNow : UpdatedUtc;
    }

    public string TrackId { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public GroundTextureId GroundTexture { get; init; } = GroundTextureId.StadiumTurf;

    public List<PlacedTrackObject> Objects
    {
        get => _objects;
        init => _objects = value ?? new List<PlacedTrackObject>();
    }

    public DateTime UpdatedUtc { get; init; } = DateTime.UtcNow;

    /// <summary>
    /// Creates an independent deep copy of this track definition and its placed object list.
    /// </summary>
    public CustomTrackDefinition DeepClone() => new(
        TrackId: TrackId,
        Name: Name,
        GroundTexture: GroundTexture,
        Objects: Objects.Select(o => o with { }).ToList(),
        UpdatedUtc: UpdatedUtc);

    /// <summary>
    /// Compiles gate-eligible placed objects into a playable <see cref="RaceCourse"/>.
    /// Returns a clean failure result when fewer than 2 gate objects are placed.
    /// </summary>
    public TrackCourseBuildResult BuildRaceCourse()
    {
        var eligible = new List<(PlacedTrackObject Obj, int PlacementIndex)>();
        for (int i = 0; i < Objects.Count; i++)
        {
            PlacedTrackObject? obj = Objects[i];
            if (obj is null || !IsGateObject(obj.Type))
            {
                continue;
            }

            if (!IsFiniteObject(obj))
            {
                continue;
            }

            eligible.Add((obj, i));
        }

        if (eligible.Count < 2)
        {
            return new TrackCourseBuildResult(false, null, InsufficientGatesErrorMessage);
        }

        int startIndex = eligible.FindIndex(e => e.Obj.Type == TrackObjectType.StartFinishArch);
        if (startIndex < 0)
        {
            startIndex = 0;
        }

        (PlacedTrackObject Obj, int PlacementIndex) gate0Entry = eligible[startIndex];
        var remaining = new List<(PlacedTrackObject Obj, int PlacementIndex)>(eligible.Count - 1);
        for (int i = 0; i < eligible.Count; i++)
        {
            if (i != startIndex)
            {
                remaining.Add(eligible[i]);
            }
        }

        remaining.Sort((a, b) =>
        {
            int keyA = a.Obj.GateOrder ?? a.PlacementIndex;
            int keyB = b.Obj.GateOrder ?? b.PlacementIndex;
            int cmp = keyA.CompareTo(keyB);
            return cmp != 0 ? cmp : a.PlacementIndex.CompareTo(b.PlacementIndex);
        });

        var ordered = new List<PlacedTrackObject>(eligible.Count) { gate0Entry.Obj };
        foreach ((PlacedTrackObject obj, _) in remaining)
        {
            ordered.Add(obj);
        }

        var gates = new GateDefinition[ordered.Count];
        for (int i = 0; i < ordered.Count; i++)
        {
            PlacedTrackObject item = ordered[i];
            (float baseHalfWidth, float baseHalfHeight, float pitchOffsetDeg) = GetGateDimensions(item.Type);
            float safeScale = Math.Clamp(item.Scale, 0.25f, 4.0f);

            gates[i] = GateDefinition.FromYawPitch(
                index: i,
                center: item.Position,
                yawDeg: item.YawDeg,
                pitchDeg: item.PitchDeg + pitchOffsetDeg,
                halfWidth: baseHalfWidth * safeScale,
                halfHeight: baseHalfHeight * safeScale,
                isStartFinish: i == 0);
        }

        GateDefinition gate0 = gates[0];
        Vector3 horizontalForward = new(gate0.Forward.X, 0f, gate0.Forward.Z);
        if (horizontalForward.LengthSquared() < 1e-6f)
        {
            Quaternion yawFallback = Quaternion.CreateFromAxisAngle(Vector3.UnitY, ordered[0].YawDeg * DegToRad);
            horizontalForward = Vector3.Transform(-Vector3.UnitZ, yawFallback);
        }

        horizontalForward = Vector3.Normalize(horizontalForward);
        Vector3 behindGate0 = gate0.Center - (horizontalForward * SpawnBackoffMeters);
        float spawnY = MathF.Max(MinSpawnAltitudeMeters, gate0.Center.Y - SpawnGateCenterDropMeters);
        Vector3 spawnPosition = new(behindGate0.X, spawnY, behindGate0.Z);

        float spawnYawRad = MathF.Atan2(-horizontalForward.X, -horizontalForward.Z);
        Quaternion spawnOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, spawnYawRad);

        string courseId = string.IsNullOrWhiteSpace(TrackId) ? "custom_stadium_track" : TrackId.Trim();
        string displayName = string.IsNullOrWhiteSpace(Name) ? "Custom Stadium Track" : Name.Trim();

        var course = new RaceCourse(
            CourseId: courseId,
            DisplayName: displayName,
            SpawnPosition: spawnPosition,
            SpawnOrientation: spawnOrientation,
            Gates: gates);

        return new TrackCourseBuildResult(true, course, null);
    }

    public static bool IsGateObject(TrackObjectType type) => type is
        TrackObjectType.StartFinishArch
        or TrackObjectType.RaceGate
        or TrackObjectType.DiveGate
        or TrackObjectType.NeonRing;

    private static (float HalfWidth, float HalfHeight, float PitchOffsetDeg) GetGateDimensions(TrackObjectType type) =>
        type switch
        {
            TrackObjectType.StartFinishArch => (3.0f, 2.25f, 0f),
            TrackObjectType.RaceGate => (2.25f, 1.75f, 0f),
            TrackObjectType.DiveGate => (2.5f, 2.5f, -90f),
            TrackObjectType.NeonRing => (2.2f, 2.2f, 0f),
            _ => (2.25f, 1.75f, 0f),
        };

    internal static bool IsFiniteObject(PlacedTrackObject obj) =>
        float.IsFinite(obj.Position.X)
        && float.IsFinite(obj.Position.Y)
        && float.IsFinite(obj.Position.Z)
        && float.IsFinite(obj.YawDeg)
        && float.IsFinite(obj.PitchDeg)
        && float.IsFinite(obj.Scale)
        && obj.Scale > 0f;
}
