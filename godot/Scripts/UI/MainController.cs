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

    // --verify-visual live Forward+ GPU 6-screenshot & 4-tier Vega 8 FPS benchmark harness
    private enum VisualVerifyStage
    {
        Inactive = 0,
        WarmupMenu = 1,
        BenchMedium = 2,
        BenchHighNative = 3,
        BenchHighFsr80 = 4,
        BenchUltra = 5,
        MegaFactoryInteriorSettle = 6,
        CloudSkySunSettle = 7,
        WallOcclusionSettle = 8,
        NightNeonSettle = 9,
        StadiumBuilderSettle = 10,
        SettingsV3Settle = 11,
        Done = 12,
    }

    private VisualVerifyStage _verifyStage = VisualVerifyStage.Inactive;
    private string _verifyScreenshotDir = string.Empty;
    private int _verifyFrameCounter;
    private double _verifyElapsedSec;
    private ulong _verifyLastTickUsec;
    private bool _verifySkipNextFpsSample;
    private readonly List<double> _verifyFrameTimesSec = new(1024);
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

            if (_drone.Freeze && _verifyStage != VisualVerifyStage.NightNeonSettle)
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
        _verifyScreenshotDir = Path.GetFullPath(Path.Combine(projectDir, "..", ".superpowers", "sdd", "holy-fpv-v3", "screenshots"));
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
            DisplayServer.WindowSetTitle("HOLY FPV v3.0 — Forward+ Visual & Vega 8 Benchmark");
        }

        // Enforce v3.0 Default Showcase (High, Native 100%, GoldenHour, LightBreeze, AnalogVtx 1.0x, VSync OFF)
        SimSettings benchSettings = _settingsPanel!.CurrentSettings with
        {
            GraphicsPreset = GraphicsQualityPreset.High,
            RenderScale = RenderScaleMode.Native100,
            TimeOfDay = TimeOfDayPreset.GoldenHour,
            WindPreset = WindPreset.LightBreeze,
            VideoMode = VideoFeedMode.AnalogVtx,
            AnalogStaticScale = 1.0f,
            VSyncEnabled = false,
            FisheyeEnabled = true,
        };
        ApplySettings(benchSettings);
        _settingsPanel.SetGraphicsPreset(GraphicsQualityPreset.High, persist: false);
        _settingsPanel.SetRenderScaleMode(RenderScaleMode.Native100, persist: false);
        _settingsPanel.SetTimeOfDay(TimeOfDayPreset.GoldenHour, persist: false);
        _settingsPanel.SetWindPreset(WindPreset.LightBreeze, persist: false);
        _settingsPanel.SetVideoSettings(VideoFeedMode.AnalogVtx, 1.0f, persist: false);

        string adapterName = RenderingServer.GetVideoAdapterName();
        string adapterVendor = RenderingServer.GetVideoAdapterVendor();
        Vector2I winSize = headless ? new Vector2I(1280, 720) : DisplayServer.WindowGetSize();
        RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true);

        GD.Print("[VERIFY-VISUAL] Starting v3.0.0 live Forward+ GPU 6-screenshot & 4-tier FPS benchmark");
        GD.Print($"[VERIFY-VISUAL] DisplayServer={DisplayServer.GetName()} GPU=\"{adapterName}\" Vendor=\"{adapterVendor}\" Resolution={winSize.X}x{winSize.Y} VSync={DisplayServer.WindowGetVsyncMode()} OccCull={ProjectSettings.GetSetting("rendering/occlusion_culling/use_occlusion_culling")} SkyProc={_worldEnv?.Environment?.Sky?.ProcessMode}");

        _orbitAngle = 0.65f;
        UpdateOrbitMenuCamera(0f);
        _verifyStage = VisualVerifyStage.WarmupMenu;
        _verifyFrameCounter = 0;
        ResetVerifyBenchAccumulators();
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
        StartFreestyle();
        _osd!.Verbosity = OsdVerbosity.Full;
        _drone!.Freeze = false;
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

        // Ignore the very first frames' shader/SDFGI init stall when advancing warmup clock
        if (_verifyFrameCounter <= 2)
        {
            return;
        }

        _verifyElapsedSec += dt;

        // Smooth lower banked cruise over wet Bando yard looking toward Mega-Factory, Silo & props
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
            case VisualVerifyStage.WarmupMenu:
            {
                _verifyFrameCounter++;
                if (_verifyFrameCounter >= 16)
                {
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
                    onComplete: SetupMegaFactoryInteriorStage);
                break;
            }

            case VisualVerifyStage.MegaFactoryInteriorSettle:
            {
                _verifyFrameCounter++;
                if (_verifyFrameCounter >= 24)
                {
                    VtxSignalState vtx = _drone!.RefreshVtxSignalNow(0.05f);
                    GD.Print(string.Create(
                        CultureInfo.InvariantCulture,
                        $"[VERIFY-VISUAL] v3_01 Mega-Factory Interior: RSSI={vtx.RssiPercent:F1}% Shelter={_drone.CachedShelterFactor:F2} GroundFx={_drone.CurrentTelemetry.GroundEffectFactor:F3}"));
                    CaptureScreenshot("v3_01_megafactory_interior.png");
                    SetupCloudSkySunStage();
                }

                break;
            }

            case VisualVerifyStage.CloudSkySunSettle:
            {
                _verifyFrameCounter++;
                if (_verifyFrameCounter >= 32)
                {
                    VtxSignalState vtx = _drone!.RefreshVtxSignalNow(0.05f);
                    GD.Print(string.Create(
                        CultureInfo.InvariantCulture,
                        $"[VERIFY-VISUAL] v3_02 Cloud Sky & Sun Glare: RSSI={vtx.RssiPercent:F1}% SunVis={_drone.CameraRig.SunVisibility:F2} Glare={_drone.CameraRig.SunGlareStrength:F2} Unobstructed={_drone.CameraRig.IsSunUnobstructed}"));
                    CaptureScreenshot("v3_02_bando_cloud_sky_sun.png");
                    SetupWallOcclusionStage();
                }

                break;
            }

            case VisualVerifyStage.WallOcclusionSettle:
            {
                _verifyFrameCounter++;
                if (_verifyFrameCounter >= 20)
                {
                    VtxSignalState vtx = _drone!.RefreshVtxSignalNow(0.05f);
                    GD.Print(string.Create(
                        CultureInfo.InvariantCulture,
                        $"[VERIFY-VISUAL] v3_03 Wall Occlusion VTX: RSSI={vtx.RssiPercent:F1}% Occ={_drone.LastVtxOccluderCount} Static={vtx.StaticIntensity:F3} Glitch={vtx.RollingGlitch:F3} Critical={vtx.IsSignalCritical}"));
                    CaptureScreenshot("v3_03_bando_wall_occlusion.png");
                    SetupNightNeonStage();
                }

                break;
            }

            case VisualVerifyStage.NightNeonSettle:
            {
                _verifyFrameCounter++;
                if (_verifyFrameCounter >= 30)
                {
                    CaptureScreenshot("v3_04_bando_night_neon.png");
                    SetupStadiumBuilderStage();
                }

                break;
            }

            case VisualVerifyStage.StadiumBuilderSettle:
            {
                _verifyFrameCounter++;
                if (_verifyFrameCounter >= 24)
                {
                    CaptureScreenshot("v3_05_stadium_track_builder.png");
                    SetupSettingsV3Stage();
                }

                break;
            }

            case VisualVerifyStage.SettingsV3Settle:
            {
                _verifyFrameCounter++;
                if (_verifyFrameCounter >= 20)
                {
                    CaptureScreenshot("v3_06_settings_v3.png");
                    _verifyStage = VisualVerifyStage.Done;
                    GD.Print($"[VERIFY-VISUAL] COMPLETE — 6 v3.0.0 Forward+ screenshots saved to \"{_verifyScreenshotDir}\"");
                    GetTree().Quit(0);
                }

                break;
            }
        }
    }

    private void SetupMegaFactoryInteriorStage()
    {
        ApplyGraphicsPreset(GraphicsQualityPreset.High);
        ApplyRenderScaleMode(RenderScaleMode.Native100);
        ApplyTimeOfDay(TimeOfDayPreset.GoldenHour);
        ApplyWindPreset(WindPreset.LightBreeze);
        ApplyVideoSettings(VideoFeedMode.DigitalHd, 1.0f);
        StartFreestyle();
        _osd!.Verbosity = OsdVerbosity.Full;
        _osd.ShowToast(string.Empty, 0.01f);

        // Inside the expanded 84x52x22m Mega-Factory West/Center hall framing:
        // safety-yellow double-girder gantry crane + cab + hook, twin riveted boiler tanks,
        // sweeping overhead steel pipe arches, 2-tier mezzanines, kicker ramp, and sunlit sawtooth trusses!
        _drone!.ResetToSpawn(_spawnTransform);
        Vector3 interiorPos = new(-11.4f, 7.2f, -37.2f);
        Vector3 interiorLook = new(-34.8f, 8.8f, -56.5f);
        Transform3D interiorTf = new Transform3D(Basis.Identity, interiorPos).LookingAt(interiorLook, Vector3.Up);

        _drone.Freeze = true;
        _drone.GlobalTransform = interiorTf;
        if (_drone.IsInsideTree() && _drone.GetRid().IsValid)
        {
            PhysicsServer3D.BodySetState(_drone.GetRid(), PhysicsServer3D.BodyState.Transform, interiorTf);
        }

        _drone.LinearVelocity = new Vector3(-10.8f, 0.4f, -8.2f);
        _drone.CameraRig.ViewMode = CameraViewMode.Fpv;
        _drone.CameraRig.UptiltDeg = 0f;
        _drone.CameraRig.FovDeg = 96f;
        _drone.CameraRig.FisheyeEnabled = true;
        _drone.InputBridge.SetSyntheticOverride(new StickCommand(
            Throttle: 0.46f,
            Roll: -0.08f,
            Pitch: -0.14f,
            Yaw: 0.06f,
            ArmSwitch: true,
            RequestedFlightMode: FlightMode.Acro));

        for (int i = 0; i < 12; i++)
        {
            _drone.RefreshVtxSignalNow(0.05f);
        }

        _verifyStage = VisualVerifyStage.MegaFactoryInteriorSettle;
        _verifyFrameCounter = 0;
    }

    private void SetupCloudSkySunStage()
    {
        ApplyGraphicsPreset(GraphicsQualityPreset.High);
        ApplyRenderScaleMode(RenderScaleMode.Native100);
        ApplyTimeOfDay(TimeOfDayPreset.GoldenHour);
        ApplyWindPreset(WindPreset.LightBreeze);
        ApplyVideoSettings(VideoFeedMode.AnalogVtx, 0.75f);
        StartFreestyle();
        _osd!.Verbosity = OsdVerbosity.Full;
        _osd.ShowToast(string.Empty, 0.01f);

        // Outdoor Bando flight looking WSW directly toward the Golden Hour sun & animated cloud dome
        // over the 84x52x22m Mega-Factory, 38m Silo Tower, 360° valley mountains, and wet asphalt puddles
        // with unobstructed pilot VTX line-of-sight (~92% RSSI), live optical sun lens glare + Betaflight OSD!
        _drone!.ResetToSpawn(_spawnTransform);
        Vector3 skyShotPos = new(74.0f, 11.2f, -44.0f);
        Vector3 skyShotLook = new(-10.0f, 17.5f, -24.0f);
        Transform3D skyTf = new Transform3D(Basis.Identity, skyShotPos).LookingAt(skyShotLook, Vector3.Up);

        _drone.Freeze = true;
        _drone.GlobalTransform = skyTf;
        if (_drone.IsInsideTree() && _drone.GetRid().IsValid)
        {
            PhysicsServer3D.BodySetState(_drone.GetRid(), PhysicsServer3D.BodyState.Transform, skyTf);
        }

        _drone.LinearVelocity = new Vector3(-13.4f, 1.2f, 9.6f);
        _drone.CameraRig.ViewMode = CameraViewMode.Fpv;
        _drone.CameraRig.UptiltDeg = 4f;
        _drone.CameraRig.FovDeg = 104f;
        _drone.CameraRig.FisheyeEnabled = true;
        _drone.InputBridge.SetSyntheticOverride(new StickCommand(
            Throttle: 0.54f,
            Roll: 0.08f,
            Pitch: -0.22f,
            Yaw: -0.05f,
            ArmSwitch: true,
            RequestedFlightMode: FlightMode.Acro));

        for (int i = 0; i < 16; i++)
        {
            _drone.RefreshVtxSignalNow(0.05f);
        }

        _verifyStage = VisualVerifyStage.CloudSkySunSettle;
        _verifyFrameCounter = 0;
    }

    private void SetupWallOcclusionStage()
    {
        ApplyGraphicsPreset(GraphicsQualityPreset.High);
        ApplyRenderScaleMode(RenderScaleMode.Native100);
        ApplyTimeOfDay(TimeOfDayPreset.GoldenHour);
        ApplyVideoSettings(VideoFeedMode.AnalogVtx, 1.0f);
        StartFreestyle();
        _osd!.Verbosity = OsdVerbosity.Full;
        _osd.ShowToast(string.Empty, 0.01f);

        // Keep PilotPosition anchored at launchpad (0, 2.03, 20), then fly directly behind the 38m concrete
        // Bando Silo Tower (44, 0, -32) -> ray crosses 1 solid concrete cylinder (2 faces -> Occ=2, RSSI ~31-34%!)
        // cleanly framing the Silo & 84m Mega-Factory through LOW RSSI alert, RF static, chroma bleed & sync-tear!
        _drone!.ResetToSpawn(_spawnTransform);
        Vector3 behindWallPos = new(66.0f, 6.2f, -58.0f);
        Vector3 lookTarget = new(-4.0f, 9.5f, -36.0f);
        Transform3D occludedTf = new Transform3D(Basis.Identity, behindWallPos).LookingAt(lookTarget, Vector3.Up);

        _drone.Freeze = true;
        _drone.GlobalTransform = occludedTf;
        if (_drone.IsInsideTree() && _drone.GetRid().IsValid)
        {
            PhysicsServer3D.BodySetState(_drone.GetRid(), PhysicsServer3D.BodyState.Transform, occludedTf);
        }

        _drone.LinearVelocity = new Vector3(11.2f, 0.5f, 5.8f);
        _drone.CameraRig.ViewMode = CameraViewMode.Fpv;
        _drone.CameraRig.UptiltDeg = 4f;
        _drone.CameraRig.FovDeg = 110f;
        _drone.CameraRig.FisheyeEnabled = true;
        _drone.InputBridge.SetSyntheticOverride(new StickCommand(
            Throttle: 0.48f,
            Roll: 0.12f,
            Pitch: -0.18f,
            Yaw: 0.05f,
            ArmSwitch: true,
            RequestedFlightMode: FlightMode.Acro));

        // Converge VTX signal EMA across multiple solid concrete wall hits so LOW RSSI & static tear are live
        for (int i = 0; i < 24; i++)
        {
            _drone.RefreshVtxSignalNow(0.05f);
        }

        _verifyStage = VisualVerifyStage.WallOcclusionSettle;
        _verifyFrameCounter = 0;
    }

    private void SetupNightNeonStage()
    {
        _drone!.Freeze = false;
        ApplyGraphicsPreset(GraphicsQualityPreset.High);
        ApplyRenderScaleMode(RenderScaleMode.Native100);
        ApplyTimeOfDay(TimeOfDayPreset.NightNeon);
        ApplyVideoSettings(VideoFeedMode.AnalogVtx, 0.85f);

        StartTimeTrial(RaceFormat.ThreeLapRace);
        _osd!.Verbosity = OsdVerbosity.Full;
        _osd.ShowToast(string.Empty, 0.01f);

        // Fast-forward countdown and pass Gate 0 so Gate 1 glows bright Cyan and Gate 2 glows Orange
        for (int s = 0; s < 31; s++)
        {
            _raceManager!.UpdateDronePose(_spawnTransform.Origin, _spawnTransform.Origin, Quaternion.Identity, 0.1f);
        }

        _raceManager!.UpdateDronePose(
            new Vector3(0f, 2.5f, 14f),
            new Vector3(0f, 2.5f, 10f),
            Quaternion.Identity,
            0.85f);

        // Frame low over wet asphalt puddles looking NE through glowing Start Arch & Cyan Gate 1
        // toward the lit Mega-Factory, Silo beacon, starry night sky & luminous silver-blue Moon!
        Vector3 nightPos = new(-6.8f, 2.35f, 22.8f);
        Vector3 nightLook = new(11.5f, 8.2f, -24.0f);
        Transform3D nightTf = new Transform3D(Basis.Identity, nightPos).LookingAt(nightLook, Vector3.Up);
        _drone.ResetToSpawn(_spawnTransform);
        _drone.Freeze = true;
        _drone.GlobalTransform = nightTf;
        if (_drone.IsInsideTree() && _drone.GetRid().IsValid)
        {
            PhysicsServer3D.BodySetState(_drone.GetRid(), PhysicsServer3D.BodyState.Transform, nightTf);
        }

        _drone.LinearVelocity = new Vector3(4.2f, 0.2f, -13.8f);
        _drone.CameraRig.ViewMode = CameraViewMode.Fpv;
        _drone.CameraRig.UptiltDeg = 12f;
        _drone.CameraRig.FovDeg = 112f;
        _drone.CameraRig.FisheyeEnabled = true;
        _drone.InputBridge.SetSyntheticOverride(new StickCommand(
            Throttle: 0.45f,
            Roll: -0.05f,
            Pitch: -0.20f,
            Yaw: 0f,
            ArmSwitch: true,
            RequestedFlightMode: FlightMode.Angle));

        for (int i = 0; i < 14; i++)
        {
            _drone.RefreshVtxSignalNow(0.05f);
        }

        _verifyStage = VisualVerifyStage.NightNeonSettle;
        _verifyFrameCounter = 0;
    }

    private void SetupStadiumBuilderStage()
    {
        _drone!.Freeze = false;
        _drone.InputBridge.SetSyntheticOverride(null);
        _drone.CameraRig.ApplyDroneCameraSettings(_activePreset);

        ReturnToMainMenu();
        SwitchMap(MapId.StadiumArena);
        ApplyGraphicsPreset(GraphicsQualityPreset.High);
        ApplyRenderScaleMode(RenderScaleMode.Native100);
        ApplyTimeOfDay(TimeOfDayPreset.GoldenHour);
        ApplyVideoSettings(VideoFeedMode.AnalogVtx, 1.0f);
        _osd!.Verbosity = OsdVerbosity.Full;

        EnterTrackBuilder();
        _trackBuilder!.LoadSampleCourse();
        _trackBuilder.SetGroundTexture(GroundTextureId.DarkNeonGrid);

        // Paint custom materials across props so the material painter & palette showcase richly
        if (_trackBuilder.SelectObject("prop_ramp"))
        {
            _trackBuilder.SetActiveMaterial(TrackMaterialId.MirrorMetal, applyToSelected: true);
        }

        if (_trackBuilder.SelectObject("prop_container_1"))
        {
            _trackBuilder.SetActiveMaterial(TrackMaterialId.CarbonFiber, applyToSelected: true);
        }

        _trackBuilder.SelectObject("gate_3");
        _trackBuilderHud!.RefreshFromController();

        // Aim 3D editor camera across the custom course, stadium bowl & new physical golden-hour cloud sky!
        _trackBuilder.EditorCamera.LookAtFromPosition(
            new Vector3(-46f, 21f, 54f),
            new Vector3(6f, 10.5f, -14f),
            Vector3.Up);

        _verifyStage = VisualVerifyStage.StadiumBuilderSettle;
        _verifyFrameCounter = 0;
    }

    private void SetupSettingsV3Stage()
    {
        _drone!.Freeze = false;
        _drone.InputBridge.SetSyntheticOverride(null);
        _drone.CameraRig.ApplyDroneCameraSettings(_activePreset);

        ReturnToMainMenu();
        SwitchMap(MapId.BandoFactory);
        ApplyGraphicsPreset(GraphicsQualityPreset.High);
        ApplyRenderScaleMode(RenderScaleMode.Native100);
        ApplyTimeOfDay(TimeOfDayPreset.GoldenHour);
        ApplyWindPreset(WindPreset.LightBreeze);
        ApplyVideoSettings(VideoFeedMode.AnalogVtx, 1.0f);

        _orbitAngle = 0.65f;
        UpdateOrbitMenuCamera(0f);
        OpenSettings();

        _verifyStage = VisualVerifyStage.SettingsV3Settle;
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
}
