using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using HolyFpv.Core.UI;

namespace HolyFpv.Godot.UI;

/// <summary>
/// Motorsport post-race finish summary showing total time, best lap, lap-by-lap splits,
/// PB/Unranked badge, ghost toggle, and restart/exit actions.
/// </summary>
public partial class RaceSummary : Control
{
    public event Action? RaceAgainRequested;
    public event Action? FreeFlightRequested;
    public event Action? MainMenuRequested;
    public event Action<bool>? GhostReplayToggled;

    private Label? _badgeLabel;
    private Label? _totalTimeValue;
    private Label? _bestLapValue;
    private Label? _droneValue;
    private VBoxContainer? _lapsContainer;
    private CheckButton? _ghostToggle;
    private bool _suppressGhostSignal;
    private bool _built;

    public override void _Ready()
    {
        EnsureBuilt();
    }

    public void Populate(
        string droneName,
        float totalTimeSec,
        float bestLapSec,
        IReadOnlyList<float> lapTimes,
        bool isNewPb,
        bool isRanked,
        bool ghostEnabled)
    {
        EnsureBuilt();

        _totalTimeValue!.Text = OsdFormatter.FormatTimerMmSsCc(totalTimeSec);
        _bestLapValue!.Text = OsdFormatter.FormatTimerMmSsCc(bestLapSec);
        _droneValue!.Text = droneName.ToUpperInvariant();

        if (!isRanked)
        {
            _badgeLabel!.Visible = true;
            _badgeLabel.Text = "UNRANKED — CUSTOM PHYSICS";
            _badgeLabel.AddThemeColorOverride("font_color", BmwMotorsportStyle.SemanticWarning);
        }
        else if (isNewPb)
        {
            _badgeLabel!.Visible = true;
            _badgeLabel.Text = "NEW PERSONAL BEST";
            _badgeLabel.AddThemeColorOverride("font_color", BmwMotorsportStyle.SemanticSuccess);
        }
        else
        {
            _badgeLabel!.Visible = false;
        }

        foreach (Node child in _lapsContainer!.GetChildren())
        {
            child.QueueFree();
        }

        for (int i = 0; i < lapTimes.Count; i++)
        {
            float lapSec = lapTimes[i];
            bool isBest = MathF.Abs(lapSec - bestLapSec) < 0.005f;

            var row = new HBoxContainer();
            var lapLabel = BmwMotorsportStyle.CreateMonoLabel(
                string.Create(CultureInfo.InvariantCulture, $"LAP {i + 1}"),
                13,
                BmwMotorsportStyle.BodyText);
            lapLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            row.AddChild(lapLabel);

            string suffix = isBest ? "  [BEST]" : string.Empty;
            var timeLabel = BmwMotorsportStyle.CreateMonoLabel(
                $"{OsdFormatter.FormatTimerMmSsCc(lapSec)}{suffix}",
                13,
                isBest ? BmwMotorsportStyle.SemanticSuccess : BmwMotorsportStyle.InkWhite,
                HorizontalAlignment.Right);
            row.AddChild(timeLabel);

            _lapsContainer.AddChild(row);
        }

        _suppressGhostSignal = true;
        _ghostToggle!.ButtonPressed = ghostEnabled;
        _suppressGhostSignal = false;
    }

    private void EnsureBuilt()
    {
        if (_built)
        {
            return;
        }

        _built = true;
        Name = "RaceSummary";
        ProcessMode = ProcessModeEnum.Always;
        SetAnchorsPreset(LayoutPreset.FullRect);
        Theme = BmwMotorsportStyle.GetTheme();

        AddChild(BmwMotorsportStyle.CreateScrimOverlay());

        var center = new CenterContainer();
        center.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(center);

        var wrapper = new VBoxContainer
        {
            CustomMinimumSize = new Vector2(540f, 0f),
        };
        wrapper.AddThemeConstantOverride("separation", 0);
        center.AddChild(wrapper);

        wrapper.AddChild(BmwMotorsportStyle.CreateTricolorStripe(4f));

        var card = new PanelContainer();
        card.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceCard, BmwMotorsportStyle.BorderHairline, 1, 26, 22));
        wrapper.AddChild(card);

        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 12);
        card.AddChild(col);

        var headerRow = new HBoxContainer();
        col.AddChild(headerRow);

        var title = BmwMotorsportStyle.CreateHeadingLabel("TIME TRIAL COMPLETE", 24, BmwMotorsportStyle.InkWhite);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        headerRow.AddChild(title);

        _badgeLabel = BmwMotorsportStyle.CreateHeadingLabel("NEW PERSONAL BEST", 12, BmwMotorsportStyle.SemanticSuccess);
        headerRow.AddChild(_badgeLabel);

        col.AddChild(new HSeparator());

        // Top 3 Spec Cells
        var statRow = new HBoxContainer();
        statRow.AddThemeConstantOverride("separation", 10);
        col.AddChild(statRow);

        statRow.AddChild(BmwMotorsportStyle.CreateSpecCell("TOTAL TIME", out _totalTimeValue));
        statRow.AddChild(BmwMotorsportStyle.CreateSpecCell("BEST LAP", out _bestLapValue));
        statRow.AddChild(BmwMotorsportStyle.CreateSpecCell("AIRFRAME", out _droneValue));

        // Lap-by-Lap breakdown box
        var lapsPanel = new PanelContainer();
        lapsPanel.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceSoft, BmwMotorsportStyle.BorderStrong, 1, 14, 10));
        col.AddChild(lapsPanel);

        var lapsOuter = new VBoxContainer();
        lapsOuter.AddThemeConstantOverride("separation", 6);
        lapsPanel.AddChild(lapsOuter);

        lapsOuter.AddChild(BmwMotorsportStyle.CreateHeadingLabel("LAP BREAKDOWN", 11, BmwMotorsportStyle.MutedText));

        _lapsContainer = new VBoxContainer();
        _lapsContainer.AddThemeConstantOverride("separation", 4);
        lapsOuter.AddChild(_lapsContainer);

        // Ghost Toggle
        _ghostToggle = new CheckButton
        {
            Text = "GHOST REPLAY ENABLED",
            ButtonPressed = true,
        };
        _ghostToggle.Toggled += pressed =>
        {
            if (!_suppressGhostSignal)
            {
                GhostReplayToggled?.Invoke(pressed);
            }
        };
        col.AddChild(_ghostToggle);

        col.AddChild(new HSeparator());

        // Action Buttons
        var btnRow = new HBoxContainer();
        btnRow.AddThemeConstantOverride("separation", 10);
        col.AddChild(btnRow);

        var raceAgainBtn = BmwMotorsportStyle.CreatePrimaryButton("RACE AGAIN (R)", () => RaceAgainRequested?.Invoke(), 40f);
        raceAgainBtn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        btnRow.AddChild(raceAgainBtn);

        var freeFlightBtn = BmwMotorsportStyle.CreateSecondaryButton("FREE FLIGHT", () => FreeFlightRequested?.Invoke(), 40f);
        freeFlightBtn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        btnRow.AddChild(freeFlightBtn);

        var mainMenuBtn = BmwMotorsportStyle.CreateSecondaryButton("MAIN MENU", () => MainMenuRequested?.Invoke(), 40f);
        mainMenuBtn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        btnRow.AddChild(mainMenuBtn);
    }
}
