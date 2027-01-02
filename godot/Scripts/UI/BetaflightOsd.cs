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
/// below menu overlays). Supports authentic Betaflight MAX7456 4:3 Analog Goggle presentation (with
/// dynamic 14.5% safe margins, mAh drawn counter, ELRS LQ/RSSI/VTX channel line, and 1 Hz blinking
/// DVR ● REC indicator) as well as full 16:9 widescreen Digital HD / Clean mode, and F1 verbosity cycling.
/// </summary>
public partial class BetaflightOsd : Control
{
    private static readonly Color Max7456White = Color.FromHtml("#f4f7fa");
    private static readonly Color Max7456Soft = Color.FromHtml("#d4dde8");
    private static readonly Color Max7456Hint = Color.FromHtml("#b9c4d0");
    private static readonly Color Max7456Outline = new(0f, 0f, 0f, 1f);
    private static readonly Color DvrRecRed = Color.FromHtml("#ff3434");
    private static readonly Color ModeAccentCyan = Color.FromHtml("#26a9e0");
    private static readonly Color ModeAccentAmber = Color.FromHtml("#f5a623");

    private ArtificialHorizonControl? _horizon;
    private Control? _safeAreaRoot;
    private StickOverlay? _stickOverlay;

    // Top-left
    private VBoxContainer? _topLeftBox;
    private HBoxContainer? _analogTopLeftRow;
    private Label? _craftCallsignLabel;
    private Label? _analogFlightTimerLabel;
    private Label? _dvrRecLabel;
    private HBoxContainer? _digitalTopLeftRow;
    private Label? _digitalModeLabel;
    private Label? _digitalPresetLabel;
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
    private Label? _analogLinkLabel;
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
    private Label? _mahDrawnLabel;

    // Bottom-right
    private VBoxContainer? _bottomRightBox;
    private HBoxContainer? _analogModeRow;
    private Label? _analogModeLabel;
    private Label? _analogThrottleLabel;
    private Label? _flightTimerLabel;
    private Label? _controlsHintLabel;

    private OsdVerbosity _verbosity = OsdVerbosity.Full;
    private VideoFeedMode _videoMode = VideoFeedMode.AnalogVtx;
    private bool _goggleMaskEnabled = true;
    private CameraViewMode _activeViewMode = CameraViewMode.Fpv;

    private float _mahDrawn;
    private float _recBlinkClockSec;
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
            ApplyPresentationAndVerbosity();
        }
    }

    public VideoFeedMode VideoMode => _videoMode;

    public bool GoggleMaskEnabled => _goggleMaskEnabled;

    public float MahDrawn => _mahDrawn;

    public float SafeMarginLeft => _safeAreaRoot?.OffsetLeft ?? 20f;

    public float SafeMarginRight => _safeAreaRoot is not null ? -_safeAreaRoot.OffsetRight : 20f;

    public override void _Ready()
    {
        EnsureBuilt();
    }

    public override void _Notification(int what)
    {
        if (what == (long)NotificationResized && _built)
        {
            UpdateSafeMargins();
        }
    }

    public OsdVerbosity CycleVerbosity()
    {
        Verbosity = OsdFormatter.CycleVerbosity(_verbosity);
        return _verbosity;
    }

    public void SetVideoPresentation(VideoFeedMode mode, bool goggleMaskEnabled)
    {
        EnsureBuilt();
        _videoMode = mode;
        _goggleMaskEnabled = goggleMaskEnabled;
        ApplyPresentationAndVerbosity();
    }

    public void ResetFlightStats(float initialMahDrawn = 0f)
    {
        _mahDrawn = float.IsFinite(initialMahDrawn) && initialMahDrawn > 0f ? initialMahDrawn : 0f;
        _recBlinkClockSec = 0f;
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
        ResetFlightStats();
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

        FlightState tel = drone.CurrentTelemetry;
        if (tel.IsArmed && float.IsFinite(tel.CurrentAmps) && tel.CurrentAmps > 0f)
        {
            _mahDrawn += tel.CurrentAmps * safeDt / 3.6f;
        }

        _recBlinkClockSec = (_recBlinkClockSec + safeDt) % 60f;

        if (_activeViewMode != drone.CameraRig.ViewMode)
        {
            _activeViewMode = drone.CameraRig.ViewMode;
            UpdateSafeMargins();
        }

        if (_verbosity == OsdVerbosity.Off)
        {
            // Keep transient toasts (e.g., "OSD: OFF") visible briefly, hide everything else
            return;
        }

        StickCommand cmd = drone.CurrentStickCommand;
        VtxSignalState vtx = drone.CurrentVtxSignal;
        float speedMps = drone.LinearVelocity.Length();
        float altitudeM = MathF.Max(0f, drone.GlobalPosition.Y - 0.25f);

        float rawFrameMs = safeDt * 1000f;
        _smoothedFrameMs = Mathf.Lerp(_smoothedFrameMs, Math.Clamp(rawFrameMs, 1f, 200f), 0.12f);
        double fps = Engine.GetFramesPerSecond();

        bool isAnalog = _videoMode == VideoFeedMode.AnalogVtx;
        Color primaryInk = isAnalog ? Max7456White : BmwMotorsportStyle.InkWhite;

        FlightMode displayMode = drone.InputBridge.IsFlightInputPaused
            ? drone.InputBridge.SelectedFlightMode
            : tel.FlightMode;
        bool airmodeOn = drone.InputBridge.IsFlightInputPaused
            ? drone.ActivePreset.AirmodeEnabled
            : tel.AirmodeEnabled;
        string modeBadge = FormatModeWithAirmode(displayMode, airmodeOn);
        Color modeColor = ResolveModeColor(displayMode, primaryInk);

        OsdAlertLevel rssiLevel = OsdFormatter.EvaluateRssiSeverity(vtx.RssiPercent);
        Color rssiColor = ResolveAlertColor(rssiLevel, primaryInk);
        OsdAlertLevel battLevel = OsdFormatter.GetBatteryAlertLevel(tel.CellVoltage, drone.InfiniteBattery);
        Color battColor = ResolveAlertColor(battLevel, primaryInk);

        if (isAnalog)
        {
            // Authentic Betaflight MAX7456 Analog Goggle Layout
            _craftCallsignLabel!.Text = OsdFormatter.FormatCraftCallsign(drone.ActivePreset.Id);
            _analogFlightTimerLabel!.Text = OsdFormatter.FormatFlightClockMmSs(flightTimeSec);
            UpdateDvrRecIndicator();
            _perfLabel!.Text = string.Create(CultureInfo.InvariantCulture, $"{fps:0} FPS");

            string channelShort = FormatAnalogChannelShort(vtx.ChannelLabel);
            _analogLinkLabel!.Text = OsdFormatter.FormatAnalogLinkLine(vtx.RssiPercent, vtx.LinkQualityPercent, channelShort);
            _analogLinkLabel.AddThemeColorOverride("font_color", rssiColor);
            _speedLabel!.Text = OsdFormatter.FormatSpeedKmh(speedMps);
            _altitudeLabel!.Text = $"ALT {OsdFormatter.FormatAltitudeM(altitudeM)}";

            _voltageLabel!.Text = OsdFormatter.FormatVoltage(tel.BatteryVoltage, tel.CellVoltage);
            _voltageLabel.AddThemeColorOverride("font_color", battColor);
            _currentThrottleLabel!.Text = OsdFormatter.FormatCurrent(tel.CurrentAmps);
            _mahDrawnLabel!.Text = OsdFormatter.FormatMahDrawn(_mahDrawn);

            _analogModeLabel!.Text = modeBadge;
            _analogModeLabel.AddThemeColorOverride("font_color", modeColor);
            _analogThrottleLabel!.Text = $"THR {OsdFormatter.FormatThrottlePercent(cmd.Throttle)}";
            _controlsHintLabel!.Text = drone.InputBridge.UsingKeyboardMouse
                ? "W/S: THR  A/D: YAW  MOUSE: P/R  C: CAM\nM/TAB: MODE  F2: AIRMODE  R: RST  ESC: MENU"
                : "B/AUX: ARM  R: RST  C: CAM  F1: OSD\nM/TAB: MODE  F2: AIRMODE  ESC: MENU";
        }
        else
        {
            // Full 16:9 Widescreen Digital HD / Clean Telemetry Layout
            string presetName = drone.ActivePreset.Name.ToUpperInvariant();
            _digitalModeLabel!.Text = modeBadge;
            _digitalModeLabel.AddThemeColorOverride("font_color", modeColor);
            _digitalPresetLabel!.Text = $"|  {presetName}";
            _cameraLabel!.Text = OsdFormatter.FormatCameraTag(drone.CameraRig.ViewMode.ToString(), drone.CameraRig.UptiltDeg);
            _perfLabel!.Text = string.Create(CultureInfo.InvariantCulture, $"{fps:0} FPS  {_smoothedFrameMs:0.0}ms");

            string ctrlTag = OsdFormatter.FormatControllerTag(
                drone.InputBridge.ActiveProfile.Kind,
                drone.InputBridge.UsingKeyboardMouse,
                drone.InputBridge.ActiveDeviceName);
            _controllerLabel!.Text = $"CTRL  {ctrlTag}";
            _speedLabel!.Text = OsdFormatter.FormatSpeedKmh(speedMps);
            _altitudeLabel!.Text = $"ALT  {OsdFormatter.FormatAltitudeM(altitudeM)}";

            _rssiLabel!.Text = OsdFormatter.FormatRssi(vtx.RssiPercent, vtx.ChannelLabel);
            _rssiLabel.AddThemeColorOverride("font_color", rssiColor);

            _voltageLabel!.Text = OsdFormatter.FormatVoltage(tel.BatteryVoltage, tel.CellVoltage);
            _voltageLabel.AddThemeColorOverride("font_color", battColor);
            _currentThrottleLabel!.Text = $"{OsdFormatter.FormatCurrent(tel.CurrentAmps)}   THR {OsdFormatter.FormatThrottlePercent(cmd.Throttle)}";

            _flightTimerLabel!.Text = $"FLT  {OsdFormatter.FormatFlightClockMmSs(flightTimeSec)}";
            _controlsHintLabel!.Text = drone.InputBridge.UsingKeyboardMouse
                ? "W/S: THR  A/D: YAW  MOUSE: PITCH/ROLL  C: CAM  F1: OSD\nM/TAB: MODE  F2: AIRMODE  R: RESET  ESC: MENU"
                : "B/AUX: ARM  F/AUX: TURTLE  R: RESET  C: CAM  [/]: TILT\nM/TAB: MODE  F2: AIRMODE  F1: OSD  ESC: MENU";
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
            _alertLabel.AddThemeColorOverride("font_color", ResolveAlertColor(primaryAlert.Value.Level, primaryInk));
        }
        else
        {
            _alertLabel!.Visible = false;
        }

        // Time Trial Race HUD
        UpdateRaceHud(raceSession, isTimeTrial, isAnalog);
    }

    private void UpdateDvrRecIndicator()
    {
        if (_dvrRecLabel is null)
        {
            return;
        }

        // Smooth 1 Hz DVR blink (vivid full-bright red for 60% duty cycle, soft pulse dip for 40%)
        float phase = _recBlinkClockSec % 1.0f;
        float alpha = phase < 0.55f
            ? 1.0f
            : Mathf.Lerp(0.35f, 1.0f, MathF.Abs(((phase - 0.55f) / 0.45f) * 2f - 1f));
        _dvrRecLabel.Text = "● REC";
        _dvrRecLabel.AddThemeColorOverride("font_color", new Color(DvrRecRed.R, DvrRecRed.G, DvrRecRed.B, alpha));
    }

    private void UpdateRaceHud(RaceSession? session, bool isTimeTrial, bool isAnalog)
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
        float timerVal = session.Format == RaceFormat.RollingHotlap
            ? session.CurrentLapElapsedSec
            : session.ElapsedSec;
        string timerText = OsdFormatter.FormatTimerMmSsCc(timerVal);

        if (isAnalog)
        {
            _raceGateLapLabel!.Text = $"{gateText}  {lapText}  {timerText}";
            _raceTimerLabel!.Visible = false;
        }
        else
        {
            _raceGateLapLabel!.Text = $"{gateText}   |   {lapText}";
            _raceTimerLabel!.Text = timerText;
            _raceTimerLabel.Visible = true;
        }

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

    private void ApplyPresentationAndVerbosity()
    {
        EnsureBuilt();

        bool showAny = _verbosity != OsdVerbosity.Off;
        bool full = _verbosity == OsdVerbosity.Full;
        bool isAnalog = _videoMode == VideoFeedMode.AnalogVtx;

        // Top-Left
        _topLeftBox!.Visible = showAny;
        _analogTopLeftRow!.Visible = showAny && isAnalog;
        _dvrRecLabel!.Visible = showAny && isAnalog;
        _digitalTopLeftRow!.Visible = showAny && !isAnalog;
        _cameraLabel!.Visible = full && !isAnalog;
        _perfLabel!.Visible = full;

        // Top-Right
        _topRightBox!.Visible = showAny;
        _analogLinkLabel!.Visible = showAny && isAnalog;
        _controllerLabel!.Visible = full && !isAnalog;
        _speedLabel!.Visible = showAny;
        _altitudeLabel!.Visible = full;

        // Bottom-Left
        _bottomLeftBox!.Visible = showAny;
        _rssiLabel!.Visible = showAny && !isAnalog;
        _voltageLabel!.Visible = showAny;
        _currentThrottleLabel!.Visible = full;
        _mahDrawnLabel!.Visible = full && isAnalog;

        // Bottom-Right
        _bottomRightBox!.Visible = showAny;
        _analogModeRow!.Visible = showAny && isAnalog;
        _flightTimerLabel!.Visible = showAny && !isAnalog;
        _controlsHintLabel!.Visible = isAnalog ? full : showAny;

        // Horizon & Sticks
        _stickOverlay!.Visible = full;
        _horizon!.Visible = showAny && _activeViewMode == CameraViewMode.Fpv;

        if (!showAny)
        {
            _raceHudBox!.Visible = false;
            _countdownLabel!.Visible = false;
            _alertLabel!.Visible = false;
        }

        ApplyTypographyStyle(isAnalog);
        UpdateSafeMargins();
    }

    private void ApplyTypographyStyle(bool isAnalog)
    {
        int outlinePx = isAnalog ? 3 : 2;
        Color primary = isAnalog ? Max7456White : BmwMotorsportStyle.InkWhite;
        Color secondary = isAnalog ? Max7456Soft : BmwMotorsportStyle.BodyText;
        Color hint = isAnalog ? Max7456Hint : BmwMotorsportStyle.BodyText;

        ConfigureLabelStyle(_craftCallsignLabel!, 16, outlinePx, primary);
        ConfigureLabelStyle(_analogFlightTimerLabel!, 15, outlinePx, primary);
        ConfigureLabelStyle(_dvrRecLabel!, 14, outlinePx, DvrRecRed);
        ConfigureLabelStyle(_digitalModeLabel!, 15, outlinePx, primary);
        ConfigureLabelStyle(_digitalPresetLabel!, 15, outlinePx, primary);
        ConfigureLabelStyle(_cameraLabel!, 13, outlinePx, secondary);
        ConfigureLabelStyle(_perfLabel!, isAnalog ? 12 : 12, outlinePx, secondary);

        ConfigureLabelStyle(_raceGateLapLabel!, isAnalog ? 15 : 14, outlinePx, isAnalog ? primary : secondary);
        ConfigureLabelStyle(_raceTimerLabel!, 24, outlinePx, primary);
        ConfigureLabelStyle(_raceSplitLabel!, 14, outlinePx, BmwMotorsportStyle.SemanticSuccess);
        ConfigureLabelStyle(_unrankedBadge!, 12, outlinePx, BmwMotorsportStyle.SemanticWarning);

        ConfigureLabelStyle(_analogLinkLabel!, 14, outlinePx, primary);
        ConfigureLabelStyle(_controllerLabel!, 13, outlinePx, secondary);
        ConfigureLabelStyle(_speedLabel!, isAnalog ? 16 : 18, outlinePx, primary);
        ConfigureLabelStyle(_altitudeLabel!, 13, outlinePx, secondary);

        ConfigureLabelStyle(_rssiLabel!, 13, outlinePx, primary);
        ConfigureLabelStyle(_voltageLabel!, 16, outlinePx, primary);
        ConfigureLabelStyle(_currentThrottleLabel!, 14, outlinePx, isAnalog ? primary : secondary);
        ConfigureLabelStyle(_mahDrawnLabel!, 14, outlinePx, secondary);

        ConfigureLabelStyle(_analogModeLabel!, 15, outlinePx, primary);
        ConfigureLabelStyle(_analogThrottleLabel!, 15, outlinePx, primary);
        ConfigureLabelStyle(_flightTimerLabel!, 16, outlinePx, primary);
        ConfigureLabelStyle(_controlsHintLabel!, isAnalog ? 10 : 11, 2, hint);
        ConfigureLabelStyle(_toastLabel!, 15, outlinePx, primary);
    }

    private void UpdateSafeMargins()
    {
        if (_safeAreaRoot is null || _stickOverlay is null)
        {
            return;
        }

        bool useMaskMargins = _videoMode == VideoFeedMode.AnalogVtx
            && _goggleMaskEnabled
            && _activeViewMode == CameraViewMode.Fpv;

        if (useMaskMargins)
        {
            Vector2 vpSize = GetViewportRect().Size;
            if (vpSize.X < 320f || vpSize.Y < 200f)
            {
                vpSize = new Vector2(1280f, 720f);
            }

            float vpAspect = vpSize.X / MathF.Max(vpSize.Y, 1f);
            float bezelLeftFrac = MathF.Max(0f, 0.5f - (0.5f * ((4f / 3f) / MathF.Max(vpAspect, 0.5f))));
            float horizMargin = MathF.Max(20f, MathF.Round(vpSize.X * (bezelLeftFrac + 0.02f)));

            _safeAreaRoot.OffsetLeft = horizMargin;
            _safeAreaRoot.OffsetRight = -horizMargin;
            _safeAreaRoot.OffsetTop = 28f;
            _safeAreaRoot.OffsetBottom = -24f;

            _stickOverlay.BoxSize = 56f;
            _stickOverlay.BoxGap = 12f;
        }
        else
        {
            _safeAreaRoot.OffsetLeft = 20f;
            _safeAreaRoot.OffsetRight = -20f;
            _safeAreaRoot.OffsetTop = 18f;
            _safeAreaRoot.OffsetBottom = -18f;

            _stickOverlay.BoxSize = 62f;
            _stickOverlay.BoxGap = 14f;
        }
    }

    private static void ConfigureLabelStyle(Label label, int fontSize, int outlineSize, Color color)
    {
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeConstantOverride("outline_size", outlineSize);
        label.AddThemeColorOverride("font_outline_color", Max7456Outline);
        label.AddThemeColorOverride("font_color", color);
    }

    private static Color ResolveAlertColor(OsdAlertLevel level, Color normalColor) => level switch
    {
        OsdAlertLevel.Critical => BmwMotorsportStyle.SemanticDanger,
        OsdAlertLevel.Warning => BmwMotorsportStyle.SemanticWarning,
        _ => normalColor,
    };

    private static string FormatModeWithAirmode(FlightMode mode, bool airmodeEnabled)
    {
        string tag = OsdFormatter.FormatFlightModeTag(mode);
        return airmodeEnabled ? $"{tag} · AIR" : tag;
    }

    private static Color ResolveModeColor(FlightMode mode, Color defaultInk) => mode switch
    {
        FlightMode.AcroTrainer or FlightMode.Inverted3D => ModeAccentCyan,
        FlightMode.Horizon or FlightMode.Angle => ModeAccentAmber,
        _ => defaultInk,
    };

    private static string FormatAnalogChannelShort(string? channelLabel)
    {
        if (string.IsNullOrWhiteSpace(channelLabel))
        {
            return "R:1:600";
        }

        string trimmed = channelLabel.Trim();
        if (trimmed.Contains(':', StringComparison.Ordinal))
        {
            return trimmed.ToUpperInvariant();
        }

        // Convert standard "R1 600mW" -> "R:1:600"
        string[] parts = trimmed.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 2 && parts[0].Length >= 2)
        {
            char band = char.ToUpperInvariant(parts[0][0]);
            string channel = parts[0][1..];
            string power = parts[1].Replace("mW", string.Empty, StringComparison.OrdinalIgnoreCase);
            return $"{band}:{channel}:{power}";
        }

        return "R:1:600";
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

        // Dynamic safe-zone overlay root (adjusts OffsetLeft/OffsetRight to 14.5% inside 4:3 goggle mask or 20px full 16:9)
        _safeAreaRoot = new Control
        {
            Name = "SafeAreaRoot",
            MouseFilter = MouseFilterEnum.Ignore,
            AnchorLeft = 0f,
            AnchorTop = 0f,
            AnchorRight = 1f,
            AnchorBottom = 1f,
            OffsetLeft = 20f,
            OffsetTop = 18f,
            OffsetRight = -20f,
            OffsetBottom = -18f,
        };
        AddChild(_safeAreaRoot);

        // TOP-LEFT
        _topLeftBox = new VBoxContainer
        {
            MouseFilter = MouseFilterEnum.Ignore,
            AnchorLeft = 0f,
            AnchorTop = 0f,
            AnchorRight = 0.42f,
            AnchorBottom = 0f,
            OffsetLeft = 0f,
            OffsetTop = 0f,
            OffsetRight = 0f,
            OffsetBottom = 0f,
            GrowVertical = GrowDirection.End,
        };
        _topLeftBox.AddThemeConstantOverride("separation", 3);
        _safeAreaRoot.AddChild(_topLeftBox);

        _analogTopLeftRow = new HBoxContainer
        {
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _analogTopLeftRow.AddThemeConstantOverride("separation", 14);
        _topLeftBox.AddChild(_analogTopLeftRow);

        _craftCallsignLabel = BmwMotorsportStyle.CreateOsdLabel(16, HorizontalAlignment.Left, Max7456White);
        _analogFlightTimerLabel = BmwMotorsportStyle.CreateOsdLabel(15, HorizontalAlignment.Left, Max7456White);
        _dvrRecLabel = BmwMotorsportStyle.CreateOsdLabel(14, HorizontalAlignment.Left, DvrRecRed);
        _dvrRecLabel.Text = "● REC";
        _analogTopLeftRow.AddChild(_craftCallsignLabel);
        _analogTopLeftRow.AddChild(_analogFlightTimerLabel);
        _analogTopLeftRow.AddChild(_dvrRecLabel);

        _digitalTopLeftRow = new HBoxContainer
        {
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _digitalTopLeftRow.AddThemeConstantOverride("separation", 10);
        _topLeftBox.AddChild(_digitalTopLeftRow);

        _digitalModeLabel = BmwMotorsportStyle.CreateOsdLabel(15, HorizontalAlignment.Left);
        _digitalPresetLabel = BmwMotorsportStyle.CreateOsdLabel(15, HorizontalAlignment.Left);
        _digitalTopLeftRow.AddChild(_digitalModeLabel);
        _digitalTopLeftRow.AddChild(_digitalPresetLabel);

        _cameraLabel = BmwMotorsportStyle.CreateOsdLabel(13, HorizontalAlignment.Left, BmwMotorsportStyle.BodyText);
        _perfLabel = BmwMotorsportStyle.CreateOsdLabel(12, HorizontalAlignment.Left, BmwMotorsportStyle.BodyText);
        _topLeftBox.AddChild(_cameraLabel);
        _topLeftBox.AddChild(_perfLabel);

        // TOP-CENTER (Time Trial)
        _raceHudBox = new VBoxContainer
        {
            MouseFilter = MouseFilterEnum.Ignore,
            Visible = false,
            Alignment = BoxContainer.AlignmentMode.Begin,
            AnchorLeft = 0.22f,
            AnchorTop = 0f,
            AnchorRight = 0.78f,
            AnchorBottom = 0f,
            OffsetLeft = 0f,
            OffsetTop = 0f,
            OffsetRight = 0f,
            OffsetBottom = 0f,
            GrowVertical = GrowDirection.End,
        };
        _raceHudBox.AddThemeConstantOverride("separation", 2);
        _safeAreaRoot.AddChild(_raceHudBox);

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
            AnchorLeft = 0.54f,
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
        _safeAreaRoot.AddChild(_topRightBox);

        _analogLinkLabel = BmwMotorsportStyle.CreateOsdLabel(14, HorizontalAlignment.Right, Max7456White);
        _controllerLabel = BmwMotorsportStyle.CreateOsdLabel(13, HorizontalAlignment.Right, BmwMotorsportStyle.BodyText);
        _speedLabel = BmwMotorsportStyle.CreateOsdLabel(18, HorizontalAlignment.Right, BmwMotorsportStyle.InkWhite);
        _altitudeLabel = BmwMotorsportStyle.CreateOsdLabel(13, HorizontalAlignment.Right, BmwMotorsportStyle.BodyText);
        _topRightBox.AddChild(_analogLinkLabel);
        _topRightBox.AddChild(_controllerLabel);
        _topRightBox.AddChild(_speedLabel);
        _topRightBox.AddChild(_altitudeLabel);

        // BOTTOM-LEFT
        _bottomLeftBox = new VBoxContainer
        {
            MouseFilter = MouseFilterEnum.Ignore,
            AnchorLeft = 0f,
            AnchorTop = 1f,
            AnchorRight = 0.36f,
            AnchorBottom = 1f,
            OffsetLeft = 0f,
            OffsetTop = 0f,
            OffsetRight = 0f,
            OffsetBottom = 0f,
            GrowVertical = GrowDirection.Begin,
        };
        _bottomLeftBox.AddThemeConstantOverride("separation", 3);
        _safeAreaRoot.AddChild(_bottomLeftBox);

        _rssiLabel = BmwMotorsportStyle.CreateOsdLabel(13, HorizontalAlignment.Left, BmwMotorsportStyle.InkWhite);
        _voltageLabel = BmwMotorsportStyle.CreateOsdLabel(16, HorizontalAlignment.Left, BmwMotorsportStyle.InkWhite);
        _currentThrottleLabel = BmwMotorsportStyle.CreateOsdLabel(14, HorizontalAlignment.Left, BmwMotorsportStyle.BodyText);
        _mahDrawnLabel = BmwMotorsportStyle.CreateOsdLabel(14, HorizontalAlignment.Left, Max7456Soft);
        _bottomLeftBox.AddChild(_rssiLabel);
        _bottomLeftBox.AddChild(_voltageLabel);
        _bottomLeftBox.AddChild(_currentThrottleLabel);
        _bottomLeftBox.AddChild(_mahDrawnLabel);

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
        _safeAreaRoot.AddChild(_stickOverlay);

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
        _safeAreaRoot.AddChild(_bottomRightBox);

        _analogModeRow = new HBoxContainer
        {
            MouseFilter = MouseFilterEnum.Ignore,
            Alignment = BoxContainer.AlignmentMode.End,
        };
        _analogModeRow.AddThemeConstantOverride("separation", 14);
        _bottomRightBox.AddChild(_analogModeRow);

        _analogModeLabel = BmwMotorsportStyle.CreateOsdLabel(15, HorizontalAlignment.Right, Max7456White);
        _analogThrottleLabel = BmwMotorsportStyle.CreateOsdLabel(15, HorizontalAlignment.Right, Max7456White);
        _analogModeRow.AddChild(_analogModeLabel);
        _analogModeRow.AddChild(_analogThrottleLabel);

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
        _safeAreaRoot.AddChild(_countdownLabel);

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
        _safeAreaRoot.AddChild(_alertLabel);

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
        _safeAreaRoot.AddChild(_toastLabel);

        ApplyPresentationAndVerbosity();
    }
}
