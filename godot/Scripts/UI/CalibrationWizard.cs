using System;
using System.Globalization;
using Godot;
using HolyFpv.Core.Input;
using HolyFpv.Godot.Input;

namespace HolyFpv.Godot.UI;

/// <summary>
/// Step-by-step 5-page Controller Calibration Wizard supporting USB HID FPV Radios (EdgeTX/OpenTX/TBS/ELRS),
/// DualShock/DualSense/Xbox gamepads, and Keyboard+Mouse with persistent live raw axes and StickOverlay preview.
/// </summary>
public partial class CalibrationWizard : Control
{
    public event Action? Closed;

    private const int VisibleAxisCount = 8;
    private const int StepCount = 5;

    private static readonly string[] StepTitles =
    [
        "1. CONTROLLER",
        "2. CENTER & SWEEP",
        "3. ASSIGN STICKS",
        "4. AUX SWITCHES",
        "5. VERIFY & SAVE",
    ];

    private enum AuxSlot
    {
        None,
        Arm,
        ModeAcroTrainer,
        ModeAngle,
        ModeHorizon,
        Mode3D,
        Turtle,
        Reset,
    }

    private readonly InputProcessor _previewProcessor = new();
    private readonly ProgressBar[] _axisBars = new ProgressBar[VisibleAxisCount];
    private readonly Label[] _axisValLabels = new Label[VisibleAxisCount];
    private readonly float[] _sweepMin = new float[VisibleAxisCount];
    private readonly float[] _sweepMax = new float[VisibleAxisCount];

    private readonly Button[] _stepPillButtons = new Button[StepCount];
    private readonly Control[] _stepPages = new Control[StepCount];

    private GodotInputBridge? _inputBridge;
    private ControllerProfile _workingProfile = new();
    private int _currentStep;

    private Label? _deviceNameLabel;
    private Label? _deviceKindBadge;
    private Label? _headerDeviceSummary;
    private Label? _wizardStatusLabel;
    private StickOverlay? _stickPreview;

    // Step 1 controls
    private readonly Button[] _radioModeChips = new Button[4];
    private Button? _fullRangeChip;
    private Button? _springCenterChip;

    // Step 2 controls
    private Button? _sweepToggleBtn;
    private Label? _centerReadoutLabel;
    private Label? _sweepReadoutLabel;

    // Step 3: Axis assignment controls (0=Throttle, 1=Yaw, 2=Pitch, 3=Roll)
    private readonly Label[] _assignAxisLabels = new Label[4];
    private readonly CheckBox[] _assignInvertBoxes = new CheckBox[4];
    private readonly HSlider[] _assignDeadzoneSliders = new HSlider[4];
    private readonly Label[] _assignDeadzoneLabels = new Label[4];

    // Step 4: AUX status labels
    private Label? _auxArmLabel;
    private Label? _auxAcroTrainerLabel;
    private Label? _auxAngleLabel;
    private Label? _auxHorizonLabel;
    private Label? _aux3DLabel;
    private Label? _auxTurtleLabel;
    private Label? _auxResetLabel;

    // Step 5: Summary label
    private Label? _summaryTextLabel;

    // Footer nav buttons
    private Button? _backStepBtn;
    private Button? _nextStepBtn;
    private Button? _saveFooterBtn;

    private bool _sweepingExtremes;
    private int _detectingStickSlot = -1;
    private float[] _detectBaselineAxes = Array.Empty<float>();
    private AuxSlot _capturingAux = AuxSlot.None;
    private bool[] _captureBaselineButtons = Array.Empty<bool>();
    private bool _suppressUiEvents;
    private bool _built;

    public int CurrentStep => _currentStep;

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

        SelectStep(0);
        RefreshHeaderAndControls();
        _wizardStatusLabel!.Text = "STEP 1: CONFIRM YOUR CONTROLLER, RADIO MODE & THROTTLE TYPE, OR CLICK [AUTO-DETECT DEFAULTS].";
    }

    public void SelectStep(int stepIndex)
    {
        EnsureBuilt();
        _currentStep = Math.Clamp(stepIndex, 0, StepCount - 1);

        // Cancel transient interactive captures when leaving their step
        if (_currentStep != 1)
        {
            _sweepingExtremes = false;
        }

        if (_currentStep != 2)
        {
            _detectingStickSlot = -1;
        }

        if (_currentStep != 3)
        {
            _capturingAux = AuxSlot.None;
        }

        for (int i = 0; i < StepCount; i++)
        {
            bool active = i == _currentStep;
            bool completed = i < _currentStep;
            BmwMotorsportStyle.ApplyStepPillStyle(_stepPillButtons[i], active, completed);
            _stepPages[i].Visible = active;
        }

        if (_backStepBtn is not null)
        {
            _backStepBtn.Disabled = _currentStep == 0;
        }

        if (_nextStepBtn is not null && _saveFooterBtn is not null)
        {
            bool onLast = _currentStep == StepCount - 1;
            _nextStepBtn.Visible = !onLast;
            _saveFooterBtn.Visible = onLast;
        }

        UpdateStepDefaultPrompt();
        RefreshHeaderAndControls();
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

        // Update persistent live StickOverlay preview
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

    private void UpdateStepDefaultPrompt()
    {
        if (_wizardStatusLabel is null)
        {
            return;
        }

        _wizardStatusLabel.Text = _currentStep switch
        {
            0 => "STEP 1: CONFIRM YOUR CONTROLLER, RADIO MODE & THROTTLE TYPE, OR CLICK [AUTO-DETECT DEFAULTS].",
            1 => "STEP 2: RELEASE STICKS TO CENTER AND CLICK [CAPTURE CENTERS], THEN SWEEP FULL STICK DEFLECTION.",
            2 => "STEP 3: VERIFY OR DETECT EACH STICK AXIS, INVERT DIRECTION IF NEEDED, AND TUNE DEADZONES.",
            3 => "STEP 4: OPTIONAL — BIND ANALOG CH5–CH8 SWITCHES OR GAMEPAD BUTTONS TO ARM, MODES, TURTLE & RESET.",
            _ => "STEP 5: TEST BOTH STICKS IN THE LIVE PREVIEW ON THE RIGHT, THEN CLICK [SAVE CALIBRATION].",
        };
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

        _wizardStatusLabel!.Text = "CENTERS CAPTURED. NEXT: CLICK [START SWEEP EXTREMES] AND MOVE BOTH STICKS TO ALL 4 CORNERS.";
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
            _wizardStatusLabel!.Text = "SWEEPING LIVE... MOVE BOTH STICKS THROUGH FULL DEFLECTION, THEN CLICK [LOCK EXTREMES].";
            RefreshHeaderAndControls();
        }
        else
        {
            _sweepingExtremes = false;
            ApplySweepToAxis(0);
            ApplySweepToAxis(1);
            ApplySweepToAxis(2);
            ApplySweepToAxis(3);
            _wizardStatusLabel!.Text = "EXTREMES LOCKED. PROCEED TO [NEXT >] TO VERIFY STICK ASSIGNMENTS.";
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
            _wizardStatusLabel!.Text = $"ASSIGNED AXIS {bestIdx}. CHECK THE LIVE STICK PREVIEW ON THE RIGHT.";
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
                AuxSlot.ModeAcroTrainer => aux with { ModeAcroTrainer = binding },
                AuxSlot.ModeAngle => aux with { ModeAngle = binding },
                AuxSlot.ModeHorizon => aux with { ModeHorizon = binding },
                AuxSlot.Mode3D => aux with { Mode3D = binding },
                AuxSlot.Turtle => aux with { Turtle = binding },
                AuxSlot.Reset => aux with { Reset = binding },
                _ => aux,
            },
        };
    }

    private void OnSelectRadioMode(RadioMode mode)
    {
        _workingProfile = _workingProfile.ApplyRadioMode(mode);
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

        _wizardStatusLabel!.Text = "AUTO-DETECTED DEFAULT PROFILE APPLIED. PROCEED THROUGH STEPS OR SAVE ON STEP 5.";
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
        string devUpper = devName.ToUpperInvariant();
        string kindLabel = _workingProfile.Kind switch
        {
            ControllerKind.FpvRadioHid => "FPV RADIO HID",
            ControllerKind.DualShockGamepad => "DUALSHOCK / GAMEPAD",
            _ => "NO USB RADIO DETECTED — FALLBACK MODE",
        };
        Color kindColor = _workingProfile.Kind == ControllerKind.FpvRadioHid
            ? BmwMotorsportStyle.SemanticSuccess
            : (_workingProfile.Kind == ControllerKind.DualShockGamepad
                ? BmwMotorsportStyle.MBlueDark
                : BmwMotorsportStyle.MutedText);

        _deviceNameLabel!.Text = devUpper;
        _deviceKindBadge!.Text = kindLabel;
        _deviceKindBadge.AddThemeColorOverride("font_color", kindColor);
        _headerDeviceSummary!.Text = _workingProfile.Kind == ControllerKind.KeyboardMouse
            ? devUpper
            : $"{devUpper}  ·  {kindLabel}";

        for (int i = 0; i < 4; i++)
        {
            RadioMode m = (RadioMode)(i + 1);
            BmwMotorsportStyle.ApplyChipSelectedStyle(_radioModeChips[i], _workingProfile.RadioMode == m);
        }

        bool fullRange = _workingProfile.ThrottleMode == ThrottleMode.FullRange;
        BmwMotorsportStyle.ApplyChipSelectedStyle(_fullRangeChip!, fullRange);
        BmwMotorsportStyle.ApplyChipSelectedStyle(_springCenterChip!, !fullRange);

        // Step 2 readouts
        _centerReadoutLabel!.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"CENTERS: THR {_workingProfile.ThrottleAxis.Center:+0.00;-0.00;0.00}  ·  YAW {_workingProfile.YawAxis.Center:+0.00;-0.00;0.00}  ·  PIT {_workingProfile.PitchAxis.Center:+0.00;-0.00;0.00}  ·  ROL {_workingProfile.RollAxis.Center:+0.00;-0.00;0.00}");
        _sweepReadoutLabel!.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"RANGES: THR [{_workingProfile.ThrottleAxis.Min:0.00}..{_workingProfile.ThrottleAxis.Max:0.00}]  ·  ROL [{_workingProfile.RollAxis.Min:0.00}..{_workingProfile.RollAxis.Max:0.00}]");
        _sweepToggleBtn!.Text = _sweepingExtremes ? "LOCK EXTREMES (SWEEPING...)" : "START SWEEP EXTREMES";
        BmwMotorsportStyle.ApplyChipSelectedStyle(_sweepToggleBtn, _sweepingExtremes);

        // Step 3 axis rows
        for (int s = 0; s < 4; s++)
        {
            AxisCalibration cal = GetSlotCalibration(s);
            _assignAxisLabels[s].Text = $"AX {cal.AxisIndex}";
            _assignInvertBoxes[s].ButtonPressed = cal.Inverted;
            _assignDeadzoneSliders[s].Value = cal.Deadzone;
            _assignDeadzoneLabels[s].Text = cal.Deadzone.ToString("0.00", CultureInfo.InvariantCulture);
        }

        // Step 4 AUX rows
        AuxBindings aux = _workingProfile.Aux ?? new AuxBindings();
        _auxArmLabel!.Text = FormatAux(aux.Arm);
        _auxAcroTrainerLabel!.Text = FormatAux(aux.ModeAcroTrainer);
        _auxAngleLabel!.Text = FormatAux(aux.ModeAngle);
        _auxHorizonLabel!.Text = FormatAux(aux.ModeHorizon);
        _aux3DLabel!.Text = FormatAux(aux.Mode3D);
        _auxTurtleLabel!.Text = FormatAux(aux.Turtle);
        _auxResetLabel!.Text = FormatAux(aux.Reset);

        // Step 5 summary
        int boundAuxCount = 0;
        if (aux.Arm?.IsEnabled == true) boundAuxCount++;
        if (aux.ModeAcroTrainer?.IsEnabled == true) boundAuxCount++;
        if (aux.ModeAngle?.IsEnabled == true) boundAuxCount++;
        if (aux.ModeHorizon?.IsEnabled == true) boundAuxCount++;
        if (aux.Mode3D?.IsEnabled == true) boundAuxCount++;
        if (aux.Turtle?.IsEnabled == true) boundAuxCount++;
        if (aux.Reset?.IsEnabled == true) boundAuxCount++;

        _summaryTextLabel!.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"CONTROLLER:   {devName.ToUpperInvariant()} ({kindLabel})\n" +
            $"RADIO MODE:   MODE {(int)_workingProfile.RadioMode}   ·   THROTTLE: {(fullRange ? "FULL RANGE (-1..+1)" : "SPRING-CENTER ZERO")}\n" +
            $"STICK AXES:   THR AX {_workingProfile.ThrottleAxis.AxisIndex}  |  YAW AX {_workingProfile.YawAxis.AxisIndex}  |  PIT AX {_workingProfile.PitchAxis.AxisIndex}  |  ROL AX {_workingProfile.RollAxis.AxisIndex}\n" +
            $"AUX SWITCHES: {boundAuxCount} OF 7 BOUND");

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
        BmwMotorsportStyle.SetFullRect(this);
        Theme = BmwMotorsportStyle.GetTheme();

        AddChild(BmwMotorsportStyle.CreateScrimOverlay());

        var center = new CenterContainer();
        BmwMotorsportStyle.SetFullRect(center);
        AddChild(center);

        var wrapper = new VBoxContainer
        {
            CustomMinimumSize = new Vector2(1020f, 590f),
        };
        wrapper.AddThemeConstantOverride("separation", 0);
        center.AddChild(wrapper);

        wrapper.AddChild(BmwMotorsportStyle.CreateTricolorStripe(4f));

        var card = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        card.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceCard, BmwMotorsportStyle.BorderHairline, 1, 24, 18));
        wrapper.AddChild(card);

        var rootCol = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        rootCol.AddThemeConstantOverride("separation", 12);
        card.AddChild(rootCol);

        // Header
        var headerRow = new HBoxContainer();
        headerRow.AddThemeConstantOverride("separation", 12);
        rootCol.AddChild(headerRow);

        var title = BmwMotorsportStyle.CreateHeadingLabel("CONTROLLER CALIBRATION", 24, BmwMotorsportStyle.InkWhite);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        headerRow.AddChild(title);

        _headerDeviceSummary = BmwMotorsportStyle.CreateMonoLabel("KEYBOARD + MOUSE", 12, BmwMotorsportStyle.BodyText, HorizontalAlignment.Right);
        headerRow.AddChild(_headerDeviceSummary);

        // Top 5-step progress bar (clickable pills)
        var stepBar = new HBoxContainer();
        stepBar.AddThemeConstantOverride("separation", 6);
        rootCol.AddChild(stepBar);

        for (int i = 0; i < StepCount; i++)
        {
            int idx = i;
            var pill = new Button
            {
                Text = StepTitles[i],
                CustomMinimumSize = new Vector2(0f, 38f),
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                FocusMode = FocusModeEnum.All,
            };
            pill.Pressed += () => SelectStep(idx);
            _stepPillButtons[i] = pill;
            stepBar.AddChild(pill);
        }

        // Main Split: Left Active Step Content (~660px) | Right Persistent Live Monitor (280px)
        var split = new HBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        split.AddThemeConstantOverride("separation", 18);
        rootCol.AddChild(split);

        // LEFT: Status banner + Active Step Page ONLY
        var leftMain = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        leftMain.AddThemeConstantOverride("separation", 14);
        split.AddChild(leftMain);

        var statusBar = new PanelContainer();
        statusBar.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateAccentLeftBox(BmwMotorsportStyle.SurfaceSoft, BmwMotorsportStyle.MBlueDark, 14, 9));
        _wizardStatusLabel = BmwMotorsportStyle.CreateMonoLabel("READY", 12, BmwMotorsportStyle.InkWhite);
        _wizardStatusLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        statusBar.AddChild(_wizardStatusLabel);
        leftMain.AddChild(statusBar);

        var stepHost = new Control
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        leftMain.AddChild(stepHost);

        _stepPages[0] = BuildStep1ControllerPage();
        _stepPages[1] = BuildStep2CenterSweepPage();
        _stepPages[2] = BuildStep3AssignSticksPage();
        _stepPages[3] = BuildStep4AuxSwitchesPage();
        _stepPages[4] = BuildStep5VerifySavePage();

        foreach (Control page in _stepPages)
        {
            BmwMotorsportStyle.SetFullRect(page);
            stepHost.AddChild(page);
        }

        // RIGHT: Persistent 280px Live Raw Axes + Live StickOverlay Verification
        var rightPanel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(280f, 0f),
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        rightPanel.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceSoft, BmwMotorsportStyle.BorderStrong, 1, 14, 12));
        split.AddChild(rightPanel);

        var rightCol = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        rightCol.AddThemeConstantOverride("separation", 6);
        rightPanel.AddChild(rightCol);

        rightCol.AddChild(BmwMotorsportStyle.CreateHeadingLabel("LIVE RAW AXES (0..7)", 12, BmwMotorsportStyle.BodyText));

        for (int i = 0; i < VisibleAxisCount; i++)
        {
            var axRow = new HBoxContainer();
            axRow.AddThemeConstantOverride("separation", 6);
            rightCol.AddChild(axRow);

            var lbl = BmwMotorsportStyle.CreateMonoLabel($"AX {i}", 11, BmwMotorsportStyle.MutedText);
            lbl.CustomMinimumSize = new Vector2(36f, 0f);
            axRow.AddChild(lbl);

            var bar = new ProgressBar
            {
                MinValue = 0,
                MaxValue = 100,
                Value = 50,
                ShowPercentage = false,
                CustomMinimumSize = new Vector2(0f, 13f),
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
            };
            _axisBars[i] = bar;
            axRow.AddChild(bar);

            var valLbl = BmwMotorsportStyle.CreateMonoLabel(" 0.00", 11, BmwMotorsportStyle.InkWhite, HorizontalAlignment.Right);
            valLbl.CustomMinimumSize = new Vector2(44f, 0f);
            _axisValLabels[i] = valLbl;
            axRow.AddChild(valLbl);
        }

        rightCol.AddChild(new HSeparator());
        rightCol.AddChild(BmwMotorsportStyle.CreateHeadingLabel("LIVE STICK VERIFICATION", 12, BmwMotorsportStyle.BodyText));

        var previewCenter = new CenterContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        rightCol.AddChild(previewCenter);
        _stickPreview = new StickOverlay
        {
            BoxSize = 86f,
            BoxGap = 18f,
            ShowLabels = true,
        };
        previewCenter.AddChild(_stickPreview);

        rootCol.AddChild(new HSeparator());

        // Footer Navigation Row: CLOSE on left | < BACK + NEXT > / SAVE CALIBRATION on right
        var footerRow = new HBoxContainer();
        footerRow.AddThemeConstantOverride("separation", 10);
        rootCol.AddChild(footerRow);

        Button closeBtn = BmwMotorsportStyle.CreateSecondaryButton("CLOSE", () => Closed?.Invoke(), 42f);
        closeBtn.CustomMinimumSize = new Vector2(120f, 42f);
        footerRow.AddChild(closeBtn);

        footerRow.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });

        _backStepBtn = BmwMotorsportStyle.CreateSecondaryButton("< BACK", () => SelectStep(_currentStep - 1), 42f);
        _backStepBtn.CustomMinimumSize = new Vector2(130f, 42f);
        footerRow.AddChild(_backStepBtn);

        _nextStepBtn = BmwMotorsportStyle.CreatePrimaryButton("NEXT >", () => SelectStep(_currentStep + 1), 42f);
        _nextStepBtn.CustomMinimumSize = new Vector2(150f, 42f);
        _nextStepBtn.Alignment = HorizontalAlignment.Center;
        footerRow.AddChild(_nextStepBtn);

        _saveFooterBtn = BmwMotorsportStyle.CreatePrimaryButton("SAVE CALIBRATION", OnSaveCalibration, 42f);
        _saveFooterBtn.CustomMinimumSize = new Vector2(210f, 42f);
        _saveFooterBtn.Alignment = HorizontalAlignment.Center;
        _saveFooterBtn.AddThemeStyleboxOverride("normal", BmwMotorsportStyle.CreateAccentLeftBox(BmwMotorsportStyle.SurfaceElevated, BmwMotorsportStyle.MBlueDark, 16, 10));
        _saveFooterBtn.Visible = false;
        footerRow.AddChild(_saveFooterBtn);

        SelectStep(0);
    }

    private Control BuildStep1ControllerPage()
    {
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 16);

        // Detected Device Card
        var devCard = new PanelContainer();
        devCard.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceSoft, BmwMotorsportStyle.BorderHairline, 1, 18, 14));
        col.AddChild(devCard);

        var devRow = new HBoxContainer();
        devRow.AddThemeConstantOverride("separation", 12);
        devCard.AddChild(devRow);

        var devInfo = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        devInfo.AddThemeConstantOverride("separation", 4);
        devRow.AddChild(devInfo);

        devInfo.AddChild(BmwMotorsportStyle.CreateHeadingLabel("DETECTED INPUT DEVICE", 11, BmwMotorsportStyle.MutedText));
        _deviceNameLabel = BmwMotorsportStyle.CreateHeadingLabel("KEYBOARD + MOUSE", 18, BmwMotorsportStyle.InkWhite);
        _deviceKindBadge = BmwMotorsportStyle.CreateHeadingLabel("KEYBOARD + MOUSE", 12, BmwMotorsportStyle.MBlueDark);
        devInfo.AddChild(_deviceNameLabel);
        devInfo.AddChild(_deviceKindBadge);

        var btnCol = new HBoxContainer
        {
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
        };
        btnCol.AddThemeConstantOverride("separation", 8);
        devRow.AddChild(btnCol);

        Button refreshBtn = BmwMotorsportStyle.CreateSecondaryButton("REFRESH", () =>
        {
            _inputBridge?.RefreshConnectedControllers();
            if (_inputBridge is not null)
            {
                _workingProfile = _inputBridge.ActiveProfile;
                RefreshHeaderAndControls();
            }
        }, 40f);
        btnCol.AddChild(refreshBtn);

        Button autoBtn = BmwMotorsportStyle.CreateSecondaryButton("AUTO-DETECT DEFAULTS", OnAutoDetectDefaults, 40f);
        btnCol.AddChild(autoBtn);

        // Radio Mode
        var modeBox = new VBoxContainer();
        modeBox.AddThemeConstantOverride("separation", 8);
        col.AddChild(modeBox);
        modeBox.AddChild(BmwMotorsportStyle.CreateSectionHeader("RADIO STICK MODE (STANDARD FPV = MODE 2)", 13));

        var modeRow = new HBoxContainer();
        modeRow.AddThemeConstantOverride("separation", 8);
        modeBox.AddChild(modeRow);
        for (int i = 0; i < 4; i++)
        {
            RadioMode mode = (RadioMode)(i + 1);
            _radioModeChips[i] = BmwMotorsportStyle.CreateSelectableChip($"MODE {i + 1}", i == 1, () => OnSelectRadioMode(mode), 42f);
            _radioModeChips[i].SizeFlagsHorizontal = SizeFlags.ExpandFill;
            modeRow.AddChild(_radioModeChips[i]);
        }

        // Throttle Mode
        var thrBox = new VBoxContainer();
        thrBox.AddThemeConstantOverride("separation", 8);
        col.AddChild(thrBox);
        thrBox.AddChild(BmwMotorsportStyle.CreateSectionHeader("THROTTLE STICK MECHANISM", 13));

        var thrRow = new HBoxContainer();
        thrRow.AddThemeConstantOverride("separation", 10);
        thrBox.AddChild(thrRow);

        _fullRangeChip = BmwMotorsportStyle.CreateSelectableChip("FULL RANGE (-1..+1)  ·  FPV RADIO", true, () => OnSelectThrottleMode(ThrottleMode.FullRange), 44f);
        _springCenterChip = BmwMotorsportStyle.CreateSelectableChip("SPRING-CENTER ZERO  ·  DS4 / DS5 / XBOX", false, () => OnSelectThrottleMode(ThrottleMode.SpringCenterZero), 44f);
        _fullRangeChip.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _springCenterChip.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        thrRow.AddChild(_fullRangeChip);
        thrRow.AddChild(_springCenterChip);

        return col;
    }

    private Control BuildStep2CenterSweepPage()
    {
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 16);

        // Card A: Capture Centers
        var centerCard = new PanelContainer();
        centerCard.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceSoft, BmwMotorsportStyle.BorderHairline, 1, 18, 16));
        col.AddChild(centerCard);

        var centerCol = new VBoxContainer();
        centerCol.AddThemeConstantOverride("separation", 10);
        centerCard.AddChild(centerCol);

        centerCol.AddChild(BmwMotorsportStyle.CreateHeadingLabel("A. CAPTURE STICK CENTERS", 15, BmwMotorsportStyle.InkWhite));
        var centerDesc = BmwMotorsportStyle.CreateSubtleLabel(
            "Release Pitch, Roll, and Yaw sticks to their natural neutral center, then click Capture Centers.",
            13,
            BmwMotorsportStyle.BodyText);
        centerDesc.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        centerCol.AddChild(centerDesc);

        Button captureBtn = BmwMotorsportStyle.CreatePrimaryButton("CAPTURE CENTERS", OnCaptureCenters, 44f);
        captureBtn.Alignment = HorizontalAlignment.Center;
        centerCol.AddChild(captureBtn);

        _centerReadoutLabel = BmwMotorsportStyle.CreateMonoLabel("CENTERS: --", 12, BmwMotorsportStyle.MutedText);
        centerCol.AddChild(_centerReadoutLabel);

        // Card B: Sweep Extremes
        var sweepCard = new PanelContainer();
        sweepCard.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceSoft, BmwMotorsportStyle.BorderHairline, 1, 18, 16));
        col.AddChild(sweepCard);

        var sweepCol = new VBoxContainer();
        sweepCol.AddThemeConstantOverride("separation", 10);
        sweepCard.AddChild(sweepCol);

        sweepCol.AddChild(BmwMotorsportStyle.CreateHeadingLabel("B. SWEEP STICK EXTREMES", 15, BmwMotorsportStyle.InkWhite));
        var sweepDesc = BmwMotorsportStyle.CreateSubtleLabel(
            "Click Start Sweep, stir both gimbals fully into all 4 corners, then click Lock Extremes.",
            13,
            BmwMotorsportStyle.BodyText);
        sweepDesc.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        sweepCol.AddChild(sweepDesc);

        _sweepToggleBtn = BmwMotorsportStyle.CreateSelectableChip("START SWEEP EXTREMES", false, OnToggleSweepExtremes, 44f);
        sweepCol.AddChild(_sweepToggleBtn);

        _sweepReadoutLabel = BmwMotorsportStyle.CreateMonoLabel("RANGES: --", 12, BmwMotorsportStyle.MutedText);
        sweepCol.AddChild(_sweepReadoutLabel);

        return col;
    }

    private Control BuildStep3AssignSticksPage()
    {
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 12);

        col.AddChild(BmwMotorsportStyle.CreateSectionHeader("ASSIGN THROTTLE / YAW / PITCH / ROLL + INVERT & DEADZONE", 13));

        string[] slotNames = ["THROTTLE", "YAW", "PITCH", "ROLL"];
        for (int s = 0; s < 4; s++)
        {
            int slot = s;
            var rowCard = new PanelContainer();
            rowCard.AddThemeStyleboxOverride(
                "panel",
                BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceSoft, BmwMotorsportStyle.BorderStrong, 1, 14, 10));
            col.AddChild(rowCard);

            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 10);
            rowCard.AddChild(row);

            var nameLbl = BmwMotorsportStyle.CreateHeadingLabel(slotNames[s], 14, BmwMotorsportStyle.InkWhite);
            nameLbl.CustomMinimumSize = new Vector2(92f, 0f);
            row.AddChild(nameLbl);

            var prevAx = BmwMotorsportStyle.CreateSecondaryButton("-", () => CycleAxisIndex(slot, -1), 34f);
            prevAx.CustomMinimumSize = new Vector2(34f, 34f);
            row.AddChild(prevAx);

            var axLbl = BmwMotorsportStyle.CreateMonoLabel("AX 0", 13, BmwMotorsportStyle.InkWhite, HorizontalAlignment.Center);
            axLbl.CustomMinimumSize = new Vector2(48f, 0f);
            _assignAxisLabels[s] = axLbl;
            row.AddChild(axLbl);

            var nextAx = BmwMotorsportStyle.CreateSecondaryButton("+", () => CycleAxisIndex(slot, 1), 34f);
            nextAx.CustomMinimumSize = new Vector2(34f, 34f);
            row.AddChild(nextAx);

            var detectBtn = BmwMotorsportStyle.CreateSecondaryButton("DETECT", () => BeginDetectAxis(slot), 34f);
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

            row.AddChild(BmwMotorsportStyle.CreateSubtleLabel("DZ", 12, BmwMotorsportStyle.MutedText));

            var dzSlider = new HSlider
            {
                MinValue = 0f,
                MaxValue = 0.20f,
                Step = 0.01f,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
            };
            var dzVal = BmwMotorsportStyle.CreateMonoLabel("0.00", 12, BmwMotorsportStyle.BodyText, HorizontalAlignment.Right);
            dzVal.CustomMinimumSize = new Vector2(40f, 0f);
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

        return col;
    }

    private Control BuildStep4AuxSwitchesPage()
    {
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 6);

        col.AddChild(BmwMotorsportStyle.CreateSectionHeader("OPTIONAL AUX SWITCHES (ANALOG CH5–CH8 OR GAMEPAD BUTTONS)", 13));

        var modeHint = BmwMotorsportStyle.CreateSubtleLabel(
            "All Mode AUX switches default to OFF (guaranteed Pure Acro). Bind only if you want physical radio switches.",
            12,
            BmwMotorsportStyle.BodyText);
        modeHint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        col.AddChild(modeHint);

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        col.AddChild(scroll);

        var rowsCol = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        rowsCol.AddThemeConstantOverride("separation", 5);
        scroll.AddChild(rowsCol);

        rowsCol.AddChild(CreateAuxRow("ARM SWITCH", AuxSlot.Arm, out _auxArmLabel));
        rowsCol.AddChild(CreateAuxRow("MODE: ACRO TRAINER", AuxSlot.ModeAcroTrainer, out _auxAcroTrainerLabel));
        rowsCol.AddChild(CreateAuxRow("MODE: HORIZON", AuxSlot.ModeHorizon, out _auxHorizonLabel));
        rowsCol.AddChild(CreateAuxRow("MODE: ANGLE", AuxSlot.ModeAngle, out _auxAngleLabel));
        rowsCol.AddChild(CreateAuxRow("MODE: 3D INVERTED", AuxSlot.Mode3D, out _aux3DLabel));
        rowsCol.AddChild(CreateAuxRow("TURTLE MODE", AuxSlot.Turtle, out _auxTurtleLabel));
        rowsCol.AddChild(CreateAuxRow("RESET QUAD", AuxSlot.Reset, out _auxResetLabel));

        col.AddChild(BmwMotorsportStyle.CreateSubtleLabel(
            "AUX bindings are optional — keyboard shortcuts (R reset, M/TAB flight mode, F2 airmode, F turtle) remain available anytime.",
            11,
            BmwMotorsportStyle.MutedText));

        return col;
    }

    private Control BuildStep5VerifySavePage()
    {
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 16);

        col.AddChild(BmwMotorsportStyle.CreateSectionHeader("CALIBRATION SUMMARY", 13));

        var sumCard = new PanelContainer();
        sumCard.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceSoft, BmwMotorsportStyle.BorderHairline, 1, 18, 16));
        col.AddChild(sumCard);

        _summaryTextLabel = BmwMotorsportStyle.CreateMonoLabel("", 13, BmwMotorsportStyle.InkWhite);
        _summaryTextLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        sumCard.AddChild(_summaryTextLabel);

        var verifyNote = new PanelContainer();
        verifyNote.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateAccentLeftBox(BmwMotorsportStyle.SurfaceSoft, BmwMotorsportStyle.SemanticSuccess, 16, 12));
        var verifyLbl = BmwMotorsportStyle.CreateSubtleLabel(
            "Move both sticks now and confirm the Live Stick Verification dots on the right track smoothly in all directions. Click [SAVE CALIBRATION] below to persist to user://calibration.json.",
            13,
            BmwMotorsportStyle.BodyText);
        verifyLbl.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        verifyNote.AddChild(verifyLbl);
        col.AddChild(verifyNote);

        return col;
    }

    private PanelContainer CreateAuxRow(string title, AuxSlot slot, out Label statusLabel)
    {
        var rowCard = new PanelContainer();
        rowCard.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceSoft, BmwMotorsportStyle.BorderStrong, 1, 12, 5));

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        rowCard.AddChild(row);

        var lbl = BmwMotorsportStyle.CreateHeadingLabel(title, 12, BmwMotorsportStyle.InkWhite);
        lbl.CustomMinimumSize = new Vector2(168f, 0f);
        row.AddChild(lbl);

        statusLabel = BmwMotorsportStyle.CreateMonoLabel("UNBOUND", 12, BmwMotorsportStyle.BodyText);
        statusLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(statusLabel);

        row.AddChild(BmwMotorsportStyle.CreateSecondaryButton("CAPTURE", () => BeginCaptureAux(slot), 28f));
        row.AddChild(BmwMotorsportStyle.CreateSecondaryButton("CLEAR", () => ClearAux(slot), 28f));
        return rowCard;
    }
}
