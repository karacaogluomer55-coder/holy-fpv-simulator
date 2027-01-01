using System;
using Godot;
using HolyFpv.Core.Builder;
using HolyFpv.Godot.Race;

namespace HolyFpv.Godot.Maps;

/// <summary>
/// Manages StadiumArena.tscn ground texture switching across all 5 <see cref="GroundTextureId"/>
/// presets, floodlight / atmosphere control, spawn transform, and custom Track Builder obstacle root.
/// </summary>
public partial class StadiumArenaController : Node3D
{
    public const float FieldHalfWidthM = 90f;
    public const float FieldHalfDepthM = 60f;
    public const float DefaultSpawnY = 0.38f;

    private MeshInstance3D? _groundMesh;
    private ShaderMaterial? _groundMaterial;
    private Node3D? _customObjectsRoot;
    private AtmosphereController? _atmosphere;
    private RaceCourseManager? _raceManager;
    private Marker3D? _spawnPoint;
    private bool _discovered;

    public GroundTextureId ActiveGroundTexture { get; private set; } = GroundTextureId.StadiumTurf;

    public Node3D CustomObjectsRoot
    {
        get
        {
            EnsureDiscovered();
            return _customObjectsRoot!;
        }
    }

    public AtmosphereController? Atmosphere
    {
        get
        {
            EnsureDiscovered();
            return _atmosphere;
        }
    }

    public RaceCourseManager? RaceManager
    {
        get
        {
            EnsureDiscovered();
            return _raceManager;
        }
    }

    public Marker3D? SpawnPoint
    {
        get
        {
            EnsureDiscovered();
            return _spawnPoint;
        }
    }

    public override void _Ready()
    {
        EnsureDiscovered();
        SetGroundTexture(ActiveGroundTexture);
    }

    /// <summary>
    /// Switches the Stadium floor shader preset live between StadiumTurf, WetAsphalt,
    /// IndustrialConcrete, DirtTrack, and DarkNeonGrid.
    /// </summary>
    public void SetGroundTexture(GroundTextureId preset)
    {
        EnsureDiscovered();
        ActiveGroundTexture = Enum.IsDefined(preset) ? preset : GroundTextureId.StadiumTurf;

        if (_groundMaterial is not null && GodotObject.IsInstanceValid(_groundMaterial))
        {
            _groundMaterial.SetShaderParameter("ground_preset", (int)ActiveGroundTexture);
        }
    }

    public Transform3D GetDefaultSpawnTransform()
    {
        EnsureDiscovered();
        if (_spawnPoint is not null && GodotObject.IsInstanceValid(_spawnPoint))
        {
            return new Transform3D(
                _spawnPoint.GlobalBasis.Orthonormalized(),
                new Vector3(_spawnPoint.GlobalPosition.X, MathF.Max(DefaultSpawnY, _spawnPoint.GlobalPosition.Y), _spawnPoint.GlobalPosition.Z));
        }

        return new Transform3D(Basis.Identity, new Vector3(0f, DefaultSpawnY, 18f));
    }

    private void EnsureDiscovered()
    {
        if (_discovered)
        {
            return;
        }

        _discovered = true;
        _groundMesh = GetNodeOrNull<MeshInstance3D>("GroundArena/GroundMesh");
        _groundMaterial = _groundMesh?.MaterialOverride as ShaderMaterial;
        _atmosphere = GetNodeOrNull<AtmosphereController>("AtmosphereController");
        _raceManager = GetNodeOrNull<RaceCourseManager>("RaceCourseManager");
        _spawnPoint = GetNodeOrNull<Marker3D>("SpawnPoint");

        _customObjectsRoot = GetNodeOrNull<Node3D>("CustomObjects");
        if (_customObjectsRoot is null)
        {
            _customObjectsRoot = new Node3D { Name = "CustomObjects" };
            AddChild(_customObjectsRoot);
        }
    }
}
