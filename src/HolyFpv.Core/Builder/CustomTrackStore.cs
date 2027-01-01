using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using HolyFpv.Core.Race;

namespace HolyFpv.Core.Builder;

/// <summary>
/// Persists custom Stadium Track Builder definitions as JSON files on disk with
/// path-traversal protection and finite-float Vector3 validation.
/// </summary>
public sealed class CustomTrackStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters =
        {
            new JsonStringEnumConverter(),
            new Vector3JsonConverter(),
        },
    };

    private readonly string _directoryPath;

    public CustomTrackStore(string directoryPath)
    {
        if (string.IsNullOrWhiteSpace(directoryPath))
        {
            throw new ArgumentException("Track store directory path must be provided.", nameof(directoryPath));
        }

        _directoryPath = directoryPath;
    }

    public IReadOnlyList<CustomTrackDefinition> ListAll()
    {
        var tracks = new List<CustomTrackDefinition>();
        if (!Directory.Exists(_directoryPath))
        {
            return tracks;
        }

        foreach (string filePath in Directory.EnumerateFiles(_directoryPath, "*.json"))
        {
            CustomTrackDefinition? loaded = TryLoadFromPath(filePath);
            if (loaded is not null)
            {
                tracks.Add(loaded);
            }
        }

        tracks.Sort((a, b) =>
        {
            int nameCmp = StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name);
            return nameCmp != 0 ? nameCmp : StringComparer.Ordinal.Compare(a.TrackId, b.TrackId);
        });

        return tracks;
    }

    public CustomTrackDefinition? Load(string trackId)
    {
        ValidateTrackId(trackId);
        string filePath = GetTrackFilePath(trackId);
        if (!File.Exists(filePath))
        {
            return null;
        }

        return TryLoadFromPath(filePath);
    }

    public CustomTrackDefinition Save(CustomTrackDefinition track)
    {
        ArgumentNullException.ThrowIfNull(track);
        ValidateTrackId(track.TrackId);

        foreach (PlacedTrackObject obj in track.Objects)
        {
            if (obj is null || !CustomTrackDefinition.IsFiniteObject(obj))
            {
                throw new ArgumentException("Track contains a null or non-finite object definition.", nameof(track));
            }
        }

        CustomTrackDefinition normalized = track.DeepClone() with
        {
            TrackId = track.TrackId.Trim(),
            Name = string.IsNullOrWhiteSpace(track.Name) ? track.TrackId.Trim() : track.Name.Trim(),
            UpdatedUtc = track.UpdatedUtc == default ? DateTime.UtcNow : track.UpdatedUtc.ToUniversalTime(),
        };

        Directory.CreateDirectory(_directoryPath);
        string filePath = GetTrackFilePath(normalized.TrackId);
        string json = JsonSerializer.Serialize(normalized, SerializerOptions);
        File.WriteAllText(filePath, json);

        return normalized;
    }

    public bool Delete(string trackId)
    {
        ValidateTrackId(trackId);
        string filePath = GetTrackFilePath(trackId);
        if (!File.Exists(filePath))
        {
            return false;
        }

        File.Delete(filePath);
        return true;
    }

    /// <summary>
    /// Creates an empty clean Stadium canvas with <see cref="GroundTextureId.StadiumTurf"/>.
    /// </summary>
    public static CustomTrackDefinition CreateDefaultStadiumStarterTrack() => new(
        TrackId: "stadium_canvas",
        Name: "Stadium Canvas",
        GroundTexture: GroundTextureId.StadiumTurf,
        Objects: new List<PlacedTrackObject>(),
        UpdatedUtc: DateTime.UtcNow);

    /// <summary>
    /// Creates a fun 8-gate Stadium starter course with dive tower, neon rings, and arena obstacles.
    /// </summary>
    public static CustomTrackDefinition CreateSampleStadiumCourse() => new(
        TrackId: "stadium_sample_gp",
        Name: "Stadium Grand Prix (8-Gate)",
        GroundTexture: GroundTextureId.StadiumTurf,
        Objects:
        [
            // 8 ordered race gates forming a fast clockwise stadium loop
            new PlacedTrackObject("gate_0", TrackObjectType.StartFinishArch, new Vector3(-32f, 2.5f, 16f), YawDeg: 0f, PitchDeg: 0f, Scale: 1.0f, Material: TrackMaterialId.NeonCyan, GateOrder: 0),
            new PlacedTrackObject("gate_1", TrackObjectType.RaceGate, new Vector3(-32f, 3.2f, -14f), YawDeg: 0f, PitchDeg: 0f, Scale: 1.0f, Material: TrackMaterialId.NeonOrange, GateOrder: 1),
            new PlacedTrackObject("gate_2", TrackObjectType.RaceGate, new Vector3(-10f, 4.5f, -34f), YawDeg: -85f, PitchDeg: 4f, Scale: 1.0f, Material: TrackMaterialId.NeonOrange, GateOrder: 2),
            new PlacedTrackObject("gate_3", TrackObjectType.NeonRing, new Vector3(24f, 7.5f, -28f), YawDeg: -135f, PitchDeg: 0f, Scale: 1.0f, Material: TrackMaterialId.NeonCyan, GateOrder: 3),
            new PlacedTrackObject("gate_4", TrackObjectType.DiveGate, new Vector3(38f, 12.0f, -4f), YawDeg: 180f, PitchDeg: 0f, Scale: 1.0f, Material: TrackMaterialId.NeonRed, GateOrder: 4),
            new PlacedTrackObject("gate_5", TrackObjectType.RaceGate, new Vector3(32f, 3.2f, 22f), YawDeg: 165f, PitchDeg: 0f, Scale: 1.0f, Material: TrackMaterialId.NeonOrange, GateOrder: 5),
            new PlacedTrackObject("gate_6", TrackObjectType.RaceGate, new Vector3(4f, 3.8f, 34f), YawDeg: 95f, PitchDeg: 0f, Scale: 1.0f, Material: TrackMaterialId.NeonOrange, GateOrder: 6),
            new PlacedTrackObject("gate_7", TrackObjectType.NeonRing, new Vector3(-24f, 3.2f, 32f), YawDeg: 25f, PitchDeg: 0f, Scale: 1.0f, Material: TrackMaterialId.NeonCyan, GateOrder: 7),

            // Stadium center freestyle & framing props (ignored as race gates)
            new PlacedTrackObject("prop_tower", TrackObjectType.ScaffoldingTower, new Vector3(38f, 0f, -12f), YawDeg: 0f, PitchDeg: 0f, Scale: 1.0f, Material: TrackMaterialId.RustedSteel),
            new PlacedTrackObject("prop_ramp", TrackObjectType.FreestyleRamp, new Vector3(0f, 0f, 0f), YawDeg: -45f, PitchDeg: 0f, Scale: 1.0f, Material: TrackMaterialId.WeatheredConcrete),
            new PlacedTrackObject("prop_container_1", TrackObjectType.ShippingContainer, new Vector3(-8f, 0f, 14f), YawDeg: 15f, PitchDeg: 0f, Scale: 1.0f, Material: TrackMaterialId.RustedSteel),
            new PlacedTrackObject("prop_flag_1", TrackObjectType.SlalomFlag, new Vector3(14f, 0f, 26f), YawDeg: 0f, PitchDeg: 0f, Scale: 1.0f, Material: TrackMaterialId.NeonRed),
            new PlacedTrackObject("prop_tires_1", TrackObjectType.TireBarrier, new Vector3(-20f, 0f, -24f), YawDeg: 45f, PitchDeg: 0f, Scale: 1.0f, Material: TrackMaterialId.Default),
            new PlacedTrackObject("prop_light_nw", TrackObjectType.FloodlightPole, new Vector3(-56f, 0f, -44f), YawDeg: -45f, PitchDeg: 0f, Scale: 1.0f, Material: TrackMaterialId.MirrorMetal),
            new PlacedTrackObject("prop_light_se", TrackObjectType.FloodlightPole, new Vector3(56f, 0f, 44f), YawDeg: 135f, PitchDeg: 0f, Scale: 1.0f, Material: TrackMaterialId.MirrorMetal),
        ],
        UpdatedUtc: DateTime.UtcNow);

    private CustomTrackDefinition? TryLoadFromPath(string filePath)
    {
        try
        {
            string json = File.ReadAllText(filePath);
            CustomTrackDefinition? loaded = JsonSerializer.Deserialize<CustomTrackDefinition>(json, SerializerOptions);
            if (loaded is null || !IsValidTrackId(loaded.TrackId))
            {
                return null;
            }

            foreach (PlacedTrackObject? obj in loaded.Objects)
            {
                if (obj is null || !CustomTrackDefinition.IsFiniteObject(obj))
                {
                    return null;
                }
            }

            return loaded;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private string GetTrackFilePath(string trackId) => Path.Combine(_directoryPath, $"{trackId.Trim()}.json");

    private static bool IsValidTrackId(string? trackId)
    {
        if (string.IsNullOrWhiteSpace(trackId))
        {
            return false;
        }

        string trimmed = trackId.Trim();
        return !trimmed.Contains("..", StringComparison.Ordinal)
            && trimmed.IndexOfAny(['/', '\\']) < 0
            && trimmed.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
    }

    private static void ValidateTrackId(string trackId)
    {
        if (!IsValidTrackId(trackId))
        {
            throw new ArgumentException($"Track id '{trackId}' is empty or contains invalid path characters.", nameof(trackId));
        }
    }
}
