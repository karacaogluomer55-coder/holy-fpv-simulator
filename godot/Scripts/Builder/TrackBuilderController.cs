using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Godot;
using HolyFpv.Core.Builder;
using HolyFpv.Godot.Maps;
using GodotInput = global::Godot.Input;
using NumVec3 = System.Numerics.Vector3;

namespace HolyFpv.Godot.Builder;

/// <summary>
/// Interactive 3D Stadium Track &amp; Texture Builder with free-fly editor camera,
/// translucent cyan placement ghost, all 12 placeable objects, 9 PBR/neon surface materials,
/// 5 stadium ground textures, Undo/Redo stack, JSON persistence, and programmatic test API.
/// </summary>
public partial class TrackBuilderController : Node3D
{
    public event Action? TrackStateChanged;
    public event Action<string, bool>? StatusMessageRaised;

    private const float FieldClampX = 86f;
    private const float FieldClampZ = 56f;
    private const float MinElevationM = 0f;
    private const float MaxElevationM = 45f;
    private const float MinScale = 0.5f;
    private const float MaxScale = 2.5f;

    private const float BaseCameraMoveSpeed = 28f;
    private const float FastCameraMoveMultiplier = 2.4f;
    private const float CameraLookSensitivity = 0.0032f;

    private readonly TrackUndoStack _undoStack = new();
    private readonly Dictionary<string, Node3D> _spawnedNodes = new(StringComparer.Ordinal);
    private readonly Dictionary<TrackObjectType, PackedScene?> _sceneCache = new();
    private readonly TrackMaterialLibrary _materialLibrary = new();

    private CustomTrackStore? _trackStore;
    private StadiumArenaController? _arena;
    private Camera3D? _editorCamera;
    private Node3D? _ghostRoot;
    private Node3D? _selectionRing;

    private CustomTrackDefinition _currentTrack = CustomTrackStore.CreateDefaultStadiumStarterTrack();
    private TrackObjectType _selectedObjectType = TrackObjectType.RaceGate;
    private TrackMaterialId _activeMaterial = TrackMaterialId.Default;
    private string? _selectedInstanceId;

    private float _placementYawDeg;
    private float _placementPitchDeg;
    private float _placementElevationOffsetM;
    private float _placementScale = 1.0f;
    private Vector3 _cursorWorldPos = new(0f, 0f, 0f);

    private bool _isBuilderActive;
    private bool _raceGatesSuppressed;
    private bool _orbitLooking;
    private bool _rmbDragged;
    private float _camYawRad;
    private float _camPitchRad = Mathf.DegToRad(-28f);
    private int _nextInstanceSeq = 1;
    private bool _initialized;

    public Camera3D EditorCamera
    {
        get
        {
            EnsureInitialized();
            return _editorCamera!;
        }
    }

    public TrackMaterialLibrary MaterialLibrary => _materialLibrary;

    public CustomTrackDefinition CurrentTrack => _currentTrack;

    public TrackObjectType SelectedObjectType => _selectedObjectType;

    public TrackMaterialId ActiveMaterial => _activeMaterial;

    public string? SelectedInstanceId => _selectedInstanceId;

    public float PlacementYawDeg => _placementYawDeg;

    public float PlacementElevationOffsetM => _placementElevationOffsetM;

    public float PlacementScale => _placementScale;

    public bool IsBuilderActive => _isBuilderActive;

    public bool CanUndo => _undoStack.CanUndo;

    public bool CanRedo => _undoStack.CanRedo;

    public string LastStatusMessage { get; private set; } = string.Empty;

    public int PlacedGateCount
    {
        get
        {
            int count = 0;
            foreach (PlacedTrackObject obj in _currentTrack.Objects)
            {
                if (CustomTrackDefinition.IsGateObject(obj.Type))
                {
                    count++;
                }
            }

            return count;
        }
    }

    public int SpawnedObjectCount => _spawnedNodes.Count;

    public bool AreRaceGatesSuppressed => _raceGatesSuppressed;

    public override void _Ready()
    {
        EnsureInitialized();
    }

    public override void _Process(double delta)
    {
        if (!_initialized || !_isBuilderActive)
        {
            return;
        }

        if (_orbitLooking && !GodotInput.IsMouseButtonPressed(MouseButton.Right))
        {
            _orbitLooking = false;
        }

        float dt = float.IsFinite((float)delta) && delta > 0 ? Math.Min((float)delta, 0.1f) : 1f / 60f;
        UpdateFreeFlyCamera(dt);
        UpdateGhostPreviewTransform();
        UpdateSelectionIndicator();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!_initialized || !_isBuilderActive)
        {
            return;
        }

        if (@event is InputEventMouseButton mouseBtn)
        {
            if (mouseBtn.Pressed && GetViewport().GuiGetFocusOwner() is LineEdit focusedEdit)
            {
                focusedEdit.ReleaseFocus();
            }

            HandleMouseButton(mouseBtn);
            return;
        }

        if (@event is InputEventMouseMotion mouseMotion)
        {
            if (_orbitLooking)
            {
                if (mouseMotion.Relative.LengthSquared() > 1f)
                {
                    _rmbDragged = true;
                }

                _camYawRad -= mouseMotion.Relative.X * CameraLookSensitivity;
                _camPitchRad = Math.Clamp(
                    _camPitchRad - (mouseMotion.Relative.Y * CameraLookSensitivity),
                    Mathf.DegToRad(-85f),
                    Mathf.DegToRad(15f));
                ApplyCameraAngles();
                GetViewport().SetInputAsHandled();
            }

            return;
        }

        // Ignore keyboard shortcuts while typing inside the Track Name LineEdit
        if (GetViewport().GuiGetFocusOwner() is LineEdit)
        {
            return;
        }

        if (@event is InputEventKey keyEvent && keyEvent.Pressed && !keyEvent.Echo)
        {
            HandleBuilderKey(keyEvent);
        }
    }

    // === Arena Binding & Activation ===

    public void BindArena(StadiumArenaController arena)
    {
        ArgumentNullException.ThrowIfNull(arena);
        EnsureInitialized();
        _arena = arena;
        _arena.SetGroundTexture(_currentTrack.GroundTexture);
        RebuildSceneObjects();
        ResetCameraToOverview();
        TrackStateChanged?.Invoke();
    }

    public void UnbindArena()
    {
        _orbitLooking = false;
        _isBuilderActive = false;
        _raceGatesSuppressed = false;
        _spawnedNodes.Clear();
        _arena = null;
        if (_ghostRoot is not null)
        {
            _ghostRoot.Visible = false;
        }

        if (_selectionRing is not null)
        {
            _selectionRing.Visible = false;
        }
    }

    public void SetBuilderActive(bool active)
    {
        EnsureInitialized();
        _isBuilderActive = active;
        _orbitLooking = false;

        if (_ghostRoot is not null)
        {
            _ghostRoot.Visible = active;
        }

        if (_selectionRing is not null)
        {
            _selectionRing.Visible = active && _selectedInstanceId is not null;
        }

        if (active)
        {
            SetRaceGatesSuppressed(false);
            RebuildGhostMesh();
            UpdateGhostPreviewTransform();
            UpdateSelectionIndicator();
        }
    }

    /// <summary>
    /// Hides or shows builder-spawned gate models so <see cref="Race.RaceCourseManager"/>'s
    /// live LED <see cref="Race.GateVisual"/> instances render with zero overlap during racing.
    /// Non-gate obstacles always remain visible and collidable.
    /// </summary>
    public void SetRaceGatesSuppressed(bool suppressed)
    {
        _raceGatesSuppressed = suppressed;
        foreach (PlacedTrackObject obj in _currentTrack.Objects)
        {
            if (!CustomTrackDefinition.IsGateObject(obj.Type))
            {
                continue;
            }

            if (_spawnedNodes.TryGetValue(obj.InstanceId, out Node3D? node) && GodotObject.IsInstanceValid(node))
            {
                node.Visible = !suppressed;
            }
        }
    }

    public void ResetCameraToOverview()
    {
        EnsureInitialized();
        _editorCamera!.Position = new Vector3(0f, 32f, 64f);
        _camYawRad = 0f;
        _camPitchRad = Mathf.DegToRad(-28f);
        ApplyCameraAngles();
    }

    // === Public Programmatic & Interactive Builder API ===

    public void SetTrackName(string name)
    {
        EnsureInitialized();
        string cleanName = string.IsNullOrWhiteSpace(name) ? "Custom Stadium Track" : name.Trim();
        _currentTrack = _currentTrack with
        {
            Name = cleanName,
            UpdatedUtc = DateTime.UtcNow,
        };
    }

    public void SetSelectedObjectType(TrackObjectType type)
    {
        EnsureInitialized();
        _selectedObjectType = type;
        _placementElevationOffsetM = 0f;
        RebuildGhostMesh();
        UpdateGhostPreviewTransform();
        TrackStateChanged?.Invoke();
    }

    public void SetActiveMaterial(TrackMaterialId material, bool applyToSelected = true)
    {
        EnsureInitialized();
        _activeMaterial = material;

        if (applyToSelected && !string.IsNullOrEmpty(_selectedInstanceId))
        {
            int idx = FindObjectIndex(_selectedInstanceId);
            if (idx >= 0 && _currentTrack.Objects[idx].Material != material)
            {
                PushUndoSnapshot();
                PlacedTrackObject updated = _currentTrack.Objects[idx] with { Material = material };
                _currentTrack.Objects[idx] = updated;
                if (_spawnedNodes.TryGetValue(updated.InstanceId, out Node3D? node) && GodotObject.IsInstanceValid(node))
                {
                    _materialLibrary.ApplyMaterialOverride(node, material);
                }

                RaiseStatus($"PAINTED {GetObjectDisplayName(updated.Type)} -> {GetMaterialDisplayName(material)}", isError: false);
            }
        }

        TrackStateChanged?.Invoke();
    }

    public void SetGroundTexture(GroundTextureId texture)
    {
        EnsureInitialized();
        if (_currentTrack.GroundTexture == texture)
        {
            _arena?.SetGroundTexture(texture);
            TrackStateChanged?.Invoke();
            return;
        }

        PushUndoSnapshot();
        _currentTrack = _currentTrack with
        {
            GroundTexture = texture,
            UpdatedUtc = DateTime.UtcNow,
        };
        _arena?.SetGroundTexture(texture);
        RaiseStatus($"ARENA SURFACE: {GetGroundDisplayName(texture)}", isError: false);
        TrackStateChanged?.Invoke();
    }

    public PlacedTrackObject PlaceObject(
        TrackObjectType type,
        Vector3 position,
        float yawDeg = 0f,
        float pitchDeg = 0f,
        float scale = 1.0f,
        TrackMaterialId? material = null)
    {
        EnsureInitialized();
        PushUndoSnapshot();

        float clampedX = Math.Clamp(position.X, -FieldClampX, FieldClampX);
        float clampedY = Math.Clamp(position.Y, MinElevationM, MaxElevationM);
        float clampedZ = Math.Clamp(position.Z, -FieldClampZ, FieldClampZ);
        float clampedScale = Math.Clamp(scale, MinScale, MaxScale);
        float normYaw = NormalizeAngleDeg(yawDeg);
        float normPitch = Math.Clamp(pitchDeg, -85f, 85f);
        TrackMaterialId chosenMat = material ?? _activeMaterial;

        int? gateOrder = CustomTrackDefinition.IsGateObject(type) ? PlacedGateCount : null;
        string instanceId = GenerateInstanceId(type);

        var placed = new PlacedTrackObject(
            InstanceId: instanceId,
            Type: type,
            Position: new NumVec3(clampedX, clampedY, clampedZ),
            YawDeg: normYaw,
            PitchDeg: normPitch,
            Scale: clampedScale,
            Material: chosenMat,
            GateOrder: gateOrder);

        _currentTrack.Objects.Add(placed);
        _currentTrack = _currentTrack with { UpdatedUtc = DateTime.UtcNow };

        SpawnObjectVisual(placed);
        _selectedInstanceId = placed.InstanceId;
        UpdateSelectionIndicator();

        RaiseStatus($"PLACED {GetObjectDisplayName(type)} ({_currentTrack.Objects.Count} OBJECTS)", isError: false);
        TrackStateChanged?.Invoke();
        return placed;
    }

    public bool SelectObject(string? instanceId)
    {
        EnsureInitialized();
        if (string.IsNullOrEmpty(instanceId))
        {
            _selectedInstanceId = null;
            UpdateSelectionIndicator();
            TrackStateChanged?.Invoke();
            return false;
        }

        int idx = FindObjectIndex(instanceId);
        if (idx < 0)
        {
            return false;
        }

        _selectedInstanceId = instanceId;
        PlacedTrackObject obj = _currentTrack.Objects[idx];
        _activeMaterial = obj.Material;
        UpdateSelectionIndicator();
        TrackStateChanged?.Invoke();
        return true;
    }

    public bool DeleteSelected()
    {
        EnsureInitialized();
        if (string.IsNullOrEmpty(_selectedInstanceId))
        {
            return false;
        }

        return DeleteObjectById(_selectedInstanceId);
    }

    public bool DeleteObjectById(string instanceId)
    {
        EnsureInitialized();
        int idx = FindObjectIndex(instanceId);
        if (idx < 0)
        {
            return false;
        }

        PushUndoSnapshot();
        PlacedTrackObject removed = _currentTrack.Objects[idx];
        _currentTrack.Objects.RemoveAt(idx);
        _currentTrack = _currentTrack with { UpdatedUtc = DateTime.UtcNow };

        if (_spawnedNodes.Remove(instanceId, out Node3D? node) && GodotObject.IsInstanceValid(node))
        {
            node.GetParent()?.RemoveChild(node);
            node.QueueFree();
        }

        if (string.Equals(_selectedInstanceId, instanceId, StringComparison.Ordinal))
        {
            _selectedInstanceId = _currentTrack.Objects.Count > 0 ? _currentTrack.Objects[^1].InstanceId : null;
        }

        UpdateSelectionIndicator();
        RaiseStatus($"DELETED {GetObjectDisplayName(removed.Type)}", isError: false);
        TrackStateChanged?.Invoke();
        return true;
    }

    public void RotateSelected(float deltaYawDeg)
    {
        EnsureInitialized();
        _placementYawDeg = NormalizeAngleDeg(_placementYawDeg + deltaYawDeg);

        if (!string.IsNullOrEmpty(_selectedInstanceId))
        {
            int idx = FindObjectIndex(_selectedInstanceId);
            if (idx >= 0)
            {
                PushUndoSnapshot();
                PlacedTrackObject obj = _currentTrack.Objects[idx];
                PlacedTrackObject updated = obj with { YawDeg = NormalizeAngleDeg(obj.YawDeg + deltaYawDeg) };
                _currentTrack.Objects[idx] = updated;
                ApplyObjectTransform(updated);
                RaiseStatus(string.Create(CultureInfo.InvariantCulture, $"YAW {updated.YawDeg:0}°"), isError: false);
            }
        }

        UpdateGhostPreviewTransform();
        UpdateSelectionIndicator();
        TrackStateChanged?.Invoke();
    }

    public void AdjustElevation(float deltaY)
    {
        EnsureInitialized();
        _placementElevationOffsetM = Math.Clamp(_placementElevationOffsetM + deltaY, 0f, MaxElevationM);

        if (!string.IsNullOrEmpty(_selectedInstanceId))
        {
            int idx = FindObjectIndex(_selectedInstanceId);
            if (idx >= 0)
            {
                PushUndoSnapshot();
                PlacedTrackObject obj = _currentTrack.Objects[idx];
                float newY = Math.Clamp(obj.Position.Y + deltaY, MinElevationM, MaxElevationM);
                PlacedTrackObject updated = obj with { Position = new NumVec3(obj.Position.X, newY, obj.Position.Z) };
                _currentTrack.Objects[idx] = updated;
                ApplyObjectTransform(updated);
                RaiseStatus(string.Create(CultureInfo.InvariantCulture, $"ELEVATION {newY:0.0}M"), isError: false);
            }
        }

        UpdateGhostPreviewTransform();
        UpdateSelectionIndicator();
        TrackStateChanged?.Invoke();
    }

    public void AdjustScale(float deltaScale)
    {
        EnsureInitialized();
        _placementScale = Math.Clamp(_placementScale + deltaScale, MinScale, MaxScale);

        if (!string.IsNullOrEmpty(_selectedInstanceId))
        {
            int idx = FindObjectIndex(_selectedInstanceId);
            if (idx >= 0)
            {
                PushUndoSnapshot();
                PlacedTrackObject obj = _currentTrack.Objects[idx];
                float newScale = Math.Clamp(obj.Scale + deltaScale, MinScale, MaxScale);
                PlacedTrackObject updated = obj with { Scale = newScale };
                _currentTrack.Objects[idx] = updated;
                ApplyObjectTransform(updated);
                RaiseStatus(string.Create(CultureInfo.InvariantCulture, $"SCALE {newScale:0.0}X"), isError: false);
            }
        }

        UpdateGhostPreviewTransform();
        UpdateSelectionIndicator();
        TrackStateChanged?.Invoke();
    }

    public bool Undo()
    {
        EnsureInitialized();
        CustomTrackDefinition? previous = _undoStack.Undo(_currentTrack);
        if (previous is null)
        {
            RaiseStatus("NOTHING TO UNDO", isError: false);
            return false;
        }

        _currentTrack = previous;
        if (_selectedInstanceId is not null && FindObjectIndex(_selectedInstanceId) < 0)
        {
            _selectedInstanceId = null;
        }

        _arena?.SetGroundTexture(_currentTrack.GroundTexture);
        RebuildSceneObjects();
        UpdateSelectionIndicator();
        RaiseStatus("UNDO APPLIED", isError: false);
        TrackStateChanged?.Invoke();
        return true;
    }

    public bool Redo()
    {
        EnsureInitialized();
        CustomTrackDefinition? next = _undoStack.Redo(_currentTrack);
        if (next is null)
        {
            RaiseStatus("NOTHING TO REDO", isError: false);
            return false;
        }

        _currentTrack = next;
        if (_selectedInstanceId is not null && FindObjectIndex(_selectedInstanceId) < 0)
        {
            _selectedInstanceId = null;
        }

        _arena?.SetGroundTexture(_currentTrack.GroundTexture);
        RebuildSceneObjects();
        UpdateSelectionIndicator();
        RaiseStatus("REDO APPLIED", isError: false);
        TrackStateChanged?.Invoke();
        return true;
    }

    public void ClearTrack()
    {
        EnsureInitialized();
        if (_currentTrack.Objects.Count > 0 || _currentTrack.GroundTexture != GroundTextureId.StadiumTurf)
        {
            PushUndoSnapshot();
        }

        _currentTrack = CustomTrackStore.CreateDefaultStadiumStarterTrack() with
        {
            TrackId = string.IsNullOrWhiteSpace(_currentTrack.TrackId) ? "stadium_canvas" : _currentTrack.TrackId,
            Name = string.IsNullOrWhiteSpace(_currentTrack.Name) ? "Stadium Canvas" : _currentTrack.Name,
            GroundTexture = _currentTrack.GroundTexture,
        };
        _selectedInstanceId = null;
        RebuildSceneObjects();
        UpdateSelectionIndicator();
        RaiseStatus("ARENA CLEARED", isError: false);
        TrackStateChanged?.Invoke();
    }

    public void LoadSampleCourse()
    {
        EnsureInitialized();
        PushUndoSnapshot();
        _currentTrack = CustomTrackStore.CreateSampleStadiumCourse();
        _selectedInstanceId = null;
        _arena?.SetGroundTexture(_currentTrack.GroundTexture);
        RebuildSceneObjects();
        UpdateSelectionIndicator();
        RaiseStatus("LOADED 8-GATE STADIUM GRAND PRIX SAMPLE", isError: false);
        TrackStateChanged?.Invoke();
    }

    public void SetTrackStoreDirectory(string directoryPath)
    {
        if (string.IsNullOrWhiteSpace(directoryPath))
        {
            throw new ArgumentException("Track store directory must be non-empty.", nameof(directoryPath));
        }

        EnsureInitialized();
        _trackStore = new CustomTrackStore(directoryPath);
        TrackStateChanged?.Invoke();
    }

    public CustomTrackDefinition SaveTrack(string? trackName = null, string? trackId = null)
    {
        EnsureInitialized();
        string resolvedName = !string.IsNullOrWhiteSpace(trackName)
            ? trackName.Trim()
            : (string.IsNullOrWhiteSpace(_currentTrack.Name) ? "Custom Stadium Track" : _currentTrack.Name.Trim());
        string resolvedId = !string.IsNullOrWhiteSpace(trackId)
            ? SanitizeTrackId(trackId)
            : SanitizeTrackId(resolvedName);

        _currentTrack = _currentTrack with
        {
            TrackId = resolvedId,
            Name = resolvedName,
            UpdatedUtc = DateTime.UtcNow,
        };

        try
        {
            CustomTrackDefinition saved = _trackStore!.Save(_currentTrack);
            _currentTrack = saved.DeepClone();
            RaiseStatus($"SAVED TRACK: {saved.Name.ToUpperInvariant()}", isError: false);
            TrackStateChanged?.Invoke();
            return saved;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"TrackBuilderController: Could not save track '{resolvedId}' ({ex.Message}).");
            RaiseStatus("SAVE FAILED: STORAGE ACCESS DENIED", isError: true);
            return _currentTrack.DeepClone();
        }
    }

    public bool LoadTrack(string trackId)
    {
        EnsureInitialized();
        if (string.IsNullOrWhiteSpace(trackId))
        {
            return false;
        }

        CustomTrackDefinition? loaded = _trackStore!.Load(trackId);
        if (loaded is null)
        {
            RaiseStatus($"TRACK NOT FOUND: {trackId}", isError: true);
            return false;
        }

        PushUndoSnapshot();
        _currentTrack = loaded.DeepClone();
        _selectedInstanceId = null;
        _arena?.SetGroundTexture(_currentTrack.GroundTexture);
        RebuildSceneObjects();
        UpdateSelectionIndicator();
        RaiseStatus($"LOADED TRACK: {_currentTrack.Name.ToUpperInvariant()}", isError: false);
        TrackStateChanged?.Invoke();
        return true;
    }

    public bool DeleteSavedTrack(string trackId)
    {
        EnsureInitialized();
        if (string.IsNullOrWhiteSpace(trackId))
        {
            return false;
        }

        bool deleted = _trackStore!.Delete(trackId);
        if (deleted)
        {
            RaiseStatus($"DELETED SAVED TRACK: {trackId}", isError: false);
            TrackStateChanged?.Invoke();
        }

        return deleted;
    }

    public IReadOnlyList<CustomTrackDefinition> ListSavedTracks()
    {
        EnsureInitialized();
        return _trackStore!.ListAll();
    }

    /// <summary>
    /// Compiles current track into a playable <see cref="HolyFpv.Core.Race.RaceCourse"/>.
    /// Emits <c>"PLACE AT LEAST 2 GATES TO RACE"</c> cleanly when fewer than 2 gates exist (Review Focus #3).
    /// </summary>
    public TrackCourseBuildResult BuildCurrentRaceCourse()
    {
        EnsureInitialized();
        TrackCourseBuildResult result = _currentTrack.BuildRaceCourse();
        if (!result.Success)
        {
            string msg = result.ErrorMessage ?? CustomTrackDefinition.InsufficientGatesErrorMessage;
            RaiseStatus(msg, isError: true);
        }

        return result;
    }

    /// <summary>
    /// Returns the gate objects in the exact order generated by <see cref="CustomTrackDefinition.BuildRaceCourse"/>
    /// so <see cref="Race.RaceCourseManager"/> can spawn matching gate models and scales.
    /// </summary>
    public IReadOnlyList<PlacedTrackObject> GetOrderedGateObjects()
    {
        var eligible = new List<(PlacedTrackObject Obj, int PlacementIndex)>();
        for (int i = 0; i < _currentTrack.Objects.Count; i++)
        {
            PlacedTrackObject obj = _currentTrack.Objects[i];
            if (CustomTrackDefinition.IsGateObject(obj.Type))
            {
                eligible.Add((obj, i));
            }
        }

        if (eligible.Count < 2)
        {
            return Array.Empty<PlacedTrackObject>();
        }

        int startIdx = eligible.FindIndex(e => e.Obj.Type == TrackObjectType.StartFinishArch);
        if (startIdx < 0)
        {
            startIdx = 0;
        }

        var remaining = new List<(PlacedTrackObject Obj, int PlacementIndex)>(eligible.Count - 1);
        for (int i = 0; i < eligible.Count; i++)
        {
            if (i != startIdx)
            {
                remaining.Add(eligible[i]);
            }
        }

        remaining.Sort((a, b) =>
        {
            int keyA = a.Obj.GateOrder ?? a.PlacementIndex;
            int keyB = b.Obj.GateOrder ?? b.PlacementIndex;
            int cmp = keyA.CompareTo(keyB);
            return cmp != 0 ? cmp : a.PlacementIndex.CompareTo(b.PlacementIndex);
        });

        var ordered = new List<PlacedTrackObject>(eligible.Count) { eligible[startIdx].Obj };
        foreach ((PlacedTrackObject obj, _) in remaining)
        {
            ordered.Add(obj);
        }

        return ordered;
    }

    // === Static Labels & Asset Mapping ===

    public static string? ResolveModelPath(TrackObjectType type) => type switch
    {
        TrackObjectType.RaceGate => "res://Assets/Models/race_gate.glb",
        TrackObjectType.StartFinishArch => "res://Assets/Models/start_finish_arch.glb",
        TrackObjectType.DiveGate => "res://Assets/Models/builder_dive_gate.glb",
        TrackObjectType.SlalomFlag => "res://Assets/Models/builder_slalom_flag.glb",
        TrackObjectType.ConcreteBlock => "res://Assets/Models/builder_concrete_block.glb",
        TrackObjectType.ShippingContainer => "res://Assets/Models/yard_container.glb",
        TrackObjectType.PipeTunnel => "res://Assets/Models/yard_pipe_tunnel.glb",
        TrackObjectType.FreestyleRamp => "res://Assets/Models/builder_ramp.glb",
        TrackObjectType.ScaffoldingTower => "res://Assets/Models/builder_scaffolding_tower.glb",
        TrackObjectType.NeonRing => "res://Assets/Models/builder_neon_ring.glb",
        TrackObjectType.TireBarrier => "res://Assets/Models/prop_tire_stack.glb",
        TrackObjectType.FloodlightPole => null, // Procedural 16m stadium floodlight pole
        _ => null,
    };

    public static float GetDefaultElevation(TrackObjectType type) => type switch
    {
        TrackObjectType.StartFinishArch => 2.5f,
        TrackObjectType.RaceGate => 2.4f,
        TrackObjectType.NeonRing => 3.0f,
        TrackObjectType.DiveGate => 6.0f,
        _ => 0.0f,
    };

    public static string GetObjectDisplayName(TrackObjectType type) => type switch
    {
        TrackObjectType.StartFinishArch => "START/FINISH ARCH",
        TrackObjectType.RaceGate => "RACE GATE",
        TrackObjectType.DiveGate => "DIVE GATE",
        TrackObjectType.NeonRing => "NEON RING",
        TrackObjectType.SlalomFlag => "SLALOM FLAG",
        TrackObjectType.ConcreteBlock => "CONCRETE BLOCK",
        TrackObjectType.ShippingContainer => "SHIPPING CONTAINER",
        TrackObjectType.PipeTunnel => "PIPE TUNNEL",
        TrackObjectType.FreestyleRamp => "FREESTYLE RAMP",
        TrackObjectType.ScaffoldingTower => "SCAFFOLD TOWER",
        TrackObjectType.TireBarrier => "TIRE BARRIER",
        TrackObjectType.FloodlightPole => "FLOODLIGHT POLE",
        _ => type.ToString().ToUpperInvariant(),
    };

    public static string GetMaterialDisplayName(TrackMaterialId mat) => mat switch
    {
        TrackMaterialId.Default => "DEFAULT",
        TrackMaterialId.WeatheredConcrete => "CONCRETE",
        TrackMaterialId.RustedSteel => "RUSTED STEEL",
        TrackMaterialId.CarbonFiber => "CARBON FIBER",
        TrackMaterialId.WoodCrate => "WOOD CRATE",
        TrackMaterialId.MirrorMetal => "MIRROR METAL",
        TrackMaterialId.NeonCyan => "NEON CYAN",
        TrackMaterialId.NeonOrange => "NEON ORANGE",
        TrackMaterialId.NeonRed => "NEON RED",
        _ => mat.ToString().ToUpperInvariant(),
    };

    public static string GetGroundDisplayName(GroundTextureId ground) => ground switch
    {
        GroundTextureId.StadiumTurf => "STADIUM TURF",
        GroundTextureId.WetAsphalt => "WET ASPHALT",
        GroundTextureId.IndustrialConcrete => "CONCRETE",
        GroundTextureId.DirtTrack => "DIRT TRACK",
        GroundTextureId.DarkNeonGrid => "DARK NEON GRID",
        _ => ground.ToString().ToUpperInvariant(),
    };

    // === Internal Helpers ===

    private void EnsureInitialized()
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;
        Name = "TrackBuilderController";
        ProcessMode = ProcessModeEnum.Always;

        _trackStore = new CustomTrackStore(ProjectSettings.GlobalizePath("user://tracks"));

        _editorCamera = new Camera3D
        {
            Name = "TrackBuilderEditorCamera",
            Fov = 64f,
            Near = 0.1f,
            Far = 800f,
            ProcessMode = ProcessModeEnum.Always,
        };
        AddChild(_editorCamera);

        _ghostRoot = new Node3D
        {
            Name = "PlacementGhost",
            Visible = false,
            ProcessMode = ProcessModeEnum.Always,
        };
        AddChild(_ghostRoot);

        _selectionRing = BuildSelectionRingNode();
        _selectionRing.Visible = false;
        AddChild(_selectionRing);

        ResetCameraToOverview();
    }

    private void HandleMouseButton(InputEventMouseButton mouseBtn)
    {
        if (mouseBtn.ButtonIndex == MouseButton.Right)
        {
            if (mouseBtn.Pressed)
            {
                _orbitLooking = true;
                _rmbDragged = false;
            }
            else
            {
                bool wasShortClick = _orbitLooking && !_rmbDragged;
                _orbitLooking = false;
                if (wasShortClick)
                {
                    string? hovered = PickPlacedObjectAtMouse(mouseBtn.Position);
                    if (!string.IsNullOrEmpty(hovered))
                    {
                        DeleteObjectById(hovered);
                    }
                }
            }

            GetViewport().SetInputAsHandled();
            return;
        }

        if (!mouseBtn.Pressed)
        {
            return;
        }

        if (mouseBtn.ButtonIndex == MouseButton.WheelUp)
        {
            AdjustElevation(1.0f);
            GetViewport().SetInputAsHandled();
            return;
        }

        if (mouseBtn.ButtonIndex == MouseButton.WheelDown)
        {
            AdjustElevation(-1.0f);
            GetViewport().SetInputAsHandled();
            return;
        }

        if (mouseBtn.ButtonIndex == MouseButton.Left)
        {
            if (mouseBtn.AltPressed)
            {
                string? picked = PickPlacedObjectAtMouse(mouseBtn.Position);
                if (!string.IsNullOrEmpty(picked))
                {
                    SelectObject(picked);
                    GetViewport().SetInputAsHandled();
                    return;
                }
            }

            if (TryRaycastGroundPlane(mouseBtn.Position, out Vector3 hitPoint))
            {
                _cursorWorldPos = hitPoint;
                float placeY = Math.Clamp(GetDefaultElevation(_selectedObjectType) + _placementElevationOffsetM, MinElevationM, MaxElevationM);
                PlaceObject(
                    _selectedObjectType,
                    new Vector3(hitPoint.X, placeY, hitPoint.Z),
                    yawDeg: _placementYawDeg,
                    pitchDeg: _placementPitchDeg,
                    scale: _placementScale,
                    material: _activeMaterial);
                GetViewport().SetInputAsHandled();
            }
        }
    }

    private void HandleBuilderKey(InputEventKey keyEvent)
    {
        Key key = keyEvent.PhysicalKeycode != Key.None ? keyEvent.PhysicalKeycode : keyEvent.Keycode;

        if (keyEvent.CtrlPressed)
        {
            if (key == Key.Z)
            {
                if (keyEvent.ShiftPressed)
                {
                    Redo();
                }
                else
                {
                    Undo();
                }

                GetViewport().SetInputAsHandled();
                return;
            }

            if (key == Key.Y)
            {
                Redo();
                GetViewport().SetInputAsHandled();
                return;
            }
        }

        switch (key)
        {
            case Key.R:
                RotateSelected(15f);
                GetViewport().SetInputAsHandled();
                break;

            case Key.Bracketleft:
                RotateSelected(-45f);
                GetViewport().SetInputAsHandled();
                break;

            case Key.Bracketright:
                RotateSelected(45f);
                GetViewport().SetInputAsHandled();
                break;

            case Key.Pageup:
                AdjustElevation(1.0f);
                GetViewport().SetInputAsHandled();
                break;

            case Key.Pagedown:
                AdjustElevation(-1.0f);
                GetViewport().SetInputAsHandled();
                break;

            case Key.Equal:
            case Key.KpAdd:
                AdjustScale(0.1f);
                GetViewport().SetInputAsHandled();
                break;

            case Key.Minus:
            case Key.KpSubtract:
                AdjustScale(-0.1f);
                GetViewport().SetInputAsHandled();
                break;

            case Key.Delete:
            case Key.Backspace:
                DeleteSelected();
                GetViewport().SetInputAsHandled();
                break;
        }
    }

    private void UpdateFreeFlyCamera(float dt)
    {
        if (_editorCamera is null || GetViewport().GuiGetFocusOwner() is LineEdit)
        {
            return;
        }

        Vector3 forward = -_editorCamera.GlobalBasis.Z;
        forward.Y = 0f;
        if (forward.LengthSquared() < 1e-5f)
        {
            forward = Vector3.Forward;
        }
        else
        {
            forward = forward.Normalized();
        }

        Vector3 right = _editorCamera.GlobalBasis.X;
        right.Y = 0f;
        right = right.LengthSquared() > 1e-5f ? right.Normalized() : Vector3.Right;

        Vector3 move = Vector3.Zero;
        if (GodotInput.IsPhysicalKeyPressed(Key.W)) move += forward;
        if (GodotInput.IsPhysicalKeyPressed(Key.S)) move -= forward;
        if (GodotInput.IsPhysicalKeyPressed(Key.D)) move += right;
        if (GodotInput.IsPhysicalKeyPressed(Key.A)) move -= right;
        if (GodotInput.IsPhysicalKeyPressed(Key.E)) move += Vector3.Up;
        if (GodotInput.IsPhysicalKeyPressed(Key.Q)) move += Vector3.Down;

        if (move.LengthSquared() > 1e-5f)
        {
            float speed = BaseCameraMoveSpeed * (GodotInput.IsPhysicalKeyPressed(Key.Shift) ? FastCameraMoveMultiplier : 1f);
            Vector3 nextPos = _editorCamera.Position + (move.Normalized() * speed * dt);
            nextPos.X = Math.Clamp(nextPos.X, -115f, 115f);
            nextPos.Y = Math.Clamp(nextPos.Y, 1.8f, 88f);
            nextPos.Z = Math.Clamp(nextPos.Z, -85f, 85f);
            _editorCamera.Position = nextPos;
        }
    }

    private void ApplyCameraAngles()
    {
        if (_editorCamera is null)
        {
            return;
        }

        _editorCamera.Basis = Basis.FromEuler(new Vector3(_camPitchRad, _camYawRad, 0f), EulerOrder.Yxz);
    }

    private void UpdateGhostPreviewTransform()
    {
        if (_ghostRoot is null || !_isBuilderActive)
        {
            return;
        }

        if (!IsHeadless() && TryRaycastGroundPlane(GetViewport().GetMousePosition(), out Vector3 hitPos))
        {
            _cursorWorldPos = hitPos;
        }

        float y = Math.Clamp(GetDefaultElevation(_selectedObjectType) + _placementElevationOffsetM, MinElevationM, MaxElevationM);
        Basis basis = Basis.FromEuler(
            new Vector3(Mathf.DegToRad(_placementPitchDeg), Mathf.DegToRad(_placementYawDeg), 0f),
            EulerOrder.Yxz).Scaled(Vector3.One * _placementScale);
        _ghostRoot.Transform = new Transform3D(basis, new Vector3(_cursorWorldPos.X, y, _cursorWorldPos.Z));
    }

    private void RebuildGhostMesh()
    {
        if (_ghostRoot is null)
        {
            return;
        }

        foreach (Node child in _ghostRoot.GetChildren())
        {
            _ghostRoot.RemoveChild(child);
            child.QueueFree();
        }

        Node3D preview = InstantiateVisualForType(_selectedObjectType, withPhysics: false);
        preview.Name = "GhostVisual";
        _materialLibrary.ApplyGhostOverride(preview, valid: true);
        _ghostRoot.AddChild(preview);
    }

    private void RebuildSceneObjects()
    {
        _spawnedNodes.Clear();
        if (_arena is null || !GodotObject.IsInstanceValid(_arena))
        {
            return;
        }

        Node3D container = _arena.CustomObjectsRoot;
        foreach (Node child in container.GetChildren())
        {
            container.RemoveChild(child);
            child.QueueFree();
        }

        foreach (PlacedTrackObject obj in _currentTrack.Objects)
        {
            SpawnObjectVisual(obj);
        }
    }

    private void SpawnObjectVisual(PlacedTrackObject obj)
    {
        if (_arena is null || !GodotObject.IsInstanceValid(_arena))
        {
            return;
        }

        bool isGate = CustomTrackDefinition.IsGateObject(obj.Type);
        Node3D wrapper = new()
        {
            Name = obj.InstanceId,
            Visible = !(isGate && _raceGatesSuppressed),
        };

        // Gates keep inner opening 100% unobstructed (no solid Layer 1 collider across opening);
        // non-gate obstacles get exact trimesh colliders so containers/pipes/scaffolding remain fly-through!
        Node3D visual = InstantiateVisualForType(obj.Type, withPhysics: !isGate);
        visual.Name = "Model";
        wrapper.AddChild(visual);

        if (obj.Material != TrackMaterialId.Default)
        {
            _materialLibrary.ApplyMaterialOverride(visual, obj.Material);
        }

        wrapper.Transform = BuildTransform(obj);
        _arena.CustomObjectsRoot.AddChild(wrapper);
        _spawnedNodes[obj.InstanceId] = wrapper;
    }

    private void ApplyObjectTransform(PlacedTrackObject obj)
    {
        if (_spawnedNodes.TryGetValue(obj.InstanceId, out Node3D? node) && GodotObject.IsInstanceValid(node))
        {
            node.Transform = BuildTransform(obj);
        }
    }

    private static Transform3D BuildTransform(PlacedTrackObject obj)
    {
        float safeScale = Math.Clamp(obj.Scale, 0.25f, 4.0f);
        Basis basis = Basis.FromEuler(
            new Vector3(Mathf.DegToRad(obj.PitchDeg), Mathf.DegToRad(obj.YawDeg), 0f),
            EulerOrder.Yxz).Scaled(Vector3.One * safeScale);
        return new Transform3D(basis, new Vector3(obj.Position.X, obj.Position.Y, obj.Position.Z));
    }

    private Node3D InstantiateVisualForType(TrackObjectType type, bool withPhysics)
    {
        if (type == TrackObjectType.FloodlightPole)
        {
            return BuildProceduralFloodlightPole(withPhysics);
        }

        string? modelPath = ResolveModelPath(type);
        if (string.IsNullOrEmpty(modelPath))
        {
            return new Node3D();
        }

        if (!_sceneCache.TryGetValue(type, out PackedScene? packed))
        {
            packed = ResourceLoader.Exists(modelPath) ? ResourceLoader.Load<PackedScene>(modelPath) : null;
            _sceneCache[type] = packed;
        }

        if (packed is null)
        {
            GD.PushError($"TrackBuilderController: Failed to load model '{modelPath}'.");
            return new Node3D();
        }

        Node3D instance = packed.Instantiate<Node3D>();
        if (withPhysics)
        {
            GenerateTrimeshCollidersRecursive(instance);
        }

        return instance;
    }

    private static Node3D BuildProceduralFloodlightPole(bool withPhysics)
    {
        var poleRoot = new Node3D { Name = "FloodlightPole" };

        var steelMat = new StandardMaterial3D
        {
            ResourceName = "PoleSteel",
            AlbedoColor = new Color(0.22f, 0.24f, 0.28f),
            Metallic = 0.70f,
            Roughness = 0.42f,
        };

        var lampMat = new StandardMaterial3D
        {
            ResourceName = "PoleLamp",
            AlbedoColor = new Color(1.0f, 0.94f, 0.84f),
            EmissionEnabled = true,
            Emission = new Color(0.92f, 0.96f, 1.0f),
            EmissionEnergyMultiplier = 3.2f,
        };

        var shaft = new MeshInstance3D
        {
            Name = "Shaft",
            Position = new Vector3(0f, 8f, 0f),
            Mesh = new CylinderMesh
            {
                TopRadius = 0.14f,
                BottomRadius = 0.24f,
                Height = 16f,
                RadialSegments = 10,
                Material = steelMat,
            },
        };
        poleRoot.AddChild(shaft);

        var crossbar = new MeshInstance3D
        {
            Name = "Crossbar",
            Position = new Vector3(0f, 15.85f, 0f),
            Mesh = new BoxMesh
            {
                Size = new Vector3(2.8f, 0.24f, 0.34f),
                Material = steelMat,
            },
        };
        poleRoot.AddChild(crossbar);

        var lampHead = new MeshInstance3D
        {
            Name = "LampHead",
            Position = new Vector3(0f, 15.82f, -0.22f),
            Mesh = new BoxMesh
            {
                Size = new Vector3(2.4f, 0.36f, 0.16f),
                Material = lampMat,
            },
        };
        poleRoot.AddChild(lampHead);

        if (withPhysics)
        {
            var body = new StaticBody3D
            {
                Name = "PoleBody",
                CollisionLayer = 1,
                CollisionMask = 1,
            };
            body.AddChild(new CollisionShape3D
            {
                Position = new Vector3(0f, 8f, 0f),
                Shape = new CylinderShape3D { Height = 16f, Radius = 0.25f },
            });
            poleRoot.AddChild(body);
        }

        return poleRoot;
    }

    private static void GenerateTrimeshCollidersRecursive(Node root, PhysicsMaterial? sharedPhysicsMaterial = null)
    {
        sharedPhysicsMaterial ??= new PhysicsMaterial
        {
            Friction = 0.70f,
            Bounce = 0.20f,
        };

        if (root is MeshInstance3D meshInstance && meshInstance.Mesh is not null)
        {
            bool hasBody = false;
            foreach (Node child in meshInstance.GetChildren())
            {
                if (child is StaticBody3D)
                {
                    hasBody = true;
                    break;
                }
            }

            if (!hasBody)
            {
                meshInstance.CreateTrimeshCollision();
            }

            foreach (Node child in meshInstance.GetChildren())
            {
                if (child is not StaticBody3D body)
                {
                    continue;
                }

                body.CollisionLayer = 1;
                body.CollisionMask = 1;
                body.PhysicsMaterialOverride ??= sharedPhysicsMaterial;

                foreach (Node shapeChild in body.GetChildren())
                {
                    if (shapeChild is not CollisionShape3D collisionShape)
                    {
                        continue;
                    }

                    if (collisionShape.Shape is ConcavePolygonShape3D concave)
                    {
                        concave.BackfaceCollision = true;
                        concave.Margin = 0.02f;
                    }
                    else if (collisionShape.Shape is Shape3D shape)
                    {
                        shape.Margin = 0.02f;
                    }
                }
            }
        }

        foreach (Node child in root.GetChildren())
        {
            GenerateTrimeshCollidersRecursive(child, sharedPhysicsMaterial);
        }
    }

    private bool TryRaycastGroundPlane(Vector2 screenPos, out Vector3 worldPoint)
    {
        worldPoint = _cursorWorldPos;
        if (_editorCamera is null)
        {
            return false;
        }

        Vector3 rayOrigin = _editorCamera.ProjectRayOrigin(screenPos);
        Vector3 rayDir = _editorCamera.ProjectRayNormal(screenPos);
        if (MathF.Abs(rayDir.Y) < 1e-4f)
        {
            return false;
        }

        float t = -rayOrigin.Y / rayDir.Y;
        if (t <= 0.1f || t > 400f)
        {
            return false;
        }

        Vector3 hit = rayOrigin + (rayDir * t);
        worldPoint = new Vector3(
            Math.Clamp(hit.X, -FieldClampX, FieldClampX),
            0f,
            Math.Clamp(hit.Z, -FieldClampZ, FieldClampZ));
        return true;
    }

    private string? PickPlacedObjectAtMouse(Vector2 screenPos)
    {
        if (_editorCamera is null || _currentTrack.Objects.Count == 0)
        {
            return null;
        }

        Vector3 rayOrigin = _editorCamera.ProjectRayOrigin(screenPos);
        Vector3 rayDir = _editorCamera.ProjectRayNormal(screenPos).Normalized();

        string? bestId = null;
        float bestDistAlongRay = float.MaxValue;

        foreach (PlacedTrackObject obj in _currentTrack.Objects)
        {
            float centerOffsetY = CustomTrackDefinition.IsGateObject(obj.Type) ? 0f : 2.0f * obj.Scale;
            Vector3 center = new(obj.Position.X, obj.Position.Y + centerOffsetY, obj.Position.Z);
            float pickRadius = Math.Clamp(3.2f * obj.Scale, 1.8f, 8.0f);

            Vector3 toCenter = center - rayOrigin;
            float proj = toCenter.Dot(rayDir);
            if (proj <= 0f || proj >= bestDistAlongRay)
            {
                continue;
            }

            Vector3 closest = rayOrigin + (rayDir * proj);
            if (closest.DistanceTo(center) <= pickRadius)
            {
                bestDistAlongRay = proj;
                bestId = obj.InstanceId;
            }
        }

        return bestId;
    }

    private void UpdateSelectionIndicator()
    {
        if (_selectionRing is null)
        {
            return;
        }

        if (!_isBuilderActive || string.IsNullOrEmpty(_selectedInstanceId))
        {
            _selectionRing.Visible = false;
            return;
        }

        int idx = FindObjectIndex(_selectedInstanceId);
        if (idx < 0)
        {
            _selectionRing.Visible = false;
            return;
        }

        PlacedTrackObject obj = _currentTrack.Objects[idx];
        _selectionRing.Visible = true;
        _selectionRing.Position = new Vector3(obj.Position.X, MathF.Max(0.08f, obj.Position.Y), obj.Position.Z);
        float ringScale = Math.Clamp(obj.Scale * 1.15f, 0.75f, 3.0f);
        _selectionRing.Scale = new Vector3(ringScale, 1f, ringScale);
    }

    private static Node3D BuildSelectionRingNode()
    {
        var root = new Node3D { Name = "SelectionRing", ProcessMode = ProcessModeEnum.Always };
        var mat = new StandardMaterial3D
        {
            AlbedoColor = Color.FromHtml("#00e5ff"),
            EmissionEnabled = true,
            Emission = Color.FromHtml("#00e5ff"),
            EmissionEnergyMultiplier = 2.6f,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        };
        var torus = new TorusMesh
        {
            InnerRadius = 2.65f,
            OuterRadius = 2.85f,
            Rings = 32,
            RingSegments = 8,
            Material = mat,
        };
        root.AddChild(new MeshInstance3D { Mesh = torus });
        return root;
    }

    private void PushUndoSnapshot()
    {
        _undoStack.PushSnapshot(_currentTrack);
    }

    private int FindObjectIndex(string instanceId)
    {
        for (int i = 0; i < _currentTrack.Objects.Count; i++)
        {
            if (string.Equals(_currentTrack.Objects[i].InstanceId, instanceId, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    private string GenerateInstanceId(TrackObjectType type)
    {
        string prefix = type.ToString().ToLowerInvariant();
        while (true)
        {
            string candidate = $"{prefix}_{_nextInstanceSeq++:D3}";
            if (FindObjectIndex(candidate) < 0)
            {
                return candidate;
            }
        }
    }

    private static string SanitizeTrackId(string raw)
    {
        string trimmed = raw.Trim().ToLowerInvariant();
        char[] buffer = new char[trimmed.Length];
        int len = 0;
        foreach (char c in trimmed)
        {
            if (char.IsLetterOrDigit(c) || c == '_' || c == '-')
            {
                buffer[len++] = c;
            }
            else if (char.IsWhiteSpace(c))
            {
                buffer[len++] = '_';
            }
        }

        string clean = new string(buffer, 0, len).Trim('_');
        return string.IsNullOrWhiteSpace(clean) ? "custom_stadium_track" : clean;
    }

    private void RaiseStatus(string message, bool isError)
    {
        LastStatusMessage = message;
        StatusMessageRaised?.Invoke(message, isError);
    }

    private static float NormalizeAngleDeg(float deg)
    {
        float r = deg % 360f;
        if (r > 180f) r -= 360f;
        if (r < -180f) r += 360f;
        return r;
    }

    private static bool IsHeadless() =>
        string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase);
}
