using System;
using System.Globalization;
using Godot;
using HolyFpv.Core.Presets;
using HolyFpv.Core.Race;
using HolyFpv.Core.UI;

namespace HolyFpv.Godot.UI;

/// <summary>
/// Left-anchored BMW M Motorsport main menu overlaid over the live 3D orbiting Bando launchpad.
/// </summary>
public partial class MainMenu : Control
{
    public event Action? FreeFlightRequested;
    public event Action? ThreeLapRaceRequested;
    public event Action? HotlapRequested;
    public event Action? TuningRequested;
    public event Action? CalibrationRequested;
    public event Action? SettingsRequested;
    public event Action? QuitRequested;
    public event Action<int>? DroneCycleRequested;

    private Label? _droneNameLabel;
    private Label? _droneTagLabel;
    private Label? _twrValue;
    private Label? _weightValue;
    private Label? _tiltValue;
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
        PersonalBestRecord? hotlapPb)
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
        SetAnchorsPreset(LayoutPreset.FullRect);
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
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.MenuSideScrim, BmwMotorsportStyle.BorderStrong, 1, 28, 24));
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
        rootCol.AddThemeConstantOverride("separation", 14);
        scroll.AddChild(rootCol);

        // Brand Wordmark + BMW M Tricolor Stripe
        var brandBox = new VBoxContainer();
        brandBox.AddThemeConstantOverride("separation", 4);
        rootCol.AddChild(brandBox);

        var title = BmwMotorsportStyle.CreateHeadingLabel("HOLY FPV", 38, BmwMotorsportStyle.InkWhite);
        brandBox.AddChild(title);

        brandBox.AddChild(BmwMotorsportStyle.CreateTricolorStripe(4f));

        var subtitle = BmwMotorsportStyle.CreateHeadingLabel("FREESTYLE & RACING SIMULATOR", 11, BmwMotorsportStyle.BodyText);
        brandBox.AddChild(subtitle);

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
        actionsCol.AddThemeConstantOverride("separation", 8);
        rootCol.AddChild(actionsCol);

        actionsCol.AddChild(BmwMotorsportStyle.CreatePrimaryButton("FREE FLIGHT (BANDO)", () => FreeFlightRequested?.Invoke(), 42f));
        actionsCol.AddChild(BmwMotorsportStyle.CreatePrimaryButton("TIME TRIAL — 3 LAP RACE", () => ThreeLapRaceRequested?.Invoke(), 40f));
        actionsCol.AddChild(BmwMotorsportStyle.CreatePrimaryButton("TIME TRIAL — HOTLAP", () => HotlapRequested?.Invoke(), 40f));

        actionsCol.AddChild(new HSeparator());

        actionsCol.AddChild(BmwMotorsportStyle.CreateSecondaryButton("GARAGE & BETAFLIGHT TUNING", () => TuningRequested?.Invoke(), 36f, HorizontalAlignment.Left));
        actionsCol.AddChild(BmwMotorsportStyle.CreateSecondaryButton("CONTROLLER CALIBRATION", () => CalibrationRequested?.Invoke(), 36f, HorizontalAlignment.Left));
        actionsCol.AddChild(BmwMotorsportStyle.CreateSecondaryButton("GRAPHICS & AUDIO SETTINGS", () => SettingsRequested?.Invoke(), 36f, HorizontalAlignment.Left));
        actionsCol.AddChild(BmwMotorsportStyle.CreateDangerButton("QUIT", () => QuitRequested?.Invoke(), 34f));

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
