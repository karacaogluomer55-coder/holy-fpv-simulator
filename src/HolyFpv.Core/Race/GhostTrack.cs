using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HolyFpv.Core.Race;

/// <summary>
/// A single timestamped 6-DOF pose sample captured for ghost playback.
/// </summary>
public readonly record struct GhostSample(
    float TimeSec,
    Vector3 Position,
    Quaternion Orientation);

/// <summary>
/// Stores a 30 Hz ghost replay track and provides binary-searched smooth interpolation
/// (linear position + shortest-path quaternion slerp) plus JSON serialization.
/// </summary>
public sealed class GhostTrack
{
    public const float DefaultSampleIntervalSec = 1f / 30f;

    internal static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = false,
        PropertyNameCaseInsensitive = true,
        Converters =
        {
            new JsonStringEnumConverter(),
            new Vector3JsonConverter(),
            new QuaternionJsonConverter(),
        },
    };

    public string CourseId { get; set; } = string.Empty;

    public string DronePresetId { get; set; } = string.Empty;

    public RaceFormat Format { get; set; } = RaceFormat.ThreeLapRace;

    public float TotalTimeSec { get; set; }

    public float SampleIntervalSec { get; set; } = DefaultSampleIntervalSec;

    public List<GhostSample> Samples { get; set; } = new();

    /// <summary>
    /// Samples the ghost pose at <paramref name="timeSec"/> using binary search,
    /// <see cref="Vector3.Lerp"/>, and shortest-path <see cref="Quaternion.Slerp"/>.
    /// Clamps safely at track boundaries and returns identity pose for empty tracks.
    /// </summary>
    public (Vector3 Position, Quaternion Orientation) SampleAt(float timeSec)
    {
        if (Samples is null || Samples.Count == 0)
        {
            return (Vector3.Zero, Quaternion.Identity);
        }

        if (Samples.Count == 1 || !float.IsFinite(timeSec) || timeSec <= Samples[0].TimeSec)
        {
            return (Samples[0].Position, NormalizeOrIdentity(Samples[0].Orientation));
        }

        GhostSample last = Samples[^1];
        if (timeSec >= last.TimeSec)
        {
            return (last.Position, NormalizeOrIdentity(last.Orientation));
        }

        // Binary search for the smallest index hi such that Samples[hi].TimeSec >= timeSec.
        int lo = 0;
        int hi = Samples.Count - 1;
        while (lo + 1 < hi)
        {
            int mid = lo + ((hi - lo) >> 1);
            if (Samples[mid].TimeSec <= timeSec)
            {
                lo = mid;
            }
            else
            {
                hi = mid;
            }
        }

        GhostSample a = Samples[lo];
        GhostSample b = Samples[hi];
        float span = b.TimeSec - a.TimeSec;
        if (span <= 1e-6f)
        {
            return (b.Position, NormalizeOrIdentity(b.Orientation));
        }

        float t = Math.Clamp((timeSec - a.TimeSec) / span, 0f, 1f);
        Vector3 position = Vector3.Lerp(a.Position, b.Position, t);

        Quaternion qa = NormalizeOrIdentity(a.Orientation);
        Quaternion qb = NormalizeOrIdentity(b.Orientation);
        if (Quaternion.Dot(qa, qb) < 0f)
        {
            qb = Quaternion.Negate(qb);
        }

        Quaternion orientation = Quaternion.Normalize(Quaternion.Slerp(qa, qb, t));
        return (position, orientation);
    }

    public string ToJson() => JsonSerializer.Serialize(this, SerializerOptions);

    public static GhostTrack? FromJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<GhostTrack>(json, SerializerOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static Quaternion NormalizeOrIdentity(Quaternion q) =>
        q.LengthSquared() > 1e-8f ? Quaternion.Normalize(q) : Quaternion.Identity;
}

internal sealed class Vector3JsonConverter : JsonConverter<Vector3>
{
    public override Vector3 Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
        {
            throw new JsonException("Expected JSON object for Vector3.");
        }

        float x = 0f;
        float y = 0f;
        float z = 0f;

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
            {
                return new Vector3(x, y, z);
            }

            if (reader.TokenType != JsonTokenType.PropertyName)
            {
                throw new JsonException("Expected property name in Vector3 object.");
            }

            string? propName = reader.GetString();
            if (!reader.Read())
            {
                throw new JsonException("Unexpected end of JSON while reading Vector3.");
            }

            if (string.Equals(propName, "x", StringComparison.OrdinalIgnoreCase))
            {
                x = ReadFiniteSingle(ref reader, "Vector3.x");
            }
            else if (string.Equals(propName, "y", StringComparison.OrdinalIgnoreCase))
            {
                y = ReadFiniteSingle(ref reader, "Vector3.y");
            }
            else if (string.Equals(propName, "z", StringComparison.OrdinalIgnoreCase))
            {
                z = ReadFiniteSingle(ref reader, "Vector3.z");
            }
            else
            {
                reader.Skip();
            }
        }

        throw new JsonException("Unterminated Vector3 JSON object.");
    }

    public override void Write(Utf8JsonWriter writer, Vector3 value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteNumber("x", value.X);
        writer.WriteNumber("y", value.Y);
        writer.WriteNumber("z", value.Z);
        writer.WriteEndObject();
    }

    internal static float ReadFiniteSingle(ref Utf8JsonReader reader, string context)
    {
        if (reader.TokenType != JsonTokenType.Number
            || !reader.TryGetSingle(out float value)
            || !float.IsFinite(value))
        {
            throw new JsonException($"Expected finite numeric value for {context}.");
        }

        return value;
    }
}

internal sealed class QuaternionJsonConverter : JsonConverter<Quaternion>
{
    public override Quaternion Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
        {
            throw new JsonException("Expected JSON object for Quaternion.");
        }

        float x = 0f;
        float y = 0f;
        float z = 0f;
        float w = 1f;

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
            {
                return new Quaternion(x, y, z, w);
            }

            if (reader.TokenType != JsonTokenType.PropertyName)
            {
                throw new JsonException("Expected property name in Quaternion object.");
            }

            string? propName = reader.GetString();
            if (!reader.Read())
            {
                throw new JsonException("Unexpected end of JSON while reading Quaternion.");
            }

            if (string.Equals(propName, "x", StringComparison.OrdinalIgnoreCase))
            {
                x = Vector3JsonConverter.ReadFiniteSingle(ref reader, "Quaternion.x");
            }
            else if (string.Equals(propName, "y", StringComparison.OrdinalIgnoreCase))
            {
                y = Vector3JsonConverter.ReadFiniteSingle(ref reader, "Quaternion.y");
            }
            else if (string.Equals(propName, "z", StringComparison.OrdinalIgnoreCase))
            {
                z = Vector3JsonConverter.ReadFiniteSingle(ref reader, "Quaternion.z");
            }
            else if (string.Equals(propName, "w", StringComparison.OrdinalIgnoreCase))
            {
                w = Vector3JsonConverter.ReadFiniteSingle(ref reader, "Quaternion.w");
            }
            else
            {
                reader.Skip();
            }
        }

        throw new JsonException("Unterminated Quaternion JSON object.");
    }

    public override void Write(Utf8JsonWriter writer, Quaternion value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteNumber("x", value.X);
        writer.WriteNumber("y", value.Y);
        writer.WriteNumber("z", value.Z);
        writer.WriteNumber("w", value.W);
        writer.WriteEndObject();
    }
}
