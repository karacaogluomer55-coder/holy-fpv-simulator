using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Godot;
using HolyFpv.Core.Builder;
using HolyFpv.Core.Components;
using HolyFpv.Core.Input;
using HolyFpv.Core.Physics;
using HolyFpv.Core.Presets;
using HolyFpv.Core.Race;
using HolyFpv.Core.UI;
using HolyFpv.Core.Video;
using HolyFpv.Godot.Builder;
using HolyFpv.Godot.Camera;
using HolyFpv.Godot.Maps;
using HolyFpv.Godot.Race;
using HolyFpv.Godot.Simulation;
using NumQuat = System.Numerics.Quaternion;
using NumVec3 = System.Numerics.Vector3;

namespace HolyFpv.Godot.UI;

public enum GameScreenState
{
    MainMenu = 0,
    FlyingFreestyle = 1,
    FlyingTimeTrial = 2,
    Paused = 3,
    Tuning = 4,
    Calibration = 5,
    Settings = 6,
    RaceSummary = 7,
    TrackBuilder = 8,
    PlaySetup = 9,
}

/// <summary>
/// Root game host orchestrating the live 3D menu orbit, BandoFactory &amp; StadiumArena maps,
/// Stadium Track &amp; Texture Builder, Freestyle &amp; Time Trial flight loops, Betaflight OSD (CanvasLayer 5),
/// BMW M menus (CanvasLayer 10), pause/focus safety (Review Focus #4/#5), hotkeys, presets, audio, and graphics quality settings.
/// </summary>
public partial class MainController : Node3D
{
    private const string BandoMapScenePath = "res://Scenes/Maps/BandoFactory.tscn";
    private const string StadiumMapScenePath = "res://Scenes/Maps/StadiumArena.tscn";
    private const string DroneScenePath = "res://Scenes/Drone/DroneRig.tscn";

    private readonly List<float> _currentRunLapTimes = new();

    private MapId _activeMap = MapId.BandoFactory;
    private Node3D? _mapInstance;
    private StadiumArenaController? _stadiumArena;
    private AtmosphereController? _atmosphere;
    private RaceCourseManager? _raceManager;
    private DirectionalLight3D? _sunLight;
    private WorldEnvironment? _worldEnv;
    private DroneRig? _drone;
    private Camera3D? _orbitMenuCamera;
    private TrackBuilderController? _trackBuilder;

    private CanvasLayer? _osdLayer;
    private BetaflightOsd? _osd;
    private CanvasLayer? _menuLayer;
    private MainMenu? _mainMenu;
    private PlaySetupPanel? _playSetupPanel;
    private PauseMenu? _pauseMenu;
    private TuningPanel? _tuningPanel;
    private CalibrationWizard? _calibrationWizard;
    private SettingsPanel? _settingsPanel;
    private RaceSummary? _raceSummary;
    private TrackBuilderHud? _trackBuilderHud;

    private PresetStore? _presetStore;
    private RaceRecordStore? _recordStore;
    private QuadParameters _activePreset = DronePresetCatalog.Freestyle5In6S;
    private string _activeHandlingPresetId = FlightHandlingPresetCatalog.FreestyleFlowId;
    private SimGameplayOptions _simOptions = new(DamageEnabled: false, InfiniteBattery: true, RequireManualArm: false);

    private GameScreenState _currentState = GameScreenState.MainMenu;
    private GameScreenState _activeFlightState = GameScreenState.FlyingFreestyle;
    private GameScreenState _subPanelReturnState = GameScreenState.MainMenu;
    private RaceFormat _activeRaceFormat = RaceFormat.ThreeLapRace;

    private Transform3D _spawnTransform = Transform3D.Identity;
    private Vector3 _prevDronePos;
    private float _flightTimeSec;
    private float _orbitAngle = 0.65f;
    private bool _freestyleGatesVisible = true;
    private bool _initialized;

    // --verify-visual live Forward+ GPU v4.0.0 6-screenshot & 4-tier Vega 8 FPS benchmark harness
    private enum VisualVerifyStage
    {
        Inactive = 0,
        DroneCloseup5InSettle = 1,
        WorkbenchUiSettle = 2,
        LongRange7InCloseupSettle = 3,
        BenchMedium = 4,
        BenchHighNative = 5,
        BenchHighFsr80 = 6,
        BenchUltra = 7,
        BandoOverpassGroundSettle = 8,
        BandoWaterTowerRallySettle = 9,
        AnalogGoggleMegaFactorySettle = 10,
        Done = 11,
    }

    private VisualVerifyStage _verifyStage = VisualVerifyStage.Inactive;
    private string _verifyScreenshotDir = string.Empty;
    private bool _verifyCameraLocked;
    private int _verifyFrameCounter;
    private double _verifyElapsedSec;
    private ulong _verifyLastTickUsec;
    private bool _verifySkipNextFpsSample;
    private readonly List<double> _verifyFrameTimesSec = new();
    private double _verifyDrawCallsSum;
    private double _verifyPrimitivesSum;
    private double _verifyObjectsSum;
    private double _verifyGpuMsSum;
    private double _verifyCpuMsSum;
    private double _verifyPhysMsSum;
    private double _verifyProcMsSum;
    private int _verifyPerfSampleCount;

    public GameScreenState CurrentState => _currentState;

    public DroneRig Drone
    {
        get
        {
            EnsureInitialized();
            return _drone!;
        }
    }

    public RaceCourseManager RaceManager
    {
        get
        {
            EnsureInitialized();
            return _raceManager!;
        }
    }

    public BetaflightOsd Osd
    {
        get
        {
            EnsureInitialized();
            return _osd!;
        }
    }

    public SettingsPanel SettingsPanel
    {
        get
        {
            EnsureInitialized();
            return _settingsPanel!;
        }
    }

    public TuningPanel TuningPanel
    {
        get
        {
            EnsureInitialized();
            return _tuningPanel!;
        }
    }

    public CalibrationWizard CalibrationWizard
    {
        get
        {
            EnsureInitialized();
            return _calibrationWizard!;
        }
    }

    public MainMenu MainMenu
    {
        get
        {
            EnsureInitialized();
            return _mainMenu!;
        }
    }

    public PlaySetupPanel PlaySetupPanel
    {
        get
        {
            EnsureInitialized();
            return _playSetupPanel!;
        }
    }

    public PauseMenu PauseMenu
    {
        get
        {
            EnsureInitialized();
            return _pauseMenu!;
        }
    }

    public RaceSummary RaceSummary
    {
        get
        {
            EnsureInitialized();
            return _raceSummary!;
        }
    }

    public TrackBuilderController TrackBuilder
    {
        get
        {
            EnsureInitialized();
            return _trackBuilder!;
        }
    }

    public TrackBuilderHud TrackBuilderHud
    {
        get
        {
            EnsureInitialized();
            return _trackBuilderHud!;
        }
    }

    public MapId ActiveMap => _activeMap;

    public StadiumArenaController? StadiumArena => _stadiumArena;

    public DirectionalLight3D? SunLight => _sunLight;

    public WorldEnvironment? WorldEnv => _worldEnv;

    public AtmosphereController? Atmosphere => _atmosphere;

    public bool IsFlightPaused => _currentState is not (GameScreenState.FlyingFreestyle or GameScreenState.FlyingTimeTrial);

    public override void _Ready()
    {
        EnsureInitialized();
        if (HasVerifyVisualArg())
        {
            BeginVisualVerification();
        }
    }

    public override void _ExitTree()
    {
        if (IsInsideTree())
        {
            GetTree().Paused = false;
        }
    }

    public override void _Notification(int what)
    {
        if (what == (long)NotificationApplicationFocusOut || what == (long)NotificationApplicationPaused)
        {
            if (_currentState is GameScreenState.FlyingFreestyle or GameScreenState.FlyingTimeTrial)
            {
                PauseFlight();
            }
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (!_initialized || @event is not InputEventKey keyEvent || !keyEvent.Pressed || keyEvent.Echo)
        {
            return;
        }

        Key key = keyEvent.PhysicalKeycode != Key.None ? keyEvent.PhysicalKeycode : keyEvent.Keycode;

        if (_currentState == GameScreenState.Paused)
        {
            if (key == Key.R)
            {
                HandleResetRequested();
                return;
            }

            if (key == Key.G && _activeFlightState == GameScreenState.FlyingFreestyle)
            {
                ToggleFreestyleGates();
                return;
            }
        }

        if (_currentState == GameScreenState.FlyingFreestyle && key == Key.G)
        {
            ToggleFreestyleGates();
            return;
        }

        if (_currentState == GameScreenState.FlyingTimeTrial && key == Key.F3)
        {
            ToggleGhost();
            return;
        }

        if (_currentState == GameScreenState.RaceSummary && key == Key.R)
        {
            StartTimeTrial(_activeRaceFormat);
        }
    }

    public override void _Process(double delta)
    {
        if (!_initialized)
        {
            return;
        }

        float dt = float.IsFinite((float)delta) && delta > 0 ? (float)delta : 1f / 60f;

        if (IsMenuOrbitVisible())
        {
            UpdateOrbitMenuCamera(dt);
        }

        if (_osd is not null && _osdLayer is not null && _osdLayer.Visible && _drone is not null && _raceManager is not null)
        {
            _osd.UpdateTelemetry(
                _drone,
                _raceManager.Session,
                _activeFlightState == GameScreenState.FlyingTimeTrial,
                _flightTimeSec,
                dt);
        }

        if (_verifyStage != VisualVerifyStage.Inactive)
        {
            StepVisualVerification(delta);
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!_initialized || _drone is null || _raceManager is null)
        {
            return;
        }

        if (GetTree().Paused || _currentState is not (GameScreenState.FlyingFreestyle or GameScreenState.FlyingTimeTrial))
        {
            return;
        }

        float dt = (float)delta;
        _flightTimeSec += dt;

        if (_currentState == GameScreenState.FlyingTimeTrial)
        {
            if (_raceManager.Session.State == RaceState.Countdown)
            {
                // Hold drone cleanly immobilized on launchpad during 3-2-1 countdown
                if (!_drone.Freeze)
                {
                    _drone.Freeze = true;
                }

                _drone.GlobalTransform = _spawnTransform;
                _drone.LinearVelocity = Vector3.Zero;
                _drone.AngularVelocity = Vector3.Zero;
                _prevDronePos = _spawnTransform.Origin;

                Quaternion spawnRot = _spawnTransform.Basis.Orthonormalized().GetRotationQuaternion();
                _raceManager.UpdateDronePose(_spawnTransform.Origin, _spawnTransform.Origin, spawnRot, dt);

                if (_raceManager.Session.State == RaceState.Running)
                {
                    _drone.Freeze = false;
                    _drone.ResetToSpawn(_spawnTransform);
                    _prevDronePos = _spawnTransform.Origin;
                }

                return;
            }

            if (_drone.Freeze)
            {
                _drone.Freeze = false;
            }

            if (_raceManager.Session.State == RaceState.Running)
            {
                Vector3 currPos = _drone.GlobalPosition;
                Quaternion currRot = _drone.GlobalBasis.Orthonormalized().GetRotationQuaternion();
                _raceManager.UpdateDronePose(_prevDronePos, currPos, currRot, dt);
                _prevDronePos = currPos;
            }
        }
    }

    // === Public State Transition & Action API ===

    public void SwitchMap(MapId targetMap)
    {
        EnsureInitialized();
        if (_activeMap == targetMap && _mapInstance is not null && GodotObject.IsInstanceValid(_mapInstance))
        {
            return;
        }

        LoadMapScene(targetMap);

        if (_settingsPanel is not null)
        {
            ApplySettings(_settingsPanel.CurrentSettings);
        }

        _drone!.Freeze = false;
        _drone.ResetToSpawn(_spawnTransform);
        _prevDronePos = _spawnTransform.Origin;

        if (_currentState == GameScreenState.MainMenu || _currentState == GameScreenState.PlaySetup)
        {
            UpdateOrbitMenuCamera(0f);
        }

        RefreshMainMenuStatus();
    }

    public void EnterTrackBuilder()
    {
        EnsureInitialized();
        if (_activeMap != MapId.StadiumArena)
        {
            SwitchMap(MapId.StadiumArena);
        }

        _currentState = GameScreenState.TrackBuilder;
        _raceManager?.ClearCourse();
        _raceManager?.SetGatesVisible(false);
        _currentRunLapTimes.Clear();
        _flightTimeSec = 0f;

        // Review Focus #4: Release mouse capture, zero KBM sticks, pause DroneRig cleanly
        _drone!.SetInputPaused(true);
        _drone.Freeze = false;
        _drone.CameraRig.OverlaySuppressed = true;
        _drone.CameraRig.FisheyeEnabled = false;
        _drone.CameraRig.ActiveCamera.Current = false;
        _orbitMenuCamera!.Current = false;
        GetTree().Paused = true;

        _trackBuilder!.SetBuilderActive(true);
        _trackBuilder.EditorCamera.Current = true;
        _trackBuilderHud!.RefreshFromController();
        SyncScreenVisibility();
    }

    public void StartStadiumTestFly()
    {
        EnsureInitialized();
        if (_activeMap != MapId.StadiumArena)
        {
            SwitchMap(MapId.StadiumArena);
        }

        _trackBuilder!.SetBuilderActive(false);
        _trackBuilder.EditorCamera.Current = false;

        SyncStadiumCourseForFreestyle();
        StartFreestyle();
    }

    /// <summary>
    /// Compiles the current Stadium Track Builder layout into a playable <see cref="RaceCourse"/>
    /// and launches Time Trial racing. Returns <c>false</c> cleanly with status
    /// <c>"PLACE AT LEAST 2 GATES TO RACE"</c> if fewer than 2 gates exist (Review Focus #3).
    /// </summary>
    public bool StartStadiumCustomRace(RaceFormat format = RaceFormat.ThreeLapRace)
    {
        EnsureInitialized();
        if (_activeMap != MapId.StadiumArena)
        {
            SwitchMap(MapId.StadiumArena);
        }

        TrackCourseBuildResult build = _trackBuilder!.BuildCurrentRaceCourse();
        if (!build.Success || build.Course is null)
        {
            string msg = build.ErrorMessage ?? CustomTrackDefinition.InsufficientGatesErrorMessage;
            _trackBuilderHud!.ShowStatusToast(msg, isError: true, durationSec: 4.5f);
            return false;
        }

        _trackBuilder.SetBuilderActive(false);
        _trackBuilder.EditorCamera.Current = false;

        StartTimeTrial(format);
        return true;
    }

    public void StartFreestyle()
    {
        EnsureInitialized();
        _trackBuilder!.SetBuilderActive(false);
        _trackBuilder.EditorCamera.Current = false;

        if (_activeMap == MapId.StadiumArena)
        {
            SyncStadiumCourseForFreestyle();
        }

        _activeFlightState = GameScreenState.FlyingFreestyle;
        _raceManager!.StopTimeTrial();
        _raceManager.SetGatesVisible(_activeMap == MapId.StadiumArena ? (_raceManager.HasLoadedCourse && _freestyleGatesVisible) : _freestyleGatesVisible);
        _currentRunLapTimes.Clear();
        _flightTimeSec = 0f;

        ApplyDroneSimOptions();
        _drone!.Freeze = false;
        _drone.ResetToSpawn(_spawnTransform);
        _prevDronePos = _spawnTransform.Origin;
        _osd!.ResetTransientState();

        EnterActiveFlight(GameScreenState.FlyingFreestyle);
        string toast = _activeMap == MapId.StadiumArena ? "FREE FLIGHT — STADIUM ARENA" : "FREE FLIGHT — BANDO FACTORY";
        _osd.ShowToast(toast, 1.8f);
    }

    public void StartTimeTrial(RaceFormat format)
    {
        EnsureInitialized();

        if (_activeMap == MapId.StadiumArena)
        {
            if (_trackBuilder!.PlacedGateCount < 2)
            {
                if (_trackBuilder.PlacedGateCount == 0 && _currentState != GameScreenState.TrackBuilder)
                {
                    _trackBuilder.LoadSampleCourse();
                }
                else
                {
                    EnterTrackBuilder();
                    _trackBuilderHud!.ShowStatusToast(CustomTrackDefinition.InsufficientGatesErrorMessage, isError: true, durationSec: 4.5f);
                    return;
                }
            }

            TrackCourseBuildResult build = _trackBuilder.BuildCurrentRaceCourse();
            if (!build.Success || build.Course is null)
            {
                EnterTrackBuilder();
                _trackBuilderHud!.ShowStatusToast(build.ErrorMessage ?? CustomTrackDefinition.InsufficientGatesErrorMessage, isError: true, durationSec: 4.5f);
                return;
            }

            _raceManager!.LoadCustomCourse(build.Course, _trackBuilder.GetOrderedGateObjects(), _trackBuilder.MaterialLibrary);
            _trackBuilder.SetRaceGatesSuppressed(true);
            _spawnTransform = _raceManager.GetSpawnTransform();
        }

        _trackBuilder!.SetBuilderActive(false);
        _trackBuilder.EditorCamera.Current = false;

        _activeFlightState = GameScreenState.FlyingTimeTrial;
        _activeRaceFormat = format;
        _currentRunLapTimes.Clear();
        _flightTimeSec = 0f;

        ApplyDroneSimOptions();
        _drone!.Freeze = false;
        _drone.ResetToSpawn(_spawnTransform);
        _prevDronePos = _spawnTransform.Origin;
        _osd!.ResetTransientState();

        bool isRanked = IsActivePresetRankedStock();
        _raceManager!.StartTimeTrial(format, _activePreset.Id, isRanked);

        EnterActiveFlight(GameScreenState.FlyingTimeTrial);
        string toast = format == RaceFormat.ThreeLapRace ? "TIME TRIAL — 3 LAP RACE" : "TIME TRIAL — ROLLING HOTLAP";
        _osd.ShowToast(toast, 1.8f);
    }

    public void PauseFlight()
    {
        EnsureInitialized();
        if (_currentState is not (GameScreenState.FlyingFreestyle or GameScreenState.FlyingTimeTrial))
        {
            return;
        }

        _activeFlightState = _currentState;
        _currentState = GameScreenState.Paused;
        _drone!.SetInputPaused(true);
        GetTree().Paused = true;

        string mapTag = _activeMap == MapId.StadiumArena ? "STADIUM ARENA" : "BANDO FACTORY";
        string subtitle = _activeFlightState == GameScreenState.FlyingTimeTrial
            ? (_activeRaceFormat == RaceFormat.ThreeLapRace ? $"TIME TRIAL — 3 LAP RACE ({mapTag})" : $"TIME TRIAL — ROLLING HOTLAP ({mapTag})")
            : $"FREESTYLE — {mapTag}";
        _pauseMenu!.ConfigureContext(
            _activeFlightState == GameScreenState.FlyingTimeTrial,
            subtitle,
            _raceManager!.GatesVisible,
            showTrackBuilderButton: _activeMap == MapId.StadiumArena);
        _pauseMenu.SetActiveFlightMode(_drone.InputBridge.SelectedFlightMode, _activePreset.AirmodeEnabled);
        SyncScreenVisibility();
    }

    public void ResumeFlight()
    {
        EnsureInitialized();
        EnterActiveFlight(_activeFlightState);
    }

    public void ReturnToMainMenu()
    {
        EnsureInitialized();
        _currentState = GameScreenState.MainMenu;
        _trackBuilder!.SetBuilderActive(false);
        _trackBuilder.EditorCamera.Current = false;

        _raceManager!.StopTimeTrial();
        if (_activeMap == MapId.StadiumArena)
        {
            _raceManager.SetGatesVisible(false);
            _trackBuilder.SetRaceGatesSuppressed(false);
            _spawnTransform = _stadiumArena?.GetDefaultSpawnTransform() ?? new Transform3D(Basis.Identity, new Vector3(0f, 0.38f, 18f));
        }
        else
        {
            _raceManager.SetGatesVisible(true);
            _spawnTransform = _raceManager.GetSpawnTransform();
        }

        _currentRunLapTimes.Clear();
        _flightTimeSec = 0f;

        _drone!.SetInputPaused(true);
        _drone.Freeze = false;
        _drone.ResetToSpawn(_spawnTransform);
        _drone.CameraRig.OverlaySuppressed = true;
        _drone.CameraRig.FisheyeEnabled = false;
        _drone.CameraRig.ActiveCamera.Current = false;
        _orbitMenuCamera!.Current = true;
        GetTree().Paused = true;

        UpdateOrbitMenuCamera(0f);
        RefreshMainMenuStatus();
        SyncScreenVisibility();
    }

    public void OpenPlaySetup()
    {
        EnsureInitialized();
        _subPanelReturnState = GameScreenState.MainMenu;
        _currentState = GameScreenState.PlaySetup;
        _drone!.SetInputPaused(true);
        GetTree().Paused = true;
        RefreshMainMenuStatus();
        SyncScreenVisibility();
    }

    public void OpenTuning()
    {
        EnsureInitialized();
        EnterSubPanel(GameScreenState.Tuning);
        _tuningPanel!.OpenWith(_activePreset, _simOptions);
        _tuningPanel.SetActiveFlightMode(_drone!.InputBridge.SelectedFlightMode);
        _tuningPanel.SetSelectedHandlingPresetId(_activeHandlingPresetId);
        if (_subPanelReturnState == GameScreenState.MainMenu)
        {
            UpdateOrbitMenuCamera(0f);
        }

        SyncScreenVisibility();
    }

    public void OpenCalibration()
    {
        EnsureInitialized();
        EnterSubPanel(GameScreenState.Calibration);
        _calibrationWizard!.OpenWith(_drone!.InputBridge);
        SyncScreenVisibility();
    }

    public void OpenSettings()
    {
        EnsureInitialized();
        EnterSubPanel(GameScreenState.Settings);
        SyncScreenVisibility();
    }

    public void ApplyPreset(QuadParameters preset)
    {
        ArgumentNullException.ThrowIfNull(preset);
        EnsureInitialized();
        ApplyActivePreset(preset);
    }

    public void ShowRaceSummary(float totalTimeSec, float bestLapSec, bool isNewPb, bool isRanked)
    {
        EnsureInitialized();
        _currentState = GameScreenState.RaceSummary;
        _drone!.SetInputPaused(true);
        GetTree().Paused = true;

        _raceSummary!.Populate(
            _activePreset.Name,
            totalTimeSec,
            bestLapSec,
            _currentRunLapTimes,
            isNewPb,
            isRanked,
            _raceManager!.GhostEnabled);
        SyncScreenVisibility();
    }

    public bool SelectPresetById(string presetId)
    {
        EnsureInitialized();
        IReadOnlyList<QuadParameters> all = _presetStore!.ListAll();
        foreach (QuadParameters p in all)
        {
            if (string.Equals(p.Id, presetId, StringComparison.OrdinalIgnoreCase))
            {
                ApplyActivePreset(p);
                return true;
            }
        }

        QuadParameters? stock = DronePresetCatalog.GetStockById(presetId);
        if (stock is not null)
        {
            ApplyActivePreset(stock);
            return true;
        }

        return false;
    }

    public void CyclePreset(int delta)
    {
        EnsureInitialized();
        IReadOnlyList<QuadParameters> all = _presetStore!.ListAll();
        if (all.Count == 0)
        {
            return;
        }

        int curIdx = 0;
        for (int i = 0; i < all.Count; i++)
        {
            if (string.Equals(all[i].Id, _activePreset.Id, StringComparison.OrdinalIgnoreCase))
            {
                curIdx = i;
                break;
            }
        }

        int nextIdx = ((curIdx + delta) % all.Count + all.Count) % all.Count;
        ApplyActivePreset(all[nextIdx]);
    }

    public OsdVerbosity CycleOsdVerbosity()
    {
        EnsureInitialized();
        OsdVerbosity next = _osd!.CycleVerbosity();
        _osd.ShowToast($"OSD: {next.ToString().ToUpperInvariant()}", 1.4f);
        return next;
    }

    public CameraViewMode CycleCameraView()
    {
        EnsureInitialized();
        CameraViewMode next = _drone!.CameraRig.CycleViewMode();
        _osd!.ShowToast($"CAM: {OsdFormatter.FormatCameraTag(next.ToString(), _drone.CameraRig.UptiltDeg)}", 1.4f);
        return next;
    }

    public void ApplyGraphicsPreset(GraphicsQualityPreset preset)
    {
        EnsureInitialized();
        _settingsPanel!.SetGraphicsPreset(preset, persist: false);
    }

    public void ApplyTimeOfDay(TimeOfDayPreset timeOfDay)
    {
        EnsureInitialized();
        _settingsPanel!.SetTimeOfDay(timeOfDay, persist: false);
    }

    public void ApplyWindPreset(WindPreset windPreset)
    {
        EnsureInitialized();
        _settingsPanel!.SetWindPreset(windPreset, persist: false);
    }

    public void ApplyRenderScaleMode(RenderScaleMode renderScaleMode)
    {
        EnsureInitialized();
        _settingsPanel!.SetRenderScaleMode(renderScaleMode, persist: false);
    }

    public void ApplyVideoSettings(VideoFeedMode mode, float analogStaticScale = 1.0f)
    {
        EnsureInitialized();
        _settingsPanel!.SetVideoSettings(mode, analogStaticScale, persist: false);
    }

    public void ToggleFreestyleGates()
    {
        EnsureInitialized();
        _freestyleGatesVisible = !_freestyleGatesVisible;
        _raceManager!.SetGatesVisible(_freestyleGatesVisible);
        _osd!.ShowToast(_freestyleGatesVisible ? "RACE GATES: ON" : "RACE GATES: OFF", 1.4f);
        if (_currentState == GameScreenState.Paused)
        {
            string mapTag = _activeMap == MapId.StadiumArena ? "STADIUM ARENA" : "BANDO FACTORY";
            _pauseMenu!.ConfigureContext(false, $"FREESTYLE — {mapTag}", _freestyleGatesVisible, showTrackBuilderButton: _activeMap == MapId.StadiumArena);
        }
    }

    public void ToggleGhost()
    {
        EnsureInitialized();
        _raceManager!.GhostEnabled = !_raceManager.GhostEnabled;
        _osd!.ShowToast(_raceManager.GhostEnabled ? "GHOST REPLAY: ON" : "GHOST REPLAY: OFF", 1.4f);
    }

    // === Internal Orchestration ===

    private void EnterSubPanel(GameScreenState targetPanel)
    {
        if (_currentState is GameScreenState.FlyingFreestyle or GameScreenState.FlyingTimeTrial)
        {
            _activeFlightState = _currentState;
            _subPanelReturnState = GameScreenState.Paused;
        }
        else if (_currentState == GameScreenState.MainMenu)
        {
            _subPanelReturnState = GameScreenState.MainMenu;
        }
        else if (_currentState == GameScreenState.Paused)
        {
            _subPanelReturnState = GameScreenState.Paused;
        }

        _currentState = targetPanel;
        _drone!.SetInputPaused(true);
        GetTree().Paused = true;
    }

    private void EnterActiveFlight(GameScreenState flightState)
    {
        _currentState = flightState;
        _trackBuilder!.SetBuilderActive(false);
        _trackBuilder.EditorCamera.Current = false;
        _orbitMenuCamera!.Current = false;
        _drone!.CameraRig.ActiveCamera.Current = true;
        _drone.CameraRig.OverlaySuppressed = false;
        _drone.CameraRig.FisheyeEnabled = _settingsPanel!.CurrentSettings.FisheyeEnabled;
        _drone.CameraRig.AnalogGoggleMaskEnabled = _settingsPanel.CurrentSettings.AnalogGoggleMask;
        _drone.SetVideoSettings(_settingsPanel.CurrentSettings.VideoMode, _settingsPanel.CurrentSettings.AnalogStaticScale);
        _osd?.SetVideoPresentation(_settingsPanel.CurrentSettings.VideoMode, _settingsPanel.CurrentSettings.AnalogGoggleMask);

        GetTree().Paused = false;
        _drone.SetInputPaused(false);
        SyncScreenVisibility();
    }

    private void HandleEscapePressed()
    {
        switch (_currentState)
        {
            case GameScreenState.FlyingFreestyle:
            case GameScreenState.FlyingTimeTrial:
                PauseFlight();
                break;

            case GameScreenState.Paused:
                ResumeFlight();
                break;

            case GameScreenState.TrackBuilder:
                ReturnToMainMenu();
                break;

            case GameScreenState.PlaySetup:
                ReturnToMainMenu();
                break;

            case GameScreenState.Tuning:
            case GameScreenState.Calibration:
            case GameScreenState.Settings:
                CloseSubPanel();
                break;

            case GameScreenState.RaceSummary:
                ReturnToMainMenu();
                break;
        }
    }

    private void CloseSubPanel()
    {
        if (_currentState == GameScreenState.Tuning && _tuningPanel is not null)
        {
            _tuningPanel.SaveCurrentChanges();
            ApplyActivePreset(_tuningPanel.ActivePreset);
        }
        else if (_currentState == GameScreenState.Settings)
        {
            _settingsPanel?.SaveToDisk();
        }

        if (_subPanelReturnState == GameScreenState.MainMenu)
        {
            _currentState = GameScreenState.MainMenu;
            UpdateOrbitMenuCamera(0f);
            RefreshMainMenuStatus();
        }
        else
        {
            _currentState = GameScreenState.Paused;
            string mapTag = _activeMap == MapId.StadiumArena ? "STADIUM ARENA" : "BANDO FACTORY";
            string subtitle = _activeFlightState == GameScreenState.FlyingTimeTrial
                ? (_activeRaceFormat == RaceFormat.ThreeLapRace ? $"TIME TRIAL — 3 LAP RACE ({mapTag})" : $"TIME TRIAL — ROLLING HOTLAP ({mapTag})")
                : $"FREESTYLE — {mapTag}";
            _pauseMenu!.ConfigureContext(
                _activeFlightState == GameScreenState.FlyingTimeTrial,
                subtitle,
                _raceManager!.GatesVisible,
                showTrackBuilderButton: _activeMap == MapId.StadiumArena);
            _pauseMenu.SetActiveFlightMode(_drone!.InputBridge.SelectedFlightMode, _activePreset.AirmodeEnabled);
        }

        SyncScreenVisibility();
    }

    private void HandleResetRequested()
    {
        if (_currentState == GameScreenState.FlyingFreestyle)
        {
            _flightTimeSec = 0f;
            _drone!.ResetToSpawn(_spawnTransform);
            _prevDronePos = _spawnTransform.Origin;
            _osd!.ResetFlightStats();
            _osd.ShowToast("RESET TO LAUNCHPAD", 1.2f);
        }
        else if (_currentState == GameScreenState.FlyingTimeTrial)
        {
            _currentRunLapTimes.Clear();
            _flightTimeSec = 0f;
            _drone!.Freeze = false;
            _drone.ResetToSpawn(_spawnTransform);
            _prevDronePos = _spawnTransform.Origin;
            _raceManager!.StartTimeTrial(_activeRaceFormat, _activePreset.Id, IsActivePresetRankedStock());
            _osd!.ResetTransientState();
            _osd.ShowToast("TIME TRIAL RESTARTED", 1.4f);
        }
        else if (_currentState == GameScreenState.Paused)
        {
            if (_activeFlightState == GameScreenState.FlyingTimeTrial)
            {
                StartTimeTrial(_activeRaceFormat);
            }
            else
            {
                StartFreestyle();
            }
        }
    }

    private void ToggleFreestyleTimeTrial()
    {
        if (_currentState == GameScreenState.FlyingFreestyle)
        {
            StartTimeTrial(_activeRaceFormat);
        }
        else if (_currentState == GameScreenState.FlyingTimeTrial)
        {
            StartFreestyle();
        }
    }

    private void ApplyActivePreset(QuadParameters preset)
    {
        _activePreset = preset;
        _drone!.ApplyPreset(preset);
        _pauseMenu?.SetActiveFlightMode(_drone.InputBridge.SelectedFlightMode, _activePreset.AirmodeEnabled);
        SyncTimeTrialSessionForActivePreset();
        RefreshMainMenuStatus();
    }

    private void ApplyHandlingPresetById(string presetId)
    {
        FlightHandlingPreset? handling = FlightHandlingPresetCatalog.GetById(presetId);
        if (handling is null)
        {
            return;
        }

        _activeHandlingPresetId = handling.Id;
        QuadParameters updated = handling.ApplyTo(_activePreset);
        ApplyActivePreset(updated);
        _tuningPanel?.SetSelectedHandlingPresetId(handling.Id);
    }

    private void SetAirmodeEnabled(bool enabled, bool showToast)
    {
        QuadParameters updated = _activePreset with { AirmodeEnabled = enabled };
        ApplyActivePreset(updated);
        _tuningPanel?.SyncAirmode(enabled);
        _pauseMenu?.SetActiveFlightMode(_drone!.InputBridge.SelectedFlightMode, enabled);

        if (showToast && _osd is not null)
        {
            _osd.ShowToast(enabled ? "AIRMODE: ON" : "AIRMODE: OFF", 1.5f);
        }
    }

    private void OnInputBridgeFlightModeChanged(int rawMode)
    {
        FlightMode mode = Enum.IsDefined(typeof(FlightMode), rawMode)
            ? (FlightMode)rawMode
            : FlightMode.Acro;

        _playSetupPanel?.SetSelectedControlMode(mode);
        _tuningPanel?.SetActiveFlightMode(mode);
        _pauseMenu?.SetActiveFlightMode(mode, _activePreset.AirmodeEnabled);

        if (_currentState is GameScreenState.FlyingFreestyle or GameScreenState.FlyingTimeTrial or GameScreenState.Paused)
        {
            _osd?.ShowToast($"MODE: {OsdFormatter.FormatFlightModeName(mode)}", 1.6f);
        }
    }

    private void SyncTimeTrialSessionForActivePreset()
    {
        if (_raceManager is null || _activeFlightState != GameScreenState.FlyingTimeTrial)
        {
            return;
        }

        if (_raceManager.Session.State == RaceState.Idle)
        {
            return;
        }

        bool isRanked = IsActivePresetRankedStock();
        bool presetIdChanged = !string.Equals(_raceManager.Session.DronePresetId, _activePreset.Id, StringComparison.OrdinalIgnoreCase);
        bool rankedChanged = _raceManager.Session.IsRanked != isRanked;

        if (!presetIdChanged && !rankedChanged)
        {
            return;
        }

        _currentRunLapTimes.Clear();
        _flightTimeSec = 0f;
        _drone!.Freeze = false;
        _drone.ResetToSpawn(_spawnTransform);
        _prevDronePos = _spawnTransform.Origin;
        _raceManager.StartTimeTrial(_activeRaceFormat, _activePreset.Id, isRanked);
        _osd?.ResetTransientState();
    }

    private void ApplyDroneSimOptions()
    {
        if (_drone is null)
        {
            return;
        }

        _drone.DamageEnabled = _simOptions.DamageEnabled;
        _drone.InfiniteBattery = _simOptions.InfiniteBattery;
        _drone.RequireManualArm = _simOptions.RequireManualArm;
    }

    private void ApplySettings(SimSettings settings)
    {
        SettingsPanel.ApplyGraphicsAndDisplay(settings, _sunLight, _worldEnv, GetViewport(), _atmosphere);

        if (_drone is not null)
        {
            _drone.WindPreset = settings.WindPreset;
            _drone.CameraRig.SetAtmosphere(_atmosphere);

            _drone.AudioEngine.MasterVolume = settings.MasterVolume;
            _drone.AudioEngine.MotorVolume = settings.MotorVolume;
            _drone.AudioEngine.WindVolume = settings.WindVolume;
            _drone.AudioEngine.SfxVolume = settings.SfxVolume;

            _drone.InputBridge.KbmMapper.MouseSensitivity = settings.KbmMouseSensitivity;
            _drone.InputBridge.KbmMapper.InvertMousePitch = settings.InvertMousePitch;

            bool inFlight = _currentState is GameScreenState.FlyingFreestyle or GameScreenState.FlyingTimeTrial or GameScreenState.Paused;
            _drone.CameraRig.OverlaySuppressed = !inFlight;
            _drone.CameraRig.FisheyeEnabled = inFlight && settings.FisheyeEnabled;
            _drone.CameraRig.SunGlareEnabled = settings.SunGlareEnabled;
            _drone.CameraRig.AnalogGoggleMaskEnabled = settings.AnalogGoggleMask;
            _drone.SetVideoSettings(settings.VideoMode, settings.AnalogStaticScale);
        }

        _osd?.SetVideoPresentation(settings.VideoMode, settings.AnalogGoggleMask);

        RefreshMainMenuStatus();
    }

    private bool IsActivePresetRankedStock()
    {
        QuadParameters? stock = DronePresetCatalog.GetStockById(_activePreset.Id);
        if (stock is null || !_activePreset.IsStock)
        {
            return false;
        }

        return !_activePreset.HasCustomPhysicsModifications(stock);
    }

    private void RefreshMainMenuStatus()
    {
        if (_mainMenu is null || _drone is null || _raceManager is null)
        {
            return;
        }

        string courseId = _activeMap == MapId.StadiumArena
            ? (_raceManager.HasLoadedCourse
                ? _raceManager.Course.CourseId
                : (string.IsNullOrWhiteSpace(_trackBuilder?.CurrentTrack.TrackId)
                    ? "custom_stadium_track"
                    : _trackBuilder!.CurrentTrack.TrackId.Trim()))
            : _raceManager.Course.CourseId;

        PersonalBestRecord? racePb = _recordStore?.GetPersonalBest(courseId, _activePreset.Id, RaceFormat.ThreeLapRace);
        PersonalBestRecord? hotlapPb = _recordStore?.GetPersonalBest(courseId, _activePreset.Id, RaceFormat.RollingHotlap);
        TimeOfDayPreset tod = _settingsPanel?.CurrentSettings.TimeOfDay ?? TimeOfDayPreset.GoldenHour;

        _mainMenu.RefreshStatus(
            _activePreset,
            _drone.InputBridge.ActiveDeviceName,
            _drone.InputBridge.UsingKeyboardMouse,
            racePb,
            hotlapPb,
            _activeMap,
            tod);

        _playSetupPanel?.RefreshState(_activePreset, _activeMap, tod);
        _playSetupPanel?.SetSelectedControlMode(_drone.InputBridge.SelectedFlightMode);
        _playSetupPanel?.SetSelectedHandlingPreset(_activeHandlingPresetId);
    }

    private bool IsMenuOrbitVisible() =>
        _currentState is GameScreenState.MainMenu or GameScreenState.PlaySetup
        || (_currentState is GameScreenState.Tuning or GameScreenState.Calibration or GameScreenState.Settings
            && _subPanelReturnState == GameScreenState.MainMenu);

    private void UpdateOrbitMenuCamera(float dt)
    {
        if (_orbitMenuCamera is null || _verifyCameraLocked)
        {
            return;
        }

        bool isWorkbenchPreview = _currentState == GameScreenState.Tuning
            && _subPanelReturnState == GameScreenState.MainMenu;

        float orbitSpeed = isWorkbenchPreview ? 0.16f : 0.22f;
        _orbitAngle = Mathf.PosMod(_orbitAngle + (dt * orbitSpeed), Mathf.Tau);

        Vector3 droneCenter = _spawnTransform.Origin + new Vector3(0f, isWorkbenchPreview ? 0.04f : 0.08f, 0f);
        float radius = isWorkbenchPreview ? 0.56f : 1.65f;
        float camHeight = isWorkbenchPreview
            ? 0.21f + (0.03f * MathF.Sin(_orbitAngle * 1.5f))
            : 0.55f + (0.08f * MathF.Sin(_orbitAngle * 1.5f));
        Vector3 camPos = droneCenter + new Vector3(
            MathF.Sin(_orbitAngle) * radius,
            camHeight,
            MathF.Cos(_orbitAngle) * radius);

        // Offset look target slightly to camera-left on Main Menu so the drone frames cleanly in the right 60% beside the left menu
        Vector3 lookTarget = droneCenter;
        if (!isWorkbenchPreview)
        {
            Vector3 toCam = (camPos - droneCenter).Normalized();
            Vector3 right = Vector3.Up.Cross(toCam).Normalized();
            lookTarget = droneCenter - (right * 0.34f);
        }

        _orbitMenuCamera.Fov = isWorkbenchPreview ? 46f : 54f;
        _orbitMenuCamera.LookAtFromPosition(camPos, lookTarget, Vector3.Up);
    }

    private void SyncScreenVisibility()
    {
        bool showOsd = _currentState is GameScreenState.FlyingFreestyle
            or GameScreenState.FlyingTimeTrial
            or GameScreenState.Paused;
        _osdLayer!.Visible = showOsd;

        _mainMenu!.Visible = _currentState == GameScreenState.MainMenu;
        _playSetupPanel!.Visible = _currentState == GameScreenState.PlaySetup;
        _pauseMenu!.Visible = _currentState == GameScreenState.Paused;
        _tuningPanel!.Visible = _currentState == GameScreenState.Tuning;
        _calibrationWizard!.Visible = _currentState == GameScreenState.Calibration;
        _settingsPanel!.Visible = _currentState == GameScreenState.Settings;
        _raceSummary!.Visible = _currentState == GameScreenState.RaceSummary;
        _trackBuilderHud!.Visible = _currentState == GameScreenState.TrackBuilder;
    }

    private void SyncStadiumCourseForFreestyle()
    {
        if (_activeMap != MapId.StadiumArena || _trackBuilder is null || _raceManager is null)
        {
            return;
        }

        if (_trackBuilder.PlacedGateCount >= 2)
        {
            TrackCourseBuildResult build = _trackBuilder.BuildCurrentRaceCourse();
            if (build.Success && build.Course is not null)
            {
                _raceManager.LoadCustomCourse(build.Course, _trackBuilder.GetOrderedGateObjects(), _trackBuilder.MaterialLibrary);
                _trackBuilder.SetRaceGatesSuppressed(true);
                _spawnTransform = _raceManager.GetSpawnTransform();
                return;
            }
        }

        _raceManager.ClearCourse();
        _trackBuilder.SetRaceGatesSuppressed(false);
        _spawnTransform = _stadiumArena?.GetDefaultSpawnTransform() ?? new Transform3D(Basis.Identity, new Vector3(0f, 0.38f, 18f));
    }

    private void LoadMapScene(MapId targetMap)
    {
        if (_raceManager is not null && GodotObject.IsInstanceValid(_raceManager))
        {
            _raceManager.GatePassed -= OnRaceGatePassed;
            _raceManager.LapCompleted -= OnRaceLapCompleted;
            _raceManager.RaceFinished -= OnRaceFinished;
        }

        _trackBuilder?.UnbindArena();

        if (_mapInstance is not null && GodotObject.IsInstanceValid(_mapInstance))
        {
            RemoveChild(_mapInstance);
            _mapInstance.QueueFree();
            _mapInstance = null;
        }

        _activeMap = targetMap;
        string scenePath = targetMap == MapId.StadiumArena ? StadiumMapScenePath : BandoMapScenePath;
        string nodeName = targetMap == MapId.StadiumArena ? "StadiumArena" : "BandoFactory";

        _mapInstance = GetNodeOrNull<Node3D>(nodeName);
        if (_mapInstance is null)
        {
            PackedScene? mapPacked = ResourceLoader.Load<PackedScene>(scenePath);
            if (mapPacked is not null)
            {
                _mapInstance = mapPacked.Instantiate<Node3D>();
                _mapInstance.Name = nodeName;
                AddChild(_mapInstance);
                MoveChild(_mapInstance, 0);
            }
            else
            {
                GD.PushError($"MainController: Failed to load {scenePath}.");
                return;
            }
        }

        _mapInstance.ProcessMode = ProcessModeEnum.Pausable;
        _stadiumArena = _mapInstance as StadiumArenaController;
        _atmosphere = _mapInstance.GetNodeOrNull<AtmosphereController>("AtmosphereController");
        _raceManager = _mapInstance.GetNodeOrNull<RaceCourseManager>("RaceCourseManager");
        _sunLight = _mapInstance.GetNodeOrNull<DirectionalLight3D>("SunLight");
        _worldEnv = _mapInstance.GetNodeOrNull<WorldEnvironment>("WorldEnvironment");
        _drone?.CameraRig.SetAtmosphere(_atmosphere);

        if (_raceManager is not null)
        {
            _raceManager.GatePassed += OnRaceGatePassed;
            _raceManager.LapCompleted += OnRaceLapCompleted;
            _raceManager.RaceFinished += OnRaceFinished;
        }

        if (targetMap == MapId.StadiumArena && _stadiumArena is not null)
        {
            _trackBuilder?.BindArena(_stadiumArena);
            _spawnTransform = _stadiumArena.GetDefaultSpawnTransform();
        }
        else
        {
            _spawnTransform = _raceManager?.GetSpawnTransform() ?? new Transform3D(Basis.Identity, new Vector3(0f, 0.38f, 20f));
        }
    }

    private void OnRaceGatePassed(int gateIndex, float splitDeltaSec)
    {
        _drone?.AudioEngine.TriggerGatePassSound(false);
    }

    private void OnRaceLapCompleted(int lapNumber, float lapTimeSec, bool isNewPb)
    {
        _currentRunLapTimes.Add(lapTimeSec);
        _drone?.AudioEngine.TriggerGatePassSound(true);
        string lapToast = isNewPb
            ? $"NEW PB LAP  {OsdFormatter.FormatTimerMmSsCc(lapTimeSec)}"
            : $"LAP  {OsdFormatter.FormatTimerMmSsCc(lapTimeSec)}";
        _osd?.ShowToast(lapToast, 2.0f);
    }

    private void OnRaceFinished(float totalTimeSec, float bestLapSec, bool isNewPb, bool isRanked)
    {
        _drone?.AudioEngine.TriggerGatePassSound(true);
        ShowRaceSummary(totalTimeSec, bestLapSec, isNewPb, isRanked);
    }

    private void EnsureInitialized()
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;
        ProcessMode = ProcessModeEnum.Always;

        _presetStore = new PresetStore(ProjectSettings.GlobalizePath("user://presets"));
        _recordStore = new RaceRecordStore(ProjectSettings.GlobalizePath("user://records"));

        // 0. Stadium Track Builder Controller (ProcessMode.Always so editing works while DroneRig is paused)
        _trackBuilder = new TrackBuilderController();
        AddChild(_trackBuilder);

        // 1. Load 3D World (Default: BandoFactory)
        LoadMapScene(MapId.BandoFactory);

        // 2. Load 3D DroneRig
        _drone = GetNodeOrNull<DroneRig>("DroneRig");
        if (_drone is null)
        {
            PackedScene? dronePacked = ResourceLoader.Load<PackedScene>(DroneScenePath);
            if (dronePacked is not null)
            {
                _drone = dronePacked.Instantiate<DroneRig>();
                _drone.Name = "DroneRig";
                AddChild(_drone);
            }
            else
            {
                GD.PushError($"MainController: Failed to load {DroneScenePath}.");
                return;
            }
        }

        _drone.ProcessMode = ProcessModeEnum.Pausable;
        _drone.AutoResetOnTrigger = false;
        IReadOnlyList<QuadParameters> loadedPresets = _presetStore.ListAll();
        _activePreset = loadedPresets.Count > 0 ? loadedPresets[0] : DronePresetCatalog.Freestyle5In6S;
        _drone.ApplyPreset(_activePreset);
        ApplyDroneSimOptions();
        _drone.ResetToSpawn(_spawnTransform);
        _prevDronePos = _spawnTransform.Origin;

        // 3. Orbit Menu Camera
        _orbitMenuCamera = GetNodeOrNull<Camera3D>("OrbitMenuCamera");
        if (_orbitMenuCamera is null)
        {
            _orbitMenuCamera = new Camera3D
            {
                Name = "OrbitMenuCamera",
                Fov = 54f,
                Near = 0.02f,
                Far = 600f,
                ProcessMode = ProcessModeEnum.Always,
            };
            AddChild(_orbitMenuCamera);
        }
        else
        {
            _orbitMenuCamera.Near = 0.02f;
        }

        // 4. Betaflight OSD Layer (Layer = 5, above FpvLensLayer = 1)
        _osdLayer = new CanvasLayer
        {
            Name = "BetaflightOsdLayer",
            Layer = 5,
            ProcessMode = ProcessModeEnum.Always,
        };
        AddChild(_osdLayer);

        _osd = new BetaflightOsd { Name = "BetaflightOsd" };
        _osdLayer.AddChild(_osd);

        // 5. Menus Layer (Layer = 10, above OSD = 5 and FPV lens = 1)
        _menuLayer = new CanvasLayer
        {
            Name = "MenuLayer",
            Layer = 10,
            ProcessMode = ProcessModeEnum.Always,
        };
        AddChild(_menuLayer);

        _mainMenu = new MainMenu();
        _playSetupPanel = new PlaySetupPanel();
        _pauseMenu = new PauseMenu();
        _tuningPanel = new TuningPanel();
        _calibrationWizard = new CalibrationWizard();
        _settingsPanel = new SettingsPanel();
        _raceSummary = new RaceSummary();
        _trackBuilderHud = new TrackBuilderHud();

        _menuLayer.AddChild(_mainMenu);
        _menuLayer.AddChild(_playSetupPanel);
        _menuLayer.AddChild(_pauseMenu);
        _menuLayer.AddChild(_tuningPanel);
        _menuLayer.AddChild(_calibrationWizard);
        _menuLayer.AddChild(_settingsPanel);
        _menuLayer.AddChild(_raceSummary);
        _menuLayer.AddChild(_trackBuilderHud);

        _trackBuilderHud.BindController(_trackBuilder);
        _tuningPanel.Initialize(_presetStore, _activePreset, _simOptions);
        SimSettings loadedSettings = _settingsPanel.LoadFromDisk();
        ApplySettings(loadedSettings);

        WireSignals();
        ReturnToMainMenu();
        UpdateOrbitMenuCamera(0f);
    }

    private void WireSignals()
    {
        // InputBridge hotkeys
        _drone!.InputBridge.PauseToggleRequested += HandleEscapePressed;
        _drone.InputBridge.ResetRequested += HandleResetRequested;
        _drone.InputBridge.OsdCycleRequested += () => CycleOsdVerbosity();
        _drone.InputBridge.TimeTrialToggleRequested += ToggleFreestyleTimeTrial;
        _drone.InputBridge.CameraModeCycleRequested += () =>
        {
            string tag = OsdFormatter.FormatCameraTag(_drone.CameraRig.ViewMode.ToString(), _drone.CameraRig.UptiltDeg);
            _osd!.ShowToast($"CAM: {tag}", 1.4f);
        };
        _drone.InputBridge.CameraUptiltAdjustRequested += _ =>
        {
            string tiltMsg = string.Create(CultureInfo.InvariantCulture, $"CAM TILT {_drone.CameraRig.UptiltDeg:0}°");
            _osd!.ShowToast(tiltMsg, 1.4f);
        };
        _drone.InputBridge.FlightModeChanged += OnInputBridgeFlightModeChanged;
        _drone.InputBridge.AirmodeToggleRequested += () => SetAirmodeEnabled(!_activePreset.AirmodeEnabled, showToast: true);
        _drone.InputBridge.ControllerChanged += (_, _, _) => RefreshMainMenuStatus();

        // MainMenu actions
        _mainMenu!.PlaySetupRequested += OpenPlaySetup;
        _mainMenu.TrackBuilderRequested += EnterTrackBuilder;
        _mainMenu.TuningRequested += OpenTuning;
        _mainMenu.SettingsRequested += OpenSettings;
        _mainMenu.QuitRequested += () => GetTree().Quit(0);

        // PlaySetupPanel actions
        _playSetupPanel!.MapSelected += SwitchMap;
        _playSetupPanel.TimeOfDaySelected += tod => _settingsPanel!.SetTimeOfDay(tod, persist: true);
        _playSetupPanel.DroneCycleRequested += CyclePreset;
        _playSetupPanel.ControlModeChanged += mode => _drone.InputBridge.SetFlightMode(mode);
        _playSetupPanel.HandlingPresetSelected += ApplyHandlingPresetById;
        _playSetupPanel.LaunchRequested += mode =>
        {
            _drone.InputBridge.SetFlightMode(_playSetupPanel.SelectedControlMode);
            switch (mode)
            {
                case PlayFlightMode.ThreeLapRace:
                    StartTimeTrial(RaceFormat.ThreeLapRace);
                    break;
                case PlayFlightMode.RollingHotlap:
                    StartTimeTrial(RaceFormat.RollingHotlap);
                    break;
                default:
                    StartFreestyle();
                    break;
            }
        };
        _playSetupPanel.Closed += ReturnToMainMenu;

        // PauseMenu actions
        _pauseMenu!.ResumeRequested += ResumeFlight;
        _pauseMenu.ResetRequested += HandleResetRequested;
        _pauseMenu.ToggleGatesRequested += ToggleFreestyleGates;
        _pauseMenu.TrackBuilderRequested += EnterTrackBuilder;
        _pauseMenu.TuningRequested += OpenTuning;
        _pauseMenu.CalibrationRequested += OpenCalibration;
        _pauseMenu.SettingsRequested += OpenSettings;
        _pauseMenu.MainMenuRequested += ReturnToMainMenu;
        _pauseMenu.FlightModeSelected += mode => _drone.InputBridge.SetFlightMode(mode);
        _pauseMenu.AirmodeToggled += enabled => SetAirmodeEnabled(enabled, showToast: true);

        // TrackBuilderHud actions
        _trackBuilderHud!.TestFlyRequested += StartStadiumTestFly;
        _trackBuilderHud.RaceTrackRequested += () => StartStadiumCustomRace(RaceFormat.ThreeLapRace);
        _trackBuilderHud.ExitToMenuRequested += ReturnToMainMenu;

        // TuningPanel actions
        _tuningPanel!.PresetApplied += preset =>
        {
            ApplyActivePreset(preset);
            if (_currentState == GameScreenState.FlyingTimeTrial || _activeFlightState == GameScreenState.FlyingTimeTrial)
            {
                RefreshMainMenuStatus();
            }
        };
        _tuningPanel.LivePreviewRequested += previewQuad =>
        {
            _drone!.ApplyPreset(previewQuad);
        };
        _tuningPanel.FlightModeSelected += mode => _drone.InputBridge.SetFlightMode(mode);
        _tuningPanel.SimOptionsChanged += opts =>
        {
            _simOptions = opts;
            ApplyDroneSimOptions();
        };
        _tuningPanel.Closed += CloseSubPanel;

        // CalibrationWizard actions
        _calibrationWizard!.Closed += () =>
        {
            RefreshMainMenuStatus();
            CloseSubPanel();
        };

        // SettingsPanel actions
        _settingsPanel!.SettingsChanged += ApplySettings;
        _settingsPanel.CalibrationRequested += OpenCalibration;
        _settingsPanel.Closed += CloseSubPanel;

        // RaceSummary actions
        _raceSummary!.RaceAgainRequested += () => StartTimeTrial(_activeRaceFormat);
        _raceSummary.FreeFlightRequested += StartFreestyle;
        _raceSummary.MainMenuRequested += ReturnToMainMenu;
        _raceSummary.GhostReplayToggled += enabled =>
        {
            if (_raceManager is not null)
            {
                _raceManager.GhostEnabled = enabled;
            }
        };
    }

    // === Live GPU Visual & FPS Verification (--verify-visual) ===

    private static bool HasVerifyVisualArg()
    {
        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            if (string.Equals(arg, "--verify-visual", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        foreach (string arg in OS.GetCmdlineArgs())
        {
            if (string.Equals(arg, "--verify-visual", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private void BeginVisualVerification()
    {
        string projectDir = ProjectSettings.GlobalizePath("res://").TrimEnd('/', '\\');
        _verifyScreenshotDir = Path.GetFullPath(Path.Combine(projectDir, "..", ".superpowers", "sdd", "holy-fpv-v40", "screenshots"));
        Directory.CreateDirectory(_verifyScreenshotDir);
        try
        {
            File.WriteAllText(Path.Combine(_verifyScreenshotDir, "benchmark_metrics.txt"), string.Empty);
        }
        catch (IOException)
        {
        }

        bool headless = string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase);
        if (!headless)
        {
            DisplayServer.WindowSetSize(new Vector2I(1280, 720));
            DisplayServer.WindowSetTitle("HOLY FPV v4.0.0 — Live GPU Visual QA & Vega 8 Benchmark");
        }

        RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true);

        SimSettings showcaseSettings = _settingsPanel!.CurrentSettings with
        {
            GraphicsPreset = GraphicsQualityPreset.High,
            RenderScale = RenderScaleMode.Native100,
            TimeOfDay = TimeOfDayPreset.GoldenHour,
            WindPreset = WindPreset.LightBreeze,
            VideoMode = VideoFeedMode.AnalogVtx,
            AnalogStaticScale = 1.0f,
            AnalogGoggleMask = true,
            VSyncEnabled = false,
            FisheyeEnabled = true,
            SunGlareEnabled = true,
        };
        ApplySettings(showcaseSettings);
        _settingsPanel.SetGraphicsPreset(GraphicsQualityPreset.High, persist: false);
        _settingsPanel.SetRenderScaleMode(RenderScaleMode.Native100, persist: false);
        _settingsPanel.SetTimeOfDay(TimeOfDayPreset.GoldenHour, persist: false);
        _settingsPanel.SetWindPreset(WindPreset.LightBreeze, persist: false);
        _settingsPanel.SetVideoSettings(VideoFeedMode.AnalogVtx, 1.0f, persist: false);

        string adapterName = RenderingServer.GetVideoAdapterName();
        string adapterVendor = RenderingServer.GetVideoAdapterVendor();
        Vector2I winSize = headless ? new Vector2I(1280, 720) : DisplayServer.WindowGetSize();
        GD.Print($"[VERIFY-VISUAL] Starting v4.0.0 6-screenshot QA & 4-tier Vega 8 FPS benchmark on GPU=\"{adapterName}\" Vendor=\"{adapterVendor}\" ({winSize.X}x{winSize.Y}) VSync={DisplayServer.WindowGetVsyncMode()}");

        SetupDroneCloseupStage(
            DronePresetCatalog.Freestyle5In6S,
            localCamOffset: new Vector3(-0.32f, 0.19f, -0.31f),
            localLookTarget: new Vector3(0f, 0.015f, 0f),
            fovDeg: 42f,
            nextStage: VisualVerifyStage.DroneCloseup5InSettle);
        ResetVerifyBenchAccumulators();
    }

    private void SetupDroneCloseupStage(
        QuadParameters preset,
        Vector3 localCamOffset,
        Vector3 localLookTarget,
        float fovDeg,
        VisualVerifyStage nextStage)
    {
        _verifyCameraLocked = false;
        ReturnToMainMenu();
        ApplyActivePreset(preset);
        _drone!.ResetToSpawn(_spawnTransform);
        _menuLayer!.Visible = false;
        _osdLayer!.Visible = false;

        _verifyCameraLocked = true;
        _orbitMenuCamera!.Fov = fovDeg;
        _orbitMenuCamera.Near = 0.02f;
        _orbitMenuCamera.Current = true;
        Vector3 worldCamPos = _spawnTransform * localCamOffset;
        Vector3 worldLookTarget = _spawnTransform * localLookTarget;
        _orbitMenuCamera.LookAtFromPosition(worldCamPos, worldLookTarget, Vector3.Up);

        _verifyStage = nextStage;
        _verifyFrameCounter = 0;
    }

    private void ResetVerifyBenchAccumulators()
    {
        _verifyElapsedSec = 0d;
        _verifyLastTickUsec = Time.GetTicksUsec();
        _verifySkipNextFpsSample = true;
        _verifyFrameTimesSec.Clear();
        _verifyDrawCallsSum = 0d;
        _verifyPrimitivesSum = 0d;
        _verifyObjectsSum = 0d;
        _verifyGpuMsSum = 0d;
        _verifyCpuMsSum = 0d;
        _verifyPhysMsSum = 0d;
        _verifyProcMsSum = 0d;
        _verifyPerfSampleCount = 0;
    }

    private void StartFlightBenchmarkTier(
        GraphicsQualityPreset preset,
        RenderScaleMode renderScale,
        VisualVerifyStage nextStage)
    {
        ApplyGraphicsPreset(preset);
        ApplyRenderScaleMode(renderScale);
        ApplyTimeOfDay(TimeOfDayPreset.GoldenHour);
        ApplyWindPreset(WindPreset.LightBreeze);
        ApplyVideoSettings(VideoFeedMode.AnalogVtx, 1.0f);
        _drone!.CameraRig.AnalogGoggleMaskEnabled = true;
        _osd!.SetVideoPresentation(VideoFeedMode.AnalogVtx, goggleMaskEnabled: true);
        StartFreestyle();
        _osd.Verbosity = OsdVerbosity.Full;
        _drone.Freeze = false;
        _drone.CameraRig.ApplyDroneCameraSettings(_activePreset);
        _drone.CameraRig.ViewMode = CameraViewMode.Fpv;
        _drone.InputBridge.SetSyntheticOverride(new StickCommand(
            Throttle: 0.56f,
            Roll: 0.05f,
            Pitch: -0.26f,
            Yaw: -0.04f,
            ArmSwitch: true,
            RequestedFlightMode: FlightMode.Angle));

        _verifyStage = nextStage;
        _verifyFrameCounter = 0;
        ResetVerifyBenchAccumulators();
    }

    private void StepFlightBenchmarkTier(
        double dt,
        string tierLabel,
        double warmupSec,
        double benchDurationSec,
        Action onComplete)
    {
        bool skipSample = _verifySkipNextFpsSample;
        _verifySkipNextFpsSample = false;
        _verifyFrameCounter++;

        if (_verifyFrameCounter <= 2)
        {
            return;
        }

        _verifyElapsedSec += dt;

        // Smooth banked cruise over wet Bando yard framing Mega-Factory, Silo, Abandoned Truck & props
        if (_verifyElapsedSec >= 0.95d && _verifyElapsedSec < 1.15d)
        {
            _drone!.InputBridge.SetSyntheticOverride(new StickCommand(
                Throttle: 0.41f,
                Roll: -0.14f,
                Pitch: -0.28f,
                Yaw: 0.11f,
                ArmSwitch: true,
                RequestedFlightMode: FlightMode.Angle));
        }

        double sampleEndSec = warmupSec + benchDurationSec;
        if (_verifyElapsedSec >= warmupSec && _verifyElapsedSec <= sampleEndSec && !skipSample)
        {
            _verifyFrameTimesSec.Add(dt);
            _verifyDrawCallsSum += Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame);
            _verifyPrimitivesSum += Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame);
            _verifyObjectsSum += Performance.GetMonitor(Performance.Monitor.RenderTotalObjectsInFrame);
            Rid vpRid = GetViewport().GetViewportRid();
            _verifyGpuMsSum += RenderingServer.ViewportGetMeasuredRenderTimeGpu(vpRid);
            _verifyCpuMsSum += RenderingServer.ViewportGetMeasuredRenderTimeCpu(vpRid);
            _verifyPhysMsSum += Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess) * 1000d;
            _verifyProcMsSum += Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000d;
            _verifyPerfSampleCount++;
        }

        if (_verifyElapsedSec >= sampleEndSec)
        {
            ReportVisualPerfMetrics(tierLabel);
            onComplete();
        }
    }

    private void StepVisualVerification(double rawDelta)
    {
        ulong nowUsec = Time.GetTicksUsec();
        double dt = _verifyLastTickUsec > 0 && nowUsec > _verifyLastTickUsec
            ? (nowUsec - _verifyLastTickUsec) / 1_000_000.0d
            : (double.IsFinite(rawDelta) && rawDelta > 0d ? rawDelta : (1d / 60d));
        _verifyLastTickUsec = nowUsec;

        switch (_verifyStage)
        {
            case VisualVerifyStage.DroneCloseup5InSettle:
            {
                _verifyFrameCounter++;
                if (_verifyFrameCounter >= 24)
                {
                    CaptureScreenshot("v40_01_drone_closeup_hardware.png");

                    _verifyCameraLocked = false;
                    _menuLayer!.Visible = true;
                    _orbitAngle = 0.65f;
                    ReturnToMainMenu();
                    OpenTuning();
                    _tuningPanel!.SelectTab(0);
                    _tuningPanel.ApplyWorkbenchBuild(new DroneBuildSpec
                    {
                        FrameId = DroneComponentCatalog.FrameFreestyle5InId,
                        StackId = DroneComponentCatalog.StackH765ARaceId,
                        MotorId = DroneComponentCatalog.Motor22072450KvId,
                        PropId = DroneComponentCatalog.Prop51493BRaceId,
                        BatteryId = DroneComponentCatalog.Battery6S1300Id,
                        CameraVtxId = DroneComponentCatalog.CamHdActionId,
                    }, applyCameraDefaults: true);

                    _verifyStage = VisualVerifyStage.WorkbenchUiSettle;
                    _verifyFrameCounter = 0;
                }

                break;
            }

            case VisualVerifyStage.WorkbenchUiSettle:
            {
                _verifyFrameCounter++;
                if (_verifyFrameCounter >= 22)
                {
                    CaptureScreenshot("v40_02_drone_workbench_ui.png");

                    SetupDroneCloseupStage(
                        DronePresetCatalog.LongRange7In6S,
                        localCamOffset: new Vector3(-0.42f, 0.24f, -0.40f),
                        localLookTarget: new Vector3(0f, 0.020f, 0f),
                        fovDeg: 42f,
                        nextStage: VisualVerifyStage.LongRange7InCloseupSettle);
                }

                break;
            }

            case VisualVerifyStage.LongRange7InCloseupSettle:
            {
                _verifyFrameCounter++;
                if (_verifyFrameCounter >= 24)
                {
                    CaptureScreenshot("v40_03_longrange_7in_closeup.png");

                    _verifyCameraLocked = false;
                    _menuLayer!.Visible = true;
                    _orbitMenuCamera!.Fov = 54f;
                    ApplyActivePreset(DronePresetCatalog.Freestyle5In6S);
                    StartFlightBenchmarkTier(GraphicsQualityPreset.Medium, RenderScaleMode.Native100, VisualVerifyStage.BenchMedium);
                }

                break;
            }

            case VisualVerifyStage.BenchMedium:
            {
                StepFlightBenchmarkTier(
                    dt,
                    tierLabel: "Medium (Native 100%)",
                    warmupSec: 0.7d,
                    benchDurationSec: 3.0d,
                    onComplete: () => StartFlightBenchmarkTier(GraphicsQualityPreset.High, RenderScaleMode.Native100, VisualVerifyStage.BenchHighNative));
                break;
            }

            case VisualVerifyStage.BenchHighNative:
            {
                StepFlightBenchmarkTier(
                    dt,
                    tierLabel: "High (Native 100%)",
                    warmupSec: 0.7d,
                    benchDurationSec: 3.0d,
                    onComplete: () => StartFlightBenchmarkTier(GraphicsQualityPreset.High, RenderScaleMode.FsrQuality80, VisualVerifyStage.BenchHighFsr80));
                break;
            }

            case VisualVerifyStage.BenchHighFsr80:
            {
                StepFlightBenchmarkTier(
                    dt,
                    tierLabel: "High (FSR 80%)",
                    warmupSec: 0.7d,
                    benchDurationSec: 3.0d,
                    onComplete: () => StartFlightBenchmarkTier(GraphicsQualityPreset.Ultra, RenderScaleMode.Native100, VisualVerifyStage.BenchUltra));
                break;
            }

            case VisualVerifyStage.BenchUltra:
            {
                StepFlightBenchmarkTier(
                    dt,
                    tierLabel: "Ultra (SDFGI)",
                    warmupSec: 1.0d,
                    benchDurationSec: 3.0d,
                    onComplete: SetupBandoOverpassGroundStage);
                break;
            }

            case VisualVerifyStage.BandoOverpassGroundSettle:
            {
                _verifyFrameCounter++;
                if (_verifyFrameCounter >= 30)
                {
                    double draws = Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame);
                    GD.Print(string.Create(
                        CultureInfo.InvariantCulture,
                        $"[VERIFY-VISUAL] v40_04 Bando Overpass & Anti-Tiling Ground: DrawCalls={draws:F0}"));
                    CaptureScreenshot("v40_04_bando_overpass_ground.png");
                    SetupBandoWaterTowerRallyStage();
                }

                break;
            }

            case VisualVerifyStage.BandoWaterTowerRallySettle:
            {
                _verifyFrameCounter++;
                if (_verifyFrameCounter >= 28)
                {
                    double draws = Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame);
                    GD.Print(string.Create(
                        CultureInfo.InvariantCulture,
                        $"[VERIFY-VISUAL] v40_05 Bando Water Tower, Dock Ramp & Rally Berm: DrawCalls={draws:F0}"));
                    CaptureScreenshot("v40_05_bando_water_tower_rally.png");
                    SetupAnalogGoggleAcroAirStage();
                }

                break;
            }

            case VisualVerifyStage.AnalogGoggleMegaFactorySettle:
            {
                _verifyFrameCounter++;
                if (_verifyFrameCounter >= 32)
                {
                    VtxSignalState vtx = _drone!.RefreshVtxSignalNow(0.05f);
                    GD.Print(string.Create(
                        CultureInfo.InvariantCulture,
                        $"[VERIFY-VISUAL] v40_06 Analog 4:3 Mega-Factory ACRO·AIR: RSSI={vtx.RssiPercent:F1}% LQ={vtx.LinkQualityPercent:F1}% Mah={_osd!.MahDrawn:F1} MarginL={_osd.SafeMarginLeft:F0}px"));
                    CaptureScreenshot("v40_06_analog_goggle_megafactory.png");
                    _drone.InputBridge.SetSyntheticOverride(null);
                    _verifyStage = VisualVerifyStage.Done;
                    GD.Print($"[VERIFY-VISUAL] COMPLETE — 6 v4.0.0 screenshots & 4-tier Vega 8 benchmarks saved to \"{_verifyScreenshotDir}\"");
                    GetTree().Quit(0);
                }

                break;
            }
        }
    }

    private Vector3? FindMapLandmarkPosition(params string[] keywords)
    {
        if (_mapInstance is null || !GodotObject.IsInstanceValid(_mapInstance))
        {
            return null;
        }

        return FindMapLandmarkRecursive(_mapInstance, keywords);
    }

    private static Vector3? FindMapLandmarkRecursive(Node node, string[] keywords)
    {
        if (node is Node3D n3d)
        {
            string name = n3d.Name.ToString();
            foreach (string keyword in keywords)
            {
                if (name.Contains(keyword, StringComparison.OrdinalIgnoreCase))
                {
                    return n3d.GlobalPosition;
                }
            }
        }

        foreach (Node child in node.GetChildren())
        {
            Vector3? found = FindMapLandmarkRecursive(child, keywords);
            if (found.HasValue)
            {
                return found;
            }
        }

        return null;
    }

    private void SetupBandoOverpassGroundStage()
    {
        ApplyGraphicsPreset(GraphicsQualityPreset.High);
        ApplyRenderScaleMode(RenderScaleMode.Native100);
        ApplyTimeOfDay(TimeOfDayPreset.GoldenHour);
        ApplyWindPreset(WindPreset.LightBreeze);
        ApplyVideoSettings(VideoFeedMode.DigitalHd, 1.0f);
        _drone!.CameraRig.AnalogGoggleMaskEnabled = false;
        _osd!.SetVideoPresentation(VideoFeedMode.DigitalHd, goggleMaskEnabled: false);
        SetAirmodeEnabled(true, showToast: false);
        _drone.InputBridge.SetFlightMode(FlightMode.Acro);
        StartFreestyle();
        _osd.Verbosity = OsdVerbosity.Minimal;
        _osd.ShowToast(string.Empty, 0.01f);

        _drone.ResetToSpawn(_spawnTransform);

        Vector3? overpassPos = FindMapLandmarkPosition("Overpass", "Bridge");
        Vector3? towerPos = FindMapLandmarkPosition("WaterTower", "Water_Tower");

        Vector3 lookTarget = overpassPos.HasValue && towerPos.HasValue
            ? (overpassPos.Value * 0.65f + towerPos.Value * 0.35f) + new Vector3(0f, 3.8f, 0f)
            : (overpassPos.HasValue
                ? overpassPos.Value + new Vector3(0f, 3.2f, 0f)
                : new Vector3(6f, 4.5f, -12f));
        Vector3 camPos = overpassPos.HasValue
            ? overpassPos.Value + new Vector3(-28f, 11.5f, 24f)
            : new Vector3(-44f, 12.0f, 34f);

        Transform3D tf = new Transform3D(Basis.Identity, camPos).LookingAt(lookTarget, Vector3.Up);
        _drone.Freeze = true;
        _drone.GlobalTransform = tf;
        if (_drone.IsInsideTree() && _drone.GetRid().IsValid)
        {
            PhysicsServer3D.BodySetState(_drone.GetRid(), PhysicsServer3D.BodyState.Transform, tf);
        }

        _drone.LinearVelocity = new Vector3(9.2f, 0.3f, -8.5f);
        _drone.CameraRig.ViewMode = CameraViewMode.Fpv;
        _drone.CameraRig.UptiltDeg = 0f;
        _drone.CameraRig.FovDeg = 104f;
        _drone.CameraRig.FisheyeEnabled = true;
        _drone.InputBridge.SetSyntheticOverride(new StickCommand(
            Throttle: 0.44f,
            Roll: 0.04f,
            Pitch: -0.10f,
            Yaw: 0.0f,
            ArmSwitch: true,
            RequestedFlightMode: FlightMode.Acro));

        _flightTimeSec = 21.0f;
        _osd.ResetFlightStats(148f);

        for (int i = 0; i < 10; i++)
        {
            _drone.RefreshVtxSignalNow(0.05f);
        }

        _verifyStage = VisualVerifyStage.BandoOverpassGroundSettle;
        _verifyFrameCounter = 0;
    }

    private void SetupBandoWaterTowerRallyStage()
    {
        ApplyGraphicsPreset(GraphicsQualityPreset.High);
        ApplyRenderScaleMode(RenderScaleMode.Native100);
        ApplyTimeOfDay(TimeOfDayPreset.GoldenHour);
        ApplyWindPreset(WindPreset.LightBreeze);
        ApplyVideoSettings(VideoFeedMode.DigitalHd, 1.0f);
        _drone!.CameraRig.AnalogGoggleMaskEnabled = false;
        _osd!.SetVideoPresentation(VideoFeedMode.DigitalHd, goggleMaskEnabled: false);
        SetAirmodeEnabled(true, showToast: false);
        _drone.InputBridge.SetFlightMode(FlightMode.Acro);
        StartFreestyle();
        _osd.Verbosity = OsdVerbosity.Minimal;
        _osd.ShowToast(string.Empty, 0.01f);

        _drone.ResetToSpawn(_spawnTransform);

        Vector3? towerPos = FindMapLandmarkPosition("WaterTower", "Water_Tower");
        Vector3? dockPos = FindMapLandmarkPosition("LoadingDock", "DockRamp", "Ramp");
        Vector3? bermPos = FindMapLandmarkPosition("RallyBerm", "GravelBerm", "Berm");

        var anchorPoints = new List<Vector3>();
        if (towerPos.HasValue) anchorPoints.Add(towerPos.Value);
        if (dockPos.HasValue) anchorPoints.Add(dockPos.Value);
        if (bermPos.HasValue) anchorPoints.Add(bermPos.Value);

        Vector3 lookTarget;
        Vector3 camPos;
        if (anchorPoints.Count > 0)
        {
            Vector3 sum = Vector3.Zero;
            foreach (Vector3 pt in anchorPoints)
            {
                sum += pt;
            }

            Vector3 centroid = sum / anchorPoints.Count;
            lookTarget = centroid + new Vector3(0f, 4.2f, 0f);
            Vector3 outward = new Vector3(centroid.X, 0f, centroid.Z);
            Vector3 viewDir = outward.LengthSquared() > 1f
                ? outward.Normalized()
                : new Vector3(0.65f, 0f, 0.76f);
            Vector3 side = new(-viewDir.Z, 0f, viewDir.X);
            camPos = centroid + (viewDir * 24f) + (side * 16f) + new Vector3(0f, 10.5f, 0f);
        }
        else
        {
            camPos = new Vector3(58f, 10.5f, 42f);
            lookTarget = new Vector3(16f, 6.0f, -6f);
        }

        Transform3D tf = new Transform3D(Basis.Identity, camPos).LookingAt(lookTarget, Vector3.Up);
        _drone.Freeze = true;
        _drone.GlobalTransform = tf;
        if (_drone.IsInsideTree() && _drone.GetRid().IsValid)
        {
            PhysicsServer3D.BodySetState(_drone.GetRid(), PhysicsServer3D.BodyState.Transform, tf);
        }

        _drone.LinearVelocity = new Vector3(-8.4f, 0.4f, -6.2f);
        _drone.CameraRig.ViewMode = CameraViewMode.Fpv;
        _drone.CameraRig.UptiltDeg = 0f;
        _drone.CameraRig.FovDeg = 104f;
        _drone.CameraRig.FisheyeEnabled = true;
        _drone.InputBridge.SetSyntheticOverride(new StickCommand(
            Throttle: 0.46f,
            Roll: -0.05f,
            Pitch: -0.12f,
            Yaw: 0.02f,
            ArmSwitch: true,
            RequestedFlightMode: FlightMode.Acro));

        _flightTimeSec = 34.0f;
        _osd.ResetFlightStats(235f);

        for (int i = 0; i < 10; i++)
        {
            _drone.RefreshVtxSignalNow(0.05f);
        }

        _verifyStage = VisualVerifyStage.BandoWaterTowerRallySettle;
        _verifyFrameCounter = 0;
    }

    private void SetupAnalogGoggleAcroAirStage()
    {
        ApplyGraphicsPreset(GraphicsQualityPreset.High);
        ApplyRenderScaleMode(RenderScaleMode.Native100);
        ApplyTimeOfDay(TimeOfDayPreset.GoldenHour);
        ApplyWindPreset(WindPreset.LightBreeze);
        ApplyVideoSettings(VideoFeedMode.AnalogVtx, 0.85f);
        _drone!.CameraRig.AnalogGoggleMaskEnabled = true;
        _osd!.SetVideoPresentation(VideoFeedMode.AnalogVtx, goggleMaskEnabled: true);
        SetAirmodeEnabled(true, showToast: false);
        _drone.InputBridge.SetFlightMode(FlightMode.Acro);
        StartFreestyle();
        _osd.Verbosity = OsdVerbosity.Full;
        _osd.ShowToast(string.Empty, 0.01f);

        // Inside the expanded 84x52x22m Mega-Factory framing gantry crane, boiler tanks, pipe arches & sunlit skylight god-rays!
        _drone.ResetToSpawn(_spawnTransform);
        _drone.PilotPosition = new Vector3(-4.0f, 3.0f, -24.0f);
        Vector3 interiorPos = new(-11.4f, 7.2f, -37.2f);
        Vector3 interiorLook = new(-34.8f, 8.8f, -56.5f);
        Transform3D interiorTf = new Transform3D(Basis.Identity, interiorPos).LookingAt(interiorLook, Vector3.Up);

        _drone.Freeze = true;
        _drone.GlobalTransform = interiorTf;
        if (_drone.IsInsideTree() && _drone.GetRid().IsValid)
        {
            PhysicsServer3D.BodySetState(_drone.GetRid(), PhysicsServer3D.BodyState.Transform, interiorTf);
        }

        _drone.LinearVelocity = new Vector3(-11.2f, 0.4f, -8.6f);
        _drone.CameraRig.ViewMode = CameraViewMode.Fpv;
        _drone.CameraRig.UptiltDeg = 0f;
        _drone.CameraRig.FovDeg = 100f;
        _drone.CameraRig.FisheyeEnabled = true;
        _drone.InputBridge.SetSyntheticOverride(new StickCommand(
            Throttle: 0.45f,
            Roll: -0.10f,
            Pitch: -0.16f,
            Yaw: 0.06f,
            ArmSwitch: true,
            RequestedFlightMode: FlightMode.Acro));

        _flightTimeSec = 42.0f;
        _osd.ResetFlightStats(312f);

        for (int i = 0; i < 16; i++)
        {
            _drone.RefreshVtxSignalNow(0.05f);
        }

        _verifyStage = VisualVerifyStage.AnalogGoggleMegaFactorySettle;
        _verifyFrameCounter = 0;
    }

    private void ReportVisualPerfMetrics(string tierLabel)
    {
        if (_verifyFrameTimesSec.Count == 0)
        {
            GD.PrintErr($"[VERIFY-VISUAL] No frame samples collected during {tierLabel} active flight.");
            return;
        }

        double totalSec = 0d;
        double maxDt = 0d;
        double minDt = double.MaxValue;
        foreach (double dt in _verifyFrameTimesSec)
        {
            totalSec += dt;
            if (dt > maxDt) maxDt = dt;
            if (dt < minDt) minDt = dt;
        }

        var sorted = new List<double>(_verifyFrameTimesSec);
        sorted.Sort();
        int p99Idx = Math.Clamp((int)Math.Ceiling(sorted.Count * 0.99d) - 1, 0, sorted.Count - 1);
        double p99Dt = sorted[p99Idx];

        double avgDt = totalSec / _verifyFrameTimesSec.Count;
        double avgFps = avgDt > 0d ? (1d / avgDt) : 0d;
        double p1LowFps = p99Dt > 0d ? (1d / p99Dt) : 0d;
        double minFps = maxDt > 0d ? (1d / maxDt) : 0d;
        double maxFps = minDt > 0d ? (1d / minDt) : 0d;

        double avgDrawCalls = _verifyPerfSampleCount > 0 ? (_verifyDrawCallsSum / _verifyPerfSampleCount) : 0d;
        double avgPrimitives = _verifyPerfSampleCount > 0 ? (_verifyPrimitivesSum / _verifyPerfSampleCount) : 0d;
        double avgObjects = _verifyPerfSampleCount > 0 ? (_verifyObjectsSum / _verifyPerfSampleCount) : 0d;
        double avgGpuMs = _verifyPerfSampleCount > 0 ? (_verifyGpuMsSum / _verifyPerfSampleCount) : 0d;
        double avgCpuMs = _verifyPerfSampleCount > 0 ? (_verifyCpuMsSum / _verifyPerfSampleCount) : 0d;
        double avgPhysMs = _verifyPerfSampleCount > 0 ? (_verifyPhysMsSum / _verifyPerfSampleCount) : 0d;
        double avgProcMs = _verifyPerfSampleCount > 0 ? (_verifyProcMsSum / _verifyPerfSampleCount) : 0d;

        string reportLine = string.Create(
            CultureInfo.InvariantCulture,
            $"[VERIFY-VISUAL] PERF (3.0s active 3D flight, {tierLabel} preset): Frames={_verifyFrameTimesSec.Count} Duration={totalSec:F2}s AvgFPS={avgFps:F1} 1%LowFPS={p1LowFps:F1} MinFPS={minFps:F1} MaxFPS={maxFps:F1} AvgFrameMs={avgDt * 1000d:F2}ms P99FrameMs={p99Dt * 1000d:F2}ms GpuMs={avgGpuMs:F2} RenderCpuMs={avgCpuMs:F2} PhysMs={avgPhysMs:F2} ProcMs={avgProcMs:F2} DrawCalls={avgDrawCalls:F0} Primitives={avgPrimitives:F0} Objects={avgObjects:F0}");
        GD.Print(reportLine);
        try
        {
            File.AppendAllText(Path.Combine(_verifyScreenshotDir, "benchmark_metrics.txt"), reportLine + System.Environment.NewLine);
        }
        catch (IOException)
        {
        }
    }

    private void CaptureScreenshot(string fileName)
    {
        string path = Path.Combine(_verifyScreenshotDir, fileName);
        Image? img = GetViewport().GetTexture()?.GetImage();
        if (img is null)
        {
            GD.PrintErr($"[VERIFY-VISUAL] Failed to grab viewport image for {fileName}.");
            return;
        }

        Error err = img.SavePng(path);
        if (err != Error.Ok)
        {
            GD.PrintErr($"[VERIFY-VISUAL] SavePng failed for {fileName}: {err}");
            return;
        }

        GD.Print($"[VERIFY-VISUAL] Saved {fileName} ({img.GetWidth()}x{img.GetHeight()}) -> {path}");
    }
}
