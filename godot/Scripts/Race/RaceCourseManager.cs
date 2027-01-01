using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using HolyFpv.Core.Builder;
using HolyFpv.Core.Race;
using HolyFpv.Godot.Builder;
using NumQuat = System.Numerics.Quaternion;
using NumVec3 = System.Numerics.Vector3;

namespace HolyFpv.Godot.Race;

/// <summary>
/// Manages the 14-gate closed-loop Bando course visuals, ghost drone playback,
/// race timing via <see cref="RaceSession"/>, and persistent PB/ghost records.
/// </summary>
public partial class RaceCourseManager : Node3D
{
    [Signal]
    public delegate void GatePassedEventHandler(int gateIndex, float splitDeltaSec);

    [Signal]
    public delegate void LapCompletedEventHandler(int lapNumber, float lapTimeSec, bool isNewPb);

    [Signal]
    public delegate void RaceFinishedEventHandler(float totalTimeSec, float bestLapSec, bool isNewPb, bool isRanked);

    private const float SpawnDeckClearanceY = 0.38f;
    private const float DefaultCountdownSec = 3f;

    private readonly List<GateVisual> _gateVisuals = new();
    private readonly HashSet<int> _passedGatesInCurrentLap = new();

    private Node3D? _gatesRoot;
    private GhostVisual? _ghostVisual;
    private RaceRecordStore? _recordStore;
    private TrackMaterialLibrary? _materialLibrary;
    private bool _initialized;
    private bool _ghostEnabled = true;
    private bool _hasCrossedStartLine;

    [Export]
    public bool AutoLoadDefaultCourse { get; set; } = true;

    public RaceCourse Course { get; private set; } = BandoCourseData.CreateDefaultCourse();

    public bool HasLoadedCourse { get; private set; }

    public RaceSession Session { get; private set; } = new();

    public bool GatesVisible { get; private set; } = true;

    public bool GhostEnabled
    {
        get => _ghostEnabled;
        set
        {
            _ghostEnabled = value;
            UpdateGhostVisibility();
        }
    }

    public IReadOnlyList<GateVisual> GateVisuals => _gateVisuals;

    public PersonalBestRecord? ActivePersonalBest { get; private set; }

    public GhostTrack? ActiveGhostTrack { get; private set; }

    public override void _Ready()
    {
        EnsureInitialized();
    }

    public void SetGatesVisible(bool visible)
    {
        EnsureInitialized();
        GatesVisible = visible;
        if (_gatesRoot is not null)
        {
            _gatesRoot.Visible = visible;
        }
    }

    public void StartTimeTrial(RaceFormat format, string dronePresetId, bool isStockRanked)
    {
        EnsureInitialized();
        if (string.IsNullOrWhiteSpace(dronePresetId))
        {
            throw new ArgumentException("Drone preset ID must be non-empty.", nameof(dronePresetId));
        }

        ActivePersonalBest = _recordStore?.GetPersonalBest(Course.CourseId, dronePresetId, format);
        ActiveGhostTrack = _recordStore?.LoadGhost(Course.CourseId, dronePresetId, format);

        Session.Start(
            course: Course,
            format: format,
            dronePresetId: dronePresetId,
            isStockRanked: isStockRanked,
            existingPbTotalOrLapSec: ActivePersonalBest?.BestTimeSec,
            referenceSplits: ActivePersonalBest?.GateSplitTimes,
            countdownSec: DefaultCountdownSec);

        _passedGatesInCurrentLap.Clear();
        _hasCrossedStartLine = false;
        SetGatesVisible(true);

        if (_ghostVisual is not null)
        {
            _ghostVisual.SetGhostTrack(ActiveGhostTrack);
            _ghostVisual.UpdateTime(0f);
        }

        UpdateGhostVisibility();
        RefreshGateHighlights();
    }

    public void StopTimeTrial()
    {
        EnsureInitialized();
        Session = new RaceSession();
        _passedGatesInCurrentLap.Clear();
        _hasCrossedStartLine = false;
        ActivePersonalBest = null;
        ActiveGhostTrack = null;

        if (_ghostVisual is not null)
        {
            _ghostVisual.SetGhostTrack(null);
            _ghostVisual.SetGhostVisible(false);
        }

        RefreshGateHighlights();
    }

    public void RestartTimeTrial()
    {
        EnsureInitialized();
        if (Session.Course is null)
        {
            return;
        }

        Session.Start(
            course: Course,
            format: Session.Format,
            dronePresetId: Session.DronePresetId,
            isStockRanked: Session.IsRanked,
            existingPbTotalOrLapSec: ActivePersonalBest?.BestTimeSec,
            referenceSplits: ActivePersonalBest?.GateSplitTimes,
            countdownSec: DefaultCountdownSec);
        _passedGatesInCurrentLap.Clear();
        _hasCrossedStartLine = false;

        if (_ghostVisual is not null)
        {
            _ghostVisual.SetGhostTrack(ActiveGhostTrack);
            _ghostVisual.UpdateTime(0f);
        }

        UpdateGhostVisibility();
        RefreshGateHighlights();
    }

    public RaceUpdateResult UpdateDronePose(Vector3 prevPos, Vector3 currPos, Quaternion orientation, float dt)
    {
        EnsureInitialized();

        int lapBeforeUpdate = Session.CurrentLap;
        RaceUpdateResult result = Session.Update(
            ToNumerics(prevPos),
            ToNumerics(currPos),
            ToNumerics(orientation),
            dt);

        if (result.GatePassed && result.PassedGateIndex == 0)
        {
            _hasCrossedStartLine = true;
        }

        // Update ghost drone playback to match the active race clock.
        if (_ghostVisual is not null)
        {
            if (Session.State == RaceState.Running && ActiveGhostTrack is not null)
            {
                float ghostTime = Session.Format == RaceFormat.RollingHotlap
                    ? (_hasCrossedStartLine ? Session.CurrentLapElapsedSec : 0f)
                    : Session.ElapsedSec;
                _ghostVisual.UpdateTime(ghostTime);
            }
            else if (Session.State == RaceState.Countdown && ActiveGhostTrack is not null)
            {
                _ghostVisual.UpdateTime(0f);
            }

            UpdateGhostVisibility();
        }

        if (result.GatePassed && result.PassedGateIndex.HasValue)
        {
            int passedIndex = result.PassedGateIndex.Value;
            if (result.LapCompleted)
            {
                _passedGatesInCurrentLap.Clear();
            }
            else if (passedIndex > 0)
            {
                _passedGatesInCurrentLap.Add(passedIndex);
            }

            RefreshGateHighlights();
            EmitSignal(SignalName.GatePassed, passedIndex, result.SplitDeltaSec ?? float.NaN);
        }

        if (result.LapCompleted && result.CompletedLapSec.HasValue)
        {
            float completedLapSec = result.CompletedLapSec.Value;
            if (Session.Format == RaceFormat.RollingHotlap && result.NewPersonalBest && Session.IsRanked)
            {
                PersistPersonalBestAndGhost(completedLapSec, Session.BestLapGhost);
            }

            EmitSignal(SignalName.LapCompleted, lapBeforeUpdate, completedLapSec, result.NewPersonalBest);
        }

        if (result.RaceFinished)
        {
            if (Session.Format == RaceFormat.ThreeLapRace && result.NewPersonalBest && Session.IsRanked)
            {
                PersistPersonalBestAndGhost(Session.ElapsedSec, Session.ActiveRecording);
            }

            RefreshGateHighlights();
            EmitSignal(
                SignalName.RaceFinished,
                Session.ElapsedSec,
                Session.BestLapSec ?? Session.ElapsedSec,
                result.NewPersonalBest,
                Session.IsRanked);
        }

        return result;
    }

    public void SetPreviewGhostTrack(GhostTrack? track)
    {
        EnsureInitialized();
        ActiveGhostTrack = track;
        if (_ghostVisual is not null)
        {
            _ghostVisual.SetGhostTrack(ActiveGhostTrack);
            _ghostVisual.UpdateTime(Session.ElapsedSec);
        }

        UpdateGhostVisibility();
    }

    public Transform3D GetSpawnTransform()
    {
        float spawnY = MathF.Max(SpawnDeckClearanceY, Course.SpawnPosition.Y);
        var origin = new Vector3(Course.SpawnPosition.X, spawnY, Course.SpawnPosition.Z);
        var rot = new Quaternion(
            Course.SpawnOrientation.X,
            Course.SpawnOrientation.Y,
            Course.SpawnOrientation.Z,
            Course.SpawnOrientation.W);
        rot = rot.LengthSquared() > 1e-8f ? rot.Normalized() : Quaternion.Identity;
        return new Transform3D(new Basis(rot), origin);
    }

    /// <summary>
    /// Dynamically replaces the active course &amp; gate visuals with any custom Stadium Track Builder
    /// <see cref="RaceCourse"/> so full 3-Lap Race, Rolling Hotlap, PB, and Ghost Replay work on user tracks.
    /// </summary>
    public void LoadCustomCourse(RaceCourse customCourse)
    {
        LoadCustomCourse(customCourse, orderedGateObjects: null, materialLibrary: null);
    }

    public void LoadCustomCourse(
        RaceCourse customCourse,
        IReadOnlyList<PlacedTrackObject>? orderedGateObjects,
        TrackMaterialLibrary? materialLibrary = null)
    {
        ArgumentNullException.ThrowIfNull(customCourse);
        EnsureInitialized();

        StopTimeTrial();
        Course = customCourse;
        HasLoadedCourse = customCourse.Gates.Count > 0;
        _materialLibrary = materialLibrary ?? _materialLibrary;

        RebuildGateVisuals(orderedGateObjects);
        SetGatesVisible(HasLoadedCourse);
        RefreshGateHighlights();
    }

    public void ClearCourse()
    {
        EnsureInitialized();
        StopTimeTrial();
        HasLoadedCourse = false;
        ClearGateVisuals();
    }

    private void EnsureInitialized()
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;
        string recordsDir = ProjectSettings.GlobalizePath("user://records");
        _recordStore = new RaceRecordStore(recordsDir);

        _gatesRoot = new Node3D { Name = "GatesRoot", Visible = GatesVisible };
        AddChild(_gatesRoot);

        _ghostVisual = new GhostVisual { Name = "GhostVisual" };
        _ghostVisual.SetGhostVisible(false);
        AddChild(_ghostVisual);

        if (AutoLoadDefaultCourse)
        {
            HasLoadedCourse = true;
            RebuildGateVisuals(orderedGateObjects: null);
        }

        RefreshGateHighlights();
    }

    private void ClearGateVisuals()
    {
        _gateVisuals.Clear();
        if (_gatesRoot is null)
        {
            return;
        }

        foreach (Node child in _gatesRoot.GetChildren())
        {
            _gatesRoot.RemoveChild(child);
            child.QueueFree();
        }
    }

    private void RebuildGateVisuals(IReadOnlyList<PlacedTrackObject>? orderedGateObjects)
    {
        ClearGateVisuals();
        if (_gatesRoot is null)
        {
            return;
        }

        for (int i = 0; i < Course.Gates.Count; i++)
        {
            GateDefinition gate = Course.Gates[i];
            PlacedTrackObject? placed = orderedGateObjects is not null && i < orderedGateObjects.Count
                ? orderedGateObjects[i]
                : null;

            string modelPath;
            float visualScale;
            bool isHorizontalDive;
            TrackMaterialId matOverride = TrackMaterialId.Default;

            if (placed is not null)
            {
                modelPath = placed.Type switch
                {
                    TrackObjectType.StartFinishArch => GateVisual.StartFinishArchScenePath,
                    TrackObjectType.DiveGate => GateVisual.DiveGateScenePath,
                    TrackObjectType.NeonRing => GateVisual.NeonRingScenePath,
                    _ => GateVisual.RaceGateScenePath,
                };
                visualScale = Math.Clamp(placed.Scale, 0.25f, 4.0f);
                isHorizontalDive = placed.Type == TrackObjectType.DiveGate;
                matOverride = placed.Material;
            }
            else if (gate.IsStartFinish)
            {
                modelPath = GateVisual.StartFinishArchScenePath;
                visualScale = Math.Clamp(gate.HalfWidth / 3.0f, 0.25f, 4.0f);
                isHorizontalDive = false;
            }
            else if (MathF.Abs(gate.Forward.Y) > 0.7f)
            {
                modelPath = GateVisual.DiveGateScenePath;
                visualScale = Math.Clamp(gate.HalfWidth / 2.5f, 0.25f, 4.0f);
                isHorizontalDive = true;
            }
            else if (MathF.Abs(gate.HalfWidth - gate.HalfHeight) < 0.05f)
            {
                modelPath = GateVisual.NeonRingScenePath;
                visualScale = Math.Clamp(gate.HalfWidth / 2.2f, 0.25f, 4.0f);
                isHorizontalDive = false;
            }
            else
            {
                modelPath = GateVisual.RaceGateScenePath;
                visualScale = Math.Clamp(gate.HalfWidth / 2.25f, 0.25f, 4.0f);
                isHorizontalDive = false;
            }

            var gateVisual = new GateVisual();
            gateVisual.Initialize(
                gate,
                customModelPath: modelPath,
                visualScale: visualScale,
                isHorizontalDiveGateModel: isHorizontalDive,
                materialLibrary: _materialLibrary,
                materialOverride: matOverride);
            _gatesRoot.AddChild(gateVisual);
            _gateVisuals.Add(gateVisual);
        }
    }

    private void PersistPersonalBestAndGhost(float bestTimeSec, GhostTrack? ghostTrack)
    {
        if (_recordStore is null || !Session.IsRanked)
        {
            return;
        }

        var record = new PersonalBestRecord(
            CourseId: Course.CourseId,
            DronePresetId: Session.DronePresetId,
            Format: Session.Format,
            BestTimeSec: bestTimeSec,
            GateSplitTimes: Session.BestGateSplits.ToArray(),
            UpdatedUtc: DateTime.UtcNow);

        try
        {
            if (_recordStore.TrySavePersonalBest(record, isRanked: true))
            {
                ActivePersonalBest = record;
                if (ghostTrack is not null && ghostTrack.Samples.Count > 0)
                {
                    _recordStore.SaveGhost(ghostTrack);
                    ActiveGhostTrack = ghostTrack;
                    _ghostVisual?.SetGhostTrack(ActiveGhostTrack);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"RaceCourseManager: Could not persist PB/ghost to disk ({ex.Message}); keeping in-memory PB.");
            ActivePersonalBest = record;
            if (ghostTrack is not null && ghostTrack.Samples.Count > 0)
            {
                ActiveGhostTrack = ghostTrack;
                _ghostVisual?.SetGhostTrack(ActiveGhostTrack);
            }
        }
    }

    private void UpdateGhostVisibility()
    {
        if (_ghostVisual is null)
        {
            return;
        }

        bool activeRun = Session.State is RaceState.Countdown or RaceState.Running;
        _ghostVisual.SetGhostVisible(_ghostEnabled && activeRun && ActiveGhostTrack is { Samples.Count: > 0 });
    }

    private void RefreshGateHighlights()
    {
        for (int i = 0; i < _gateVisuals.Count; i++)
        {
            GateVisual visual = _gateVisuals[i];
            if (Session.State == RaceState.Idle)
            {
                visual.SetHighlightState(i == 0
                    ? GateVisual.GateHighlightState.StartFinish
                    : GateVisual.GateHighlightState.Upcoming);
                continue;
            }

            if (Session.State == RaceState.Finished)
            {
                visual.SetHighlightState(GateVisual.GateHighlightState.Passed);
                continue;
            }

            if (i == Session.NextGateIndex)
            {
                visual.SetHighlightState(GateVisual.GateHighlightState.ActiveNext);
            }
            else if (i == 0)
            {
                visual.SetHighlightState(GateVisual.GateHighlightState.StartFinish);
            }
            else if (_passedGatesInCurrentLap.Contains(i))
            {
                visual.SetHighlightState(GateVisual.GateHighlightState.Passed);
            }
            else
            {
                visual.SetHighlightState(GateVisual.GateHighlightState.Upcoming);
            }
        }
    }

    private static NumVec3 ToNumerics(Vector3 v) => new(v.X, v.Y, v.Z);

    private static NumQuat ToNumerics(Quaternion q) => new(q.X, q.Y, q.Z, q.W);
}
