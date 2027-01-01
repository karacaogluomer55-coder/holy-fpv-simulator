using System.Text.Json;
using System.Text.Json.Serialization;

namespace HolyFpv.Core.Race;

public sealed record PersonalBestRecord(
    string CourseId,
    string DronePresetId,
    RaceFormat Format,
    float BestTimeSec,
    float[] GateSplitTimes,
    DateTime UpdatedUtc);

/// <summary>
/// Persists ranked personal best records and ghost tracks per (course, drone preset, race format)
/// as JSON files on disk, gracefully handling missing or corrupt files.
/// </summary>
public sealed class RaceRecordStore
{
    private static readonly JsonSerializerOptions PbSerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters =
        {
            new JsonStringEnumConverter(),
        },
    };

    private readonly string _directory;

    public RaceRecordStore(string directory)
    {
        if (string.IsNullOrWhiteSpace(directory))
        {
            throw new ArgumentException("Race record store directory must be provided.", nameof(directory));
        }

        _directory = directory;
    }

    public PersonalBestRecord? GetPersonalBest(string courseId, string dronePresetId, RaceFormat format)
    {
        ValidateId(courseId, nameof(courseId));
        ValidateId(dronePresetId, nameof(dronePresetId));

        string path = GetPersonalBestPath(courseId, dronePresetId, format);
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            string json = File.ReadAllText(path);
            PersonalBestRecord? loaded = JsonSerializer.Deserialize<PersonalBestRecord>(json, PbSerializerOptions);
            if (loaded is null || !float.IsFinite(loaded.BestTimeSec) || loaded.BestTimeSec <= 0f)
            {
                return null;
            }

            return loaded;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public bool TrySavePersonalBest(PersonalBestRecord record, bool isRanked)
    {
        ArgumentNullException.ThrowIfNull(record);

        if (!isRanked)
        {
            return false;
        }

        ValidateId(record.CourseId, nameof(record.CourseId));
        ValidateId(record.DronePresetId, nameof(record.DronePresetId));

        if (!float.IsFinite(record.BestTimeSec) || record.BestTimeSec <= 0f)
        {
            return false;
        }

        PersonalBestRecord? existing = GetPersonalBest(record.CourseId, record.DronePresetId, record.Format);
        if (existing is not null && record.BestTimeSec >= existing.BestTimeSec)
        {
            return false;
        }

        Directory.CreateDirectory(_directory);
        string path = GetPersonalBestPath(record.CourseId, record.DronePresetId, record.Format);
        string json = JsonSerializer.Serialize(record, PbSerializerOptions);
        File.WriteAllText(path, json);
        return true;
    }

    public void SaveGhost(GhostTrack track)
    {
        ArgumentNullException.ThrowIfNull(track);
        ValidateId(track.CourseId, nameof(track.CourseId));
        ValidateId(track.DronePresetId, nameof(track.DronePresetId));

        Directory.CreateDirectory(_directory);
        string path = GetGhostPath(track.CourseId, track.DronePresetId, track.Format);
        string json = JsonSerializer.Serialize(track, GhostTrack.SerializerOptions);
        File.WriteAllText(path, json);
    }

    public GhostTrack? LoadGhost(string courseId, string dronePresetId, RaceFormat format)
    {
        ValidateId(courseId, nameof(courseId));
        ValidateId(dronePresetId, nameof(dronePresetId));

        string path = GetGhostPath(courseId, dronePresetId, format);
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            string json = File.ReadAllText(path);
            GhostTrack? loaded = JsonSerializer.Deserialize<GhostTrack>(json, GhostTrack.SerializerOptions);
            if (loaded is null)
            {
                return null;
            }

            loaded.Samples ??= new List<GhostSample>();
            return loaded;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private string GetPersonalBestPath(string courseId, string dronePresetId, RaceFormat format) =>
        Path.Combine(_directory, $"pb_{NormalizeKey(courseId)}_{NormalizeKey(dronePresetId)}_{NormalizeKey(format.ToString())}.json");

    private string GetGhostPath(string courseId, string dronePresetId, RaceFormat format) =>
        Path.Combine(_directory, $"ghost_{NormalizeKey(courseId)}_{NormalizeKey(dronePresetId)}_{NormalizeKey(format.ToString())}.json");

    private static string NormalizeKey(string value) => value.Trim().ToLowerInvariant();

    private static void ValidateId(string value, string paramName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException($"{paramName} must be non-empty.", paramName);
        }

        if (value.Contains("..", StringComparison.Ordinal)
            || value.IndexOfAny(['/', '\\']) >= 0
            || value.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            throw new ArgumentException($"{paramName} '{value}' contains invalid path characters.", paramName);
        }
    }
}
