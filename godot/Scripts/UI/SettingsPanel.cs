using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;
using HolyFpv.Core.Video;
using HolyFpv.Godot.Maps;

namespace HolyFpv.Godot.UI;

public enum GraphicsQualityPreset
{
    Low = 0,
    Medium = 1,
    High = 2,
    Ultra = 3,
}

public sealed record SimSettings
{
    public GraphicsQualityPreset GraphicsPreset { get; init; } = GraphicsQualityPreset.High;
    public TimeOfDayPreset TimeOfDay { get; init; } = TimeOfDayPreset.GoldenHour;
    public VideoFeedMode VideoMode { get; init; } = VideoFeedMode.AnalogVtx;
    public float AnalogStaticScale { get; init; } = 1.0f;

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
/// Forward+ Graphics quality (Low/Medium/High/Ultra), Time of Day (Golden Hour / Overcast Wet / Night Neon),
/// FPV Video Feed (Analog 5.8G / Digital HD / Clean + Static Scale), lens shader, VSync,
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
    private Button? _ultraChip;
    private Label? _presetDescLabel;

    private Button? _goldenChip;
    private Button? _overcastChip;
    private Button? _nightChip;

    private Button? _analogChip;
    private Button? _digitalChip;
    private Button? _cleanChip;
    private HSlider? _analogStaticSlider;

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

    public void SetTimeOfDay(TimeOfDayPreset timeOfDay, bool persist = false)
    {
        EnsureBuilt();
        _settings = _settings with { TimeOfDay = timeOfDay };
        SyncControlsFromSettings();
        SettingsChanged?.Invoke(_settings);
        if (persist)
        {
            SaveToDisk();
        }
    }

    public void SetVideoSettings(VideoFeedMode mode, float? analogStaticScale = null, bool persist = false)
    {
        EnsureBuilt();
        float scale = analogStaticScale.HasValue ? Math.Clamp(analogStaticScale.Value, 0f, 1.5f) : _settings.AnalogStaticScale;
        _settings = Sanitize(_settings with { VideoMode = mode, AnalogStaticScale = scale });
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
    /// Applies the active Forward+ Graphics Quality Preset, Time of Day, and DisplayServer VSync
    /// via <see cref="AtmosphereController"/> when available (with direct fallback otherwise).
    /// </summary>
    public static void ApplyGraphicsAndDisplay(
        SimSettings settings,
        DirectionalLight3D? sunLight,
        WorldEnvironment? worldEnv,
        Viewport? viewport,
        AtmosphereController? atmosphere = null)
    {
        if (atmosphere is not null && GodotObject.IsInstanceValid(atmosphere))
        {
            atmosphere.Apply(settings.GraphicsPreset, settings.TimeOfDay, viewport);
        }
        else
        {
            bool shadows = settings.GraphicsPreset != GraphicsQualityPreset.Low;
            bool glow = settings.GraphicsPreset != GraphicsQualityPreset.Low;
            Viewport.Msaa msaa = settings.GraphicsPreset == GraphicsQualityPreset.Ultra
                ? Viewport.Msaa.Msaa2X
                : Viewport.Msaa.Disabled;
            Viewport.ScreenSpaceAAEnum ssaa = settings.GraphicsPreset == GraphicsQualityPreset.Low
                ? Viewport.ScreenSpaceAAEnum.Disabled
                : Viewport.ScreenSpaceAAEnum.Fxaa;
            float renderScale = settings.GraphicsPreset == GraphicsQualityPreset.Low ? 0.75f : 1.0f;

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
        _analogStaticSlider!.Value = _settings.AnalogStaticScale;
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
        BmwMotorsportStyle.ApplyChipSelectedStyle(_ultraChip!, _settings.GraphicsPreset == GraphicsQualityPreset.Ultra);

        BmwMotorsportStyle.ApplyChipSelectedStyle(_goldenChip!, _settings.TimeOfDay == TimeOfDayPreset.GoldenHour);
        BmwMotorsportStyle.ApplyChipSelectedStyle(_overcastChip!, _settings.TimeOfDay == TimeOfDayPreset.OvercastWet);
        BmwMotorsportStyle.ApplyChipSelectedStyle(_nightChip!, _settings.TimeOfDay == TimeOfDayPreset.NightNeon);

        BmwMotorsportStyle.ApplyChipSelectedStyle(_analogChip!, _settings.VideoMode == VideoFeedMode.AnalogVtx);
        BmwMotorsportStyle.ApplyChipSelectedStyle(_digitalChip!, _settings.VideoMode == VideoFeedMode.DigitalHd);
        BmwMotorsportStyle.ApplyChipSelectedStyle(_cleanChip!, _settings.VideoMode == VideoFeedMode.Clean);

        _analogStaticSlider!.Editable = _settings.VideoMode == VideoFeedMode.AnalogVtx;

        _presetDescLabel!.Text = _settings.GraphicsPreset switch
        {
            GraphicsQualityPreset.Low => "LOW: 75% 3D Scale, Shadows OFF, Glow/SSR/SSAO/Volumetric OFF — Max FPS.",
            GraphicsQualityPreset.Medium => "MEDIUM: 100% Scale, 2-Split Shadows, SSAO, ACES Glow, FXAA, Probes.",
            GraphicsQualityPreset.Ultra => "ULTRA: Forward+ SSR + SSAO + Volumetric Fog + SDFGI + 2x MSAA.",
            _ => "HIGH (DEFAULT): Forward+ SSR Wet Puddles + SSAO + Volumetric Fog + 2-Split Shadows.",
        };
    }

    private static SimSettings Sanitize(SimSettings s) => s with
    {
        GraphicsPreset = Enum.IsDefined(s.GraphicsPreset) ? s.GraphicsPreset : GraphicsQualityPreset.High,
        TimeOfDay = Enum.IsDefined(s.TimeOfDay) ? s.TimeOfDay : TimeOfDayPreset.GoldenHour,
        VideoMode = Enum.IsDefined(s.VideoMode) ? s.VideoMode : VideoFeedMode.AnalogVtx,
        AnalogStaticScale = float.IsFinite(s.AnalogStaticScale) ? Math.Clamp(s.AnalogStaticScale, 0f, 1.5f) : 1.0f,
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
        BmwMotorsportStyle.SetFullRect(this);
        Theme = BmwMotorsportStyle.GetTheme();

        AddChild(BmwMotorsportStyle.CreateScrimOverlay());

        var center = new CenterContainer();
        BmwMotorsportStyle.SetFullRect(center);
        AddChild(center);

        var wrapper = new VBoxContainer
        {
            CustomMinimumSize = new Vector2(720f, 0f),
        };
        wrapper.AddThemeConstantOverride("separation", 0);
        center.AddChild(wrapper);

        wrapper.AddChild(BmwMotorsportStyle.CreateTricolorStripe(4f));

        var card = new PanelContainer();
        card.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceCard, BmwMotorsportStyle.BorderHairline, 1, 24, 14));
        wrapper.AddChild(card);

        var outerCol = new VBoxContainer();
        outerCol.AddThemeConstantOverride("separation", 6);
        card.AddChild(outerCol);

        var headerRow = new HBoxContainer();
        outerCol.AddChild(headerRow);
        var title = BmwMotorsportStyle.CreateHeadingLabel("GRAPHICS, ATMOSPHERE, VIDEO & AUDIO", 20, BmwMotorsportStyle.InkWhite);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        headerRow.AddChild(title);

        outerCol.AddChild(new HSeparator());

        var scroll = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(0f, 520f),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        outerCol.AddChild(scroll);

        var col = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        col.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(col);

        // GRAPHICS QUALITY (4 TIERS)
        col.AddChild(BmwMotorsportStyle.CreateSectionHeader("FORWARD+ GRAPHICS QUALITY"));

        var presetRow = new HBoxContainer();
        presetRow.AddThemeConstantOverride("separation", 8);
        col.AddChild(presetRow);

        _lowChip = BmwMotorsportStyle.CreateSelectableChip("LOW", false, () => UpdateSetting(s => s with { GraphicsPreset = GraphicsQualityPreset.Low }), 30f);
        _medChip = BmwMotorsportStyle.CreateSelectableChip("MEDIUM", false, () => UpdateSetting(s => s with { GraphicsPreset = GraphicsQualityPreset.Medium }), 30f);
        _highChip = BmwMotorsportStyle.CreateSelectableChip("HIGH", true, () => UpdateSetting(s => s with { GraphicsPreset = GraphicsQualityPreset.High }), 30f);
        _ultraChip = BmwMotorsportStyle.CreateSelectableChip("ULTRA", false, () => UpdateSetting(s => s with { GraphicsPreset = GraphicsQualityPreset.Ultra }), 30f);
        _lowChip.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _medChip.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _highChip.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _ultraChip.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        presetRow.AddChild(_lowChip);
        presetRow.AddChild(_medChip);
        presetRow.AddChild(_highChip);
        presetRow.AddChild(_ultraChip);

        _presetDescLabel = BmwMotorsportStyle.CreateSubtleLabel("", 12, BmwMotorsportStyle.MutedText);
        col.AddChild(_presetDescLabel);

        // TIME OF DAY
        col.AddChild(BmwMotorsportStyle.CreateSectionHeader("TIME OF DAY & WEATHER"));

        var todRow = new HBoxContainer();
        todRow.AddThemeConstantOverride("separation", 8);
        col.AddChild(todRow);

        _goldenChip = BmwMotorsportStyle.CreateSelectableChip("GOLDEN HOUR", true, () => UpdateSetting(s => s with { TimeOfDay = TimeOfDayPreset.GoldenHour }), 30f);
        _overcastChip = BmwMotorsportStyle.CreateSelectableChip("OVERCAST WET", false, () => UpdateSetting(s => s with { TimeOfDay = TimeOfDayPreset.OvercastWet }), 30f);
        _nightChip = BmwMotorsportStyle.CreateSelectableChip("NIGHT NEON", false, () => UpdateSetting(s => s with { TimeOfDay = TimeOfDayPreset.NightNeon }), 30f);
        _goldenChip.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _overcastChip.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _nightChip.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        todRow.AddChild(_goldenChip);
        todRow.AddChild(_overcastChip);
        todRow.AddChild(_nightChip);

        // FPV VIDEO FEED
        col.AddChild(BmwMotorsportStyle.CreateSectionHeader("FPV GOGGLE VIDEO FEED (5.8 GHZ VTX)"));

        var videoRow = new HBoxContainer();
        videoRow.AddThemeConstantOverride("separation", 8);
        col.AddChild(videoRow);

        _analogChip = BmwMotorsportStyle.CreateSelectableChip("ANALOG 5.8G", true, () => UpdateSetting(s => s with { VideoMode = VideoFeedMode.AnalogVtx }), 30f);
        _digitalChip = BmwMotorsportStyle.CreateSelectableChip("DIGITAL HD", false, () => UpdateSetting(s => s with { VideoMode = VideoFeedMode.DigitalHd }), 30f);
        _cleanChip = BmwMotorsportStyle.CreateSelectableChip("CLEAN", false, () => UpdateSetting(s => s with { VideoMode = VideoFeedMode.Clean }), 30f);
        _analogChip.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _digitalChip.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _cleanChip.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        videoRow.AddChild(_analogChip);
        videoRow.AddChild(_digitalChip);
        videoRow.AddChild(_cleanChip);

        col.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Analog Static Scale", 0.0f, 1.5f, 0.05f, "0.00",
            v => UpdateSetting(s => s with { AnalogStaticScale = v }),
            out _analogStaticSlider, out _));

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

        outerCol.AddChild(new HSeparator());

        var footerRow = new HBoxContainer();
        footerRow.AddThemeConstantOverride("separation", 10);
        outerCol.AddChild(footerRow);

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
