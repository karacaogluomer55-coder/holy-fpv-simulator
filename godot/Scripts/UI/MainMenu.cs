using System;
using System.Globalization;
using Godot;
using HolyFpv.Core.Presets;
using HolyFpv.Core.Race;
using HolyFpv.Core.UI;
using HolyFpv.Godot.Maps;

namespace HolyFpv.Godot.UI;

/// <summary>
/// Left-anchored BMW M Motorsport main menu overlaid over the live 3D orbiting launchpad.
/// </summary>
public partial class MainMenu : Control
{
    public event Action? FreeFlightRequested;
    public event Action? ThreeLapRaceRequested;
    public event Action? HotlapRequested;
    public event Action? TrackBuilderRequested;
    public event Action? TuningRequested;
    public event Action? CalibrationRequested;
    public event Action? SettingsRequested;
    public event Action? QuitRequested;
    public event Action<int>? DroneCycleRequested;
    public event Action<MapId>? MapSelected;
    public event Action<TimeOfDayPreset>? TimeOfDaySelected;

    private Label? _droneNameLabel;
    private Label? _droneTagLabel;
    private Label? _twrValue;
    private Label? _weightValue;
    private Label? _tiltValue;
    private Button? _bandoMapChip;
    private Button? _stadiumMapChip;
    private Button? _goldenTodChip;
    private Button? _overcastTodChip;
    private Button? _nightTodChip;
    private Button? _freeFlightBtn;
    private Label? _controllerBarLabel;
    private Label? _pbBarLabel;
    private bool _built;

    public override void _Ready()
    {
        EnsureBuilt();
    }

    public void RefreshStatus(
        QuadParameters activePreset,
        string controllerName,
        bool usingKbm,
        PersonalBestRecord? threeLapPb,
        PersonalBestRecord? hotlapPb,
        MapId activeMap = MapId.BandoFactory,
        TimeOfDayPreset activeTimeOfDay = TimeOfDayPreset.GoldenHour)
    {
        EnsureBuilt();

        _droneNameLabel!.Text = activePreset.Name.ToUpperInvariant();
        _droneTagLabel!.Text = activePreset.IsStock ? "STOCK SPEC" : "CUSTOM BUILD";
        _droneTagLabel.AddThemeColorOverride(
            "font_color",
            activePreset.IsStock ? BmwMotorsportStyle.MBlueDark : BmwMotorsportStyle.SemanticWarning);

        _twrValue!.Text = string.Create(CultureInfo.InvariantCulture, $"{activePreset.ThrustToWeightRatio:0.0}:1");
        _weightValue!.Text = string.Create(CultureInfo.InvariantCulture, $"{(activePreset.EffectiveMassKg * 1000f):0}G");
        _tiltValue!.Text = string.Create(CultureInfo.InvariantCulture, $"{activePreset.CameraUptiltDeg:0}°");

        BmwMotorsportStyle.ApplyChipSelectedStyle(_bandoMapChip!, activeMap == MapId.BandoFactory);
        BmwMotorsportStyle.ApplyChipSelectedStyle(_stadiumMapChip!, activeMap == MapId.StadiumArena);

        BmwMotorsportStyle.ApplyChipSelectedStyle(_goldenTodChip!, activeTimeOfDay == TimeOfDayPreset.GoldenHour);
        BmwMotorsportStyle.ApplyChipSelectedStyle(_overcastTodChip!, activeTimeOfDay == TimeOfDayPreset.OvercastWet);
        BmwMotorsportStyle.ApplyChipSelectedStyle(_nightTodChip!, activeTimeOfDay == TimeOfDayPreset.NightNeon);

        _freeFlightBtn!.Text = activeMap == MapId.StadiumArena
            ? "FREE FLIGHT (STADIUM ARENA)"
            : "FREE FLIGHT (BANDO FACTORY)";

        string ctrlPrefix = usingKbm ? "INPUT: KEYBOARD + MOUSE" : $"INPUT: {controllerName.ToUpperInvariant()}";
        _controllerBarLabel!.Text = ctrlPrefix;

        string racePbStr = threeLapPb is not null ? OsdFormatter.FormatTimerMmSsCc(threeLapPb.BestTimeSec) : "--:--.--";
        string hotlapPbStr = hotlapPb is not null ? OsdFormatter.FormatTimerMmSsCc(hotlapPb.BestTimeSec) : "--:--.--";
        _pbBarLabel!.Text = $"PB 3-LAP: {racePbStr}   |   PB HOTLAP: {hotlapPbStr}";
    }

    private void EnsureBuilt()
    {
        if (_built)
        {
            return;
        }

        _built = true;
        Name = "MainMenu";
        ProcessMode = ProcessModeEnum.Always;
        BmwMotorsportStyle.SetFullRect(this);
        Theme = BmwMotorsportStyle.GetTheme();

        // Subtle left-side dark column backing so live 3D drone shines on the right
        var leftBackdrop = new PanelContainer
        {
            AnchorLeft = 0f,
            AnchorTop = 0f,
            AnchorRight = 0f,
            AnchorBottom = 1f,
            OffsetLeft = 0f,
            OffsetTop = 0f,
            OffsetRight = 445f,
            OffsetBottom = -38f,
        };
        leftBackdrop.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.MenuSideScrim, BmwMotorsportStyle.BorderStrong, 1, 22, 16));
        AddChild(leftBackdrop);

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        leftBackdrop.AddChild(scroll);

        var rootCol = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        rootCol.AddThemeConstantOverride("separation", 10);
        scroll.AddChild(rootCol);

        // Brand Wordmark + BMW M Tricolor Stripe
        var brandBox = new VBoxContainer();
        brandBox.AddThemeConstantOverride("separation", 3);
        rootCol.AddChild(brandBox);

        var title = BmwMotorsportStyle.CreateHeadingLabel("HOLY FPV", 34, BmwMotorsportStyle.InkWhite);
        brandBox.AddChild(title);

        brandBox.AddChild(BmwMotorsportStyle.CreateTricolorStripe(4f));

        var subtitle = BmwMotorsportStyle.CreateHeadingLabel("FREESTYLE & RACING SIMULATOR", 11, BmwMotorsportStyle.BodyText);
        brandBox.AddChild(subtitle);

        // Map & Time-of-Day Selector Card
        var envCard = new PanelContainer();
        envCard.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceCard, BmwMotorsportStyle.BorderHairline, 1, 12, 10));
        rootCol.AddChild(envCard);

        var envCol = new VBoxContainer();
        envCol.AddThemeConstantOverride("separation", 6);
        envCard.AddChild(envCol);

        envCol.AddChild(BmwMotorsportStyle.CreateHeadingLabel("MAP ARENA", 10, BmwMotorsportStyle.MutedText));
        var mapRow = new HBoxContainer();
        mapRow.AddThemeConstantOverride("separation", 6);
        envCol.AddChild(mapRow);

        _bandoMapChip = BmwMotorsportStyle.CreateSelectableChip("BANDO FACTORY", true, () => MapSelected?.Invoke(MapId.BandoFactory), 30f);
        _stadiumMapChip = BmwMotorsportStyle.CreateSelectableChip("STADIUM ARENA", false, () => MapSelected?.Invoke(MapId.StadiumArena), 30f);
        _bandoMapChip.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _stadiumMapChip.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        mapRow.AddChild(_bandoMapChip);
        mapRow.AddChild(_stadiumMapChip);

        envCol.AddChild(BmwMotorsportStyle.CreateHeadingLabel("TIME OF DAY", 10, BmwMotorsportStyle.MutedText));
        var todRow = new HBoxContainer();
        todRow.AddThemeConstantOverride("separation", 6);
        envCol.AddChild(todRow);

        _goldenTodChip = BmwMotorsportStyle.CreateSelectableChip("GOLDEN", true, () => TimeOfDaySelected?.Invoke(TimeOfDayPreset.GoldenHour), 28f);
        _overcastTodChip = BmwMotorsportStyle.CreateSelectableChip("OVERCAST", false, () => TimeOfDaySelected?.Invoke(TimeOfDayPreset.OvercastWet), 28f);
        _nightTodChip = BmwMotorsportStyle.CreateSelectableChip("NIGHT NEON", false, () => TimeOfDaySelected?.Invoke(TimeOfDayPreset.NightNeon), 28f);
        _goldenTodChip.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _overcastTodChip.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _nightTodChip.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        todRow.AddChild(_goldenTodChip);
        todRow.AddChild(_overcastTodChip);
        todRow.AddChild(_nightTodChip);

        // Active Drone Selector Card
        var droneCard = new PanelContainer();
        droneCard.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceCard, BmwMotorsportStyle.BorderHairline, 1, 14, 12));
        rootCol.AddChild(droneCard);

        var droneCol = new VBoxContainer();
        droneCol.AddThemeConstantOverride("separation", 10);
        droneCard.AddChild(droneCol);

        var droneHeaderRow = new HBoxContainer();
        droneHeaderRow.AddThemeConstantOverride("separation", 8);
        droneCol.AddChild(droneHeaderRow);

        var prevBtn = BmwMotorsportStyle.CreateSecondaryButton("<", () => DroneCycleRequested?.Invoke(-1), 32f);
        prevBtn.CustomMinimumSize = new Vector2(36f, 32f);
        droneHeaderRow.AddChild(prevBtn);

        var droneTitleBox = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            Alignment = BoxContainer.AlignmentMode.Center,
        };
        droneTitleBox.AddThemeConstantOverride("separation", 1);
        droneHeaderRow.AddChild(droneTitleBox);

        _droneNameLabel = BmwMotorsportStyle.CreateHeadingLabel("5\" FREESTYLE 6S", 15, BmwMotorsportStyle.InkWhite);
        _droneNameLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _droneTagLabel = BmwMotorsportStyle.CreateHeadingLabel("STOCK SPEC", 10, BmwMotorsportStyle.MBlueDark);
        _droneTagLabel.HorizontalAlignment = HorizontalAlignment.Center;
        droneTitleBox.AddChild(_droneNameLabel);
        droneTitleBox.AddChild(_droneTagLabel);

        var nextBtn = BmwMotorsportStyle.CreateSecondaryButton(">", () => DroneCycleRequested?.Invoke(1), 32f);
        nextBtn.CustomMinimumSize = new Vector2(36f, 32f);
        droneHeaderRow.AddChild(nextBtn);

        var specsRow = new HBoxContainer();
        specsRow.AddThemeConstantOverride("separation", 8);
        droneCol.AddChild(specsRow);

        specsRow.AddChild(BmwMotorsportStyle.CreateSpecCell("TWR", out _twrValue));
        specsRow.AddChild(BmwMotorsportStyle.CreateSpecCell("WEIGHT", out _weightValue));
        specsRow.AddChild(BmwMotorsportStyle.CreateSpecCell("TILT", out _tiltValue));

        // Primary Mode Launch Actions
        var actionsCol = new VBoxContainer();
        actionsCol.AddThemeConstantOverride("separation", 6);
        rootCol.AddChild(actionsCol);

        _freeFlightBtn = BmwMotorsportStyle.CreatePrimaryButton("FREE FLIGHT (BANDO FACTORY)", () => FreeFlightRequested?.Invoke(), 38f);
        actionsCol.AddChild(_freeFlightBtn);
        actionsCol.AddChild(BmwMotorsportStyle.CreatePrimaryButton("TIME TRIAL — 3 LAP RACE", () => ThreeLapRaceRequested?.Invoke(), 36f));
        actionsCol.AddChild(BmwMotorsportStyle.CreatePrimaryButton("TIME TRIAL — HOTLAP", () => HotlapRequested?.Invoke(), 36f));

        Button builderBtn = BmwMotorsportStyle.CreatePrimaryButton("STADIUM TRACK BUILDER", () => TrackBuilderRequested?.Invoke(), 38f);
        builderBtn.AddThemeStyleboxOverride("normal", BmwMotorsportStyle.CreateAccentLeftBox(BmwMotorsportStyle.SurfaceElevated, BmwMotorsportStyle.MBlueDark, 16, 8));
        actionsCol.AddChild(builderBtn);

        actionsCol.AddChild(new HSeparator());

        actionsCol.AddChild(BmwMotorsportStyle.CreateSecondaryButton("GARAGE & BETAFLIGHT TUNING", () => TuningRequested?.Invoke(), 34f, HorizontalAlignment.Left));
        actionsCol.AddChild(BmwMotorsportStyle.CreateSecondaryButton("CONTROLLER CALIBRATION", () => CalibrationRequested?.Invoke(), 34f, HorizontalAlignment.Left));
        actionsCol.AddChild(BmwMotorsportStyle.CreateSecondaryButton("GRAPHICS & AUDIO SETTINGS", () => SettingsRequested?.Invoke(), 34f, HorizontalAlignment.Left));
        actionsCol.AddChild(BmwMotorsportStyle.CreateDangerButton("QUIT", () => QuitRequested?.Invoke(), 32f));

        // Bottom Telemetry Strip
        var bottomBar = new PanelContainer
        {
            AnchorLeft = 0f,
            AnchorTop = 1f,
            AnchorRight = 1f,
            AnchorBottom = 1f,
            OffsetLeft = 0f,
            OffsetTop = -38f,
            OffsetRight = 0f,
            OffsetBottom = 0f,
        };
        bottomBar.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceSoft, BmwMotorsportStyle.BorderHairline, 1, 20, 8));
        AddChild(bottomBar);

        var bottomRow = new HBoxContainer();
        bottomBar.AddChild(bottomRow);

        _controllerBarLabel = BmwMotorsportStyle.CreateMonoLabel("INPUT: KEYBOARD + MOUSE", 12, BmwMotorsportStyle.BodyText);
        _controllerBarLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        bottomRow.AddChild(_controllerBarLabel);

        _pbBarLabel = BmwMotorsportStyle.CreateMonoLabel("PB 3-LAP: --:--.--   |   PB HOTLAP: --:--.--", 12, BmwMotorsportStyle.InkWhite, HorizontalAlignment.Right);
        bottomRow.AddChild(_pbBarLabel);
    }
}
