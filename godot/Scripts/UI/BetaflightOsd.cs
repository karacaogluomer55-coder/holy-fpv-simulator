using System;
using System.Globalization;
using Godot;
using HolyFpv.Core.Input;
using HolyFpv.Core.Physics;
using HolyFpv.Core.Race;
using HolyFpv.Core.UI;
using HolyFpv.Core.Video;
using HolyFpv.Godot.Camera;
using HolyFpv.Godot.Simulation;

namespace HolyFpv.Godot.UI;

/// <summary>
/// Monospaced Betaflight-style FPV On-Screen Display rendered on CanvasLayer 5 (above FPV lens shader,
/// below menu overlays). Supports Full, Minimal, and Off verbosity modes (F1).
/// </summary>
public partial class BetaflightOsd : Control
{
    private ArtificialHorizonControl? _horizon;
    private StickOverlay? _stickOverlay;

    // Top-left
    private VBoxContainer? _topLeftBox;
    private Label? _modeAndPresetLabel;
    private Label? _cameraLabel;
    private Label? _perfLabel;

    // Top-center (Time Trial)
    private VBoxContainer? _raceHudBox;
    private Label? _raceGateLapLabel;
    private Label? _raceTimerLabel;
    private Label? _raceSplitLabel;
    private Label? _unrankedBadge;

    // Top-right
    private VBoxContainer? _topRightBox;
    private Label? _controllerLabel;
    private Label? _speedLabel;
    private Label? _altitudeLabel;

    // Center overlays
    private Label? _countdownLabel;
    private Label? _alertLabel;
    private Label? _toastLabel;

    // Bottom-left
    private VBoxContainer? _bottomLeftBox;
    private Label? _rssiLabel;
    private Label? _voltageLabel;
    private Label? _currentThrottleLabel;

    // Bottom-right
    private VBoxContainer? _bottomRightBox;
    private Label? _flightTimerLabel;
    private Label? _controlsHintLabel;

    private OsdVerbosity _verbosity = OsdVerbosity.Full;
    private float _toastRemainingSec;
    private float _goFlashRemainingSec;
    private RaceState _prevRaceState = RaceState.Idle;
    private float _smoothedFrameMs = 16.67f;
    private bool _built;

    public OsdVerbosity Verbosity
    {
        get => _verbosity;
        set
        {
            _verbosity = value;
            ApplyVerbosity();
        }
    }

    public override void _Ready()
    {
        EnsureBuilt();
    }

    public OsdVerbosity CycleVerbosity()
    {
        Verbosity = OsdFormatter.CycleVerbosity(_verbosity);
        return _verbosity;
    }

    public void ShowToast(string message, float durationSec = 1.8f)
    {
        EnsureBuilt();
        if (_toastLabel is null)
        {
            return;
        }

        _toastLabel.Text = message.ToUpperInvariant();
        _toastLabel.Visible = !string.IsNullOrWhiteSpace(message);
        _toastRemainingSec = MathF.Max(0.1f, durationSec);
    }

    public void ResetTransientState()
    {
        _goFlashRemainingSec = 0f;
        _prevRaceState = RaceState.Idle;
        _stickOverlay?.ClearTrail();
    }

    public void UpdateTelemetry(
        DroneRig drone,
        RaceSession? raceSession,
        bool isTimeTrial,
        float flightTimeSec,
        float dt)
    {
        EnsureBuilt();
        if (drone is null)
        {
            return;
        }

        float safeDt = float.IsFinite(dt) && dt > 0f ? dt : 1f / 60f;
        if (_toastRemainingSec > 0f)
        {
            _toastRemainingSec = MathF.Max(0f, _toastRemainingSec - safeDt);
            if (_toastRemainingSec <= 0f && _toastLabel is not null)
            {
                _toastLabel.Visible = false;
            }
        }

        if (_goFlashRemainingSec > 0f)
        {
            _goFlashRemainingSec = MathF.Max(0f, _goFlashRemainingSec - safeDt);
        }

        RaceState currRaceState = isTimeTrial && raceSession is not null ? raceSession.State : RaceState.Idle;
        if (_prevRaceState == RaceState.Countdown && currRaceState == RaceState.Running)
        {
            _goFlashRemainingSec = 0.85f;
        }

        _prevRaceState = currRaceState;

        if (_verbosity == OsdVerbosity.Off)
        {
            // Keep transient toasts (e.g., "OSD: OFF") visible briefly, hide everything else
            return;
        }

        FlightState tel = drone.CurrentTelemetry;
        StickCommand cmd = drone.CurrentStickCommand;
        float speedMps = drone.LinearVelocity.Length();
        float altitudeM = MathF.Max(0f, drone.GlobalPosition.Y - 0.25f);

        float rawFrameMs = safeDt * 1000f;
        _smoothedFrameMs = Mathf.Lerp(_smoothedFrameMs, Math.Clamp(rawFrameMs, 1f, 200f), 0.12f);
        double fps = Engine.GetFramesPerSecond();

        // Top-Left
        string modeTag = OsdFormatter.FormatFlightModeTag(tel.FlightMode);
        string presetName = drone.ActivePreset.Name.ToUpperInvariant();
        _modeAndPresetLabel!.Text = $"{modeTag}  |  {presetName}";
        _cameraLabel!.Text = OsdFormatter.FormatCameraTag(drone.CameraRig.ViewMode.ToString(), drone.CameraRig.UptiltDeg);
        _perfLabel!.Text = string.Create(CultureInfo.InvariantCulture, $"{fps:0} FPS  {_smoothedFrameMs:0.0}ms");

        // Top-Right
        string ctrlTag = OsdFormatter.FormatControllerTag(
            drone.InputBridge.ActiveProfile.Kind,
            drone.InputBridge.UsingKeyboardMouse,
            drone.InputBridge.ActiveDeviceName);
        _controllerLabel!.Text = $"CTRL  {ctrlTag}";
        _speedLabel!.Text = OsdFormatter.FormatSpeedKmh(speedMps);
        _altitudeLabel!.Text = $"ALT  {OsdFormatter.FormatAltitudeM(altitudeM)}";

        // Bottom-Left
        VtxSignalState vtx = drone.CurrentVtxSignal;
        _rssiLabel!.Text = OsdFormatter.FormatRssi(vtx.RssiPercent, vtx.ChannelLabel);
        OsdAlertLevel rssiLevel = OsdFormatter.EvaluateRssiSeverity(vtx.RssiPercent);
        _rssiLabel.AddThemeColorOverride("font_color", rssiLevel switch
        {
            OsdAlertLevel.Critical => BmwMotorsportStyle.SemanticDanger,
            OsdAlertLevel.Warning => BmwMotorsportStyle.SemanticWarning,
            _ => BmwMotorsportStyle.InkWhite,
        });

        _voltageLabel!.Text = OsdFormatter.FormatVoltage(tel.BatteryVoltage, tel.CellVoltage);
        OsdAlertLevel battLevel = OsdFormatter.GetBatteryAlertLevel(tel.CellVoltage, drone.InfiniteBattery);
        _voltageLabel.AddThemeColorOverride("font_color", battLevel switch
        {
            OsdAlertLevel.Critical => BmwMotorsportStyle.SemanticDanger,
            OsdAlertLevel.Warning => BmwMotorsportStyle.SemanticWarning,
            _ => BmwMotorsportStyle.InkWhite,
        });
        _currentThrottleLabel!.Text = $"{OsdFormatter.FormatCurrent(tel.CurrentAmps)}   THR {OsdFormatter.FormatThrottlePercent(cmd.Throttle)}";

        // Bottom-Right
        _flightTimerLabel!.Text = $"FLT  {OsdFormatter.FormatFlightClockMmSs(flightTimeSec)}";
        if (drone.InputBridge.UsingKeyboardMouse)
        {
            _controlsHintLabel!.Text = "[W/S] THR  [A/D] YAW  [MOUSE] PITCH/ROLL\n[R] RESET  [C] CAM  [F1] OSD  [ESC] MENU";
        }
        else
        {
            _controlsHintLabel!.Text = "[B/AUX] ARM  [F/AUX] TURTLE  [R] RESET\n[C] CAM  [[/]] TILT  [F1] OSD  [ESC] MENU";
        }

        // Horizon & Sticks
        bool isFpvView = drone.CameraRig.ViewMode == CameraViewMode.Fpv;
        _horizon!.Visible = isFpvView;
        if (isFpvView)
        {
            _horizon.UpdateAttitude(drone.GlobalBasis.Orthonormalized(), _verbosity == OsdVerbosity.Full);
        }

        if (_stickOverlay!.Visible)
        {
            _stickOverlay.UpdateSticks(cmd.Throttle, cmd.Yaw, cmd.Roll, cmd.Pitch);
        }

        // Center Alert Banner
        OsdAlert? primaryAlert = OsdFormatter.GetPrimaryAlert(
            tel,
            drone.InfiniteBattery,
            drone.DamageEnabled,
            isRssiCritical: vtx.IsSignalCritical);
        if (primaryAlert.HasValue)
        {
            _alertLabel!.Visible = true;
            _alertLabel.Text = $"! {primaryAlert.Value.Message} !";
            _alertLabel.AddThemeColorOverride("font_color", primaryAlert.Value.Level switch
            {
                OsdAlertLevel.Critical => BmwMotorsportStyle.SemanticDanger,
                OsdAlertLevel.Warning => BmwMotorsportStyle.SemanticWarning,
                _ => BmwMotorsportStyle.InkWhite,
            });
        }
        else
        {
            _alertLabel!.Visible = false;
        }

        // Time Trial Race HUD
        UpdateRaceHud(raceSession, isTimeTrial);
    }

    private void UpdateRaceHud(RaceSession? session, bool isTimeTrial)
    {
        bool showRace = isTimeTrial && session is not null && session.State != RaceState.Idle;
        _raceHudBox!.Visible = showRace;

        if (!showRace || session is null)
        {
            _countdownLabel!.Visible = false;
            return;
        }

        int totalGates = session.Course?.Gates.Count ?? 14;
        string gateText = OsdFormatter.FormatGateProgress(session.NextGateIndex, totalGates);
        string lapText = OsdFormatter.FormatLapTag(session.Format, session.CurrentLap, session.TotalLaps);
        _raceGateLapLabel!.Text = $"{gateText}   |   {lapText}";

        float timerVal = session.Format == RaceFormat.RollingHotlap
            ? session.CurrentLapElapsedSec
            : session.ElapsedSec;
        _raceTimerLabel!.Text = OsdFormatter.FormatTimerMmSsCc(timerVal);

        string splitText = OsdFormatter.FormatSplitDelta(session.SplitDeltaSec);
        _raceSplitLabel!.Visible = !string.IsNullOrEmpty(splitText);
        if (_raceSplitLabel.Visible && session.SplitDeltaSec.HasValue)
        {
            _raceSplitLabel.Text = splitText;
            _raceSplitLabel.AddThemeColorOverride(
                "font_color",
                session.SplitDeltaSec.Value <= 0f ? BmwMotorsportStyle.SemanticSuccess : BmwMotorsportStyle.SemanticDanger);
        }

        _unrankedBadge!.Visible = !session.IsRanked;

        string countdownText = OsdFormatter.FormatCountdownText(session.CountdownRemainingSec, _goFlashRemainingSec);
        _countdownLabel!.Visible = !string.IsNullOrEmpty(countdownText);
        if (_countdownLabel.Visible)
        {
            _countdownLabel.Text = countdownText;
            _countdownLabel.AddThemeColorOverride(
                "font_color",
                string.Equals(countdownText, "GO!", StringComparison.Ordinal)
                    ? BmwMotorsportStyle.SemanticSuccess
                    : BmwMotorsportStyle.SemanticWarning);
        }
    }

    private void ApplyVerbosity()
    {
        EnsureBuilt();

        bool showAny = _verbosity != OsdVerbosity.Off;
        bool full = _verbosity == OsdVerbosity.Full;

        _topLeftBox!.Visible = showAny;
        _cameraLabel!.Visible = full;
        _perfLabel!.Visible = full;

        _topRightBox!.Visible = showAny;
        _controllerLabel!.Visible = full;
        _altitudeLabel!.Visible = full;

        _bottomLeftBox!.Visible = showAny;
        _rssiLabel!.Visible = showAny;
        _currentThrottleLabel!.Visible = full;

        _bottomRightBox!.Visible = showAny;
        _controlsHintLabel!.Visible = showAny;

        _stickOverlay!.Visible = full;
        _horizon!.Visible = showAny;

        if (!showAny)
        {
            _raceHudBox!.Visible = false;
            _countdownLabel!.Visible = false;
            _alertLabel!.Visible = false;
        }
    }

    private void EnsureBuilt()
    {
        if (_built)
        {
            return;
        }

        _built = true;
        Name = "BetaflightOsd";
        MouseFilter = MouseFilterEnum.Ignore;
        BmwMotorsportStyle.SetFullRect(this);
        Theme = BmwMotorsportStyle.GetTheme();

        // Artificial Horizon spans full screen underneath text
        _horizon = new ArtificialHorizonControl { Name = "ArtificialHorizon" };
        BmwMotorsportStyle.SetFullRect(_horizon);
        AddChild(_horizon);

        // Safe margin container for edge HUD telemetry
        var margin = new MarginContainer
        {
            MouseFilter = MouseFilterEnum.Ignore,
        };
        BmwMotorsportStyle.SetFullRect(margin);
        margin.AddThemeConstantOverride("margin_left", 22);
        margin.AddThemeConstantOverride("margin_right", 22);
        margin.AddThemeConstantOverride("margin_top", 18);
        margin.AddThemeConstantOverride("margin_bottom", 18);
        AddChild(margin);

        var overlayRoot = new Control
        {
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        margin.AddChild(overlayRoot);

        // TOP-LEFT
        _topLeftBox = new VBoxContainer
        {
            MouseFilter = MouseFilterEnum.Ignore,
            AnchorLeft = 0f,
            AnchorTop = 0f,
            AnchorRight = 0.40f,
            AnchorBottom = 0f,
            OffsetLeft = 0f,
            OffsetTop = 0f,
            OffsetRight = 0f,
            OffsetBottom = 0f,
            GrowVertical = GrowDirection.End,
        };
        _topLeftBox.AddThemeConstantOverride("separation", 3);
        overlayRoot.AddChild(_topLeftBox);

        _modeAndPresetLabel = BmwMotorsportStyle.CreateOsdLabel(15, HorizontalAlignment.Left);
        _cameraLabel = BmwMotorsportStyle.CreateOsdLabel(13, HorizontalAlignment.Left, BmwMotorsportStyle.BodyText);
        _perfLabel = BmwMotorsportStyle.CreateOsdLabel(12, HorizontalAlignment.Left, BmwMotorsportStyle.BodyText);
        _topLeftBox.AddChild(_modeAndPresetLabel);
        _topLeftBox.AddChild(_cameraLabel);
        _topLeftBox.AddChild(_perfLabel);

        // TOP-CENTER (Time Trial)
        _raceHudBox = new VBoxContainer
        {
            MouseFilter = MouseFilterEnum.Ignore,
            Visible = false,
            Alignment = BoxContainer.AlignmentMode.Begin,
            AnchorLeft = 0.25f,
            AnchorTop = 0f,
            AnchorRight = 0.75f,
            AnchorBottom = 0f,
            OffsetLeft = 0f,
            OffsetTop = 0f,
            OffsetRight = 0f,
            OffsetBottom = 0f,
            GrowVertical = GrowDirection.End,
        };
        _raceHudBox.AddThemeConstantOverride("separation", 2);
        overlayRoot.AddChild(_raceHudBox);

        _raceGateLapLabel = BmwMotorsportStyle.CreateOsdLabel(14, HorizontalAlignment.Center, BmwMotorsportStyle.BodyText);
        _raceTimerLabel = BmwMotorsportStyle.CreateOsdLabel(24, HorizontalAlignment.Center, BmwMotorsportStyle.InkWhite);
        _raceSplitLabel = BmwMotorsportStyle.CreateOsdLabel(15, HorizontalAlignment.Center, BmwMotorsportStyle.SemanticSuccess);
        _unrankedBadge = BmwMotorsportStyle.CreateOsdLabel(12, HorizontalAlignment.Center, BmwMotorsportStyle.SemanticWarning);
        _unrankedBadge.Text = "UNRANKED — CUSTOM PHYSICS";
        _unrankedBadge.Visible = false;

        _raceHudBox.AddChild(_raceGateLapLabel);
        _raceHudBox.AddChild(_raceTimerLabel);
        _raceHudBox.AddChild(_raceSplitLabel);
        _raceHudBox.AddChild(_unrankedBadge);

        // TOP-RIGHT
        _topRightBox = new VBoxContainer
        {
            MouseFilter = MouseFilterEnum.Ignore,
            AnchorLeft = 0.60f,
            AnchorTop = 0f,
            AnchorRight = 1f,
            AnchorBottom = 0f,
            OffsetLeft = 0f,
            OffsetTop = 0f,
            OffsetRight = 0f,
            OffsetBottom = 0f,
            GrowVertical = GrowDirection.End,
        };
        _topRightBox.AddThemeConstantOverride("separation", 3);
        overlayRoot.AddChild(_topRightBox);

        _controllerLabel = BmwMotorsportStyle.CreateOsdLabel(13, HorizontalAlignment.Right, BmwMotorsportStyle.BodyText);
        _speedLabel = BmwMotorsportStyle.CreateOsdLabel(18, HorizontalAlignment.Right, BmwMotorsportStyle.InkWhite);
        _altitudeLabel = BmwMotorsportStyle.CreateOsdLabel(13, HorizontalAlignment.Right, BmwMotorsportStyle.BodyText);
        _topRightBox.AddChild(_controllerLabel);
        _topRightBox.AddChild(_speedLabel);
        _topRightBox.AddChild(_altitudeLabel);

        // BOTTOM-LEFT
        _bottomLeftBox = new VBoxContainer
        {
            MouseFilter = MouseFilterEnum.Ignore,
            AnchorLeft = 0f,
            AnchorTop = 1f,
            AnchorRight = 0.38f,
            AnchorBottom = 1f,
            OffsetLeft = 0f,
            OffsetTop = 0f,
            OffsetRight = 0f,
            OffsetBottom = 0f,
            GrowVertical = GrowDirection.Begin,
        };
        _bottomLeftBox.AddThemeConstantOverride("separation", 3);
        overlayRoot.AddChild(_bottomLeftBox);

        _rssiLabel = BmwMotorsportStyle.CreateOsdLabel(13, HorizontalAlignment.Left, BmwMotorsportStyle.InkWhite);
        _voltageLabel = BmwMotorsportStyle.CreateOsdLabel(16, HorizontalAlignment.Left, BmwMotorsportStyle.InkWhite);
        _currentThrottleLabel = BmwMotorsportStyle.CreateOsdLabel(14, HorizontalAlignment.Left, BmwMotorsportStyle.BodyText);
        _bottomLeftBox.AddChild(_rssiLabel);
        _bottomLeftBox.AddChild(_voltageLabel);
        _bottomLeftBox.AddChild(_currentThrottleLabel);

        // BOTTOM-CENTER (Stick Overlay)
        _stickOverlay = new StickOverlay
        {
            Name = "StickOverlay",
            BoxSize = 62f,
            BoxGap = 14f,
            ShowLabels = true,
        };
        _stickOverlay.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterBottom, LayoutPresetMode.Minsize);
        _stickOverlay.GrowHorizontal = GrowDirection.Both;
        _stickOverlay.GrowVertical = GrowDirection.Begin;
        overlayRoot.AddChild(_stickOverlay);

        // BOTTOM-RIGHT
        _bottomRightBox = new VBoxContainer
        {
            MouseFilter = MouseFilterEnum.Ignore,
            AnchorLeft = 0.58f,
            AnchorTop = 1f,
            AnchorRight = 1f,
            AnchorBottom = 1f,
            OffsetLeft = 0f,
            OffsetTop = 0f,
            OffsetRight = 0f,
            OffsetBottom = 0f,
            GrowVertical = GrowDirection.Begin,
        };
        _bottomRightBox.AddThemeConstantOverride("separation", 4);
        overlayRoot.AddChild(_bottomRightBox);

        _flightTimerLabel = BmwMotorsportStyle.CreateOsdLabel(16, HorizontalAlignment.Right, BmwMotorsportStyle.InkWhite);
        _controlsHintLabel = BmwMotorsportStyle.CreateOsdLabel(11, HorizontalAlignment.Right, BmwMotorsportStyle.BodyText);
        _bottomRightBox.AddChild(_flightTimerLabel);
        _bottomRightBox.AddChild(_controlsHintLabel);

        // CENTER COUNTDOWN, WARNING & TOAST
        _countdownLabel = BmwMotorsportStyle.CreateOsdLabel(64, HorizontalAlignment.Center, BmwMotorsportStyle.SemanticWarning);
        _countdownLabel.AnchorLeft = 0f;
        _countdownLabel.AnchorRight = 1f;
        _countdownLabel.AnchorTop = 0.5f;
        _countdownLabel.AnchorBottom = 0.5f;
        _countdownLabel.OffsetLeft = 0f;
        _countdownLabel.OffsetRight = 0f;
        _countdownLabel.OffsetTop = -125f;
        _countdownLabel.OffsetBottom = -55f;
        _countdownLabel.Visible = false;
        overlayRoot.AddChild(_countdownLabel);

        _alertLabel = BmwMotorsportStyle.CreateOsdLabel(20, HorizontalAlignment.Center, BmwMotorsportStyle.SemanticWarning);
        _alertLabel.AddThemeConstantOverride("outline_size", 5);
        _alertLabel.AddThemeColorOverride("font_outline_color", new Color(0f, 0f, 0f, 0.96f));
        _alertLabel.AnchorLeft = 0f;
        _alertLabel.AnchorRight = 1f;
        _alertLabel.AnchorTop = 0.5f;
        _alertLabel.AnchorBottom = 0.5f;
        _alertLabel.OffsetLeft = 0f;
        _alertLabel.OffsetRight = 0f;
        _alertLabel.OffsetTop = 54f;
        _alertLabel.OffsetBottom = 84f;
        _alertLabel.Visible = false;
        overlayRoot.AddChild(_alertLabel);

        _toastLabel = BmwMotorsportStyle.CreateOsdLabel(15, HorizontalAlignment.Center, BmwMotorsportStyle.InkWhite);
        _toastLabel.AnchorLeft = 0f;
        _toastLabel.AnchorRight = 1f;
        _toastLabel.AnchorTop = 0.5f;
        _toastLabel.AnchorBottom = 0.5f;
        _toastLabel.OffsetLeft = 0f;
        _toastLabel.OffsetRight = 0f;
        _toastLabel.OffsetTop = 90f;
        _toastLabel.OffsetBottom = 116f;
        _toastLabel.Visible = false;
        overlayRoot.AddChild(_toastLabel);

        ApplyVerbosity();
    }
}
