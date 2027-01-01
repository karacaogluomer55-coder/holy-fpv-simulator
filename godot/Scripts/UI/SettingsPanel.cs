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
    public bool AnalogGoggleMask { get; init; } = true;

    public bool FisheyeEnabled { get; init; } = true;
    public bool SunGlareEnabled { get; init; } = true;
    public bool VSyncEnabled { get; init; } = false;

    public float MasterVolume { get; init; } = 0.85f;
    public float MotorVolume { get; init; } = 0.80f;
    public float WindVolume { get; init; } = 0.55f;
    public float SfxVolume { get; init; } = 0.90f;

    public float KbmMouseSensitivity { get; init; } = 0.0028f;
    public bool InvertMousePitch { get; init; } = false;
}

/// <summary>
/// Clean left-rail 5-tab Settings modal (Display &amp; Quality, Goggle &amp; Video, World &amp; Wind, Audio, Controls)
/// persisted to user://settings.json. Fits 1280x720 with generous breathing room and zero scrollbars.
/// </summary>
public partial class SettingsPanel : Control
{
    public event Action<SimSettings>? SettingsChanged;
    public event Action? CalibrationRequested;
    public event Action? Closed;

    private static readonly string[] TabTitles =
    [
        "DISPLAY & QUALITY",
        "GOGGLE & VIDEO",
        "WORLD & WIND",
        "AUDIO",
        "CONTROLS",
    ];

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private SimSettings _settings = new();
    private string _settingsPath = string.Empty;
    private int _activeTabIndex;

    private readonly Button[] _railButtons = new Button[5];
    private readonly Control[] _tabPages = new Control[5];
    private Label? _activeTabBadge;

    // Tab 0: Display & Quality
    private Button? _lowChip;
    private Button? _medChip;
    private Button? _highChip;
    private Button? _ultraChip;
    private Label? _presetDescLabel;
    private Button? _nativeScaleChip;
    private Button? _fsr80Chip;
    private Button? _fsr67Chip;
    private CheckButton? _vsyncToggle;

    // Tab 1: Goggle & Video
    private Button? _analogChip;
    private Button? _digitalChip;
    private Button? _cleanChip;
    private HSlider? _analogStaticSlider;
    private CheckButton? _analogMaskToggle;
    private CheckButton? _fisheyeToggle;
    private CheckButton? _sunGlareToggle;

    // Tab 2: World & Wind
    private Button? _goldenChip;
    private Button? _overcastChip;
    private Button? _nightChip;
    private Label? _todDescLabel;
    private Button? _windCalmChip;
    private Button? _windBreezeChip;
    private Button? _windGustyChip;

    // Tab 3: Audio
    private HSlider? _masterSlider;
    private HSlider? _motorSlider;
    private HSlider? _windSlider;
    private HSlider? _sfxSlider;

    // Tab 4: Controls
    private HSlider? _mouseSensSlider;
    private CheckButton? _invertPitchToggle;

    private bool _suppressUiEvents;
    private bool _built;

    public SimSettings CurrentSettings => _settings;

    public int ActiveTabIndex => _activeTabIndex;

    public override void _Ready()
    {
        EnsureBuilt();
    }

    public void SelectTab(int index)
    {
        EnsureBuilt();
        _activeTabIndex = Math.Clamp(index, 0, TabTitles.Length - 1);

        for (int i = 0; i < TabTitles.Length; i++)
        {
            bool active = i == _activeTabIndex;
            BmwMotorsportStyle.ApplyLeftRailTabStyle(_railButtons[i], active);
            _tabPages[i].Visible = active;
        }

        if (_activeTabBadge is not null)
        {
            _activeTabBadge.Text = TabTitles[_activeTabIndex];
        }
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
                AtmosphereController.ApplyRenderScaleToViewport(viewport, settings.RenderScale, 1.0f);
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
        _analogMaskToggle!.ButtonPressed = _settings.AnalogGoggleMask;
        _fisheyeToggle!.ButtonPressed = _settings.FisheyeEnabled;
        _sunGlareToggle!.ButtonPressed = _settings.SunGlareEnabled;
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

        bool isAnalog = _settings.VideoMode == VideoFeedMode.AnalogVtx;
        _analogStaticSlider!.Editable = isAnalog;
        _analogMaskToggle!.Disabled = !isAnalog;

        _presetDescLabel!.Text = _settings.GraphicsPreset switch
        {
            GraphicsQualityPreset.Low => "Shadows, SSR, SSAO, Volumetric Fog & SDFGI disabled for maximum frame rate.",
            GraphicsQualityPreset.Medium => "2-split shadows, SSAO, ACES glow, FXAA & reflection probes — balanced iGPU speed.",
            GraphicsQualityPreset.Ultra => "Full SSR puddles, SSAO, Volumetric Fog, real-time SDFGI & 2x MSAA (dGPU recommended).",
            _ => "Forward+ wet puddle SSR, SSAO, Volumetric Fog & 2-split shadows — tuned for 60+ FPS.",
        };

        _todDescLabel!.Text = _settings.TimeOfDay switch
        {
            TimeOfDayPreset.OvercastWet => "Cool diffused cloud deck with rain-soaked mirror puddles across the asphalt yard.",
            TimeOfDayPreset.NightNeon => "Starlit moon sky with high-bay floodlights and glowing neon race gates.",
            _ => "Low golden sun casting warm shafts through the Mega-Factory skylights.",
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

        // Clean 960x540 centered left-rail modal — fits 1280x720 with huge breathing room & ZERO scrollbars
        var wrapper = new VBoxContainer
        {
            CustomMinimumSize = new Vector2(960f, 540f),
        };
        wrapper.AddThemeConstantOverride("separation", 0);
        center.AddChild(wrapper);

        wrapper.AddChild(BmwMotorsportStyle.CreateTricolorStripe(4f));

        var card = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        card.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceCard, BmwMotorsportStyle.BorderHairline, 1, 0, 0));
        wrapper.AddChild(card);

        var outerCol = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        outerCol.AddThemeConstantOverride("separation", 0);
        card.AddChild(outerCol);

        // Top Header Bar
        var headerPanel = new PanelContainer();
        headerPanel.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceCard, BmwMotorsportStyle.BorderStrong, 0, 26, 16));
        outerCol.AddChild(headerPanel);

        var headerRow = new HBoxContainer();
        headerPanel.AddChild(headerRow);

        var title = BmwMotorsportStyle.CreateHeadingLabel("SETTINGS", 24, BmwMotorsportStyle.InkWhite);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        headerRow.AddChild(title);

        _activeTabBadge = BmwMotorsportStyle.CreateHeadingLabel(TabTitles[0], 13, BmwMotorsportStyle.MBlueDark);
        headerRow.AddChild(_activeTabBadge);

        outerCol.AddChild(new HSeparator());

        // Split Body: Left 220px Tab Rail | Right Spacious Content Area
        var bodySplit = new HBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        bodySplit.AddThemeConstantOverride("separation", 0);
        outerCol.AddChild(bodySplit);

        var railPanel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(220f, 0f),
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        railPanel.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceSoft, BmwMotorsportStyle.BorderStrong, 0, 0, 12));
        bodySplit.AddChild(railPanel);

        var railCol = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        railCol.AddThemeConstantOverride("separation", 4);
        railPanel.AddChild(railCol);

        for (int i = 0; i < TabTitles.Length; i++)
        {
            int tabIdx = i;
            var btn = new Button
            {
                Text = TabTitles[i],
                CustomMinimumSize = new Vector2(220f, 48f),
                FocusMode = FocusModeEnum.All,
                Alignment = HorizontalAlignment.Left,
            };
            btn.Pressed += () => SelectTab(tabIdx);
            _railButtons[i] = btn;
            railCol.AddChild(btn);
        }

        // Hairline vertical divider
        var vDiv = new VSeparator();
        vDiv.AddThemeStyleboxOverride("separator", new StyleBoxLine
        {
            Color = BmwMotorsportStyle.BorderHairline,
            Thickness = 1,
            Vertical = true,
        });
        bodySplit.AddChild(vDiv);

        // Right Content Pane
        var contentHost = new MarginContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        contentHost.AddThemeConstantOverride("margin_left", 30);
        contentHost.AddThemeConstantOverride("margin_right", 30);
        contentHost.AddThemeConstantOverride("margin_top", 24);
        contentHost.AddThemeConstantOverride("margin_bottom", 20);
        bodySplit.AddChild(contentHost);

        _tabPages[0] = BuildDisplayQualityTab();
        _tabPages[1] = BuildGoggleVideoTab();
        _tabPages[2] = BuildWorldWindTab();
        _tabPages[3] = BuildAudioTab();
        _tabPages[4] = BuildControlsTab();

        foreach (Control page in _tabPages)
        {
            contentHost.AddChild(page);
        }

        outerCol.AddChild(new HSeparator());

        // Footer Bar
        var footerPanel = new PanelContainer();
        footerPanel.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceSoft, BmwMotorsportStyle.BorderStrong, 0, 26, 12));
        outerCol.AddChild(footerPanel);

        var footerRow = new HBoxContainer();
        footerRow.AddThemeConstantOverride("separation", 12);
        footerPanel.AddChild(footerRow);

        var resetBtn = BmwMotorsportStyle.CreateSecondaryButton("RESET DEFAULTS", () =>
        {
            _settings = new SimSettings();
            SyncControlsFromSettings();
            SettingsChanged?.Invoke(_settings);
        }, 40f);
        footerRow.AddChild(resetBtn);

        footerRow.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });

        var saveCloseBtn = BmwMotorsportStyle.CreatePrimaryButton("SAVE & CLOSE", () =>
        {
            SaveToDisk();
            Closed?.Invoke();
        }, 42f);
        saveCloseBtn.CustomMinimumSize = new Vector2(190f, 42f);
        saveCloseBtn.Alignment = HorizontalAlignment.Center;
        footerRow.AddChild(saveCloseBtn);

        SyncControlsFromSettings();
        SelectTab(0);
    }

    private Control BuildDisplayQualityTab()
    {
        var col = CreateTabColumn(separation: 18);

        // Forward+ Quality
        var qualGroup = CreateSettingGroup("FORWARD+ GRAPHICS QUALITY");
        col.AddChild(qualGroup);

        var presetRow = new HBoxContainer();
        presetRow.AddThemeConstantOverride("separation", 8);
        qualGroup.AddChild(presetRow);

        _lowChip = CreateExpandedChip("LOW", () => UpdateSetting(s => s with { GraphicsPreset = GraphicsQualityPreset.Low }));
        _medChip = CreateExpandedChip("MEDIUM", () => UpdateSetting(s => s with { GraphicsPreset = GraphicsQualityPreset.Medium }));
        _highChip = CreateExpandedChip("HIGH", () => UpdateSetting(s => s with { GraphicsPreset = GraphicsQualityPreset.High }));
        _ultraChip = CreateExpandedChip("ULTRA", () => UpdateSetting(s => s with { GraphicsPreset = GraphicsQualityPreset.Ultra }));
        presetRow.AddChild(_lowChip);
        presetRow.AddChild(_medChip);
        presetRow.AddChild(_highChip);
        presetRow.AddChild(_ultraChip);

        _presetDescLabel = BmwMotorsportStyle.CreateSubtleLabel("", 13, BmwMotorsportStyle.BodyText);
        _presetDescLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        qualGroup.AddChild(_presetDescLabel);

        // AMD FSR 1.0 Scale
        var fsrGroup = CreateSettingGroup("AMD FSR 1.0 RENDER SCALE");
        col.AddChild(fsrGroup);

        var fsrRow = new HBoxContainer();
        fsrRow.AddThemeConstantOverride("separation", 8);
        fsrGroup.AddChild(fsrRow);

        _nativeScaleChip = CreateExpandedChip("NATIVE 100%", () => UpdateSetting(s => s with { RenderScale = RenderScaleMode.Native100 }));
        _fsr80Chip = CreateExpandedChip("FSR 80%", () => UpdateSetting(s => s with { RenderScale = RenderScaleMode.FsrQuality80 }));
        _fsr67Chip = CreateExpandedChip("FSR 67%", () => UpdateSetting(s => s with { RenderScale = RenderScaleMode.FsrPerformance67 }));
        fsrRow.AddChild(_nativeScaleChip);
        fsrRow.AddChild(_fsr80Chip);
        fsrRow.AddChild(_fsr67Chip);

        fsrGroup.AddChild(BmwMotorsportStyle.CreateSubtleLabel(
            "Scales 3D rendering while keeping Betaflight OSD and menus at crisp native resolution.",
            13,
            BmwMotorsportStyle.MutedText));

        // VSync
        var syncGroup = CreateSettingGroup("FRAME PACING");
        col.AddChild(syncGroup);

        _vsyncToggle = CreateLargeToggle("VSYNC  (OFF RECOMMENDED FOR LOWEST FPV STICK LATENCY)", false);
        _vsyncToggle.Toggled += pressed => UpdateSetting(s => s with { VSyncEnabled = pressed });
        syncGroup.AddChild(_vsyncToggle);

        return col;
    }

    private Control BuildGoggleVideoTab()
    {
        var col = CreateTabColumn(separation: 16);

        var feedGroup = CreateSettingGroup("VIDEO FEED (5.8 GHZ VTX SIMULATION)");
        col.AddChild(feedGroup);

        var videoRow = new HBoxContainer();
        videoRow.AddThemeConstantOverride("separation", 8);
        feedGroup.AddChild(videoRow);

        _analogChip = CreateExpandedChip("ANALOG 5.8G", () => UpdateSetting(s => s with { VideoMode = VideoFeedMode.AnalogVtx }));
        _digitalChip = CreateExpandedChip("DIGITAL HD", () => UpdateSetting(s => s with { VideoMode = VideoFeedMode.DigitalHd }));
        _cleanChip = CreateExpandedChip("CLEAN", () => UpdateSetting(s => s with { VideoMode = VideoFeedMode.Clean }));
        videoRow.AddChild(_analogChip);
        videoRow.AddChild(_digitalChip);
        videoRow.AddChild(_cleanChip);

        col.AddChild(BmwMotorsportStyle.CreateLabeledSlider(
            "Analog Static Scale",
            0.0f,
            1.5f,
            0.05f,
            "0.00",
            v => UpdateSetting(s => s with { AnalogStaticScale = v }),
            out _analogStaticSlider,
            out _,
            labelWidth: 210f,
            fontSize: 14,
            valueSuffix: "x"));

        col.AddChild(new HSeparator());

        var opticsGroup = CreateSettingGroup("GOGGLE & OPTICS");
        col.AddChild(opticsGroup);

        _analogMaskToggle = CreateLargeToggle("ANALOG 4:3 GOGGLE MASK  (RETRO CRT BEZEL IN ANALOG 5.8G)", true);
        _analogMaskToggle.Toggled += pressed => UpdateSetting(s => s with { AnalogGoggleMask = pressed });
        opticsGroup.AddChild(_analogMaskToggle);

        _fisheyeToggle = CreateLargeToggle("FPV FISHEYE LENS  (WIDE-ANGLE BARREL DISTORTION)", true);
        _fisheyeToggle.Toggled += pressed => UpdateSetting(s => s with { FisheyeEnabled = pressed });
        opticsGroup.AddChild(_fisheyeToggle);

        _sunGlareToggle = CreateLargeToggle("OPTICAL SUN LENS GLARE  (RAYCAST-OCCLUDED SOLAR FLARE)", true);
        _sunGlareToggle.Toggled += pressed => UpdateSetting(s => s with { SunGlareEnabled = pressed });
        opticsGroup.AddChild(_sunGlareToggle);

        return col;
    }

    private Control BuildWorldWindTab()
    {
        var col = CreateTabColumn(separation: 20);

        var todGroup = CreateSettingGroup("TIME OF DAY & PHYSICAL SKY");
        col.AddChild(todGroup);

        var todRow = new HBoxContainer();
        todRow.AddThemeConstantOverride("separation", 8);
        todGroup.AddChild(todRow);

        _goldenChip = CreateExpandedChip("GOLDEN HOUR", () => UpdateSetting(s => s with { TimeOfDay = TimeOfDayPreset.GoldenHour }), 44f);
        _overcastChip = CreateExpandedChip("OVERCAST WET", () => UpdateSetting(s => s with { TimeOfDay = TimeOfDayPreset.OvercastWet }), 44f);
        _nightChip = CreateExpandedChip("NIGHT NEON", () => UpdateSetting(s => s with { TimeOfDay = TimeOfDayPreset.NightNeon }), 44f);
        todRow.AddChild(_goldenChip);
        todRow.AddChild(_overcastChip);
        todRow.AddChild(_nightChip);

        _todDescLabel = BmwMotorsportStyle.CreateSubtleLabel("", 13, BmwMotorsportStyle.BodyText);
        _todDescLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        todGroup.AddChild(_todDescLabel);

        var windGroup = CreateSettingGroup("ATMOSPHERIC WIND & GUSTS");
        col.AddChild(windGroup);

        var windRow = new HBoxContainer();
        windRow.AddThemeConstantOverride("separation", 8);
        windGroup.AddChild(windRow);

        _windCalmChip = CreateExpandedChip("CALM", () => UpdateSetting(s => s with { WindPreset = WindPreset.Calm }), 44f);
        _windBreezeChip = CreateExpandedChip("BREEZE", () => UpdateSetting(s => s with { WindPreset = WindPreset.LightBreeze }), 44f);
        _windGustyChip = CreateExpandedChip("GUSTY", () => UpdateSetting(s => s with { WindPreset = WindPreset.Gusty }), 44f);
        windRow.AddChild(_windCalmChip);
        windRow.AddChild(_windBreezeChip);
        windRow.AddChild(_windGustyChip);

        var shelterNote = new PanelContainer();
        shelterNote.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateAccentLeftBox(BmwMotorsportStyle.SurfaceSoft, BmwMotorsportStyle.MBlueLight, 16, 12));
        var shelterLbl = BmwMotorsportStyle.CreateSubtleLabel(
            "INDOOR MEGA-FACTORY SHELTER: Flying beneath the 84m steel factory roof automatically reduces ambient wind and gusts by 90%.",
            13,
            BmwMotorsportStyle.BodyText);
        shelterLbl.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        shelterNote.AddChild(shelterLbl);
        col.AddChild(shelterNote);

        return col;
    }

    private Control BuildAudioTab()
    {
        var col = CreateTabColumn(separation: 20);

        col.AddChild(BmwMotorsportStyle.CreateSectionHeader("PROCEDURAL AUDIO MIXER", 13));

        col.AddChild(BmwMotorsportStyle.CreateLabeledSlider(
            "Master Volume", 0f, 100f, 1f, "0",
            v => UpdateSetting(s => s with { MasterVolume = v / 100f }),
            out _masterSlider, out _, labelWidth: 210f, fontSize: 15, valueSuffix: "%"));

        col.AddChild(BmwMotorsportStyle.CreateLabeledSlider(
            "Motor Harmonics", 0f, 100f, 1f, "0",
            v => UpdateSetting(s => s with { MotorVolume = v / 100f }),
            out _motorSlider, out _, labelWidth: 210f, fontSize: 15, valueSuffix: "%"));

        col.AddChild(BmwMotorsportStyle.CreateLabeledSlider(
            "Airspeed Wind", 0f, 100f, 1f, "0",
            v => UpdateSetting(s => s with { WindVolume = v / 100f }),
            out _windSlider, out _, labelWidth: 210f, fontSize: 15, valueSuffix: "%"));

        col.AddChild(BmwMotorsportStyle.CreateLabeledSlider(
            "Impact & Gate SFX", 0f, 100f, 1f, "0",
            v => UpdateSetting(s => s with { SfxVolume = v / 100f }),
            out _sfxSlider, out _, labelWidth: 210f, fontSize: 15, valueSuffix: "%"));

        col.AddChild(BmwMotorsportStyle.CreateSubtleLabel(
            "All 4 brushless motor harmonics and propwash acoustics are synthesized live at 44.1 kHz.",
            13,
            BmwMotorsportStyle.MutedText));

        return col;
    }

    private Control BuildControlsTab()
    {
        var col = CreateTabColumn(separation: 18);

        var kbmGroup = CreateSettingGroup("KEYBOARD + MOUSE FLIGHT");
        col.AddChild(kbmGroup);

        kbmGroup.AddChild(BmwMotorsportStyle.CreateLabeledSlider(
            "Mouse Sensitivity", 0.0010f, 0.0080f, 0.0002f, "0.0000",
            v => UpdateSetting(s => s with { KbmMouseSensitivity = v }),
            out _mouseSensSlider, out _, labelWidth: 210f, fontSize: 15));

        _invertPitchToggle = CreateLargeToggle("INVERT MOUSE PITCH", false);
        _invertPitchToggle.Toggled += pressed => UpdateSetting(s => s with { InvertMousePitch = pressed });
        kbmGroup.AddChild(_invertPitchToggle);

        col.AddChild(new HSeparator());

        var radioGroup = CreateSettingGroup("FPV RADIOS & GAMEPADS");
        col.AddChild(radioGroup);

        var radioDesc = BmwMotorsportStyle.CreateSubtleLabel(
            "Calibrate USB HID FPV radios (EdgeTX, OpenTX, TBS, ELRS) or DualShock / Xbox controllers, set Mode 1–4, and map AUX switches.",
            13,
            BmwMotorsportStyle.BodyText);
        radioDesc.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        radioGroup.AddChild(radioDesc);

        Button calBtn = BmwMotorsportStyle.CreatePrimaryButton("OPEN CONTROLLER CALIBRATION", () =>
        {
            SaveToDisk();
            CalibrationRequested?.Invoke();
        }, 48f);
        calBtn.AddThemeFontSizeOverride("font_size", 15);
        calBtn.AddThemeStyleboxOverride("normal", BmwMotorsportStyle.CreateAccentLeftBox(BmwMotorsportStyle.SurfaceElevated, BmwMotorsportStyle.MBlueDark, 18, 12));
        radioGroup.AddChild(calBtn);

        return col;
    }

    private static VBoxContainer CreateTabColumn(int separation)
    {
        var col = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            Visible = false,
        };
        col.AddThemeConstantOverride("separation", separation);
        return col;
    }

    private static VBoxContainer CreateSettingGroup(string title)
    {
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 10);
        box.AddChild(BmwMotorsportStyle.CreateSectionHeader(title, 13));
        return box;
    }

    private static Button CreateExpandedChip(string label, Action onPressed, float height = 40f)
    {
        Button chip = BmwMotorsportStyle.CreateSelectableChip(label, false, onPressed, height);
        chip.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        chip.AddThemeFontSizeOverride("font_size", 14);
        return chip;
    }

    private static CheckButton CreateLargeToggle(string text, bool initial)
    {
        var toggle = new CheckButton
        {
            Text = text,
            ButtonPressed = initial,
            CustomMinimumSize = new Vector2(0f, 36f),
        };
        toggle.AddThemeFontSizeOverride("font_size", 14);
        return toggle;
    }
}
