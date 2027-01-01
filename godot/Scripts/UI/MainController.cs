using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Godot;
using HolyFpv.Core.Builder;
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
    private PauseMenu? _pauseMenu;
    private TuningPanel? _tuningPanel;
    private CalibrationWizard? _calibrationWizard;
    private SettingsPanel? _settingsPanel;
    private RaceSummary? _raceSummary;
    private TrackBuilderHud? _trackBuilderHud;

    private PresetStore? _presetStore;
    private RaceRecordStore? _recordStore;
    private QuadParameters _activePreset = DronePresetCatalog.Freestyle5In6S;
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

    // --verify-visual live GPU screenshot & FPS benchmark harness
    private enum VisualVerifyStage
    {
        Inactive = 0,
        MainMenuSettle = 1,
        FreestyleFlightBench = 2,
        TimeTrialFlight = 3,
        TuningPanelSettle = 4,
        CalibrationWizardSettle = 5,
        PauseMenuSettle = 6,
        Done = 7,
    }

    private VisualVerifyStage _verifyStage = VisualVerifyStage.Inactive;
    private string _verifyScreenshotDir = string.Empty;
    private int _verifyFrameCounter;
    private double _verifyElapsedSec;
    private bool _verifyFreestyleCaptured;
    private bool _verifySkipNextFpsSample;
    private readonly List<double> _verifyFrameTimesSec = new(1024);
    private double _verifyDrawCallsSum;
    private double _verifyPrimitivesSum;
    private double _verifyObjectsSum;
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

        if (_currentState == GameScreenState.FlyingTimeTrial && key == Key.F2)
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

        if (_currentState == GameScreenState.MainMenu)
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
        _raceManager?.StopTimeTrial();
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

        _raceManager!.LoadCustomCourse(build.Course, _trackBuilder.GetOrderedGateObjects(), _trackBuilder.MaterialLibrary);
        _trackBuilder.SetRaceGatesSuppressed(true);
        _spawnTransform = _raceManager.GetSpawnTransform();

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
            if (!_raceManager!.HasLoadedCourse || _raceManager.Course.Gates.Count < 2)
            {
                if (_trackBuilder!.PlacedGateCount < 2)
                {
                    if (_trackBuilder.CurrentTrack.Objects.Count == 0 && _currentState != GameScreenState.TrackBuilder)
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

                _raceManager.LoadCustomCourse(build.Course, _trackBuilder.GetOrderedGateObjects(), _trackBuilder.MaterialLibrary);
                _trackBuilder.SetRaceGatesSuppressed(true);
            }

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

    public void OpenTuning()
    {
        EnsureInitialized();
        EnterSubPanel(GameScreenState.Tuning);
        _tuningPanel!.OpenWith(_activePreset, _simOptions);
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
        _drone.SetVideoSettings(_settingsPanel.CurrentSettings.VideoMode, _settingsPanel.CurrentSettings.AnalogStaticScale);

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
        if (_currentState == GameScreenState.Tuning)
        {
            _tuningPanel?.SaveCurrentChanges();
        }
        else if (_currentState == GameScreenState.Settings)
        {
            _settingsPanel?.SaveToDisk();
        }

        if (_subPanelReturnState == GameScreenState.MainMenu)
        {
            _currentState = GameScreenState.MainMenu;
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
        }

        SyncScreenVisibility();
    }

    private void HandleResetRequested()
    {
        if (_currentState == GameScreenState.FlyingFreestyle)
        {
            _drone!.ResetToSpawn(_spawnTransform);
            _prevDronePos = _spawnTransform.Origin;
            _osd!.ShowToast("RESET TO LAUNCHPAD", 1.2f);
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
        SyncTimeTrialSessionForActivePreset();
        RefreshMainMenuStatus();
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
            _drone.AudioEngine.MasterVolume = settings.MasterVolume;
            _drone.AudioEngine.MotorVolume = settings.MotorVolume;
            _drone.AudioEngine.WindVolume = settings.WindVolume;
            _drone.AudioEngine.SfxVolume = settings.SfxVolume;

            _drone.InputBridge.KbmMapper.MouseSensitivity = settings.KbmMouseSensitivity;
            _drone.InputBridge.KbmMapper.InvertMousePitch = settings.InvertMousePitch;

            bool inFlight = _currentState is GameScreenState.FlyingFreestyle or GameScreenState.FlyingTimeTrial or GameScreenState.Paused;
            _drone.CameraRig.OverlaySuppressed = !inFlight;
            _drone.CameraRig.FisheyeEnabled = inFlight && settings.FisheyeEnabled;
            _drone.SetVideoSettings(settings.VideoMode, settings.AnalogStaticScale);
        }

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

        string courseId = _raceManager.Course.CourseId;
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
    }

    private bool IsMenuOrbitVisible() =>
        _currentState == GameScreenState.MainMenu
        || (_currentState is GameScreenState.Tuning or GameScreenState.Calibration or GameScreenState.Settings
            && _subPanelReturnState == GameScreenState.MainMenu);

    private void UpdateOrbitMenuCamera(float dt)
    {
        if (_orbitMenuCamera is null)
        {
            return;
        }

        _orbitAngle = Mathf.PosMod(_orbitAngle + (dt * 0.22f), Mathf.Tau);
        Vector3 droneCenter = _spawnTransform.Origin + new Vector3(0f, 0.08f, 0f);
        const float radius = 1.65f;
        Vector3 camPos = droneCenter + new Vector3(
            MathF.Sin(_orbitAngle) * radius,
            0.55f + (0.08f * MathF.Sin(_orbitAngle * 1.5f)),
            MathF.Cos(_orbitAngle) * radius);

        // Offset look target slightly to camera-left so the drone frames cleanly in the right 60% beside the left menu
        Vector3 toCam = (camPos - droneCenter).Normalized();
        Vector3 right = Vector3.Up.Cross(toCam).Normalized();
        Vector3 lookTarget = droneCenter - (right * 0.34f);

        _orbitMenuCamera.LookAtFromPosition(camPos, lookTarget, Vector3.Up);
    }

    private void SyncScreenVisibility()
    {
        bool showOsd = _currentState is GameScreenState.FlyingFreestyle
            or GameScreenState.FlyingTimeTrial
            or GameScreenState.Paused;
        _osdLayer!.Visible = showOsd;

        _mainMenu!.Visible = _currentState == GameScreenState.MainMenu;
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
                Near = 0.05f,
                Far = 600f,
                ProcessMode = ProcessModeEnum.Always,
            };
            AddChild(_orbitMenuCamera);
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
        _pauseMenu = new PauseMenu();
        _tuningPanel = new TuningPanel();
        _calibrationWizard = new CalibrationWizard();
        _settingsPanel = new SettingsPanel();
        _raceSummary = new RaceSummary();
        _trackBuilderHud = new TrackBuilderHud();

        _menuLayer.AddChild(_mainMenu);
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
        _drone.InputBridge.ControllerChanged += (_, _, _) => RefreshMainMenuStatus();

        // MainMenu actions
        _mainMenu!.FreeFlightRequested += StartFreestyle;
        _mainMenu.ThreeLapRaceRequested += () => StartTimeTrial(RaceFormat.ThreeLapRace);
        _mainMenu.HotlapRequested += () => StartTimeTrial(RaceFormat.RollingHotlap);
        _mainMenu.TrackBuilderRequested += EnterTrackBuilder;
        _mainMenu.MapSelected += SwitchMap;
        _mainMenu.TimeOfDaySelected += tod => _settingsPanel!.SetTimeOfDay(tod, persist: true);
        _mainMenu.TuningRequested += OpenTuning;
        _mainMenu.CalibrationRequested += OpenCalibration;
        _mainMenu.SettingsRequested += OpenSettings;
        _mainMenu.DroneCycleRequested += CyclePreset;
        _mainMenu.QuitRequested += () => GetTree().Quit(0);

        // PauseMenu actions
        _pauseMenu!.ResumeRequested += ResumeFlight;
        _pauseMenu.ResetRequested += HandleResetRequested;
        _pauseMenu.ToggleGatesRequested += ToggleFreestyleGates;
        _pauseMenu.TrackBuilderRequested += EnterTrackBuilder;
        _pauseMenu.TuningRequested += OpenTuning;
        _pauseMenu.CalibrationRequested += OpenCalibration;
        _pauseMenu.SettingsRequested += OpenSettings;
        _pauseMenu.MainMenuRequested += ReturnToMainMenu;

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
        _verifyScreenshotDir = Path.GetFullPath(Path.Combine(projectDir, "..", ".superpowers", "sdd", "holy-fpv-sim", "screenshots"));
        Directory.CreateDirectory(_verifyScreenshotDir);

        bool headless = string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase);
        if (!headless)
        {
            DisplayServer.WindowSetSize(new Vector2I(1280, 720));
            DisplayServer.WindowSetTitle("HOLY FPV — Visual & FPS Verification");
        }

        // Enforce default Medium preset with VSync OFF so true uncapped Radeon iGPU FPS is measured
        SimSettings benchSettings = _settingsPanel!.CurrentSettings with
        {
            GraphicsPreset = GraphicsQualityPreset.Medium,
            VSyncEnabled = false,
            FisheyeEnabled = true,
        };
        ApplySettings(benchSettings);

        string adapterName = RenderingServer.GetVideoAdapterName();
        string adapterVendor = RenderingServer.GetVideoAdapterVendor();
        Vector2I winSize = headless ? new Vector2I(1280, 720) : DisplayServer.WindowGetSize();

        GD.Print("[VERIFY-VISUAL] Starting live GPU visual & FPS verification");
        GD.Print($"[VERIFY-VISUAL] DisplayServer={DisplayServer.GetName()} GPU=\"{adapterName}\" Vendor=\"{adapterVendor}\" Resolution={winSize.X}x{winSize.Y} Preset=Medium VSync=OFF");

        _orbitAngle = 0.65f;
        UpdateOrbitMenuCamera(0f);
        _verifyStage = VisualVerifyStage.MainMenuSettle;
        _verifyFrameCounter = 0;
        _verifyElapsedSec = 0d;
        _verifyFreestyleCaptured = false;
        _verifySkipNextFpsSample = false;
        _verifyFrameTimesSec.Clear();
        _verifyDrawCallsSum = 0d;
        _verifyPrimitivesSum = 0d;
        _verifyObjectsSum = 0d;
        _verifyPerfSampleCount = 0;
    }

    private void StepVisualVerification(double rawDelta)
    {
        double dt = double.IsFinite(rawDelta) && rawDelta > 0d ? rawDelta : (1d / 60d);

        switch (_verifyStage)
        {
            case VisualVerifyStage.MainMenuSettle:
            {
                _verifyFrameCounter++;
                if (_verifyFrameCounter >= 20)
                {
                    CaptureScreenshot("01_main_menu.png");

                    // Transition to active mid-air Freestyle flight + 4-second FPS benchmark
                    StartFreestyle();
                    _osd!.Verbosity = OsdVerbosity.Full;
                    _drone!.CameraRig.ViewMode = CameraViewMode.Fpv;
                    _drone.InputBridge.SetSyntheticOverride(new StickCommand(
                        Throttle: 0.66f,
                        Roll: 0.08f,
                        Pitch: -0.24f,
                        Yaw: -0.04f,
                        ArmSwitch: true,
                        RequestedFlightMode: FlightMode.Angle));

                    _verifyStage = VisualVerifyStage.FreestyleFlightBench;
                    _verifyElapsedSec = 0d;
                    _verifyFrameCounter = 0;
                    _verifyFreestyleCaptured = false;
                    _verifySkipNextFpsSample = true;
                }

                break;
            }

            case VisualVerifyStage.FreestyleFlightBench:
            {
                bool skipSample = _verifySkipNextFpsSample;
                _verifySkipNextFpsSample = false;
                _verifyElapsedSec += dt;

                // After initial 1.3s climb, enter smooth banked cruise over Bando yard looking toward Factory & Silo
                if (_verifyElapsedSec >= 1.3d && _verifyElapsedSec < 1.5d)
                {
                    _drone!.InputBridge.SetSyntheticOverride(new StickCommand(
                        Throttle: 0.44f,
                        Roll: -0.18f,
                        Pitch: -0.26f,
                        Yaw: 0.14f,
                        ArmSwitch: true,
                        RequestedFlightMode: FlightMode.Angle));
                }

                // Sample steady-state active mid-air 3D flight FPS over 4.0 seconds (0.6s..4.6s)
                if (_verifyElapsedSec >= 0.6d && _verifyElapsedSec <= 4.6d && !skipSample)
                {
                    _verifyFrameTimesSec.Add(dt);
                    _verifyDrawCallsSum += Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame);
                    _verifyPrimitivesSum += Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame);
                    _verifyObjectsSum += Performance.GetMonitor(Performance.Monitor.RenderTotalObjectsInFrame);
                    _verifyPerfSampleCount++;
                }

                // Capture mid-air Freestyle OSD screenshot around t=2.2s (after toast fades, mid-bank above yard)
                if (!_verifyFreestyleCaptured && _verifyElapsedSec >= 2.2d)
                {
                    _verifyFreestyleCaptured = true;
                    CaptureScreenshot("02_freestyle_osd.png");
                    _verifySkipNextFpsSample = true;
                }

                if (_verifyElapsedSec >= 4.6d)
                {
                    ReportVisualPerfMetrics();
                    SetupTimeTrialVisualStage();
                }

                break;
            }

            case VisualVerifyStage.TimeTrialFlight:
            {
                _verifyElapsedSec += dt;
                _verifyFrameCounter++;

                if (_verifyElapsedSec >= 0.25d && _verifyFrameCounter >= 12)
                {
                    CaptureScreenshot("03_timetrial_gates.png");

                    // Clear synthetic input and open Tuning Panel over paused flight
                    _drone!.InputBridge.SetSyntheticOverride(null);
                    PauseFlight();
                    OpenTuning();

                    _verifyStage = VisualVerifyStage.TuningPanelSettle;
                    _verifyFrameCounter = 0;
                }

                break;
            }

            case VisualVerifyStage.TuningPanelSettle:
            {
                _verifyFrameCounter++;
                if (_verifyFrameCounter >= 12)
                {
                    CaptureScreenshot("04_tuning_panel.png");
                    OpenCalibration();
                    _verifyStage = VisualVerifyStage.CalibrationWizardSettle;
                    _verifyFrameCounter = 0;
                }

                break;
            }

            case VisualVerifyStage.CalibrationWizardSettle:
            {
                _verifyFrameCounter++;
                if (_verifyFrameCounter >= 12)
                {
                    CaptureScreenshot("05_calibration_wizard.png");
                    CloseSubPanel();
                    _verifyStage = VisualVerifyStage.PauseMenuSettle;
                    _verifyFrameCounter = 0;
                }

                break;
            }

            case VisualVerifyStage.PauseMenuSettle:
            {
                _verifyFrameCounter++;
                if (_verifyFrameCounter >= 12)
                {
                    CaptureScreenshot("06_pause_menu.png");
                    _verifyStage = VisualVerifyStage.Done;
                    GD.Print($"[VERIFY-VISUAL] COMPLETE — 6 screenshots saved to \"{_verifyScreenshotDir}\"");
                    GetTree().Quit(0);
                }

                break;
            }
        }
    }

    private void SetupTimeTrialVisualStage()
    {
        StartTimeTrial(RaceFormat.ThreeLapRace);
        _osd!.Verbosity = OsdVerbosity.Full;
        _osd.ShowToast(string.Empty, 0.01f);

        // Fast-forward 3-second countdown and cross Gate 0 so Gate 1 glows active Cyan LED (#00e5ff)
        for (int s = 0; s < 31; s++)
        {
            _raceManager!.UpdateDronePose(_spawnTransform.Origin, _spawnTransform.Origin, Quaternion.Identity, 0.1f);
        }

        _raceManager!.UpdateDronePose(
            new Vector3(0f, 2.5f, 14f),
            new Vector3(0f, 2.5f, 10f),
            Quaternion.Identity,
            0.85f);

        // Provide a live holographic Ghost drone ahead on the approach line into Cyan Gate 1
        var ghostRot = NumQuat.CreateFromYawPitchRoll(0f, -0.32f, 0.08f);
        var demoGhost = new GhostTrack
        {
            CourseId = BandoCourseData.CourseId,
            DronePresetId = _activePreset.Id,
            Format = RaceFormat.ThreeLapRace,
            TotalTimeSec = 25.0f,
            Samples =
            {
                new GhostSample(0.0f, new NumVec3(0.4f, 2.8f, 3.0f), ghostRot),
                new GhostSample(0.85f, new NumVec3(0.35f, 3.05f, -1.8f), ghostRot),
                new GhostSample(1.40f, new NumVec3(0.15f, 3.10f, -6.5f), ghostRot),
                new GhostSample(2.20f, new NumVec3(0.0f, 3.15f, -16.0f), ghostRot),
            },
        };
        _raceManager.GhostEnabled = true;
        _raceManager.SetPreviewGhostTrack(demoGhost);

        // Position drone flying cleanly toward glowing Cyan Gate 1 at (0, 3.0, -8) with Factory South bay behind
        var approachTransform = new Transform3D(Basis.Identity, new Vector3(0f, 3.1f, 2.2f));
        _drone!.Freeze = false;
        _drone.ResetToSpawn(approachTransform);
        _drone.LinearVelocity = new Vector3(0f, 0.2f, -11.5f);
        _prevDronePos = approachTransform.Origin;
        _drone.CameraRig.ViewMode = CameraViewMode.Fpv;
        _drone.InputBridge.SetSyntheticOverride(new StickCommand(
            Throttle: 0.44f,
            Roll: 0.05f,
            Pitch: -0.32f,
            Yaw: 0f,
            ArmSwitch: true,
            RequestedFlightMode: FlightMode.Angle));

        _verifyStage = VisualVerifyStage.TimeTrialFlight;
        _verifyElapsedSec = 0d;
        _verifyFrameCounter = 0;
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

    private void ReportVisualPerfMetrics()
    {
        if (_verifyFrameTimesSec.Count == 0)
        {
            GD.PrintErr("[VERIFY-VISUAL] No frame samples collected during active flight.");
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

        GD.Print(string.Create(
            CultureInfo.InvariantCulture,
            $"[VERIFY-VISUAL] PERF (4.0s active mid-air 3D flight, Medium preset): Frames={_verifyFrameTimesSec.Count} Duration={totalSec:F2}s AvgFPS={avgFps:F1} 1%LowFPS={p1LowFps:F1} MinFPS={minFps:F1} MaxFPS={maxFps:F1} AvgFrameMs={avgDt * 1000d:F2}ms P99FrameMs={p99Dt * 1000d:F2}ms DrawCalls={avgDrawCalls:F0} Primitives={avgPrimitives:F0} Objects={avgObjects:F0}"));
    }
}
