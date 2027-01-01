using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HolyFpv.Core.Presets;

/// <summary>
/// Persists custom drone presets and stock preset overrides as JSON files on disk.
/// Stock presets cannot be deleted or renamed, and editing a stock preset writes an override
/// file that <see cref="ResetStock"/> cleanly deletes.
/// </summary>
public sealed class PresetStore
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

    public PresetStore(string directoryPath)
    {
        if (string.IsNullOrWhiteSpace(directoryPath))
        {
            throw new ArgumentException("Preset store directory path must be provided.", nameof(directoryPath));
        }

        _directoryPath = directoryPath;
    }

    public IReadOnlyList<QuadParameters> ListAll()
    {
        var stockById = new Dictionary<string, QuadParameters>(StringComparer.OrdinalIgnoreCase);
        var stockOrder = new List<string>();
        foreach (QuadParameters stock in DronePresetCatalog.GetAllStock())
        {
            stockById[stock.Id] = stock;
            stockOrder.Add(stock.Id);
        }

        var customPresets = new List<QuadParameters>();

        if (Directory.Exists(_directoryPath))
        {
            foreach (string filePath in Directory.EnumerateFiles(_directoryPath, "*.json"))
            {
                QuadParameters? loaded;
                try
                {
                    string json = File.ReadAllText(filePath);
                    loaded = JsonSerializer.Deserialize<QuadParameters>(json, SerializerOptions);
                }
                catch (Exception ex) when (ex is JsonException or IOException)
                {
                    continue;
                }

                if (loaded is null || string.IsNullOrWhiteSpace(loaded.Id))
                {
                    continue;
                }

                if (stockById.TryGetValue(loaded.Id, out QuadParameters? canonicalStock))
                {
                    stockById[canonicalStock.Id] = loaded with { Id = canonicalStock.Id, IsStock = true };
                }
                else
                {
                    customPresets.Add(loaded with { IsStock = false });
                }
            }
        }

        customPresets.Sort((a, b) =>
        {
            int nameCmp = StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name);
            return nameCmp != 0 ? nameCmp : StringComparer.Ordinal.Compare(a.Id, b.Id);
        });

        var result = new List<QuadParameters>(stockOrder.Count + customPresets.Count);
        foreach (string stockId in stockOrder)
        {
            result.Add(stockById[stockId]);
        }

        result.AddRange(customPresets);
        return result;
    }

    public QuadParameters SaveCustom(QuadParameters preset)
    {
        ArgumentNullException.ThrowIfNull(preset);
        ValidatePresetId(preset.Id);

        QuadParameters? stockMatch = DronePresetCatalog.GetStockById(preset.Id);
        QuadParameters normalized = stockMatch is not null
            ? preset with { Id = stockMatch.Id, IsStock = true }
            : preset with { IsStock = false };

        Directory.CreateDirectory(_directoryPath);
        string filePath = GetPresetFilePath(normalized.Id);
        string json = JsonSerializer.Serialize(normalized, SerializerOptions);
        File.WriteAllText(filePath, json);

        return normalized;
    }

    public QuadParameters RenameCustom(string id, string newName)
    {
        ValidatePresetId(id);

        if (string.IsNullOrWhiteSpace(newName))
        {
            throw new ArgumentException("Preset name cannot be blank.", nameof(newName));
        }

        if (DronePresetCatalog.GetStockById(id) is not null)
        {
            throw new InvalidOperationException($"Stock preset '{id}' cannot be renamed.");
        }

        string filePath = GetPresetFilePath(id);
        if (!File.Exists(filePath))
        {
            throw new KeyNotFoundException($"Custom preset '{id}' was not found.");
        }

        QuadParameters? loaded = JsonSerializer.Deserialize<QuadParameters>(File.ReadAllText(filePath), SerializerOptions)
            ?? throw new InvalidDataException($"Custom preset '{id}' could not be deserialized.");

        QuadParameters renamed = loaded with
        {
            Name = newName.Trim(),
            IsStock = false,
        };

        File.WriteAllText(filePath, JsonSerializer.Serialize(renamed, SerializerOptions));
        return renamed;
    }

    public bool DeleteCustom(string id)
    {
        ValidatePresetId(id);

        if (DronePresetCatalog.GetStockById(id) is not null)
        {
            throw new InvalidOperationException($"Stock preset '{id}' cannot be deleted.");
        }

        string filePath = GetPresetFilePath(id);
        if (!File.Exists(filePath))
        {
            return false;
        }

        File.Delete(filePath);
        return true;
    }

    public QuadParameters ResetStock(string id)
    {
        ValidatePresetId(id);

        QuadParameters stock = DronePresetCatalog.GetStockById(id)
            ?? throw new ArgumentException($"'{id}' is not a stock preset id.", nameof(id));

        string filePath = GetPresetFilePath(stock.Id);
        if (File.Exists(filePath))
        {
            File.Delete(filePath);
        }

        return stock;
    }

    private string GetPresetFilePath(string id) => Path.Combine(_directoryPath, $"{id}.json");

    private static void ValidatePresetId(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("Preset id must be non-empty.", nameof(id));
        }

        if (id.Contains("..", StringComparison.Ordinal)
            || id.IndexOfAny(['/', '\\']) >= 0
            || id.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            throw new ArgumentException($"Preset id '{id}' contains invalid path characters.", nameof(id));
        }
    }

    private sealed class Vector3JsonConverter : JsonConverter<Vector3>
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
                    x = reader.GetSingle();
                }
                else if (string.Equals(propName, "y", StringComparison.OrdinalIgnoreCase))
                {
                    y = reader.GetSingle();
                }
                else if (string.Equals(propName, "z", StringComparison.OrdinalIgnoreCase))
                {
                    z = reader.GetSingle();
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
    }
}
