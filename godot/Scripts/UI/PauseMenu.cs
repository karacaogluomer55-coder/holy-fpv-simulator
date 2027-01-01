using System;
using Godot;

namespace HolyFpv.Godot.UI;

/// <summary>
/// Paused flight modal overlay with translucent dark scrim over frozen 3D viewport.
/// </summary>
public partial class PauseMenu : Control
{
    public event Action? ResumeRequested;
    public event Action? ResetRequested;
    public event Action? ToggleGatesRequested;
    public event Action? TuningRequested;
    public event Action? CalibrationRequested;
    public event Action? SettingsRequested;
    public event Action? MainMenuRequested;

    private Label? _modeSubtitle;
    private Button? _resetBtn;
    private Button? _toggleGatesBtn;
    private bool _built;

    public override void _Ready()
    {
        EnsureBuilt();
    }

    public void ConfigureContext(bool isTimeTrial, string modeSubtitle, bool gatesVisible)
    {
        EnsureBuilt();
        _modeSubtitle!.Text = modeSubtitle.ToUpperInvariant();
        _resetBtn!.Text = isTimeTrial ? "RESTART TIME TRIAL (R)" : "RESET TO SPAWN (R)";
        _toggleGatesBtn!.Visible = !isTimeTrial;
        _toggleGatesBtn.Text = gatesVisible ? "HIDE RACE GATES (G)" : "SHOW RACE GATES (G)";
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
        SetAnchorsPreset(LayoutPreset.FullRect);
        Theme = BmwMotorsportStyle.GetTheme();

        AddChild(BmwMotorsportStyle.CreateScrimOverlay());

        var center = new CenterContainer();
        center.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(center);

        var cardWrapper = new VBoxContainer
        {
            CustomMinimumSize = new Vector2(420f, 0f),
        };
        cardWrapper.AddThemeConstantOverride("separation", 0);
        center.AddChild(cardWrapper);

        cardWrapper.AddChild(BmwMotorsportStyle.CreateTricolorStripe(4f));

        var card = new PanelContainer();
        card.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceCard, BmwMotorsportStyle.BorderHairline, 1, 24, 22));
        cardWrapper.AddChild(card);

        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 10);
        card.AddChild(col);

        col.AddChild(BmwMotorsportStyle.CreateHeadingLabel("FLIGHT PAUSED", 24, BmwMotorsportStyle.InkWhite));
        _modeSubtitle = BmwMotorsportStyle.CreateHeadingLabel("FREESTYLE — BANDO FACTORY", 11, BmwMotorsportStyle.BodyText);
        col.AddChild(_modeSubtitle);
        col.AddChild(new HSeparator());

        col.AddChild(BmwMotorsportStyle.CreatePrimaryButton("RESUME FLIGHT (ESC)", () => ResumeRequested?.Invoke(), 42f));

        _resetBtn = BmwMotorsportStyle.CreateSecondaryButton("RESET TO SPAWN (R)", () => ResetRequested?.Invoke(), 38f, HorizontalAlignment.Left);
        col.AddChild(_resetBtn);

        _toggleGatesBtn = BmwMotorsportStyle.CreateSecondaryButton("HIDE RACE GATES (G)", () => ToggleGatesRequested?.Invoke(), 38f, HorizontalAlignment.Left);
        col.AddChild(_toggleGatesBtn);

        col.AddChild(new HSeparator());

        col.AddChild(BmwMotorsportStyle.CreateSecondaryButton("GARAGE & BETAFLIGHT TUNING", () => TuningRequested?.Invoke(), 38f, HorizontalAlignment.Left));
        col.AddChild(BmwMotorsportStyle.CreateSecondaryButton("CONTROLLER CALIBRATION", () => CalibrationRequested?.Invoke(), 38f, HorizontalAlignment.Left));
        col.AddChild(BmwMotorsportStyle.CreateSecondaryButton("GRAPHICS & AUDIO SETTINGS", () => SettingsRequested?.Invoke(), 38f, HorizontalAlignment.Left));

        col.AddChild(new HSeparator());

        col.AddChild(BmwMotorsportStyle.CreateDangerButton("MAIN MENU", () => MainMenuRequested?.Invoke(), 38f));
    }
}
