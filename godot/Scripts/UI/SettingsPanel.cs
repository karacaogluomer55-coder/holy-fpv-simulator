using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;
using HolyFpv.Core.Physics;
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
    public RenderScaleMode RenderScale { get; init; } = RenderScaleMode.Native100;
    public TimeOfDayPreset TimeOfDay { get; init; } = TimeOfDayPreset.GoldenHour;
    public WindPreset WindPreset { get; init; } = WindPreset.LightBreeze;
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

    private Button? _nativeScaleChip;
    private Button? _fsr80Chip;
    private Button? _fsr67Chip;

    private Button? _goldenChip;
    private Button? _overcastChip;
    private Button? _nightChip;

    private Button? _windCalmChip;
    private Button? _windBreezeChip;
    private Button? _windGustyChip;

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

    public void SetWindPreset(WindPreset windPreset, bool persist = false)
    {
        EnsureBuilt();
        _settings = Sanitize(_settings with { WindPreset = windPreset });
        SyncControlsFromSettings();
        SettingsChanged?.Invoke(_settings);
        if (persist)
        {
            SaveToDisk();
        }
    }

    public void SetRenderScaleMode(RenderScaleMode renderScale, bool persist = false)
    {
        EnsureBuilt();
        _settings = Sanitize(_settings with { RenderScale = renderScale });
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
            atmosphere.Apply(settings.GraphicsPreset, settings.TimeOfDay, viewport, settings.RenderScale);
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
                AtmosphereController.ApplyRenderScaleToViewport(viewport, settings.RenderScale, renderScale);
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

        BmwMotorsportStyle.ApplyChipSelectedStyle(_nativeScaleChip!, _settings.RenderScale == RenderScaleMode.Native100);
        BmwMotorsportStyle.ApplyChipSelectedStyle(_fsr80Chip!, _settings.RenderScale == RenderScaleMode.FsrQuality80);
        BmwMotorsportStyle.ApplyChipSelectedStyle(_fsr67Chip!, _settings.RenderScale == RenderScaleMode.FsrPerformance67);

        BmwMotorsportStyle.ApplyChipSelectedStyle(_goldenChip!, _settings.TimeOfDay == TimeOfDayPreset.GoldenHour);
        BmwMotorsportStyle.ApplyChipSelectedStyle(_overcastChip!, _settings.TimeOfDay == TimeOfDayPreset.OvercastWet);
        BmwMotorsportStyle.ApplyChipSelectedStyle(_nightChip!, _settings.TimeOfDay == TimeOfDayPreset.NightNeon);

        BmwMotorsportStyle.ApplyChipSelectedStyle(_windCalmChip!, _settings.WindPreset == WindPreset.Calm);
        BmwMotorsportStyle.ApplyChipSelectedStyle(_windBreezeChip!, _settings.WindPreset == WindPreset.LightBreeze);
        BmwMotorsportStyle.ApplyChipSelectedStyle(_windGustyChip!, _settings.WindPreset == WindPreset.Gusty);

        BmwMotorsportStyle.ApplyChipSelectedStyle(_analogChip!, _settings.VideoMode == VideoFeedMode.AnalogVtx);
        BmwMotorsportStyle.ApplyChipSelectedStyle(_digitalChip!, _settings.VideoMode == VideoFeedMode.DigitalHd);
        BmwMotorsportStyle.ApplyChipSelectedStyle(_cleanChip!, _settings.VideoMode == VideoFeedMode.Clean);

        _analogStaticSlider!.Editable = _settings.VideoMode == VideoFeedMode.AnalogVtx;

        _presetDescLabel!.Text = _settings.GraphicsPreset switch
        {
            GraphicsQualityPreset.Low => "LOW: 75% FSR Scale, Shadows/SSR/SSAO/Volumetric OFF — Max FPS.",
            GraphicsQualityPreset.Medium => "MEDIUM: 2-Split Shadows, SSAO, ACES Glow, FXAA, Probes.",
            GraphicsQualityPreset.Ultra => "ULTRA: Forward+ SSR + SSAO + Volumetric Fog + SDFGI + 2x MSAA.",
            _ => "HIGH: Forward+ SSR Wet Puddles + SSAO + Volumetric Fog + 2-Split Shadows.",
        };
    }

    private static SimSettings Sanitize(SimSettings s) => s with
    {
        GraphicsPreset = Enum.IsDefined(s.GraphicsPreset) ? s.GraphicsPreset : GraphicsQualityPreset.High,
        RenderScale = Enum.IsDefined(s.RenderScale) ? s.RenderScale : RenderScaleMode.Native100,
        TimeOfDay = Enum.IsDefined(s.TimeOfDay) ? s.TimeOfDay : TimeOfDayPreset.GoldenHour,
        WindPreset = Enum.IsDefined(s.WindPreset) ? s.WindPreset : WindPreset.LightBreeze,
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

        // Two-column BMW M Motorsport layout fits all v3.0 controls cleanly at 1280x720 with ZERO clipping or scroll!
        var wrapper = new VBoxContainer
        {
            CustomMinimumSize = new Vector2(1060f, 0f),
        };
        wrapper.AddThemeConstantOverride("separation", 0);
        center.AddChild(wrapper);

        wrapper.AddChild(BmwMotorsportStyle.CreateTricolorStripe(4f));

        var card = new PanelContainer();
        card.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceCard, BmwMotorsportStyle.BorderHairline, 1, 22, 14));
        wrapper.AddChild(card);

        var outerCol = new VBoxContainer();
        outerCol.AddThemeConstantOverride("separation", 8);
        card.AddChild(outerCol);

        var headerRow = new HBoxContainer();
        outerCol.AddChild(headerRow);
        var title = BmwMotorsportStyle.CreateHeadingLabel("GRAPHICS, ATMOSPHERE, WIND, VIDEO & AUDIO", 19, BmwMotorsportStyle.InkWhite);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        headerRow.AddChild(title);

        outerCol.AddChild(new HSeparator());

        var columns = new HBoxContainer();
        columns.AddThemeConstantOverride("separation", 20);
        outerCol.AddChild(columns);

        // === LEFT COLUMN: Forward+ Graphics, FSR 1.0 Scale, Time of Day, Wind & Video ===
        var leftCol = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        leftCol.AddThemeConstantOverride("separation", 6);
        columns.AddChild(leftCol);

        // GRAPHICS QUALITY (4 TIERS)
        leftCol.AddChild(BmwMotorsportStyle.CreateSectionHeader("FORWARD+ GRAPHICS QUALITY"));

        var presetRow = new HBoxContainer();
        presetRow.AddThemeConstantOverride("separation", 6);
        leftCol.AddChild(presetRow);

        _lowChip = BmwMotorsportStyle.CreateSelectableChip("LOW", false, () => UpdateSetting(s => s with { GraphicsPreset = GraphicsQualityPreset.Low }), 28f);
        _medChip = BmwMotorsportStyle.CreateSelectableChip("MEDIUM", false, () => UpdateSetting(s => s with { GraphicsPreset = GraphicsQualityPreset.Medium }), 28f);
        _highChip = BmwMotorsportStyle.CreateSelectableChip("HIGH", true, () => UpdateSetting(s => s with { GraphicsPreset = GraphicsQualityPreset.High }), 28f);
        _ultraChip = BmwMotorsportStyle.CreateSelectableChip("ULTRA", false, () => UpdateSetting(s => s with { GraphicsPreset = GraphicsQualityPreset.Ultra }), 28f);
        _lowChip.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _medChip.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _highChip.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _ultraChip.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        presetRow.AddChild(_lowChip);
        presetRow.AddChild(_medChip);
        presetRow.AddChild(_highChip);
        presetRow.AddChild(_ultraChip);

        _presetDescLabel = BmwMotorsportStyle.CreateSubtleLabel("", 11, BmwMotorsportStyle.MutedText);
        leftCol.AddChild(_presetDescLabel);

        // FSR 1.0 RENDER SCALE (3 TIERS)
        leftCol.AddChild(BmwMotorsportStyle.CreateSectionHeader("AMD FSR 1.0 RENDER SCALE"));

        var fsrRow = new HBoxContainer();
        fsrRow.AddThemeConstantOverride("separation", 6);
        leftCol.AddChild(fsrRow);

        _nativeScaleChip = BmwMotorsportStyle.CreateSelectableChip("NATIVE 100%", true, () => UpdateSetting(s => s with { RenderScale = RenderScaleMode.Native100 }), 28f);
        _fsr80Chip = BmwMotorsportStyle.CreateSelectableChip("FSR 80%", false, () => UpdateSetting(s => s with { RenderScale = RenderScaleMode.FsrQuality80 }), 28f);
        _fsr67Chip = BmwMotorsportStyle.CreateSelectableChip("FSR 67%", false, () => UpdateSetting(s => s with { RenderScale = RenderScaleMode.FsrPerformance67 }), 28f);
        _nativeScaleChip.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _fsr80Chip.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _fsr67Chip.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        fsrRow.AddChild(_nativeScaleChip);
        fsrRow.AddChild(_fsr80Chip);
        fsrRow.AddChild(_fsr67Chip);

        // TIME OF DAY
        leftCol.AddChild(BmwMotorsportStyle.CreateSectionHeader("TIME OF DAY & PHYSICAL SKY"));

        var todRow = new HBoxContainer();
        todRow.AddThemeConstantOverride("separation", 6);
        leftCol.AddChild(todRow);

        _goldenChip = BmwMotorsportStyle.CreateSelectableChip("GOLDEN HOUR", true, () => UpdateSetting(s => s with { TimeOfDay = TimeOfDayPreset.GoldenHour }), 28f);
        _overcastChip = BmwMotorsportStyle.CreateSelectableChip("OVERCAST WET", false, () => UpdateSetting(s => s with { TimeOfDay = TimeOfDayPreset.OvercastWet }), 28f);
        _nightChip = BmwMotorsportStyle.CreateSelectableChip("NIGHT NEON", false, () => UpdateSetting(s => s with { TimeOfDay = TimeOfDayPreset.NightNeon }), 28f);
        _goldenChip.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _overcastChip.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _nightChip.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        todRow.AddChild(_goldenChip);
        todRow.AddChild(_overcastChip);
        todRow.AddChild(_nightChip);

        // WIND PRESET
        leftCol.AddChild(BmwMotorsportStyle.CreateSectionHeader("ATMOSPHERIC WIND & GUSTS"));

        var windRow = new HBoxContainer();
        windRow.AddThemeConstantOverride("separation", 6);
        leftCol.AddChild(windRow);

        _windCalmChip = BmwMotorsportStyle.CreateSelectableChip("CALM", false, () => UpdateSetting(s => s with { WindPreset = WindPreset.Calm }), 28f);
        _windBreezeChip = BmwMotorsportStyle.CreateSelectableChip("BREEZE", true, () => UpdateSetting(s => s with { WindPreset = WindPreset.LightBreeze }), 28f);
        _windGustyChip = BmwMotorsportStyle.CreateSelectableChip("GUSTY", false, () => UpdateSetting(s => s with { WindPreset = WindPreset.Gusty }), 28f);
        _windCalmChip.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _windBreezeChip.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _windGustyChip.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        windRow.AddChild(_windCalmChip);
        windRow.AddChild(_windBreezeChip);
        windRow.AddChild(_windGustyChip);

        // FPV VIDEO FEED
        leftCol.AddChild(BmwMotorsportStyle.CreateSectionHeader("FPV GOGGLE VIDEO FEED (5.8 GHZ VTX)"));

        var videoRow = new HBoxContainer();
        videoRow.AddThemeConstantOverride("separation", 6);
        leftCol.AddChild(videoRow);

        _analogChip = BmwMotorsportStyle.CreateSelectableChip("ANALOG 5.8G", true, () => UpdateSetting(s => s with { VideoMode = VideoFeedMode.AnalogVtx }), 28f);
        _digitalChip = BmwMotorsportStyle.CreateSelectableChip("DIGITAL HD", false, () => UpdateSetting(s => s with { VideoMode = VideoFeedMode.DigitalHd }), 28f);
        _cleanChip = BmwMotorsportStyle.CreateSelectableChip("CLEAN", false, () => UpdateSetting(s => s with { VideoMode = VideoFeedMode.Clean }), 28f);
        _analogChip.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _digitalChip.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _cleanChip.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        videoRow.AddChild(_analogChip);
        videoRow.AddChild(_digitalChip);
        videoRow.AddChild(_cleanChip);

        leftCol.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Analog Static Scale", 0.0f, 1.5f, 0.05f, "0.00",
            v => UpdateSetting(s => s with { AnalogStaticScale = v }),
            out _analogStaticSlider, out _, labelWidth: 150f));

        // Vertical hairline divider
        var vDiv = new VSeparator();
        vDiv.AddThemeStyleboxOverride("separator", new StyleBoxLine
        {
            Color = BmwMotorsportStyle.BorderHairline,
            Thickness = 1,
            Vertical = true,
        });
        columns.AddChild(vDiv);

        // === RIGHT COLUMN: Lens/Display, Audio Mixer & KBM Flight ===
        var rightCol = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        rightCol.AddThemeConstantOverride("separation", 6);
        columns.AddChild(rightCol);

        rightCol.AddChild(BmwMotorsportStyle.CreateSectionHeader("LENS & DISPLAY"));

        _fisheyeToggle = new CheckButton { Text = "FPV FISHEYE LENS + SUN GLARE", ButtonPressed = true };
        _fisheyeToggle.Toggled += pressed => UpdateSetting(s => s with { FisheyeEnabled = pressed });
        rightCol.AddChild(_fisheyeToggle);

        _vsyncToggle = new CheckButton { Text = "VSYNC (OFF = LOWEST LATENCY)", ButtonPressed = false };
        _vsyncToggle.Toggled += pressed => UpdateSetting(s => s with { VSyncEnabled = pressed });
        rightCol.AddChild(_vsyncToggle);

        // AUDIO
        rightCol.AddChild(BmwMotorsportStyle.CreateSectionHeader("AUDIO MIXER (%)"));
        rightCol.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Master Volume", 0f, 100f, 1f, "0",
            v => UpdateSetting(s => s with { MasterVolume = v / 100f }),
            out _masterSlider, out _, labelWidth: 150f));
        rightCol.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Motor Harmonics", 0f, 100f, 1f, "0",
            v => UpdateSetting(s => s with { MotorVolume = v / 100f }),
            out _motorSlider, out _, labelWidth: 150f));
        rightCol.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Airspeed Wind", 0f, 100f, 1f, "0",
            v => UpdateSetting(s => s with { WindVolume = v / 100f }),
            out _windSlider, out _, labelWidth: 150f));
        rightCol.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Impact & Gate SFX", 0f, 100f, 1f, "0",
            v => UpdateSetting(s => s with { SfxVolume = v / 100f }),
            out _sfxSlider, out _, labelWidth: 150f));

        // KBM
        rightCol.AddChild(BmwMotorsportStyle.CreateSectionHeader("KEYBOARD + MOUSE FLIGHT"));
        rightCol.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Mouse Sensitivity", 0.0010f, 0.0080f, 0.0002f, "0.0000",
            v => UpdateSetting(s => s with { KbmMouseSensitivity = v }),
            out _mouseSensSlider, out _, labelWidth: 150f));

        _invertPitchToggle = new CheckButton { Text = "INVERT MOUSE PITCH", ButtonPressed = false };
        _invertPitchToggle.Toggled += pressed => UpdateSetting(s => s with { InvertMousePitch = pressed });
        rightCol.AddChild(_invertPitchToggle);

        outerCol.AddChild(new HSeparator());

        var footerRow = new HBoxContainer();
        footerRow.AddThemeConstantOverride("separation", 10);
        outerCol.AddChild(footerRow);

        var resetBtn = BmwMotorsportStyle.CreateSecondaryButton("RESET DEFAULTS", () =>
        {
            _settings = new SimSettings();
            SyncControlsFromSettings();
            SettingsChanged?.Invoke(_settings);
        }, 36f);
        footerRow.AddChild(resetBtn);

        var spacer = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        footerRow.AddChild(spacer);

        var saveCloseBtn = BmwMotorsportStyle.CreatePrimaryButton("SAVE & CLOSE", () =>
        {
            SaveToDisk();
            Closed?.Invoke();
        }, 36f);
        saveCloseBtn.CustomMinimumSize = new Vector2(180f, 36f);
        footerRow.AddChild(saveCloseBtn);

        SyncControlsFromSettings();
    }
}
