using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;

namespace HolyFpv.Godot.UI;

public enum GraphicsQualityPreset
{
    Low = 0,
    Medium = 1,
    High = 2,
}

public sealed record SimSettings
{
    public GraphicsQualityPreset GraphicsPreset { get; init; } = GraphicsQualityPreset.Medium;
    public bool FisheyeEnabled { get; init; } = true;
    public bool VSyncEnabled { get; init; } = false;

    public float MasterVolume { get; init; } = 0.85f;
    public float MotorVolume { get; init; } = 0.80f;
    public float WindVolume { get; init; } = 0.55f;
    public float SfxVolume { get; init; } = 0.90f;

    public float KbmMouseSensitivity { get; init; } = 0.0028f;
    public bool InvertMousePitch { get; init; } = false;
}

/// <summary>
/// Graphics quality (Low/Medium/High tuned for Vega 8 iGPU), FPV lens shader, VSync,
/// procedural audio mixer volumes, and KBM mouse sensitivity settings persisted to user://settings.json.
/// </summary>
public partial class SettingsPanel : Control
{
    public event Action<SimSettings>? SettingsChanged;
    public event Action? Closed;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private SimSettings _settings = new();
    private string _settingsPath = string.Empty;

    private Button? _lowChip;
    private Button? _medChip;
    private Button? _highChip;
    private Label? _presetDescLabel;

    private CheckButton? _fisheyeToggle;
    private CheckButton? _vsyncToggle;

    private HSlider? _masterSlider;
    private HSlider? _motorSlider;
    private HSlider? _windSlider;
    private HSlider? _sfxSlider;

    private HSlider? _mouseSensSlider;
    private CheckButton? _invertPitchToggle;

    private bool _suppressUiEvents;
    private bool _built;

    public SimSettings CurrentSettings => _settings;

    public override void _Ready()
    {
        EnsureBuilt();
    }

    public SimSettings LoadFromDisk()
    {
        EnsureBuilt();
        _settingsPath = ProjectSettings.GlobalizePath("user://settings.json");

        if (File.Exists(_settingsPath))
        {
            try
            {
                string json = File.ReadAllText(_settingsPath);
                SimSettings? loaded = JsonSerializer.Deserialize<SimSettings>(json, JsonOptions);
                if (loaded is not null)
                {
                    _settings = Sanitize(loaded);
                }
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
            {
                GD.PushWarning($"SettingsPanel: Could not read settings ({ex.Message}); using defaults.");
                _settings = new SimSettings();
            }
        }

        SyncControlsFromSettings();
        return _settings;
    }

    public void SetGraphicsPreset(GraphicsQualityPreset preset, bool persist = false)
    {
        EnsureBuilt();
        _settings = _settings with { GraphicsPreset = preset };
        SyncControlsFromSettings();
        SettingsChanged?.Invoke(_settings);
        if (persist)
        {
            SaveToDisk();
        }
    }

    public void SaveToDisk()
    {
        if (string.IsNullOrWhiteSpace(_settingsPath))
        {
            _settingsPath = ProjectSettings.GlobalizePath("user://settings.json");
        }

        try
        {
            string? dir = Path.GetDirectoryName(_settingsPath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            File.WriteAllText(_settingsPath, JsonSerializer.Serialize(_settings, JsonOptions));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"SettingsPanel: Could not persist settings ({ex.Message}).");
        }
    }

    /// <summary>
    /// Applies the active Graphics Quality Preset dynamically to DirectionalLight3D, WorldEnvironment,
    /// Viewport MSAA/FXAA/3D render scale, and DisplayServer VSync.
    /// </summary>
    public static void ApplyGraphicsAndDisplay(
        SimSettings settings,
        DirectionalLight3D? sunLight,
        WorldEnvironment? worldEnv,
        Viewport? viewport)
    {
        bool shadows;
        bool glow;
        Viewport.Msaa msaa;
        Viewport.ScreenSpaceAAEnum ssaa;
        float renderScale;

        switch (settings.GraphicsPreset)
        {
            case GraphicsQualityPreset.Low:
                shadows = false;
                glow = false;
                msaa = Viewport.Msaa.Disabled;
                ssaa = Viewport.ScreenSpaceAAEnum.Disabled;
                renderScale = 0.75f;
                break;

            case GraphicsQualityPreset.High:
                shadows = true;
                glow = true;
                msaa = Viewport.Msaa.Msaa4X;
                ssaa = Viewport.ScreenSpaceAAEnum.Fxaa;
                renderScale = 1.0f;
                break;

            default: // Medium (60-120 FPS iGPU baseline)
                shadows = true;
                glow = true;
                msaa = Viewport.Msaa.Disabled;
                ssaa = Viewport.ScreenSpaceAAEnum.Fxaa;
                renderScale = 1.0f;
                break;
        }

        if (sunLight is not null && GodotObject.IsInstanceValid(sunLight))
        {
            sunLight.ShadowEnabled = shadows;
        }

        if (worldEnv?.Environment is not null)
        {
            worldEnv.Environment.GlowEnabled = glow;
        }

        if (viewport is not null && GodotObject.IsInstanceValid(viewport))
        {
            viewport.Msaa3D = msaa;
            viewport.ScreenSpaceAA = ssaa;
            viewport.Scaling3DScale = renderScale;
        }

        bool headless = string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase);
        if (!headless)
        {
            DisplayServer.WindowSetVsyncMode(
                settings.VSyncEnabled ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled);
        }
    }

    private void UpdateSetting(Func<SimSettings, SimSettings> mutator)
    {
        if (_suppressUiEvents)
        {
            return;
        }

        _settings = Sanitize(mutator(_settings));
        SyncPresetChips();
        SettingsChanged?.Invoke(_settings);
    }

    private void SyncControlsFromSettings()
    {
        _suppressUiEvents = true;

        SyncPresetChips();
        _fisheyeToggle!.ButtonPressed = _settings.FisheyeEnabled;
        _vsyncToggle!.ButtonPressed = _settings.VSyncEnabled;
        _masterSlider!.Value = _settings.MasterVolume * 100f;
        _motorSlider!.Value = _settings.MotorVolume * 100f;
        _windSlider!.Value = _settings.WindVolume * 100f;
        _sfxSlider!.Value = _settings.SfxVolume * 100f;
        _mouseSensSlider!.Value = _settings.KbmMouseSensitivity;
        _invertPitchToggle!.ButtonPressed = _settings.InvertMousePitch;

        _suppressUiEvents = false;
    }

    private void SyncPresetChips()
    {
        BmwMotorsportStyle.ApplyChipSelectedStyle(_lowChip!, _settings.GraphicsPreset == GraphicsQualityPreset.Low);
        BmwMotorsportStyle.ApplyChipSelectedStyle(_medChip!, _settings.GraphicsPreset == GraphicsQualityPreset.Medium);
        BmwMotorsportStyle.ApplyChipSelectedStyle(_highChip!, _settings.GraphicsPreset == GraphicsQualityPreset.High);

        _presetDescLabel!.Text = _settings.GraphicsPreset switch
        {
            GraphicsQualityPreset.Low => "LOW: 75% 3D Scale, Shadows OFF, Glow OFF — Max FPS on integrated graphics.",
            GraphicsQualityPreset.High => "HIGH: 100% 3D Scale, Shadows ON, Glow ON, 4x MSAA + FXAA.",
            _ => "MEDIUM (RECOMMENDED): 100% 3D Scale, Shadows ON, Glow ON, FXAA — Tuned for 60–120 FPS.",
        };
    }

    private static SimSettings Sanitize(SimSettings s) => s with
    {
        MasterVolume = float.IsFinite(s.MasterVolume) ? Math.Clamp(s.MasterVolume, 0f, 1f) : 0.85f,
        MotorVolume = float.IsFinite(s.MotorVolume) ? Math.Clamp(s.MotorVolume, 0f, 1f) : 0.80f,
        WindVolume = float.IsFinite(s.WindVolume) ? Math.Clamp(s.WindVolume, 0f, 1f) : 0.55f,
        SfxVolume = float.IsFinite(s.SfxVolume) ? Math.Clamp(s.SfxVolume, 0f, 1f) : 0.90f,
        KbmMouseSensitivity = float.IsFinite(s.KbmMouseSensitivity) ? Math.Clamp(s.KbmMouseSensitivity, 0.0010f, 0.0080f) : 0.0028f,
    };

    private void EnsureBuilt()
    {
        if (_built)
        {
            return;
        }

        _built = true;
        Name = "SettingsPanel";
        ProcessMode = ProcessModeEnum.Always;
        SetAnchorsPreset(LayoutPreset.FullRect);
        Theme = BmwMotorsportStyle.GetTheme();

        AddChild(BmwMotorsportStyle.CreateScrimOverlay());

        var center = new CenterContainer();
        center.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(center);

        var wrapper = new VBoxContainer
        {
            CustomMinimumSize = new Vector2(680f, 0f),
        };
        wrapper.AddThemeConstantOverride("separation", 0);
        center.AddChild(wrapper);

        wrapper.AddChild(BmwMotorsportStyle.CreateTricolorStripe(4f));

        var card = new PanelContainer();
        card.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceCard, BmwMotorsportStyle.BorderHairline, 1, 24, 20));
        wrapper.AddChild(card);

        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 12);
        card.AddChild(col);

        var headerRow = new HBoxContainer();
        col.AddChild(headerRow);
        var title = BmwMotorsportStyle.CreateHeadingLabel("GRAPHICS, AUDIO & KBM SETTINGS", 22, BmwMotorsportStyle.InkWhite);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        headerRow.AddChild(title);

        col.AddChild(new HSeparator());

        // GRAPHICS
        col.AddChild(BmwMotorsportStyle.CreateSectionHeader("GRAPHICS & DISPLAY"));

        var presetRow = new HBoxContainer();
        presetRow.AddThemeConstantOverride("separation", 8);
        col.AddChild(presetRow);

        _lowChip = BmwMotorsportStyle.CreateSelectableChip("LOW", false, () => UpdateSetting(s => s with { GraphicsPreset = GraphicsQualityPreset.Low }), 36f);
        _medChip = BmwMotorsportStyle.CreateSelectableChip("MEDIUM", true, () => UpdateSetting(s => s with { GraphicsPreset = GraphicsQualityPreset.Medium }), 36f);
        _highChip = BmwMotorsportStyle.CreateSelectableChip("HIGH", false, () => UpdateSetting(s => s with { GraphicsPreset = GraphicsQualityPreset.High }), 36f);
        _lowChip.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _medChip.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _highChip.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        presetRow.AddChild(_lowChip);
        presetRow.AddChild(_medChip);
        presetRow.AddChild(_highChip);

        _presetDescLabel = BmwMotorsportStyle.CreateSubtleLabel("", 12, BmwMotorsportStyle.MutedText);
        col.AddChild(_presetDescLabel);

        _fisheyeToggle = new CheckButton { Text = "FPV FISHEYE LENS SHADER (BARREL DISTORTION + SPEED VIGNETTE)", ButtonPressed = true };
        _fisheyeToggle.Toggled += pressed => UpdateSetting(s => s with { FisheyeEnabled = pressed });
        col.AddChild(_fisheyeToggle);

        _vsyncToggle = new CheckButton { Text = "VSYNC (DISABLE FOR LOWEST FPV INPUT LATENCY)", ButtonPressed = false };
        _vsyncToggle.Toggled += pressed => UpdateSetting(s => s with { VSyncEnabled = pressed });
        col.AddChild(_vsyncToggle);

        // AUDIO
        col.AddChild(BmwMotorsportStyle.CreateSectionHeader("AUDIO MIXER (%)"));
        col.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Master Volume", 0f, 100f, 1f, "0",
            v => UpdateSetting(s => s with { MasterVolume = v / 100f }),
            out _masterSlider, out _));
        col.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Motor Harmonics", 0f, 100f, 1f, "0",
            v => UpdateSetting(s => s with { MotorVolume = v / 100f }),
            out _motorSlider, out _));
        col.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Airspeed Wind", 0f, 100f, 1f, "0",
            v => UpdateSetting(s => s with { WindVolume = v / 100f }),
            out _windSlider, out _));
        col.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Impact & Gate SFX", 0f, 100f, 1f, "0",
            v => UpdateSetting(s => s with { SfxVolume = v / 100f }),
            out _sfxSlider, out _));

        // KBM
        col.AddChild(BmwMotorsportStyle.CreateSectionHeader("KEYBOARD + MOUSE FLIGHT"));
        col.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Mouse Sensitivity", 0.0010f, 0.0080f, 0.0002f, "0.0000",
            v => UpdateSetting(s => s with { KbmMouseSensitivity = v }),
            out _mouseSensSlider, out _));

        _invertPitchToggle = new CheckButton { Text = "INVERT MOUSE PITCH", ButtonPressed = false };
        _invertPitchToggle.Toggled += pressed => UpdateSetting(s => s with { InvertMousePitch = pressed });
        col.AddChild(_invertPitchToggle);

        col.AddChild(new HSeparator());

        var footerRow = new HBoxContainer();
        footerRow.AddThemeConstantOverride("separation", 10);
        col.AddChild(footerRow);

        var resetBtn = BmwMotorsportStyle.CreateSecondaryButton("RESET DEFAULTS", () =>
        {
            _settings = new SimSettings();
            SyncControlsFromSettings();
            SettingsChanged?.Invoke(_settings);
        }, 38f);
        footerRow.AddChild(resetBtn);

        var spacer = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        footerRow.AddChild(spacer);

        var saveCloseBtn = BmwMotorsportStyle.CreatePrimaryButton("SAVE & CLOSE", () =>
        {
            SaveToDisk();
            Closed?.Invoke();
        }, 38f);
        saveCloseBtn.CustomMinimumSize = new Vector2(180f, 38f);
        footerRow.AddChild(saveCloseBtn);

        SyncControlsFromSettings();
    }
}
