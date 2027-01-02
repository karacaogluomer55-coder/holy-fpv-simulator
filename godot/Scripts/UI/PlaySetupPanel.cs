using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using HolyFpv.Core.Physics;
using HolyFpv.Core.Presets;
using HolyFpv.Core.Race;
using HolyFpv.Godot.Maps;

namespace HolyFpv.Godot.UI;

public enum PlayFlightMode
{
    FreeFlight = 0,
    ThreeLapRace = 1,
    RollingHotlap = 2,
}

/// <summary>
/// Dedicated calm Flight Setup modal opened from MainMenu [FLY].
/// Presents Arena, Session Mode, Flight Mode, Handling Preset, Time of Day, and Active Quad quick-switcher.
/// </summary>
public partial class PlaySetupPanel : Control
{
    public event Action<MapId>? MapSelected;
    public event Action<TimeOfDayPreset>? TimeOfDaySelected;
    public event Action<int>? DroneCycleRequested;
    public event Action<PlayFlightMode>? LaunchRequested;
    public event Action<FlightMode>? ControlModeChanged;
    public event Action<string>? HandlingPresetSelected;
    public event Action? Closed;

    private static readonly (FlightMode Mode, string Label, string Subtitle)[] ControlModeOptions =
    [
        (FlightMode.Acro, "ACRO", "Pure manual rate control — zero auto-leveling"),
        (FlightMode.AcroTrainer, "ACRO TRAINER", "Rate feel with angle ceiling, no spring-back"),
        (FlightMode.Horizon, "HORIZON", "Acro flips at full stick with gentle center self-level"),
        (FlightMode.Angle, "ANGLE", "Self-leveling tilt control for steady hovering & cruising"),
        (FlightMode.Inverted3D, "3D", "Bi-directional inverted thrust (50% center zero)"),
    ];

    private static readonly (string Id, string Label)[] HandlingPresetOptions =
    [
        (FlightHandlingPresetCatalog.FreestyleFlowId, "Freestyle Flow"),
        (FlightHandlingPresetCatalog.JuicySbangId, "Juicy / SBANG"),
        (FlightHandlingPresetCatalog.RaceLockedId, "Race Locked"),
        (FlightHandlingPresetCatalog.CinematicSmoothId, "Cinematic"),
        (FlightHandlingPresetCatalog.BeginnerTrainerId, "Beginner"),
    ];

    private MapId _selectedMap = MapId.BandoFactory;
    private PlayFlightMode _selectedMode = PlayFlightMode.FreeFlight;
    private FlightMode _selectedControlMode = FlightMode.Acro;
    private string _selectedHandlingPresetId = FlightHandlingPresetCatalog.FreestyleFlowId;
    private TimeOfDayPreset _selectedTimeOfDay = TimeOfDayPreset.GoldenHour;

    private PanelContainer? _bandoCard;
    private PanelContainer? _stadiumCard;
    private PanelContainer? _freeFlightCard;
    private PanelContainer? _threeLapCard;
    private PanelContainer? _hotlapCard;
    private PanelContainer? _goldenCard;
    private PanelContainer? _overcastCard;
    private PanelContainer? _nightCard;

    private readonly List<(FlightMode Mode, Button Btn)> _controlModeButtons = new();
    private readonly List<(string PresetId, Button Btn)> _handlingPresetButtons = new();
    private Label? _controlModeSubtitleLabel;
    private Label? _handlingPresetSubtitleLabel;

    private Label? _quadNameLabel;
    private Label? _quadSpecsLabel;
    private Button? _launchBtn;
    private bool _built;

    public PlayFlightMode SelectedFlightMode => _selectedMode;

    public FlightMode SelectedControlMode => _selectedControlMode;

    public string SelectedHandlingPresetId => _selectedHandlingPresetId;

    public override void _Ready()
    {
        EnsureBuilt();
    }

    public void RefreshState(QuadParameters activePreset, MapId activeMap, TimeOfDayPreset activeTimeOfDay)
    {
        EnsureBuilt();
        _selectedMap = activeMap;
        _selectedTimeOfDay = activeTimeOfDay;

        _quadNameLabel!.Text = activePreset.Name.ToUpperInvariant();
        string tag = activePreset.IsStock ? "STOCK" : "CUSTOM";
        _quadSpecsLabel!.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"{tag}  ·  {(activePreset.EffectiveMassKg * 1000f):0}G  ·  {activePreset.ThrustToWeightRatio:0.1}:1 TWR  ·  {activePreset.CellCount}S {activePreset.BatteryCapacityMah:0}mAh  ·  {activePreset.MotorKv:0}KV  ·  {activePreset.CameraUptiltDeg:0}° TILT");

        SyncSelections();
    }

    public void SetSelectedFlightMode(PlayFlightMode mode)
    {
        EnsureBuilt();
        _selectedMode = mode;
        SyncSelections();
    }

    public void SetSelectedControlMode(FlightMode mode)
    {
        EnsureBuilt();
        _selectedControlMode = mode;
        SyncSelections();
    }

    public void SetSelectedHandlingPreset(string presetId)
    {
        EnsureBuilt();
        if (!string.IsNullOrWhiteSpace(presetId))
        {
            _selectedHandlingPresetId = presetId.Trim();
        }

        SyncSelections();
    }

    private void OnControlModeClicked(FlightMode mode)
    {
        _selectedControlMode = mode;
        SyncSelections();
        ControlModeChanged?.Invoke(mode);
    }

    private void OnHandlingPresetClicked(string presetId)
    {
        _selectedHandlingPresetId = presetId;
        bool autoSelectTrainer =
            string.Equals(presetId, FlightHandlingPresetCatalog.BeginnerTrainerId, StringComparison.OrdinalIgnoreCase)
            && _selectedControlMode != FlightMode.AcroTrainer;

        if (autoSelectTrainer)
        {
            _selectedControlMode = FlightMode.AcroTrainer;
        }

        SyncSelections();
        HandlingPresetSelected?.Invoke(presetId);

        if (autoSelectTrainer)
        {
            ControlModeChanged?.Invoke(_selectedControlMode);
        }
    }

    private void SyncSelections()
    {
        BmwMotorsportStyle.ApplyChoiceCardStyle(_bandoCard!, _selectedMap == MapId.BandoFactory, padH: 0, padV: 0);
        BmwMotorsportStyle.ApplyChoiceCardStyle(_stadiumCard!, _selectedMap == MapId.StadiumArena, padH: 0, padV: 0);

        BmwMotorsportStyle.ApplyChoiceCardStyle(_freeFlightCard!, _selectedMode == PlayFlightMode.FreeFlight, padH: 0, padV: 0);
        BmwMotorsportStyle.ApplyChoiceCardStyle(_threeLapCard!, _selectedMode == PlayFlightMode.ThreeLapRace, padH: 0, padV: 0);
        BmwMotorsportStyle.ApplyChoiceCardStyle(_hotlapCard!, _selectedMode == PlayFlightMode.RollingHotlap, padH: 0, padV: 0);

        foreach ((FlightMode mode, Button btn) in _controlModeButtons)
        {
            BmwMotorsportStyle.ApplyChipSelectedStyle(btn, mode == _selectedControlMode);
        }

        if (_controlModeSubtitleLabel is not null)
        {
            string subtitle = ControlModeOptions[0].Subtitle;
            foreach ((FlightMode mode, _, string desc) in ControlModeOptions)
            {
                if (mode == _selectedControlMode)
                {
                    subtitle = desc;
                    break;
                }
            }

            _controlModeSubtitleLabel.Text = subtitle;
        }

        foreach ((string presetId, Button btn) in _handlingPresetButtons)
        {
            bool selected = string.Equals(presetId, _selectedHandlingPresetId, StringComparison.OrdinalIgnoreCase);
            BmwMotorsportStyle.ApplyChipSelectedStyle(btn, selected);
        }

        if (_handlingPresetSubtitleLabel is not null)
        {
            FlightHandlingPreset? handling = FlightHandlingPresetCatalog.GetById(_selectedHandlingPresetId);
            _handlingPresetSubtitleLabel.Text = handling?.Description ?? string.Empty;
        }

        BmwMotorsportStyle.ApplyChoiceCardStyle(_goldenCard!, _selectedTimeOfDay == TimeOfDayPreset.GoldenHour, padH: 0, padV: 0);
        BmwMotorsportStyle.ApplyChoiceCardStyle(_overcastCard!, _selectedTimeOfDay == TimeOfDayPreset.OvercastWet, padH: 0, padV: 0);
        BmwMotorsportStyle.ApplyChoiceCardStyle(_nightCard!, _selectedTimeOfDay == TimeOfDayPreset.NightNeon, padH: 0, padV: 0);

        string modeVerb = _selectedMode switch
        {
            PlayFlightMode.ThreeLapRace => "LAUNCH 3-LAP RACE",
            PlayFlightMode.RollingHotlap => "LAUNCH HOTLAP",
            _ => "LAUNCH FLIGHT",
        };
        _launchBtn!.Text = modeVerb;
    }

    private void EnsureBuilt()
    {
        if (_built)
        {
            return;
        }

        _built = true;
        Name = "PlaySetupPanel";
        ProcessMode = ProcessModeEnum.Always;
        BmwMotorsportStyle.SetFullRect(this);
        Theme = BmwMotorsportStyle.GetTheme();

        AddChild(BmwMotorsportStyle.CreateScrimOverlay());

        var center = new CenterContainer();
        BmwMotorsportStyle.SetFullRect(center);
        AddChild(center);

        var wrapper = new VBoxContainer
        {
            CustomMinimumSize = new Vector2(940f, 0f),
        };
        wrapper.AddThemeConstantOverride("separation", 0);
        center.AddChild(wrapper);

        wrapper.AddChild(BmwMotorsportStyle.CreateTricolorStripe(4f));

        var card = new PanelContainer();
        card.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceCard, BmwMotorsportStyle.BorderHairline, 1, 28, 18));
        wrapper.AddChild(card);

        var rootCol = new VBoxContainer();
        rootCol.AddThemeConstantOverride("separation", 11);
        card.AddChild(rootCol);

        // Header
        var headerBox = new VBoxContainer();
        headerBox.AddThemeConstantOverride("separation", 2);
        rootCol.AddChild(headerBox);

        headerBox.AddChild(BmwMotorsportStyle.CreateHeadingLabel("FLIGHT SETUP", 22, BmwMotorsportStyle.InkWhite));
        headerBox.AddChild(BmwMotorsportStyle.CreateSubtleLabel(
            "Choose your arena, session format, flight control mode, handling feel, and sky conditions before arming.",
            12,
            BmwMotorsportStyle.BodyText));

        // 1. SELECT ARENA
        var arenaSection = CreateGroupSection("SELECT ARENA", out HBoxContainer arenaRow);
        rootCol.AddChild(arenaSection);

        _bandoCard = CreateChoiceCard(
            "BANDO MEGA-FACTORY",
            "84m industrial hall + 14-gate loop",
            58f,
            () =>
            {
                _selectedMap = MapId.BandoFactory;
                SyncSelections();
                MapSelected?.Invoke(MapId.BandoFactory);
            });
        _stadiumCard = CreateChoiceCard(
            "STADIUM ARENA",
            "180x120m customizable track canvas",
            58f,
            () =>
            {
                _selectedMap = MapId.StadiumArena;
                SyncSelections();
                MapSelected?.Invoke(MapId.StadiumArena);
            });
        arenaRow.AddChild(_bandoCard);
        arenaRow.AddChild(_stadiumCard);

        // 2. SESSION MODE
        var modeSection = CreateGroupSection("SESSION MODE", out HBoxContainer modeRow);
        rootCol.AddChild(modeSection);

        _freeFlightCard = CreateChoiceCard(
            "FREE FLIGHT",
            "Open freestyle & exploration",
            54f,
            () => SetSelectedFlightMode(PlayFlightMode.FreeFlight));
        _threeLapCard = CreateChoiceCard(
            "3-LAP RACE",
            "Timed 3-lap time trial",
            54f,
            () => SetSelectedFlightMode(PlayFlightMode.ThreeLapRace));
        _hotlapCard = CreateChoiceCard(
            "ROLLING HOTLAP",
            "Continuous fastest-lap chase",
            54f,
            () => SetSelectedFlightMode(PlayFlightMode.RollingHotlap));
        modeRow.AddChild(_freeFlightCard);
        modeRow.AddChild(_threeLapCard);
        modeRow.AddChild(_hotlapCard);

        // 3. FLIGHT MODE (Control Mode pills + 1-line subtitle)
        var flightModeSection = CreatePillGroupSection("FLIGHT MODE", out HBoxContainer flightModeRow, out _controlModeSubtitleLabel);
        rootCol.AddChild(flightModeSection);

        foreach ((FlightMode mode, string label, _) in ControlModeOptions)
        {
            FlightMode capturedMode = mode;
            Button pill = BmwMotorsportStyle.CreateSelectableChip(label, mode == _selectedControlMode, () => OnControlModeClicked(capturedMode), 34f);
            pill.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            pill.AddThemeFontSizeOverride("font_size", 12);
            _controlModeButtons.Add((mode, pill));
            flightModeRow.AddChild(pill);
        }

        // 4. HANDLING PRESET (5 presets + 1-line description)
        var handlingSection = CreatePillGroupSection("HANDLING PRESET", out HBoxContainer handlingRow, out _handlingPresetSubtitleLabel);
        rootCol.AddChild(handlingSection);

        foreach ((string presetId, string label) in HandlingPresetOptions)
        {
            string capturedId = presetId;
            bool selected = string.Equals(presetId, _selectedHandlingPresetId, StringComparison.OrdinalIgnoreCase);
            Button pill = BmwMotorsportStyle.CreateSelectableChip(label, selected, () => OnHandlingPresetClicked(capturedId), 34f);
            pill.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            pill.AddThemeFontSizeOverride("font_size", 12);
            _handlingPresetButtons.Add((presetId, pill));
            handlingRow.AddChild(pill);
        }

        // 5. TIME OF DAY
        var todSection = CreateGroupSection("TIME OF DAY", out HBoxContainer todRow);
        rootCol.AddChild(todSection);

        _goldenCard = CreateChoiceCard(
            "GOLDEN HOUR",
            "Low sun, volumetric rays & puddles",
            52f,
            () =>
            {
                _selectedTimeOfDay = TimeOfDayPreset.GoldenHour;
                SyncSelections();
                TimeOfDaySelected?.Invoke(TimeOfDayPreset.GoldenHour);
            });
        _overcastCard = CreateChoiceCard(
            "OVERCAST WET",
            "Soft cloud deck & mirror asphalt",
            52f,
            () =>
            {
                _selectedTimeOfDay = TimeOfDayPreset.OvercastWet;
                SyncSelections();
                TimeOfDaySelected?.Invoke(TimeOfDayPreset.OvercastWet);
            });
        _nightCard = CreateChoiceCard(
            "NIGHT NEON",
            "Floodlights, stars & glowing gates",
            52f,
            () =>
            {
                _selectedTimeOfDay = TimeOfDayPreset.NightNeon;
                SyncSelections();
                TimeOfDaySelected?.Invoke(TimeOfDayPreset.NightNeon);
            });
        todRow.AddChild(_goldenCard);
        todRow.AddChild(_overcastCard);
        todRow.AddChild(_nightCard);

        // Active Quad Quick Switcher Strip
        var quadBar = new PanelContainer();
        quadBar.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceSoft, BmwMotorsportStyle.BorderHairline, 1, 14, 8));
        rootCol.AddChild(quadBar);

        var quadRow = new HBoxContainer();
        quadRow.AddThemeConstantOverride("separation", 12);
        quadBar.AddChild(quadRow);

        var quadLabel = BmwMotorsportStyle.CreateHeadingLabel("ACTIVE QUAD", 12, BmwMotorsportStyle.MutedText);
        quadLabel.CustomMinimumSize = new Vector2(104f, 0f);
        quadRow.AddChild(quadLabel);

        Button prevBtn = BmwMotorsportStyle.CreateSecondaryButton("<", () => DroneCycleRequested?.Invoke(-1), 36f);
        prevBtn.CustomMinimumSize = new Vector2(42f, 36f);
        quadRow.AddChild(prevBtn);

        var quadCenter = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            Alignment = BoxContainer.AlignmentMode.Center,
        };
        quadCenter.AddThemeConstantOverride("separation", 1);
        quadRow.AddChild(quadCenter);

        _quadNameLabel = BmwMotorsportStyle.CreateHeadingLabel("5\" FREESTYLE 6S", 15, BmwMotorsportStyle.InkWhite);
        _quadNameLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _quadNameLabel.ClipText = true;
        _quadSpecsLabel = BmwMotorsportStyle.CreateMonoLabel("STOCK  ·  650G  ·  7.2:1 TWR  ·  6S 1300mAh  ·  1950KV  ·  25° TILT", 12, BmwMotorsportStyle.BodyText, HorizontalAlignment.Center);
        _quadSpecsLabel.ClipText = true;
        quadCenter.AddChild(_quadNameLabel);
        quadCenter.AddChild(_quadSpecsLabel);

        Button nextBtn = BmwMotorsportStyle.CreateSecondaryButton(">", () => DroneCycleRequested?.Invoke(1), 36f);
        nextBtn.CustomMinimumSize = new Vector2(42f, 36f);
        quadRow.AddChild(nextBtn);

        // Footer CTA Row
        var footerRow = new HBoxContainer();
        footerRow.AddThemeConstantOverride("separation", 14);
        rootCol.AddChild(footerRow);

        Button backBtn = BmwMotorsportStyle.CreateSecondaryButton("BACK", () => Closed?.Invoke(), 44f);
        backBtn.CustomMinimumSize = new Vector2(145f, 44f);
        footerRow.AddChild(backBtn);

        footerRow.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });

        _launchBtn = new Button
        {
            Text = "LAUNCH FLIGHT",
            CustomMinimumSize = new Vector2(260f, 46f),
            FocusMode = FocusModeEnum.All,
            Alignment = HorizontalAlignment.Center,
        };
        _launchBtn.AddThemeFontOverride("font", BmwMotorsportStyle.GetUiBoldFont());
        _launchBtn.AddThemeFontSizeOverride("font_size", 15);

        var launchNormal = BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceElevated, BmwMotorsportStyle.InkWhite, 1, 22, 10);
        launchNormal.BorderWidthLeft = 4;
        var launchHover = BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceHover, BmwMotorsportStyle.MBlueDark, 1, 22, 10);
        launchHover.BorderWidthLeft = 4;
        var launchPressed = BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfacePressed, BmwMotorsportStyle.MRed, 1, 22, 10);
        launchPressed.BorderWidthLeft = 4;

        _launchBtn.AddThemeStyleboxOverride("normal", launchNormal);
        _launchBtn.AddThemeStyleboxOverride("hover", launchHover);
        _launchBtn.AddThemeStyleboxOverride("focus", launchHover);
        _launchBtn.AddThemeStyleboxOverride("pressed", launchPressed);
        _launchBtn.Pressed += () => LaunchRequested?.Invoke(_selectedMode);
        footerRow.AddChild(_launchBtn);

        SyncSelections();
    }

    private static VBoxContainer CreateGroupSection(string title, out HBoxContainer row)
    {
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 5);

        box.AddChild(BmwMotorsportStyle.CreateHeadingLabel(title, 11, BmwMotorsportStyle.BodyText));

        row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        box.AddChild(row);
        return box;
    }

    private static VBoxContainer CreatePillGroupSection(string title, out HBoxContainer row, out Label subtitleLabel)
    {
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 4);

        var headerRow = new HBoxContainer();
        headerRow.AddThemeConstantOverride("separation", 12);
        box.AddChild(headerRow);

        headerRow.AddChild(BmwMotorsportStyle.CreateHeadingLabel(title, 11, BmwMotorsportStyle.BodyText));

        subtitleLabel = BmwMotorsportStyle.CreateSubtleLabel(string.Empty, 11, BmwMotorsportStyle.MutedText);
        subtitleLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        subtitleLabel.HorizontalAlignment = HorizontalAlignment.Right;
        subtitleLabel.ClipText = true;
        headerRow.AddChild(subtitleLabel);

        row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        box.AddChild(row);
        return box;
    }

    private static PanelContainer CreateChoiceCard(string title, string subtitle, float minHeight, Action onPressed)
    {
        var card = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, minHeight),
        };
        BmwMotorsportStyle.ApplyChoiceCardStyle(card, selected: false, padH: 0, padV: 0);

        var margin = new MarginContainer
        {
            MouseFilter = MouseFilterEnum.Ignore,
        };
        margin.AddThemeConstantOverride("margin_left", 14);
        margin.AddThemeConstantOverride("margin_right", 12);
        margin.AddThemeConstantOverride("margin_top", 7);
        margin.AddThemeConstantOverride("margin_bottom", 7);
        card.AddChild(margin);

        var textCol = new VBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        textCol.AddThemeConstantOverride("separation", 2);
        margin.AddChild(textCol);

        var titleLbl = BmwMotorsportStyle.CreateHeadingLabel(title, 14, BmwMotorsportStyle.InkWhite);
        titleLbl.MouseFilter = MouseFilterEnum.Ignore;
        textCol.AddChild(titleLbl);

        var subLbl = BmwMotorsportStyle.CreateSubtleLabel(subtitle, 11, BmwMotorsportStyle.BodyText);
        subLbl.MouseFilter = MouseFilterEnum.Ignore;
        subLbl.ClipText = true;
        textCol.AddChild(subLbl);

        var hitBtn = new Button
        {
            Text = string.Empty,
            FocusMode = FocusModeEnum.All,
            MouseFilter = MouseFilterEnum.Stop,
        };
        hitBtn.AddThemeStyleboxOverride("normal", new StyleBoxEmpty());
        hitBtn.AddThemeStyleboxOverride("hover", BmwMotorsportStyle.CreateFlatBox(new Color(1f, 1f, 1f, 0.05f), BmwMotorsportStyle.InkWhite, 1, 0, 0));
        hitBtn.AddThemeStyleboxOverride("focus", BmwMotorsportStyle.CreateFlatBox(new Color(1f, 1f, 1f, 0.04f), BmwMotorsportStyle.MBlueDark, 1, 0, 0));
        hitBtn.AddThemeStyleboxOverride("pressed", BmwMotorsportStyle.CreateFlatBox(new Color(0f, 0f, 0f, 0.20f), BmwMotorsportStyle.InkWhite, 1, 0, 0));
        hitBtn.Pressed += onPressed;
        card.AddChild(hitBtn);

        return card;
    }
}
