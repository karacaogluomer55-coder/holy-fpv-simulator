using System;
using System.Globalization;
using Godot;
using HolyFpv.Core.Presets;
using HolyFpv.Core.Race;
using HolyFpv.Core.UI;
using HolyFpv.Godot.Maps;

namespace HolyFpv.Godot.UI;

/// <summary>
/// Restored calm, spacious BMW M Motorsport main menu overlaid over the live 3D orbiting launchpad.
/// Shows only the brand identity, compact 1-line active quad pill, 5 clean primary actions, and slim bottom status bar.
/// </summary>
public partial class MainMenu : Control
{
    public event Action? PlaySetupRequested;
    public event Action? TrackBuilderRequested;
    public event Action? TuningRequested;
    public event Action? SettingsRequested;
    public event Action? QuitRequested;

    private Label? _activeQuadPillLabel;
    private Label? _activeQuadSpecsLabel;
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
        _ = activeTimeOfDay;
        EnsureBuilt();

        string customBadge = activePreset.IsStock ? string.Empty : "  [CUSTOM]";
        _activeQuadPillLabel!.Text = $"ACTIVE QUAD  ·  {activePreset.Name.ToUpperInvariant()}{customBadge}";
        _activeQuadSpecsLabel!.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"{(activePreset.EffectiveMassKg * 1000f):0}G  ·  {activePreset.CellCount}S {activePreset.BatteryCapacityMah:0}mAh  ·  {activePreset.MotorKv:0}KV  ·  {activePreset.ThrustToWeightRatio:0.1}:1 TWR");

        string ctrlPrefix = usingKbm ? "INPUT: KEYBOARD + MOUSE" : $"INPUT: {controllerName.ToUpperInvariant()}";
        _controllerBarLabel!.Text = ctrlPrefix;

        string mapLabel = activeMap == MapId.StadiumArena ? "STADIUM ARENA" : "BANDO MEGA-FACTORY";
        string racePbStr = threeLapPb is not null ? OsdFormatter.FormatTimerMmSsCc(threeLapPb.BestTimeSec) : "--:--.--";
        string hotlapPbStr = hotlapPb is not null ? OsdFormatter.FormatTimerMmSsCc(hotlapPb.BestTimeSec) : "--:--.--";
        _pbBarLabel!.Text = $"{mapLabel}   ·   PB 3-LAP: {racePbStr}   ·   HOTLAP: {hotlapPbStr}";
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

        // Calm left-anchored dark motorsport column letting the live 3D drone shine on the right
        var leftBackdrop = new PanelContainer
        {
            AnchorLeft = 0f,
            AnchorTop = 0f,
            AnchorRight = 0f,
            AnchorBottom = 1f,
            OffsetLeft = 0f,
            OffsetTop = 0f,
            OffsetRight = 450f,
            OffsetBottom = -42f,
        };
        leftBackdrop.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.MenuSideScrim, BmwMotorsportStyle.BorderStrong, 1, 34, 30));
        AddChild(leftBackdrop);

        var centerWrap = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            Alignment = BoxContainer.AlignmentMode.Center,
        };
        centerWrap.AddThemeConstantOverride("separation", 0);
        leftBackdrop.AddChild(centerWrap);

        var rootCol = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        rootCol.AddThemeConstantOverride("separation", 22);
        centerWrap.AddChild(rootCol);

        // Brand Wordmark (44px) + 4px BMW M Tricolor Stripe + Subtitle
        var brandBox = new VBoxContainer();
        brandBox.AddThemeConstantOverride("separation", 8);
        rootCol.AddChild(brandBox);

        var title = BmwMotorsportStyle.CreateHeadingLabel("HOLY FPV", 44, BmwMotorsportStyle.InkWhite);
        brandBox.AddChild(title);

        brandBox.AddChild(BmwMotorsportStyle.CreateTricolorStripe(4f));

        var subtitle = BmwMotorsportStyle.CreateHeadingLabel("FPV FREESTYLE & RACING SIMULATOR", 12, BmwMotorsportStyle.BodyText);
        brandBox.AddChild(subtitle);

        // Compact 2-line active quad telemetry pill
        var quadPill = new PanelContainer();
        quadPill.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateAccentLeftBox(BmwMotorsportStyle.SurfaceSoft, BmwMotorsportStyle.MBlueLight, 14, 9));
        rootCol.AddChild(quadPill);

        var quadPillCol = new VBoxContainer();
        quadPillCol.AddThemeConstantOverride("separation", 3);
        quadPill.AddChild(quadPillCol);

        _activeQuadPillLabel = BmwMotorsportStyle.CreateHeadingLabel(
            "ACTIVE QUAD  ·  5\" FREESTYLE 6S",
            12,
            BmwMotorsportStyle.InkWhite);
        _activeQuadPillLabel.ClipText = true;
        quadPillCol.AddChild(_activeQuadPillLabel);

        _activeQuadSpecsLabel = BmwMotorsportStyle.CreateMonoLabel(
            "650G  ·  6S 1300mAh  ·  1950KV  ·  7.2:1 TWR",
            11,
            BmwMotorsportStyle.BodyText);
        _activeQuadSpecsLabel.ClipText = true;
        quadPillCol.AddChild(_activeQuadSpecsLabel);

        // 5 Spacious, High-Contrast Primary Navigation Buttons (52px tall, 16px label, 12px spacing)
        var actionsCol = new VBoxContainer();
        actionsCol.AddThemeConstantOverride("separation", 12);
        rootCol.AddChild(actionsCol);

        Button flyBtn = CreateMenuButton("FLY", () => PlaySetupRequested?.Invoke(), isPrimaryHero: true);
        actionsCol.AddChild(flyBtn);

        actionsCol.AddChild(CreateMenuButton("STADIUM TRACK BUILDER", () => TrackBuilderRequested?.Invoke()));
        actionsCol.AddChild(CreateMenuButton("GARAGE & WORKBENCH", () => TuningRequested?.Invoke()));
        actionsCol.AddChild(CreateMenuButton("SETTINGS", () => SettingsRequested?.Invoke()));
        actionsCol.AddChild(CreateMenuButton("QUIT", () => QuitRequested?.Invoke(), isDanger: true));

        // Slim Bottom Status Strip
        var bottomBar = new PanelContainer
        {
            AnchorLeft = 0f,
            AnchorTop = 1f,
            AnchorRight = 1f,
            AnchorBottom = 1f,
            OffsetLeft = 0f,
            OffsetTop = -42f,
            OffsetRight = 0f,
            OffsetBottom = 0f,
        };
        bottomBar.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceSoft, BmwMotorsportStyle.BorderHairline, 1, 24, 10));
        AddChild(bottomBar);

        var bottomRow = new HBoxContainer();
        bottomRow.AddThemeConstantOverride("separation", 16);
        bottomBar.AddChild(bottomRow);

        _controllerBarLabel = BmwMotorsportStyle.CreateMonoLabel("INPUT: KEYBOARD + MOUSE", 12, BmwMotorsportStyle.BodyText);
        _controllerBarLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        bottomRow.AddChild(_controllerBarLabel);

        _pbBarLabel = BmwMotorsportStyle.CreateMonoLabel(
            "BANDO MEGA-FACTORY   ·   PB 3-LAP: --:--.--   ·   HOTLAP: --:--.--",
            12,
            BmwMotorsportStyle.InkWhite,
            HorizontalAlignment.Right);
        bottomRow.AddChild(_pbBarLabel);
    }

    private static Button CreateMenuButton(string label, Action onPressed, bool isPrimaryHero = false, bool isDanger = false)
    {
        var btn = new Button
        {
            Text = label.ToUpperInvariant(),
            CustomMinimumSize = new Vector2(0f, 52f),
            FocusMode = FocusModeEnum.All,
            Alignment = HorizontalAlignment.Left,
        };
        btn.AddThemeFontOverride("font", BmwMotorsportStyle.GetUiBoldFont());
        btn.AddThemeFontSizeOverride("font_size", 16);

        if (isPrimaryHero)
        {
            var normal = BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceElevated, BmwMotorsportStyle.InkWhite, 1, 20, 12);
            normal.BorderWidthLeft = 4;
            normal.BorderColor = BmwMotorsportStyle.InkWhite;

            var hover = BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceHover, BmwMotorsportStyle.MBlueDark, 1, 20, 12);
            hover.BorderWidthLeft = 4;

            var pressed = BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfacePressed, BmwMotorsportStyle.MRed, 1, 20, 12);
            pressed.BorderWidthLeft = 4;

            btn.AddThemeStyleboxOverride("normal", normal);
            btn.AddThemeStyleboxOverride("hover", hover);
            btn.AddThemeStyleboxOverride("focus", hover);
            btn.AddThemeStyleboxOverride("pressed", pressed);
            btn.AddThemeColorOverride("font_color", BmwMotorsportStyle.InkWhite);
        }
        else if (isDanger)
        {
            btn.AddThemeStyleboxOverride("normal", BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceCard, BmwMotorsportStyle.BorderHairline, 1, 20, 12));
            btn.AddThemeStyleboxOverride("hover", BmwMotorsportStyle.CreateAccentLeftBox(new Color(0.24f, 0.08f, 0.08f), BmwMotorsportStyle.SemanticDanger, 18, 12));
            btn.AddThemeStyleboxOverride("focus", BmwMotorsportStyle.CreateAccentLeftBox(new Color(0.24f, 0.08f, 0.08f), BmwMotorsportStyle.SemanticDanger, 18, 12));
            btn.AddThemeStyleboxOverride("pressed", BmwMotorsportStyle.CreateAccentLeftBox(BmwMotorsportStyle.SurfacePressed, BmwMotorsportStyle.SemanticDanger, 18, 12));
            btn.AddThemeColorOverride("font_color", BmwMotorsportStyle.BodyText);
            btn.AddThemeColorOverride("font_hover_color", BmwMotorsportStyle.InkWhite);
        }
        else
        {
            btn.AddThemeStyleboxOverride("normal", BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceCard, BmwMotorsportStyle.BorderHairline, 1, 20, 12));
            btn.AddThemeStyleboxOverride("hover", BmwMotorsportStyle.CreateAccentLeftBox(BmwMotorsportStyle.SurfaceHover, BmwMotorsportStyle.MBlueDark, 18, 12));
            btn.AddThemeStyleboxOverride("focus", BmwMotorsportStyle.CreateAccentLeftBox(BmwMotorsportStyle.SurfaceHover, BmwMotorsportStyle.InkWhite, 18, 12));
            btn.AddThemeStyleboxOverride("pressed", BmwMotorsportStyle.CreateAccentLeftBox(BmwMotorsportStyle.SurfacePressed, BmwMotorsportStyle.InkWhite, 18, 12));
            btn.AddThemeColorOverride("font_color", BmwMotorsportStyle.InkWhite);
        }

        btn.Pressed += onPressed;
        return btn;
    }
}
