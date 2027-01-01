using System;
using System.Globalization;
using Godot;
using HolyFpv.Core.Input;
using HolyFpv.Godot.Input;

namespace HolyFpv.Godot.UI;

/// <summary>
/// Interactive Controller Calibration Wizard supporting USB HID FPV Radios (EdgeTX/OpenTX/TBS/ELRS),
/// DualShock/DualSense/Xbox gamepads, and Keyboard+Mouse status with live raw axis bars,
/// 4-step calibration flow, AUX switch capture, and live StickOverlay verification.
/// </summary>
public partial class CalibrationWizard : Control
{
    public event Action? Closed;

    private const int VisibleAxisCount = 8;

    private enum AuxSlot
    {
        None,
        Arm,
        ModeAngle,
        ModeHorizon,
        Turtle,
        Reset,
    }

    private readonly InputProcessor _previewProcessor = new();
    private readonly ProgressBar[] _axisBars = new ProgressBar[VisibleAxisCount];
    private readonly Label[] _axisValLabels = new Label[VisibleAxisCount];
    private readonly float[] _sweepMin = new float[VisibleAxisCount];
    private readonly float[] _sweepMax = new float[VisibleAxisCount];

    private GodotInputBridge? _inputBridge;
    private ControllerProfile _workingProfile = new();

    private Label? _deviceNameLabel;
    private Label? _deviceKindBadge;
    private Label? _wizardStatusLabel;
    private StickOverlay? _stickPreview;

    private readonly Button[] _radioModeChips = new Button[4];
    private Button? _fullRangeChip;
    private Button? _springCenterChip;

    // Axis assignment controls (0=Throttle, 1=Yaw, 2=Pitch, 3=Roll)
    private readonly Label[] _assignAxisLabels = new Label[4];
    private readonly CheckBox[] _assignInvertBoxes = new CheckBox[4];
    private readonly HSlider[] _assignDeadzoneSliders = new HSlider[4];
    private readonly Label[] _assignDeadzoneLabels = new Label[4];

    // AUX status labels
    private Label? _auxArmLabel;
    private Label? _auxAngleLabel;
    private Label? _auxHorizonLabel;
    private Label? _auxTurtleLabel;
    private Label? _auxResetLabel;

    private bool _sweepingExtremes;
    private int _detectingStickSlot = -1;
    private float[] _detectBaselineAxes = Array.Empty<float>();
    private AuxSlot _capturingAux = AuxSlot.None;
    private bool[] _captureBaselineButtons = Array.Empty<bool>();
    private bool _suppressUiEvents;
    private bool _built;

    public override void _Ready()
    {
        EnsureBuilt();
    }

    public void OpenWith(GodotInputBridge inputBridge)
    {
        EnsureBuilt();
        _inputBridge = inputBridge;
        _workingProfile = inputBridge.ActiveProfile;
        _sweepingExtremes = false;
        _detectingStickSlot = -1;
        _capturingAux = AuxSlot.None;

        RefreshHeaderAndControls();
        _wizardStatusLabel!.Text = "STEP 1: CENTER ALL STICKS AND CLICK [CAPTURE CENTERS], OR CLICK [AUTO-DETECT DEFAULTS].";
    }

    public override void _Process(double delta)
    {
        if (!Visible || _inputBridge is null || !_built)
        {
            return;
        }

        RawInputFrame raw = _inputBridge.PollRawJoypadFrame();
        UpdateRawAxisMeters(raw);

        if (_sweepingExtremes)
        {
            TrackExtremes(raw);
        }

        if (_detectingStickSlot >= 0)
        {
            PollAxisDetection(raw);
        }

        if (_capturingAux != AuxSlot.None)
        {
            PollAuxCapture(raw);
        }

        // Update live StickOverlay preview
        if (!_inputBridge.UsingKeyboardMouse && raw.Axes.Length > 0)
        {
            StickCommand cmd = _previewProcessor.Process(raw, _workingProfile);
            _stickPreview!.UpdateSticks(cmd.Throttle, cmd.Yaw, cmd.Roll, cmd.Pitch);
        }
        else
        {
            _stickPreview!.UpdateSticks(0.5f, 0f, 0f, 0f);
        }
    }

    private void UpdateRawAxisMeters(RawInputFrame raw)
    {
        for (int i = 0; i < VisibleAxisCount; i++)
        {
            float v = i < raw.Axes.Length && float.IsFinite(raw.Axes[i]) ? Math.Clamp(raw.Axes[i], -1f, 1f) : 0f;
            _axisBars[i].Value = (v + 1f) * 50f;
            _axisValLabels[i].Text = string.Create(CultureInfo.InvariantCulture, $"{v:+0.00;-0.00; 0.00}");
        }
    }

    private void OnCaptureCenters()
    {
        if (_inputBridge is null)
        {
            return;
        }

        RawInputFrame raw = _inputBridge.PollRawJoypadFrame();
        if (raw.Axes.Length == 0)
        {
            _wizardStatusLabel!.Text = "NO JOYPAD CONNECTED — CONNECT A USB HID RADIO OR GAMEPAD TO CALIBRATE AXES.";
            return;
        }

        float SafeAxis(int idx) => idx >= 0 && idx < raw.Axes.Length ? Math.Clamp(raw.Axes[idx], -0.45f, 0.45f) : 0f;

        _workingProfile = _workingProfile with
        {
            ThrottleAxis = _workingProfile.ThrottleAxis with
            {
                Center = _workingProfile.ThrottleMode == ThrottleMode.FullRange ? 0f : SafeAxis(_workingProfile.ThrottleAxis.AxisIndex),
            },
            YawAxis = _workingProfile.YawAxis with { Center = SafeAxis(_workingProfile.YawAxis.AxisIndex) },
            PitchAxis = _workingProfile.PitchAxis with { Center = SafeAxis(_workingProfile.PitchAxis.AxisIndex) },
            RollAxis = _workingProfile.RollAxis with { Center = SafeAxis(_workingProfile.RollAxis.AxisIndex) },
        };

        _wizardStatusLabel!.Text = "CENTERS CAPTURED. STEP 2: CLICK [START SWEEP] AND MOVE BOTH STICKS TO ALL 4 CORNERS.";
        RefreshHeaderAndControls();
    }

    private void OnToggleSweepExtremes()
    {
        if (_inputBridge is null)
        {
            return;
        }

        RawInputFrame raw = _inputBridge.PollRawJoypadFrame();
        if (!_sweepingExtremes)
        {
            for (int i = 0; i < VisibleAxisCount; i++)
            {
                float cur = i < raw.Axes.Length ? raw.Axes[i] : 0f;
                _sweepMin[i] = cur;
                _sweepMax[i] = cur;
            }

            _sweepingExtremes = true;
            _wizardStatusLabel!.Text = "SWEEPING... MOVE ALL STICKS FULL DEFLECTION, THEN CLICK [LOCK EXTREMES].";
        }
        else
        {
            _sweepingExtremes = false;
            ApplySweepToAxis(0);
            ApplySweepToAxis(1);
            ApplySweepToAxis(2);
            ApplySweepToAxis(3);
            _wizardStatusLabel!.Text = "EXTREMES LOCKED. STEP 3: VERIFY AXES & INVERT FLAGS, OR BIND AUX SWITCHES.";
            RefreshHeaderAndControls();
        }
    }

    private void TrackExtremes(RawInputFrame raw)
    {
        for (int i = 0; i < VisibleAxisCount && i < raw.Axes.Length; i++)
        {
            float v = raw.Axes[i];
            if (!float.IsFinite(v))
            {
                continue;
            }

            _sweepMin[i] = MathF.Min(_sweepMin[i], v);
            _sweepMax[i] = MathF.Max(_sweepMax[i], v);
        }
    }

    private void ApplySweepToAxis(int slot)
    {
        AxisCalibration cal = GetSlotCalibration(slot);
        int idx = cal.AxisIndex;
        if (idx < 0 || idx >= VisibleAxisCount)
        {
            return;
        }

        float min = _sweepMin[idx];
        float max = _sweepMax[idx];
        if (max - min < 0.4f)
        {
            return;
        }

        float center = Math.Clamp(cal.Center, min + 0.1f, max - 0.1f);
        SetSlotCalibration(slot, cal with { Min = min, Max = max, Center = center });
    }

    private void BeginDetectAxis(int slot)
    {
        if (_inputBridge is null)
        {
            return;
        }

        RawInputFrame raw = _inputBridge.PollRawJoypadFrame();
        _detectBaselineAxes = raw.Axes.Length > 0 ? (float[])raw.Axes.Clone() : Array.Empty<float>();
        _detectingStickSlot = slot;
        _capturingAux = AuxSlot.None;
        string[] names = ["THROTTLE", "YAW", "PITCH", "ROLL"];
        _wizardStatusLabel!.Text = $"MOVE THE {names[slot]} STICK NOW TO AUTO-ASSIGN ITS AXIS...";
    }

    private void PollAxisDetection(RawInputFrame raw)
    {
        if (raw.Axes.Length == 0 || _detectBaselineAxes.Length == 0)
        {
            return;
        }

        int bestIdx = -1;
        float bestDelta = 0.35f;
        int len = Math.Min(VisibleAxisCount, Math.Min(raw.Axes.Length, _detectBaselineAxes.Length));
        for (int i = 0; i < len; i++)
        {
            float d = MathF.Abs(raw.Axes[i] - _detectBaselineAxes[i]);
            if (d > bestDelta)
            {
                bestDelta = d;
                bestIdx = i;
            }
        }

        if (bestIdx >= 0)
        {
            AxisCalibration cur = GetSlotCalibration(_detectingStickSlot);
            SetSlotCalibration(_detectingStickSlot, cur with { AxisIndex = bestIdx });
            _detectingStickSlot = -1;
            _wizardStatusLabel!.Text = $"ASSIGNED AXIS {bestIdx}. CHECK LIVE STICK PREVIEW BELOW!";
            RefreshHeaderAndControls();
        }
    }

    private void CycleAxisIndex(int slot, int delta)
    {
        AxisCalibration cur = GetSlotCalibration(slot);
        int nextIdx = ((cur.AxisIndex + delta) % VisibleAxisCount + VisibleAxisCount) % VisibleAxisCount;
        SetSlotCalibration(slot, cur with { AxisIndex = nextIdx });
        RefreshHeaderAndControls();
    }

    private void BeginCaptureAux(AuxSlot slot)
    {
        if (_inputBridge is null)
        {
            return;
        }

        RawInputFrame raw = _inputBridge.PollRawJoypadFrame();
        _detectBaselineAxes = raw.Axes.Length > 0 ? (float[])raw.Axes.Clone() : Array.Empty<float>();
        _captureBaselineButtons = raw.Buttons.Length > 0 ? (bool[])raw.Buttons.Clone() : Array.Empty<bool>();
        _capturingAux = slot;
        _detectingStickSlot = -1;
        _wizardStatusLabel!.Text = $"FLIP AN AUX SWITCH OR PRESS A GAMEPAD BUTTON FOR [{slot.ToString().ToUpperInvariant()}]...";
    }

    private void PollAuxCapture(RawInputFrame raw)
    {
        // Check digital buttons first
        int btnLen = Math.Min(raw.Buttons.Length, _captureBaselineButtons.Length);
        for (int b = 0; b < btnLen; b++)
        {
            if (raw.Buttons[b] && !_captureBaselineButtons[b])
            {
                var binding = new AuxSwitchBinding { IsEnabled = true, IsAnalogAxis = false, Index = b };
                ApplyAuxBinding(_capturingAux, binding);
                _wizardStatusLabel!.Text = $"BOUND {_capturingAux.ToString().ToUpperInvariant()} TO BUTTON {b}.";
                _capturingAux = AuxSlot.None;
                RefreshHeaderAndControls();
                return;
            }
        }

        // Check analog axes (EdgeTX/OpenTX Ch5..Ch8)
        int axisLen = Math.Min(raw.Axes.Length, _detectBaselineAxes.Length);
        for (int a = 0; a < axisLen; a++)
        {
            float delta = MathF.Abs(raw.Axes[a] - _detectBaselineAxes[a]);
            if (delta > 0.35f)
            {
                float target = raw.Axes[a];
                float rangeMin = Math.Clamp(target - 0.35f, -1.05f, 1.05f);
                float rangeMax = Math.Clamp(target + 0.35f, -1.05f, 1.05f);
                var binding = new AuxSwitchBinding
                {
                    IsEnabled = true,
                    IsAnalogAxis = true,
                    Index = a,
                    RangeMin = rangeMin,
                    RangeMax = rangeMax,
                };
                ApplyAuxBinding(_capturingAux, binding);
                _wizardStatusLabel!.Text = $"BOUND {_capturingAux.ToString().ToUpperInvariant()} TO AXIS {a} [{rangeMin:0.00}..{rangeMax:0.00}].";
                _capturingAux = AuxSlot.None;
                RefreshHeaderAndControls();
                return;
            }
        }
    }

    private void ClearAux(AuxSlot slot)
    {
        ApplyAuxBinding(slot, new AuxSwitchBinding { IsEnabled = false });
        RefreshHeaderAndControls();
    }

    private void ApplyAuxBinding(AuxSlot slot, AuxSwitchBinding binding)
    {
        AuxBindings aux = _workingProfile.Aux ?? new AuxBindings();
        _workingProfile = _workingProfile with
        {
            Aux = slot switch
            {
                AuxSlot.Arm => aux with { Arm = binding },
                AuxSlot.ModeAngle => aux with { ModeAngle = binding },
                AuxSlot.ModeHorizon => aux with { ModeHorizon = binding },
                AuxSlot.Turtle => aux with { Turtle = binding },
                AuxSlot.Reset => aux with { Reset = binding },
                _ => aux,
            },
        };
    }

    private void OnSelectRadioMode(RadioMode mode)
    {
        _workingProfile = _workingProfile.ApplyRadioMode(mode);
        // Preserve clean zero throttle deadzone in FullRange mode
        if (_workingProfile.ThrottleMode == ThrottleMode.FullRange)
        {
            _workingProfile = _workingProfile with
            {
                ThrottleAxis = _workingProfile.ThrottleAxis with { Deadzone = 0f },
            };
        }

        RefreshHeaderAndControls();
    }

    private void OnSelectThrottleMode(ThrottleMode mode)
    {
        // Keep ThrottleAxis.Deadzone == 0f by default when ThrottleMode == FullRange
        float defaultDeadzone = mode == ThrottleMode.FullRange ? 0f : 0.05f;
        _workingProfile = _workingProfile with
        {
            ThrottleMode = mode,
            ThrottleAxis = _workingProfile.ThrottleAxis with { Deadzone = defaultDeadzone },
        };
        RefreshHeaderAndControls();
    }

    private void OnAutoDetectDefaults()
    {
        if (_inputBridge is null)
        {
            return;
        }

        _inputBridge.RefreshConnectedControllers();
        if (_inputBridge.UsingKeyboardMouse)
        {
            _workingProfile = _inputBridge.ActiveProfile;
        }
        else
        {
            _workingProfile = _previewProcessor.DetectDefaultProfile(_inputBridge.ActiveDeviceName);
        }

        if (_workingProfile.ThrottleMode == ThrottleMode.FullRange)
        {
            _workingProfile = _workingProfile with
            {
                ThrottleAxis = _workingProfile.ThrottleAxis with { Deadzone = 0f },
            };
        }

        _wizardStatusLabel!.Text = "AUTO-DETECTED DEFAULT PROFILE APPLIED. VERIFY LIVE STICK OVERLAY AND CLICK [SAVE CALIBRATION].";
        RefreshHeaderAndControls();
    }

    private void OnSaveCalibration()
    {
        if (_inputBridge is null)
        {
            return;
        }

        _inputBridge.ActiveProfile = _workingProfile;
        _inputBridge.SaveActiveProfile();
        _wizardStatusLabel!.Text = "CALIBRATION SAVED TO USER://CALIBRATION.JSON.";
    }

    private void RefreshHeaderAndControls()
    {
        _suppressUiEvents = true;

        string devName = _inputBridge?.ActiveDeviceName ?? "Keyboard + Mouse";
        _deviceNameLabel!.Text = devName.ToUpperInvariant();

        string kindLabel = _workingProfile.Kind switch
        {
            ControllerKind.FpvRadioHid => "FPV RADIO HID",
            ControllerKind.DualShockGamepad => "DUALSHOCK / GAMEPAD",
            _ => "KEYBOARD + MOUSE",
        };
        _deviceKindBadge!.Text = kindLabel;
        _deviceKindBadge.AddThemeColorOverride(
            "font_color",
            _workingProfile.Kind == ControllerKind.FpvRadioHid
                ? BmwMotorsportStyle.SemanticSuccess
                : BmwMotorsportStyle.MBlueDark);

        for (int i = 0; i < 4; i++)
        {
            RadioMode m = (RadioMode)(i + 1);
            BmwMotorsportStyle.ApplyChipSelectedStyle(_radioModeChips[i], _workingProfile.RadioMode == m);
        }

        bool fullRange = _workingProfile.ThrottleMode == ThrottleMode.FullRange;
        BmwMotorsportStyle.ApplyChipSelectedStyle(_fullRangeChip!, fullRange);
        BmwMotorsportStyle.ApplyChipSelectedStyle(_springCenterChip!, !fullRange);

        for (int s = 0; s < 4; s++)
        {
            AxisCalibration cal = GetSlotCalibration(s);
            _assignAxisLabels[s].Text = $"AX {cal.AxisIndex}";
            _assignInvertBoxes[s].ButtonPressed = cal.Inverted;
            _assignDeadzoneSliders[s].Value = cal.Deadzone;
            _assignDeadzoneLabels[s].Text = cal.Deadzone.ToString("0.00", CultureInfo.InvariantCulture);
        }

        AuxBindings aux = _workingProfile.Aux ?? new AuxBindings();
        _auxArmLabel!.Text = FormatAux(aux.Arm);
        _auxAngleLabel!.Text = FormatAux(aux.ModeAngle);
        _auxHorizonLabel!.Text = FormatAux(aux.ModeHorizon);
        _auxTurtleLabel!.Text = FormatAux(aux.Turtle);
        _auxResetLabel!.Text = FormatAux(aux.Reset);

        _suppressUiEvents = false;
    }

    private AxisCalibration GetSlotCalibration(int slot) => slot switch
    {
        0 => _workingProfile.ThrottleAxis,
        1 => _workingProfile.YawAxis,
        2 => _workingProfile.PitchAxis,
        _ => _workingProfile.RollAxis,
    };

    private void SetSlotCalibration(int slot, AxisCalibration cal)
    {
        _workingProfile = slot switch
        {
            0 => _workingProfile with { ThrottleAxis = cal },
            1 => _workingProfile with { YawAxis = cal },
            2 => _workingProfile with { PitchAxis = cal },
            _ => _workingProfile with { RollAxis = cal },
        };
    }

    private static string FormatAux(AuxSwitchBinding? b)
    {
        if (b is null || !b.IsEnabled)
        {
            return "UNBOUND";
        }

        return b.IsAnalogAxis
            ? string.Create(CultureInfo.InvariantCulture, $"AX {b.Index} [{b.RangeMin:0.0}..{b.RangeMax:0.0}]")
            : string.Create(CultureInfo.InvariantCulture, $"BTN {b.Index}");
    }

    private void EnsureBuilt()
    {
        if (_built)
        {
            return;
        }

        _built = true;
        Name = "CalibrationWizard";
        ProcessMode = ProcessModeEnum.Always;
        SetAnchorsPreset(LayoutPreset.FullRect);
        Theme = BmwMotorsportStyle.GetTheme();

        AddChild(BmwMotorsportStyle.CreateScrimOverlay());

        var margin = new MarginContainer();
        margin.SetAnchorsPreset(LayoutPreset.FullRect);
        margin.AddThemeConstantOverride("margin_left", 42);
        margin.AddThemeConstantOverride("margin_right", 42);
        margin.AddThemeConstantOverride("margin_top", 24);
        margin.AddThemeConstantOverride("margin_bottom", 24);
        AddChild(margin);

        var wrapper = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        wrapper.AddThemeConstantOverride("separation", 0);
        margin.AddChild(wrapper);

        wrapper.AddChild(BmwMotorsportStyle.CreateTricolorStripe(4f));

        var card = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        card.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceCard, BmwMotorsportStyle.BorderHairline, 1, 20, 16));
        wrapper.AddChild(card);

        var rootCol = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        rootCol.AddThemeConstantOverride("separation", 10);
        card.AddChild(rootCol);

        // Header
        var headerRow = new HBoxContainer();
        headerRow.AddThemeConstantOverride("separation", 12);
        rootCol.AddChild(headerRow);

        var titleCol = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        titleCol.AddThemeConstantOverride("separation", 2);
        headerRow.AddChild(titleCol);

        titleCol.AddChild(BmwMotorsportStyle.CreateHeadingLabel("CONTROLLER CALIBRATION WIZARD", 22, BmwMotorsportStyle.InkWhite));
        var devRow = new HBoxContainer();
        devRow.AddThemeConstantOverride("separation", 10);
        titleCol.AddChild(devRow);
        _deviceNameLabel = BmwMotorsportStyle.CreateMonoLabel("KEYBOARD + MOUSE", 12, BmwMotorsportStyle.BodyText);
        _deviceKindBadge = BmwMotorsportStyle.CreateHeadingLabel("KEYBOARD + MOUSE", 11, BmwMotorsportStyle.MBlueDark);
        devRow.AddChild(_deviceNameLabel);
        devRow.AddChild(_deviceKindBadge);

        var refreshBtn = BmwMotorsportStyle.CreateSecondaryButton("REFRESH", () =>
        {
            _inputBridge?.RefreshConnectedControllers();
            if (_inputBridge is not null)
            {
                _workingProfile = _inputBridge.ActiveProfile;
                RefreshHeaderAndControls();
            }
        }, 36f);
        headerRow.AddChild(refreshBtn);

        var autoBtn = BmwMotorsportStyle.CreateSecondaryButton("AUTO-DETECT DEFAULTS", OnAutoDetectDefaults, 36f);
        headerRow.AddChild(autoBtn);

        var saveBtn = BmwMotorsportStyle.CreatePrimaryButton("SAVE CALIBRATION", OnSaveCalibration, 36f);
        headerRow.AddChild(saveBtn);

        var closeBtn = BmwMotorsportStyle.CreateSecondaryButton("CLOSE", () => Closed?.Invoke(), 36f);
        headerRow.AddChild(closeBtn);

        // Status guide strip
        var statusBar = new PanelContainer();
        statusBar.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateAccentLeftBox(BmwMotorsportStyle.SurfaceSoft, BmwMotorsportStyle.MBlueDark, 12, 6));
        _wizardStatusLabel = BmwMotorsportStyle.CreateMonoLabel("READY", 11, BmwMotorsportStyle.InkWhite);
        statusBar.AddChild(_wizardStatusLabel);
        rootCol.AddChild(statusBar);

        // Mode & Throttle Row
        var modeRow = new HBoxContainer();
        modeRow.AddThemeConstantOverride("separation", 8);
        rootCol.AddChild(modeRow);

        modeRow.AddChild(BmwMotorsportStyle.CreateHeadingLabel("RADIO MODE", 11, BmwMotorsportStyle.BodyText));
        for (int i = 0; i < 4; i++)
        {
            RadioMode mode = (RadioMode)(i + 1);
            _radioModeChips[i] = BmwMotorsportStyle.CreateSelectableChip($"MODE {i + 1}", i == 1, () => OnSelectRadioMode(mode), 30f);
            modeRow.AddChild(_radioModeChips[i]);
        }

        var spacer = new Control { CustomMinimumSize = new Vector2(18f, 0f) };
        modeRow.AddChild(spacer);

        modeRow.AddChild(BmwMotorsportStyle.CreateHeadingLabel("THROTTLE", 11, BmwMotorsportStyle.BodyText));
        _fullRangeChip = BmwMotorsportStyle.CreateSelectableChip("FULL RANGE (-1..+1)", true, () => OnSelectThrottleMode(ThrottleMode.FullRange), 30f);
        _springCenterChip = BmwMotorsportStyle.CreateSelectableChip("SPRING-CENTER ZERO (DS4/DS5)", false, () => OnSelectThrottleMode(ThrottleMode.SpringCenterZero), 30f);
        modeRow.AddChild(_fullRangeChip);
        modeRow.AddChild(_springCenterChip);

        // Main Split: Left Raw Axes + Stick Preview | Right Guided Steps + Assignments + AUX
        var split = new HBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        split.AddThemeConstantOverride("separation", 14);
        rootCol.AddChild(split);

        // LEFT: Raw Axes + Stick Preview
        var leftPanel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(310f, 0f),
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        leftPanel.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceSoft, BmwMotorsportStyle.BorderStrong, 1, 14, 12));
        split.AddChild(leftPanel);

        var leftCol = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        leftCol.AddThemeConstantOverride("separation", 6);
        leftPanel.AddChild(leftCol);

        leftCol.AddChild(BmwMotorsportStyle.CreateHeadingLabel("LIVE RAW AXES (0..7)", 12, BmwMotorsportStyle.BodyText));

        for (int i = 0; i < VisibleAxisCount; i++)
        {
            var axRow = new HBoxContainer();
            axRow.AddThemeConstantOverride("separation", 8);
            leftCol.AddChild(axRow);

            var lbl = BmwMotorsportStyle.CreateMonoLabel($"AX {i}", 11, BmwMotorsportStyle.MutedText);
            lbl.CustomMinimumSize = new Vector2(36f, 0f);
            axRow.AddChild(lbl);

            var bar = new ProgressBar
            {
                MinValue = 0,
                MaxValue = 100,
                Value = 50,
                ShowPercentage = false,
                CustomMinimumSize = new Vector2(0f, 14f),
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
            };
            _axisBars[i] = bar;
            axRow.AddChild(bar);

            var valLbl = BmwMotorsportStyle.CreateMonoLabel(" 0.00", 11, BmwMotorsportStyle.InkWhite, HorizontalAlignment.Right);
            valLbl.CustomMinimumSize = new Vector2(46f, 0f);
            _axisValLabels[i] = valLbl;
            axRow.AddChild(valLbl);
        }

        leftCol.AddChild(new HSeparator());
        leftCol.AddChild(BmwMotorsportStyle.CreateHeadingLabel("LIVE STICK VERIFICATION", 12, BmwMotorsportStyle.BodyText));

        var previewCenter = new CenterContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        leftCol.AddChild(previewCenter);
        _stickPreview = new StickOverlay
        {
            BoxSize = 86f,
            BoxGap = 20f,
            ShowLabels = true,
        };
        previewCenter.AddChild(_stickPreview);

        // RIGHT: Guided Steps + Axis Assignment + AUX
        var rightScroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        split.AddChild(rightScroll);

        var rightCol = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        rightCol.AddThemeConstantOverride("separation", 10);
        rightScroll.AddChild(rightCol);

        // Step 1 & 2 buttons
        rightCol.AddChild(BmwMotorsportStyle.CreateSectionHeader("1. CENTER STICKS   /   2. SWEEP EXTREMES"));
        var stepBtnRow = new HBoxContainer();
        stepBtnRow.AddThemeConstantOverride("separation", 8);
        rightCol.AddChild(stepBtnRow);

        var centerBtn = BmwMotorsportStyle.CreateSecondaryButton("1. CAPTURE CENTERS", OnCaptureCenters, 34f);
        centerBtn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var sweepBtn = BmwMotorsportStyle.CreateSecondaryButton("2. START / LOCK SWEEP EXTREMES", OnToggleSweepExtremes, 34f);
        sweepBtn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        stepBtnRow.AddChild(centerBtn);
        stepBtnRow.AddChild(sweepBtn);

        // Step 3: Axis Assignment
        rightCol.AddChild(BmwMotorsportStyle.CreateSectionHeader("3. ASSIGN THR / YAW / PITCH / ROLL + INVERT & DEADZONE"));

        string[] slotNames = ["THROTTLE", "YAW", "PITCH", "ROLL"];
        for (int s = 0; s < 4; s++)
        {
            int slot = s;
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 8);
            rightCol.AddChild(row);

            var nameLbl = BmwMotorsportStyle.CreateHeadingLabel(slotNames[s], 12, BmwMotorsportStyle.InkWhite);
            nameLbl.CustomMinimumSize = new Vector2(82f, 0f);
            row.AddChild(nameLbl);

            var prevAx = BmwMotorsportStyle.CreateSecondaryButton("-", () => CycleAxisIndex(slot, -1), 28f);
            prevAx.CustomMinimumSize = new Vector2(28f, 28f);
            row.AddChild(prevAx);

            var axLbl = BmwMotorsportStyle.CreateMonoLabel("AX 0", 12, BmwMotorsportStyle.InkWhite, HorizontalAlignment.Center);
            axLbl.CustomMinimumSize = new Vector2(44f, 0f);
            _assignAxisLabels[s] = axLbl;
            row.AddChild(axLbl);

            var nextAx = BmwMotorsportStyle.CreateSecondaryButton("+", () => CycleAxisIndex(slot, 1), 28f);
            nextAx.CustomMinimumSize = new Vector2(28f, 28f);
            row.AddChild(nextAx);

            var detectBtn = BmwMotorsportStyle.CreateSecondaryButton("DETECT", () => BeginDetectAxis(slot), 28f);
            row.AddChild(detectBtn);

            var invBox = new CheckBox { Text = "INV" };
            invBox.Toggled += pressed =>
            {
                if (_suppressUiEvents)
                {
                    return;
                }

                AxisCalibration c = GetSlotCalibration(slot);
                SetSlotCalibration(slot, c with { Inverted = pressed });
            };
            _assignInvertBoxes[s] = invBox;
            row.AddChild(invBox);

            var dzLblPrefix = BmwMotorsportStyle.CreateSubtleLabel("DZ", 11, BmwMotorsportStyle.MutedText);
            row.AddChild(dzLblPrefix);

            var dzSlider = new HSlider
            {
                MinValue = 0f,
                MaxValue = 0.20f,
                Step = 0.01f,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
            };
            var dzVal = BmwMotorsportStyle.CreateMonoLabel("0.00", 11, BmwMotorsportStyle.BodyText, HorizontalAlignment.Right);
            dzVal.CustomMinimumSize = new Vector2(36f, 0f);
            dzSlider.ValueChanged += rawVal =>
            {
                float dz = (float)rawVal;
                dzVal.Text = dz.ToString("0.00", CultureInfo.InvariantCulture);
                if (_suppressUiEvents)
                {
                    return;
                }

                AxisCalibration c = GetSlotCalibration(slot);
                SetSlotCalibration(slot, c with { Deadzone = dz });
            };
            _assignDeadzoneSliders[s] = dzSlider;
            _assignDeadzoneLabels[s] = dzVal;
            row.AddChild(dzSlider);
            row.AddChild(dzVal);
        }

        // Step 4: AUX Switches
        rightCol.AddChild(BmwMotorsportStyle.CreateSectionHeader("4. OPTIONAL AUX SWITCHES (ANALOG CH5-CH8 OR BUTTON)"));
        rightCol.AddChild(CreateAuxRow("ARM SWITCH", AuxSlot.Arm, out _auxArmLabel));
        rightCol.AddChild(CreateAuxRow("MODE: ANGLE", AuxSlot.ModeAngle, out _auxAngleLabel));
        rightCol.AddChild(CreateAuxRow("MODE: HORIZON", AuxSlot.ModeHorizon, out _auxHorizonLabel));
        rightCol.AddChild(CreateAuxRow("TURTLE MODE", AuxSlot.Turtle, out _auxTurtleLabel));
        rightCol.AddChild(CreateAuxRow("RESET QUAD", AuxSlot.Reset, out _auxResetLabel));
    }

    private HBoxContainer CreateAuxRow(string title, AuxSlot slot, out Label statusLabel)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);

        var lbl = BmwMotorsportStyle.CreateSubtleLabel(title, 12, BmwMotorsportStyle.BodyText);
        lbl.CustomMinimumSize = new Vector2(125f, 0f);
        row.AddChild(lbl);

        statusLabel = BmwMotorsportStyle.CreateMonoLabel("UNBOUND", 12, BmwMotorsportStyle.InkWhite);
        statusLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(statusLabel);

        row.AddChild(BmwMotorsportStyle.CreateSecondaryButton("CAPTURE", () => BeginCaptureAux(slot), 28f));
        row.AddChild(BmwMotorsportStyle.CreateSecondaryButton("CLEAR", () => ClearAux(slot), 28f));
        return row;
    }
}
