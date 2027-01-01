using System;
using System.Collections.Generic;
using Godot;
using HolyFpv.Core.Race;

namespace HolyFpv.Godot.Race;

/// <summary>
/// Renders a translucent cyan holographic ghost drone driven by a <see cref="GhostTrack"/>.
/// </summary>
public partial class GhostVisual : Node3D
{
    private const string GhostDroneScenePath = "res://Assets/Models/drone_freestyle_5in.glb";
    private const string GhostHoloShaderPath = "res://Assets/Shaders/ghost_holo.gdshader";

    private readonly List<(Node3D Node, float SpinDirection)> _propNodes = new();
    private Node3D? _modelRoot;
    private GhostTrack? _track;
    private bool _userVisible = true;
    private bool _initialized;

    private bool HasValidTrack => _track is { Samples.Count: > 0 };

    public override void _Ready()
    {
        EnsureModelLoaded();
        RefreshVisibility();
    }

    public void SetGhostTrack(GhostTrack? track)
    {
        EnsureModelLoaded();
        _track = track;
        if (HasValidTrack)
        {
            UpdateTime(0f);
        }

        RefreshVisibility();
    }

    public void UpdateTime(float timeSec)
    {
        EnsureModelLoaded();
        if (!HasValidTrack || _track is null)
        {
            Visible = false;
            return;
        }

        var (pos, rot) = _track.SampleAt(timeSec);
        var godotPos = new Vector3(pos.X, pos.Y, pos.Z);
        var godotRot = new Quaternion(rot.X, rot.Y, rot.Z, rot.W);
        if (godotRot.LengthSquared() < 1e-8f)
        {
            godotRot = Quaternion.Identity;
        }
        else
        {
            godotRot = godotRot.Normalized();
        }

        Transform = new Transform3D(new Basis(godotRot), godotPos);

        // Spin ghost propellers smoothly for unmistakable visual readability in flight.
        float propAngle = timeSec * 42f;
        foreach (var (node, spinDir) in _propNodes)
        {
            node.Rotation = new Vector3(0f, propAngle * spinDir, 0f);
        }

        RefreshVisibility();
    }

    public void SetGhostVisible(bool visible)
    {
        _userVisible = visible;
        RefreshVisibility();
    }

    private void EnsureModelLoaded()
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;
        PackedScene? packed = ResourceLoader.Load<PackedScene>(GhostDroneScenePath);
        Shader? holoShader = ResourceLoader.Load<Shader>(GhostHoloShaderPath);

        if (packed is null)
        {
            GD.PushError($"GhostVisual: Failed to load drone model '{GhostDroneScenePath}'.");
            return;
        }

        _modelRoot = packed.Instantiate<Node3D>();
        _modelRoot.Name = "GhostDroneModel";
        AddChild(_modelRoot);

        ShaderMaterial? holoMaterial = holoShader is not null
            ? new ShaderMaterial { Shader = holoShader }
            : null;

        if (holoMaterial is null)
        {
            GD.PushError($"GhostVisual: Failed to load hologram shader '{GhostHoloShaderPath}'.");
        }

        ConfigureGhostMeshesRecursive(_modelRoot, holoMaterial);
    }

    private void ConfigureGhostMeshesRecursive(Node root, ShaderMaterial? holoMaterial)
    {
        if (root is MeshInstance3D meshInstance)
        {
            if (holoMaterial is not null)
            {
                meshInstance.MaterialOverride = holoMaterial;
            }

            meshInstance.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        }

        if (root is Node3D node3D)
        {
            string nodeName = node3D.Name.ToString();
            if (nodeName.Equals("Prop_FL", StringComparison.Ordinal) || nodeName.Equals("Prop_RR", StringComparison.Ordinal))
            {
                _propNodes.Add((node3D, 1f));
            }
            else if (nodeName.Equals("Prop_FR", StringComparison.Ordinal) || nodeName.Equals("Prop_RL", StringComparison.Ordinal))
            {
                _propNodes.Add((node3D, -1f));
            }
        }

        foreach (Node child in root.GetChildren())
        {
            ConfigureGhostMeshesRecursive(child, holoMaterial);
        }
    }

    private void RefreshVisibility()
    {
        Visible = _userVisible && HasValidTrack;
    }
}
