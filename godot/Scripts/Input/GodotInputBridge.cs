using System;
using System.IO;
using Godot;
using HolyFpv.Core.Input;
using HolyFpv.Core.Physics;
using GodotInput = global::Godot.Input;

namespace HolyFpv.Godot.Input;

/// <summary>
/// Universal input bridge connecting SDL2 joypads / USB HID FPV radios and Keyboard+Mouse
/// to <see cref="InputProcessor"/>, <see cref="KbmFlightMapper"/>, and <see cref="CalibrationStore"/>.
/// </summary>
public partial class GodotInputBridge : Node
{
    [Signal]
    public delegate void ControllerChangedEventHandler(int joypadId, string deviceName, bool usingKeyboardMouse);

    [Signal]
    public delegate void ResetRequestedEventHandler();

    [Signal]
    public delegate void CameraModeCycleRequestedEventHandler();

    [Signal]
    public delegate void CameraUptiltAdjustRequestedEventHandler(float deltaDeg);

    [Signal]
    public delegate void TimeTrialToggleRequestedEventHandler();

    [Signal]
    public delegate void OsdCycleRequestedEventHandler();

    [Signal]
    public delegate void PauseToggleRequestedEventHandler();

    [Signal]
    public delegate void FlightModeChangedEventHandler(int flightMode);

    [Signal]
    public delegate void AirmodeToggleRequestedEventHandler();

    private const int RawAxisCount = 10;
    private const int RawButtonCount = 24;
    private const float UptiltStepDeg = 5f;

    private readonly InputProcessor _processor = new();
    private CalibrationStore? _calibrationStore;
    private ControllerProfile? _savedProfile;
    private ControllerProfile _activeProfile = CreateKeyboardMouseProfile();

    private StickCommand? _syntheticOverride;
    private Vector2 _accumulatedMouseDelta;
    private bool _pendingReset;
    private bool _prevJoyReset;
    private bool _keyboardArmed = true;
    private bool _joyArmXor;
    private FlightMode _keyboardFlightMode = FlightMode.Acro;
    private bool _keyboardModeOverrideActive;
    private FlightMode? _lastJoyRequestedMode;
    private bool _initialized;
    private bool _joySignalConnected;
    private ulong _lastPolledPhysicsFrame = ulong.MaxValue;
    private int _discardMouseMotionRenderFrames;
    private float _discardMouseMotionSec;

    private bool IsDiscardingMouseWarp =>
        _discardMouseMotionRenderFrames > 0 || _discardMouseMotionSec > 0f;

    public ControllerProfile ActiveProfile
    {
        get => _activeProfile;
        set
        {
            _activeProfile = value ?? CreateKeyboardMouseProfile();
            UpdateMouseCaptureState();
        }
    }

    public int ActiveJoypadId { get; private set; } = -1;

    public string ActiveDeviceName { get; private set; } = "Keyboard + Mouse";

    public bool UsingKeyboardMouse =>
        ActiveJoypadId < 0 || _activeProfile.Kind == ControllerKind.KeyboardMouse;

    public KbmFlightMapper KbmMapper { get; } = new();

    public bool IsFlightInputPaused { get; private set; }

    public RawInputFrame LastRawFrame { get; private set; } = new();

    public StickCommand CurrentCommand { get; private set; } = StickCommand.Neutral;

    public FlightMode SelectedFlightMode { get; private set; } = FlightMode.Acro;

    public void SetFlightMode(FlightMode mode)
    {
        _keyboardFlightMode = mode;
        SelectedFlightMode = mode;
        _keyboardModeOverrideActive = true;
        EmitSignal(SignalName.FlightModeChanged, (int)mode);
    }

    public override void _Ready()
    {
        EnsureInitialized();
    }

    public override void _ExitTree()
    {
        if (_joySignalConnected)
        {
            GodotInput.Singleton.JoyConnectionChanged -= OnJoyConnectionChanged;
            _joySignalConnected = false;
        }
    }

    public override void _Input(InputEvent @event)
    {
        EnsureInitialized();

        if (@event is InputEventMouseMotion mouseMotion)
        {
            if (!IsFlightInputPaused && UsingKeyboardMouse && !IsDiscardingMouseWarp)
            {
                _accumulatedMouseDelta += mouseMotion.Relative;
            }

            return;
        }

        if (@event is not InputEventKey keyEvent || !keyEvent.Pressed || keyEvent.Echo)
        {
            return;
        }

        Key key = keyEvent.PhysicalKeycode != Key.None ? keyEvent.PhysicalKeycode : keyEvent.Keycode;

        if (key == Key.Escape)
        {
            EmitSignal(SignalName.PauseToggleRequested);
            return;
        }

        if (key == Key.F1)
        {
            EmitSignal(SignalName.OsdCycleRequested);
            return;
        }

        if (IsFlightInputPaused)
        {
            return;
        }

        switch (key)
        {
            case Key.R:
                _pendingReset = true;
                EmitSignal(SignalName.ResetRequested);
                break;

            case Key.B:
                if (UsingKeyboardMouse)
                {
                    _keyboardArmed = !_keyboardArmed;
                }
                else
                {
                    _joyArmXor = !_joyArmXor;
                }
                break;

            case Key.Tab:
            case Key.M:
                SetFlightMode(CycleFlightMode(_keyboardFlightMode));
                break;

            case Key.F2:
                EmitSignal(SignalName.AirmodeToggleRequested);
                break;

            case Key.C:
                EmitSignal(SignalName.CameraModeCycleRequested);
                break;

            case Key.Bracketleft:
                EmitSignal(SignalName.CameraUptiltAdjustRequested, -UptiltStepDeg);
                break;

            case Key.Bracketright:
                EmitSignal(SignalName.CameraUptiltAdjustRequested, UptiltStepDeg);
                break;

            case Key.T:
                EmitSignal(SignalName.TimeTrialToggleRequested);
                break;
        }
    }

    public override void _Process(double delta)
    {
        if (_discardMouseMotionRenderFrames > 0)
        {
            _discardMouseMotionRenderFrames--;
            _accumulatedMouseDelta = Vector2.Zero;
        }

        if (_discardMouseMotionSec > 0f)
        {
            float dt = (float)delta;
            _discardMouseMotionSec = float.IsFinite(dt) && dt > 0f
                ? MathF.Max(0f, _discardMouseMotionSec - dt)
                : 0f;
            _accumulatedMouseDelta = Vector2.Zero;
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        EnsureInitialized();
        PollInput((float)delta);
    }

    /// <summary>
    /// Polls active input devices once per physics frame (safe to call explicitly from DroneRig
    /// before stepping physics so execution order is deterministic).
    /// </summary>
    public StickCommand PollInput(float dt)
    {
        EnsureInitialized();

        ulong currentFrame = Engine.GetPhysicsFrames();
        if (_lastPolledPhysicsFrame == currentFrame)
        {
            return CurrentCommand;
        }

        _lastPolledPhysicsFrame = currentFrame;

        if (IsDiscardingMouseWarp)
        {
            _accumulatedMouseDelta = Vector2.Zero;
        }

        if (IsFlightInputPaused)
        {
            // Keep LastRawFrame live while flight input is paused so Calibration Wizard can read sticks!
            PollRawJoypadFrame();
            _accumulatedMouseDelta = Vector2.Zero;
            _pendingReset = false;
            CurrentCommand = StickCommand.Neutral;
            return CurrentCommand;
        }

        if (_syntheticOverride.HasValue)
        {
            CurrentCommand = _syntheticOverride.Value;
            return CurrentCommand;
        }

        bool resetNow = _pendingReset;
        _pendingReset = false;

        if (!UsingKeyboardMouse && ActiveJoypadId >= 0)
        {
            RawInputFrame raw = ReadJoypadFrame(ActiveJoypadId);
            LastRawFrame = raw;

            StickCommand joyCmd = _processor.Process(raw, _activeProfile);

            bool joyResetEdge = joyCmd.ResetTriggered && !_prevJoyReset;
            _prevJoyReset = joyCmd.ResetTriggered;
            bool mergedReset = resetNow || joyResetEdge;
            if (joyResetEdge && !resetNow)
            {
                EmitSignal(SignalName.ResetRequested);
            }

            if (joyCmd.RequestedFlightMode != _lastJoyRequestedMode)
            {
                _lastJoyRequestedMode = joyCmd.RequestedFlightMode;
                if (joyCmd.RequestedFlightMode.HasValue)
                {
                    _keyboardFlightMode = joyCmd.RequestedFlightMode.Value;
                    SelectedFlightMode = _keyboardFlightMode;
                    _keyboardModeOverrideActive = false;
                    EmitSignal(SignalName.FlightModeChanged, (int)SelectedFlightMode);
                }
            }

            FlightMode effectiveMode = _keyboardModeOverrideActive
                ? _keyboardFlightMode
                : (joyCmd.RequestedFlightMode ?? _keyboardFlightMode);
            SelectedFlightMode = effectiveMode;

            bool turtle = joyCmd.TurtleSwitch || IsKeyDown(Key.F);
            bool arm = _joyArmXor ? !joyCmd.ArmSwitch : joyCmd.ArmSwitch;

            CurrentCommand = joyCmd with
            {
                ArmSwitch = arm,
                TurtleSwitch = turtle,
                ResetTriggered = mergedReset,
                RequestedFlightMode = effectiveMode,
            };
            return CurrentCommand;
        }

        // Keyboard + Mouse path
        Vector2 mouseDelta = _accumulatedMouseDelta;
        _accumulatedMouseDelta = Vector2.Zero;

        LastRawFrame = new RawInputFrame
        {
            Axes = Array.Empty<float>(),
            Buttons = Array.Empty<bool>(),
            DeviceName = ActiveDeviceName,
            DeviceGuid = "kbm",
        };

        SelectedFlightMode = _keyboardFlightMode;
        CurrentCommand = KbmMapper.Update(
            throttleUp: IsKeyDown(Key.W),
            throttleDown: IsKeyDown(Key.S),
            boost: IsKeyDown(Key.Shift),
            cutThrottle: IsKeyDown(Key.Space),
            yawLeft: IsKeyDown(Key.A),
            yawRight: IsKeyDown(Key.D),
            mouseDeltaX: mouseDelta.X,
            mouseDeltaY: mouseDelta.Y,
            dt: dt,
            armSwitch: _keyboardArmed,
            turtleSwitch: IsKeyDown(Key.F),
            resetTriggered: resetNow,
            requestedMode: _keyboardFlightMode);

        return CurrentCommand;
    }

    public void SetFlightInputPaused(bool paused)
    {
        EnsureInitialized();
        IsFlightInputPaused = paused;
        KbmMapper.ResetMouseStick();
        _accumulatedMouseDelta = Vector2.Zero;
        _pendingReset = false;

        if (paused)
        {
            CurrentCommand = StickCommand.Neutral;
            if (!IsHeadless())
            {
                GodotInput.MouseMode = GodotInput.MouseModeEnum.Visible;
            }
        }
        else
        {
            ArmMouseWarpGuard();
            UpdateMouseCaptureState();
        }
    }

    /// <summary>
    /// Reads and updates <see cref="LastRawFrame"/> from the active joypad immediately
    /// (safe to call from UI Calibration Wizard even when flight input or SceneTree is paused).
    /// </summary>
    public RawInputFrame PollRawJoypadFrame()
    {
        EnsureInitialized();
        if (ActiveJoypadId >= 0)
        {
            LastRawFrame = ReadJoypadFrame(ActiveJoypadId);
        }
        else
        {
            LastRawFrame = new RawInputFrame
            {
                Axes = Array.Empty<float>(),
                Buttons = Array.Empty<bool>(),
                DeviceName = ActiveDeviceName,
                DeviceGuid = "kbm",
            };
        }

        return LastRawFrame;
    }

    public void SaveActiveProfile()
    {
        EnsureInitialized();
        if (_calibrationStore is null)
        {
            return;
        }

        try
        {
            _calibrationStore.Save(_activeProfile);
            _savedProfile = _activeProfile;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"GodotInputBridge: Could not save calibration profile ({ex.Message}).");
        }
    }

    public void SetSyntheticOverride(StickCommand? command)
    {
        EnsureInitialized();
        _syntheticOverride = command;
        _lastPolledPhysicsFrame = ulong.MaxValue;
        CurrentCommand = command ?? StickCommand.Neutral;
    }

    /// <summary>
    /// Refreshes connected joypad discovery and auto-detects/loads the appropriate profile.
    /// </summary>
    public void RefreshConnectedControllers()
    {
        EnsureInitialized();
        var joypads = GodotInput.GetConnectedJoypads();

        if (joypads.Count > 0)
        {
            int chosenId = joypads[0];
            string deviceName = GodotInput.GetJoyName(chosenId);
            if (string.IsNullOrWhiteSpace(deviceName))
            {
                deviceName = $"Controller {chosenId}";
            }

            ActiveJoypadId = chosenId;
            ActiveDeviceName = deviceName;
            _activeProfile = ResolveProfileForDevice(deviceName);
            _prevJoyReset = false;
            _joyArmXor = false;
        }
        else
        {
            ActiveJoypadId = -1;
            ActiveDeviceName = "Keyboard + Mouse";
            _activeProfile = _savedProfile is { Kind: ControllerKind.KeyboardMouse }
                ? _savedProfile
                : CreateKeyboardMouseProfile();
        }

        UpdateMouseCaptureState();
        EmitSignal(SignalName.ControllerChanged, ActiveJoypadId, ActiveDeviceName, UsingKeyboardMouse);
    }

    private void EnsureInitialized()
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;
        ProcessMode = ProcessModeEnum.Always;
        string calibrationPath = ProjectSettings.GlobalizePath("user://calibration.json");
        _calibrationStore = new CalibrationStore(calibrationPath);
        _savedProfile = _calibrationStore.Load();

        GodotInput.Singleton.JoyConnectionChanged += OnJoyConnectionChanged;
        _joySignalConnected = true;

        RefreshConnectedControllers();
    }

    private void OnJoyConnectionChanged(long device, bool connected)
    {
        if (connected && ActiveJoypadId < 0)
        {
            RefreshConnectedControllers();
        }
        else if (!connected && device == ActiveJoypadId)
        {
            RefreshConnectedControllers();
        }
        else if (connected)
        {
            // Keep existing active controller if still valid; refresh if it disconnected.
            var joypads = GodotInput.GetConnectedJoypads();
            if (!joypads.Contains(ActiveJoypadId))
            {
                RefreshConnectedControllers();
            }
        }
    }

    private ControllerProfile ResolveProfileForDevice(string deviceName)
    {
        if (_savedProfile is not null && _savedProfile.Kind != ControllerKind.KeyboardMouse)
        {
            bool matchesPattern = !string.IsNullOrWhiteSpace(_savedProfile.DeviceNamePattern) &&
                deviceName.Contains(_savedProfile.DeviceNamePattern, StringComparison.OrdinalIgnoreCase);
            bool matchesName = string.Equals(_savedProfile.ProfileName, deviceName, StringComparison.OrdinalIgnoreCase);

            if (matchesPattern || matchesName)
            {
                return _savedProfile;
            }
        }

        return _processor.DetectDefaultProfile(deviceName);
    }

    private static RawInputFrame ReadJoypadFrame(int joypadId)
    {
        var axes = new float[RawAxisCount];
        for (int i = 0; i < RawAxisCount; i++)
        {
            axes[i] = GodotInput.GetJoyAxis(joypadId, (JoyAxis)i);
        }

        var buttons = new bool[RawButtonCount];
        for (int i = 0; i < RawButtonCount; i++)
        {
            buttons[i] = GodotInput.IsJoyButtonPressed(joypadId, (JoyButton)i);
        }

        return new RawInputFrame
        {
            Axes = axes,
            Buttons = buttons,
            DeviceName = GodotInput.GetJoyName(joypadId),
            DeviceGuid = GodotInput.GetJoyGuid(joypadId),
        };
    }

    private void UpdateMouseCaptureState()
    {
        if (IsHeadless())
        {
            return;
        }

        if (!IsFlightInputPaused && UsingKeyboardMouse)
        {
            if (GodotInput.MouseMode != GodotInput.MouseModeEnum.Captured)
            {
                ArmMouseWarpGuard();
            }

            _accumulatedMouseDelta = Vector2.Zero;
            GodotInput.MouseMode = GodotInput.MouseModeEnum.Captured;
        }
        else
        {
            GodotInput.MouseMode = GodotInput.MouseModeEnum.Visible;
        }
    }

    private void ArmMouseWarpGuard()
    {
        _discardMouseMotionRenderFrames = 2;
        _discardMouseMotionSec = 0.06f;
        _accumulatedMouseDelta = Vector2.Zero;
    }

    private static bool IsKeyDown(Key key) => GodotInput.IsPhysicalKeyPressed(key);

    private static bool IsHeadless() =>
        string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase);

    private static FlightMode CycleFlightMode(FlightMode current) => current switch
    {
        FlightMode.Acro => FlightMode.AcroTrainer,
        FlightMode.AcroTrainer => FlightMode.Horizon,
        FlightMode.Horizon => FlightMode.Angle,
        FlightMode.Angle => FlightMode.Inverted3D,
        FlightMode.Inverted3D => FlightMode.Acro,
        _ => FlightMode.Acro,
    };

    private static ControllerProfile CreateKeyboardMouseProfile() => new()
    {
        ProfileName = "Keyboard + Mouse",
        DeviceNamePattern = "Keyboard + Mouse",
        Kind = ControllerKind.KeyboardMouse,
        RadioMode = RadioMode.Mode2,
        ThrottleMode = ThrottleMode.FullRange,
    };
}
