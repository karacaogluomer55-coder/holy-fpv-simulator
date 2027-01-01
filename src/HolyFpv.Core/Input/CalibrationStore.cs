using System.Text.Json;
using System.Text.Json.Serialization;

namespace HolyFpv.Core.Input;

/// <summary>
/// Persists calibrated <see cref="ControllerProfile"/> settings to JSON on disk,
/// gracefully returning <c>null</c> when missing or corrupt.
/// </summary>
public sealed class CalibrationStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters =
        {
            new JsonStringEnumConverter(),
        },
    };

    private readonly string _filePath;

    public CalibrationStore(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException("Calibration file path must be provided.", nameof(filePath));
        }

        _filePath = filePath;
    }

    public ControllerProfile? Load()
    {
        if (!File.Exists(_filePath))
        {
            return null;
        }

        try
        {
            string json = File.ReadAllText(_filePath);
            return JsonSerializer.Deserialize<ControllerProfile>(json, SerializerOptions);
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public void Save(ControllerProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);

        string? directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string json = JsonSerializer.Serialize(profile, SerializerOptions);
        File.WriteAllText(_filePath, json);
    }
}
