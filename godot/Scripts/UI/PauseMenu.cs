using System;
using Godot;

namespace HolyFpv.Godot.UI;

/// <summary>
/// Spacious BMW M Motorsport paused flight modal overlay over the frozen 3D viewport.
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

    private Label? _modeSubtitle;
    private Button? _resetBtn;
    private Button? _toggleGatesBtn;
    private Button? _trackBuilderBtn;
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
            CustomMinimumSize = new Vector2(460f, 0f),
        };
        cardWrapper.AddThemeConstantOverride("separation", 0);
        center.AddChild(cardWrapper);

        cardWrapper.AddChild(BmwMotorsportStyle.CreateTricolorStripe(4f));

        var card = new PanelContainer();
        card.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceCard, BmwMotorsportStyle.BorderHairline, 1, 28, 26));
        cardWrapper.AddChild(card);

        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 12);
        card.AddChild(col);

        var headerBox = new VBoxContainer();
        headerBox.AddThemeConstantOverride("separation", 4);
        col.AddChild(headerBox);

        headerBox.AddChild(BmwMotorsportStyle.CreateHeadingLabel("FLIGHT PAUSED", 26, BmwMotorsportStyle.InkWhite));
        _modeSubtitle = BmwMotorsportStyle.CreateHeadingLabel("FREESTYLE — BANDO MEGA-FACTORY", 13, BmwMotorsportStyle.BodyText);
        headerBox.AddChild(_modeSubtitle);

        col.AddChild(new HSeparator());

        Button resumeBtn = BmwMotorsportStyle.CreatePrimaryButton("RESUME FLIGHT (ESC)", () => ResumeRequested?.Invoke(), 48f);
        resumeBtn.AddThemeFontSizeOverride("font_size", 15);
        col.AddChild(resumeBtn);

        _resetBtn = CreatePauseButton("RESET TO SPAWN (R)", () => ResetRequested?.Invoke());
        col.AddChild(_resetBtn);

        _toggleGatesBtn = CreatePauseButton("HIDE RACE GATES (G)", () => ToggleGatesRequested?.Invoke());
        col.AddChild(_toggleGatesBtn);

        _trackBuilderBtn = BmwMotorsportStyle.CreatePrimaryButton("RETURN TO TRACK BUILDER", () => TrackBuilderRequested?.Invoke(), 42f);
        _trackBuilderBtn.AddThemeFontSizeOverride("font_size", 14);
        _trackBuilderBtn.AddThemeStyleboxOverride("normal", BmwMotorsportStyle.CreateAccentLeftBox(BmwMotorsportStyle.SurfaceElevated, BmwMotorsportStyle.MBlueDark, 16, 10));
        _trackBuilderBtn.Visible = false;
        col.AddChild(_trackBuilderBtn);

        col.AddChild(new HSeparator());

        col.AddChild(CreatePauseButton("GARAGE & TUNING", () => TuningRequested?.Invoke()));
        col.AddChild(CreatePauseButton("CONTROLLER CALIBRATION", () => CalibrationRequested?.Invoke()));
        col.AddChild(CreatePauseButton("SETTINGS", () => SettingsRequested?.Invoke()));

        col.AddChild(new HSeparator());

        Button menuBtn = BmwMotorsportStyle.CreateDangerButton("MAIN MENU", () => MainMenuRequested?.Invoke(), 42f);
        menuBtn.AddThemeFontSizeOverride("font_size", 14);
        col.AddChild(menuBtn);
    }

    private static Button CreatePauseButton(string label, Action onPressed)
    {
        Button btn = BmwMotorsportStyle.CreateSecondaryButton(label, onPressed, 42f, HorizontalAlignment.Left);
        btn.AddThemeFontSizeOverride("font_size", 14);
        return btn;
    }
}
