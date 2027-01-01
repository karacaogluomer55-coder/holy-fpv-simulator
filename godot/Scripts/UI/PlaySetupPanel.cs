using System;
using System.Globalization;
using Godot;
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
/// Presents Arena, Flight Mode, Time of Day, and Active Quad quick-switcher with generous spacing.
/// </summary>
public partial class PlaySetupPanel : Control
{
    public event Action<MapId>? MapSelected;
    public event Action<TimeOfDayPreset>? TimeOfDaySelected;
    public event Action<int>? DroneCycleRequested;
    public event Action<PlayFlightMode>? LaunchRequested;
    public event Action? Closed;

    private MapId _selectedMap = MapId.BandoFactory;
    private PlayFlightMode _selectedMode = PlayFlightMode.FreeFlight;
    private TimeOfDayPreset _selectedTimeOfDay = TimeOfDayPreset.GoldenHour;

    private PanelContainer? _bandoCard;
    private PanelContainer? _stadiumCard;
    private PanelContainer? _freeFlightCard;
    private PanelContainer? _threeLapCard;
    private PanelContainer? _hotlapCard;
    private PanelContainer? _goldenCard;
    private PanelContainer? _overcastCard;
    private PanelContainer? _nightCard;

    private Label? _quadNameLabel;
    private Label? _quadSpecsLabel;
    private Button? _launchBtn;
    private bool _built;

    public PlayFlightMode SelectedFlightMode => _selectedMode;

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
            $"{tag}   ·   {activePreset.ThrustToWeightRatio:0.0}:1 TWR   ·   {(activePreset.EffectiveMassKg * 1000f):0}G   ·   {activePreset.CameraUptiltDeg:0}° TILT");

        SyncSelections();
    }

    public void SetSelectedFlightMode(PlayFlightMode mode)
    {
        EnsureBuilt();
        _selectedMode = mode;
        SyncSelections();
    }

    private void SyncSelections()
    {
        BmwMotorsportStyle.ApplyChoiceCardStyle(_bandoCard!, _selectedMap == MapId.BandoFactory, padH: 0, padV: 0);
        BmwMotorsportStyle.ApplyChoiceCardStyle(_stadiumCard!, _selectedMap == MapId.StadiumArena, padH: 0, padV: 0);

        BmwMotorsportStyle.ApplyChoiceCardStyle(_freeFlightCard!, _selectedMode == PlayFlightMode.FreeFlight, padH: 0, padV: 0);
        BmwMotorsportStyle.ApplyChoiceCardStyle(_threeLapCard!, _selectedMode == PlayFlightMode.ThreeLapRace, padH: 0, padV: 0);
        BmwMotorsportStyle.ApplyChoiceCardStyle(_hotlapCard!, _selectedMode == PlayFlightMode.RollingHotlap, padH: 0, padV: 0);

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
            CustomMinimumSize = new Vector2(920f, 0f),
        };
        wrapper.AddThemeConstantOverride("separation", 0);
        center.AddChild(wrapper);

        wrapper.AddChild(BmwMotorsportStyle.CreateTricolorStripe(4f));

        var card = new PanelContainer();
        card.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceCard, BmwMotorsportStyle.BorderHairline, 1, 30, 24));
        wrapper.AddChild(card);

        var rootCol = new VBoxContainer();
        rootCol.AddThemeConstantOverride("separation", 18);
        card.AddChild(rootCol);

        // Header
        var headerBox = new VBoxContainer();
        headerBox.AddThemeConstantOverride("separation", 4);
        rootCol.AddChild(headerBox);

        headerBox.AddChild(BmwMotorsportStyle.CreateHeadingLabel("FLIGHT SETUP", 26, BmwMotorsportStyle.InkWhite));
        headerBox.AddChild(BmwMotorsportStyle.CreateSubtleLabel(
            "Choose your arena, session mode, and sky conditions before arming.",
            13,
            BmwMotorsportStyle.BodyText));

        // 1. SELECT ARENA
        var arenaSection = CreateGroupSection("SELECT ARENA", out HBoxContainer arenaRow);
        rootCol.AddChild(arenaSection);

        _bandoCard = CreateChoiceCard(
            "BANDO MEGA-FACTORY",
            "84m industrial hall + 14-gate loop",
            72f,
            () =>
            {
                _selectedMap = MapId.BandoFactory;
                SyncSelections();
                MapSelected?.Invoke(MapId.BandoFactory);
            });
        _stadiumCard = CreateChoiceCard(
            "STADIUM ARENA",
            "180x120m customizable track canvas",
            72f,
            () =>
            {
                _selectedMap = MapId.StadiumArena;
                SyncSelections();
                MapSelected?.Invoke(MapId.StadiumArena);
            });
        arenaRow.AddChild(_bandoCard);
        arenaRow.AddChild(_stadiumCard);

        // 2. FLIGHT MODE
        var modeSection = CreateGroupSection("FLIGHT MODE", out HBoxContainer modeRow);
        rootCol.AddChild(modeSection);

        _freeFlightCard = CreateChoiceCard(
            "FREE FLIGHT",
            "Open freestyle & exploration",
            66f,
            () => SetSelectedFlightMode(PlayFlightMode.FreeFlight));
        _threeLapCard = CreateChoiceCard(
            "3-LAP RACE",
            "Timed 3-lap time trial",
            66f,
            () => SetSelectedFlightMode(PlayFlightMode.ThreeLapRace));
        _hotlapCard = CreateChoiceCard(
            "ROLLING HOTLAP",
            "Continuous fastest-lap chase",
            66f,
            () => SetSelectedFlightMode(PlayFlightMode.RollingHotlap));
        modeRow.AddChild(_freeFlightCard);
        modeRow.AddChild(_threeLapCard);
        modeRow.AddChild(_hotlapCard);

        // 3. TIME OF DAY
        var todSection = CreateGroupSection("TIME OF DAY", out HBoxContainer todRow);
        rootCol.AddChild(todSection);

        _goldenCard = CreateChoiceCard(
            "GOLDEN HOUR",
            "Low sun, volumetric rays & puddles",
            62f,
            () =>
            {
                _selectedTimeOfDay = TimeOfDayPreset.GoldenHour;
                SyncSelections();
                TimeOfDaySelected?.Invoke(TimeOfDayPreset.GoldenHour);
            });
        _overcastCard = CreateChoiceCard(
            "OVERCAST WET",
            "Soft cloud deck & mirror asphalt",
            62f,
            () =>
            {
                _selectedTimeOfDay = TimeOfDayPreset.OvercastWet;
                SyncSelections();
                TimeOfDaySelected?.Invoke(TimeOfDayPreset.OvercastWet);
            });
        _nightCard = CreateChoiceCard(
            "NIGHT NEON",
            "Floodlights, stars & glowing gates",
            62f,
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
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceSoft, BmwMotorsportStyle.BorderHairline, 1, 16, 10));
        rootCol.AddChild(quadBar);

        var quadRow = new HBoxContainer();
        quadRow.AddThemeConstantOverride("separation", 14);
        quadBar.AddChild(quadRow);

        var quadLabel = BmwMotorsportStyle.CreateHeadingLabel("ACTIVE QUAD", 12, BmwMotorsportStyle.MutedText);
        quadLabel.CustomMinimumSize = new Vector2(108f, 0f);
        quadRow.AddChild(quadLabel);

        Button prevBtn = BmwMotorsportStyle.CreateSecondaryButton("<", () => DroneCycleRequested?.Invoke(-1), 40f);
        prevBtn.CustomMinimumSize = new Vector2(44f, 40f);
        quadRow.AddChild(prevBtn);

        var quadCenter = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            Alignment = BoxContainer.AlignmentMode.Center,
        };
        quadCenter.AddThemeConstantOverride("separation", 2);
        quadRow.AddChild(quadCenter);

        _quadNameLabel = BmwMotorsportStyle.CreateHeadingLabel("5\" FREESTYLE 6S", 16, BmwMotorsportStyle.InkWhite);
        _quadNameLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _quadSpecsLabel = BmwMotorsportStyle.CreateMonoLabel("STOCK   ·   7.2:1 TWR   ·   650G   ·   25° TILT", 12, BmwMotorsportStyle.BodyText, HorizontalAlignment.Center);
        quadCenter.AddChild(_quadNameLabel);
        quadCenter.AddChild(_quadSpecsLabel);

        Button nextBtn = BmwMotorsportStyle.CreateSecondaryButton(">", () => DroneCycleRequested?.Invoke(1), 40f);
        nextBtn.CustomMinimumSize = new Vector2(44f, 40f);
        quadRow.AddChild(nextBtn);

        // Footer CTA Row
        var footerRow = new HBoxContainer();
        footerRow.AddThemeConstantOverride("separation", 14);
        rootCol.AddChild(footerRow);

        Button backBtn = BmwMotorsportStyle.CreateSecondaryButton("BACK", () => Closed?.Invoke(), 48f);
        backBtn.CustomMinimumSize = new Vector2(145f, 48f);
        footerRow.AddChild(backBtn);

        footerRow.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });

        _launchBtn = new Button
        {
            Text = "LAUNCH FLIGHT",
            CustomMinimumSize = new Vector2(260f, 52f),
            FocusMode = FocusModeEnum.All,
            Alignment = HorizontalAlignment.Center,
        };
        _launchBtn.AddThemeFontOverride("font", BmwMotorsportStyle.GetUiBoldFont());
        _launchBtn.AddThemeFontSizeOverride("font_size", 16);

        var launchNormal = BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceElevated, BmwMotorsportStyle.InkWhite, 1, 22, 12);
        launchNormal.BorderWidthLeft = 4;
        var launchHover = BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceHover, BmwMotorsportStyle.MBlueDark, 1, 22, 12);
        launchHover.BorderWidthLeft = 4;
        var launchPressed = BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfacePressed, BmwMotorsportStyle.MRed, 1, 22, 12);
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
        box.AddThemeConstantOverride("separation", 8);

        box.AddChild(BmwMotorsportStyle.CreateHeadingLabel(title, 12, BmwMotorsportStyle.BodyText));

        row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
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
        margin.AddThemeConstantOverride("margin_left", 16);
        margin.AddThemeConstantOverride("margin_right", 14);
        margin.AddThemeConstantOverride("margin_top", 10);
        margin.AddThemeConstantOverride("margin_bottom", 10);
        card.AddChild(margin);

        var textCol = new VBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        textCol.AddThemeConstantOverride("separation", 3);
        margin.AddChild(textCol);

        var titleLbl = BmwMotorsportStyle.CreateHeadingLabel(title, 15, BmwMotorsportStyle.InkWhite);
        titleLbl.MouseFilter = MouseFilterEnum.Ignore;
        textCol.AddChild(titleLbl);

        var subLbl = BmwMotorsportStyle.CreateSubtleLabel(subtitle, 12, BmwMotorsportStyle.BodyText);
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
