using System;
using System.Collections.Generic;
using Godot;
using HolyFpv.Core.Physics;

namespace HolyFpv.Godot.UI;

/// <summary>
/// Spacious BMW M Motorsport paused flight modal overlay over the frozen 3D viewport,
/// including 1-click mid-flight Flight Mode and Airmode controls.
/// </summary>
public partial class PauseMenu : Control
{
    public event Action? ResumeRequested;
    public event Action? ResetRequested;
    public event Action? ToggleGatesRequested;
    public event Action? TrackBuilderRequested;
    public event Action? TuningRequested;
    public event Action? CalibrationRequested;
    public event Action? SettingsRequested;
    public event Action? MainMenuRequested;
    public event Action<FlightMode>? FlightModeSelected;
    public event Action<bool>? AirmodeToggled;

    private static readonly (FlightMode Mode, string Tag)[] QuickModeButtons =
    [
        (FlightMode.Acro, "ACRO"),
        (FlightMode.AcroTrainer, "TRNR"),
        (FlightMode.Horizon, "HRZN"),
        (FlightMode.Angle, "ANGL"),
        (FlightMode.Inverted3D, "3D"),
    ];

    private readonly List<(FlightMode Mode, Button Btn)> _flightModeButtons = new();

    private Label? _modeSubtitle;
    private Button? _airmodeBtn;
    private Button? _resetBtn;
    private Button? _toggleGatesBtn;
    private Button? _trackBuilderBtn;
    private FlightMode _activeFlightMode = FlightMode.Acro;
    private bool _airmodeEnabled = true;
    private bool _built;

    public override void _Ready()
    {
        EnsureBuilt();
    }

    public void ConfigureContext(bool isTimeTrial, string modeSubtitle, bool gatesVisible, bool showTrackBuilderButton = false)
    {
        EnsureBuilt();
        _modeSubtitle!.Text = modeSubtitle.ToUpperInvariant();
        _resetBtn!.Text = isTimeTrial ? "RESTART TIME TRIAL (R)" : "RESET TO SPAWN (R)";
        _toggleGatesBtn!.Visible = !isTimeTrial;
        _toggleGatesBtn.Text = gatesVisible ? "HIDE RACE GATES (G)" : "SHOW RACE GATES (G)";
        _trackBuilderBtn!.Visible = showTrackBuilderButton;
    }

    public void SetActiveFlightMode(FlightMode mode, bool airmodeEnabled)
    {
        EnsureBuilt();
        _activeFlightMode = mode;
        _airmodeEnabled = airmodeEnabled;
        SyncFlightModeControls();
    }

    private void SyncFlightModeControls()
    {
        foreach ((FlightMode mode, Button btn) in _flightModeButtons)
        {
            BmwMotorsportStyle.ApplyChipSelectedStyle(btn, mode == _activeFlightMode);
        }

        if (_airmodeBtn is not null)
        {
            _airmodeBtn.Text = _airmodeEnabled ? "AIRMODE: ON" : "AIRMODE: OFF";
            BmwMotorsportStyle.ApplyChipSelectedStyle(_airmodeBtn, _airmodeEnabled);
        }
    }

    private void EnsureBuilt()
    {
        if (_built)
        {
            return;
        }

        _built = true;
        Name = "PauseMenu";
        ProcessMode = ProcessModeEnum.Always;
        BmwMotorsportStyle.SetFullRect(this);
        Theme = BmwMotorsportStyle.GetTheme();

        AddChild(BmwMotorsportStyle.CreateScrimOverlay());

        var center = new CenterContainer();
        BmwMotorsportStyle.SetFullRect(center);
        AddChild(center);

        var cardWrapper = new VBoxContainer
        {
            CustomMinimumSize = new Vector2(500f, 0f),
        };
        cardWrapper.AddThemeConstantOverride("separation", 0);
        center.AddChild(cardWrapper);

        cardWrapper.AddChild(BmwMotorsportStyle.CreateTricolorStripe(4f));

        var card = new PanelContainer();
        card.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceCard, BmwMotorsportStyle.BorderHairline, 1, 26, 22));
        cardWrapper.AddChild(card);

        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 10);
        card.AddChild(col);

        var headerBox = new VBoxContainer();
        headerBox.AddThemeConstantOverride("separation", 3);
        col.AddChild(headerBox);

        headerBox.AddChild(BmwMotorsportStyle.CreateHeadingLabel("FLIGHT PAUSED", 24, BmwMotorsportStyle.InkWhite));
        _modeSubtitle = BmwMotorsportStyle.CreateHeadingLabel("FREESTYLE — BANDO MEGA-FACTORY", 12, BmwMotorsportStyle.BodyText);
        headerBox.AddChild(_modeSubtitle);

        col.AddChild(new HSeparator());

        // Quick Mid-Flight Flight Mode & Airmode Bar
        var quickModePanel = new PanelContainer();
        quickModePanel.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceSoft, BmwMotorsportStyle.BorderStrong, 1, 12, 10));
        col.AddChild(quickModePanel);

        var quickModeCol = new VBoxContainer();
        quickModeCol.AddThemeConstantOverride("separation", 8);
        quickModePanel.AddChild(quickModeCol);

        var quickModeHeader = new HBoxContainer();
        quickModeHeader.AddThemeConstantOverride("separation", 8);
        quickModeCol.AddChild(quickModeHeader);

        var quickModeLabel = BmwMotorsportStyle.CreateHeadingLabel("FLIGHT MODE", 11, BmwMotorsportStyle.BodyText);
        quickModeLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        quickModeHeader.AddChild(quickModeLabel);

        _airmodeBtn = BmwMotorsportStyle.CreateSelectableChip(
            "AIRMODE: ON",
            _airmodeEnabled,
            () =>
            {
                _airmodeEnabled = !_airmodeEnabled;
                SyncFlightModeControls();
                AirmodeToggled?.Invoke(_airmodeEnabled);
            },
            28f);
        _airmodeBtn.CustomMinimumSize = new Vector2(126f, 28f);
        _airmodeBtn.AddThemeFontSizeOverride("font_size", 11);
        quickModeHeader.AddChild(_airmodeBtn);

        var modePillRow = new HBoxContainer();
        modePillRow.AddThemeConstantOverride("separation", 6);
        quickModeCol.AddChild(modePillRow);

        foreach ((FlightMode mode, string tag) in QuickModeButtons)
        {
            FlightMode captured = mode;
            Button pill = BmwMotorsportStyle.CreateSelectableChip(
                tag,
                mode == _activeFlightMode,
                () =>
                {
                    _activeFlightMode = captured;
                    SyncFlightModeControls();
                    FlightModeSelected?.Invoke(captured);
                },
                32f);
            pill.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            pill.AddThemeFontSizeOverride("font_size", 12);
            _flightModeButtons.Add((mode, pill));
            modePillRow.AddChild(pill);
        }

        Button resumeBtn = BmwMotorsportStyle.CreatePrimaryButton("RESUME FLIGHT (ESC)", () => ResumeRequested?.Invoke(), 44f);
        resumeBtn.AddThemeFontSizeOverride("font_size", 15);
        col.AddChild(resumeBtn);

        _resetBtn = CreatePauseButton("RESET TO SPAWN (R)", () => ResetRequested?.Invoke());
        col.AddChild(_resetBtn);

        _toggleGatesBtn = CreatePauseButton("HIDE RACE GATES (G)", () => ToggleGatesRequested?.Invoke());
        col.AddChild(_toggleGatesBtn);

        _trackBuilderBtn = BmwMotorsportStyle.CreatePrimaryButton("RETURN TO TRACK BUILDER", () => TrackBuilderRequested?.Invoke(), 40f);
        _trackBuilderBtn.AddThemeFontSizeOverride("font_size", 14);
        _trackBuilderBtn.AddThemeStyleboxOverride("normal", BmwMotorsportStyle.CreateAccentLeftBox(BmwMotorsportStyle.SurfaceElevated, BmwMotorsportStyle.MBlueDark, 16, 10));
        _trackBuilderBtn.Visible = false;
        col.AddChild(_trackBuilderBtn);

        col.AddChild(new HSeparator());

        col.AddChild(CreatePauseButton("GARAGE & TUNING", () => TuningRequested?.Invoke()));
        col.AddChild(CreatePauseButton("CONTROLLER CALIBRATION", () => CalibrationRequested?.Invoke()));
        col.AddChild(CreatePauseButton("SETTINGS", () => SettingsRequested?.Invoke()));

        col.AddChild(new HSeparator());

        Button menuBtn = BmwMotorsportStyle.CreateDangerButton("MAIN MENU", () => MainMenuRequested?.Invoke(), 40f);
        menuBtn.AddThemeFontSizeOverride("font_size", 14);
        col.AddChild(menuBtn);

        SyncFlightModeControls();
    }

    private static Button CreatePauseButton(string label, Action onPressed)
    {
        Button btn = BmwMotorsportStyle.CreateSecondaryButton(label, onPressed, 38f, HorizontalAlignment.Left);
        btn.AddThemeFontSizeOverride("font_size", 14);
        return btn;
    }
}
