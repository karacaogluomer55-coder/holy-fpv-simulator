using System;
using Godot;
using HolyFpv.Core.Builder;
using HolyFpv.Core.Race;
using HolyFpv.Godot.Builder;

namespace HolyFpv.Godot.Race;

/// <summary>
/// Visual representation of a single FPV race gate or the Start/Finish arch.
/// Orients itself to match <see cref="GateDefinition"/> and drives per-instance LED emissive state.
/// </summary>
public partial class GateVisual : Node3D
{
    public enum GateHighlightState
    {
        Upcoming,
        ActiveNext,
        Passed,
        StartFinish,
    }

    public const string RaceGateScenePath = "res://Assets/Models/race_gate.glb";
    public const string StartFinishArchScenePath = "res://Assets/Models/start_finish_arch.glb";
    public const string DiveGateScenePath = "res://Assets/Models/builder_dive_gate.glb";
    public const string NeonRingScenePath = "res://Assets/Models/builder_neon_ring.glb";
    private const string GateLedShaderPath = "res://Assets/Shaders/gate_led.gdshader";
    private const string GateLedMaterialName = "GateLedMaterial";

    private static readonly Color ActiveNextCyan = Color.FromHtml("#00e5ff");
    private static readonly Color StartFinishGold = Color.FromHtml("#ffc82c");
    private static readonly Color PassedGreen = Color.FromHtml("#0fa336");
    private static readonly Color UpcomingWhite = Color.FromHtml("#d8e2ec");
    private static readonly Color StartFinishOrangeRed = Color.FromHtml("#ff4b1f");

    private Node3D? _modelInstance;
    private ShaderMaterial? _ledMaterial;

    public GateDefinition? Gate { get; private set; }

    public GateHighlightState CurrentState { get; private set; } = GateHighlightState.Upcoming;

    public int LedSurfaceCount { get; private set; }

    public void Initialize(GateDefinition gate)
    {
        Initialize(gate, customModelPath: null, visualScale: 1.0f, isHorizontalDiveGateModel: false);
    }

    public void Initialize(
        GateDefinition gate,
        string? customModelPath,
        float visualScale = 1.0f,
        bool isHorizontalDiveGateModel = false,
        TrackMaterialLibrary? materialLibrary = null,
        TrackMaterialId materialOverride = TrackMaterialId.Default)
    {
        ArgumentNullException.ThrowIfNull(gate);
        Gate = gate;
        Name = gate.IsStartFinish ? $"Gate_{gate.Index:D2}_StartFinish" : $"Gate_{gate.Index:D2}";

        var right = new Vector3(gate.Right.X, gate.Right.Y, gate.Right.Z);
        var up = new Vector3(gate.Up.X, gate.Up.Y, gate.Up.Z);
        var back = new Vector3(-gate.Forward.X, -gate.Forward.Y, -gate.Forward.Z);
        var basis = new Basis(right, up, back).Orthonormalized();
        var center = new Vector3(gate.Center.X, gate.Center.Y, gate.Center.Z);
        Transform = new Transform3D(basis, center);

        if (_modelInstance is not null)
        {
            _modelInstance.QueueFree();
            _modelInstance = null;
        }

        string modelPath = !string.IsNullOrWhiteSpace(customModelPath)
            ? customModelPath
            : (gate.IsStartFinish ? StartFinishArchScenePath : RaceGateScenePath);
        PackedScene? packed = ResourceLoader.Load<PackedScene>(modelPath);
        if (packed is null)
        {
            GD.PushError($"GateVisual: Failed to load gate model '{modelPath}'.");
            return;
        }

        _modelInstance = packed.Instantiate<Node3D>();
        _modelInstance.Name = "GateModel";

        float safeScale = float.IsFinite(visualScale) ? Math.Clamp(visualScale, 0.25f, 4.0f) : 1.0f;
        Basis localBasis = isHorizontalDiveGateModel
            ? Basis.FromEuler(new Vector3(Mathf.DegToRad(90f), 0f, 0f))
            : Basis.Identity;
        _modelInstance.Transform = new Transform3D(localBasis.Scaled(Vector3.One * safeScale), Vector3.Zero);
        AddChild(_modelInstance);

        bool isStructuralMaterial = materialOverride is not (
            TrackMaterialId.Default or TrackMaterialId.NeonCyan or TrackMaterialId.NeonOrange or TrackMaterialId.NeonRed);
        if (materialLibrary is not null && isStructuralMaterial)
        {
            materialLibrary.ApplyMaterialOverride(_modelInstance, materialOverride);
        }

        Shader? ledShader = ResourceLoader.Load<Shader>(GateLedShaderPath);
        if (ledShader is null)
        {
            GD.PushError($"GateVisual: Failed to load LED shader '{GateLedShaderPath}'.");
            return;
        }

        _ledMaterial = new ShaderMaterial
        {
            Shader = ledShader,
        };

        LedSurfaceCount = ApplyLedMaterialRecursive(_modelInstance, _ledMaterial);
        if (LedSurfaceCount == 0)
        {
            GD.PushWarning($"GateVisual: No '{GateLedMaterialName}' surface found in '{modelPath}'.");
        }

        SetHighlightState(gate.IsStartFinish ? GateHighlightState.StartFinish : GateHighlightState.Upcoming);
    }

    public void SetHighlightState(GateHighlightState state)
    {
        CurrentState = state;
        if (_ledMaterial is null)
        {
            return;
        }

        bool isStartFinish = Gate?.IsStartFinish == true;

        switch (state)
        {
            case GateHighlightState.ActiveNext when isStartFinish:
                _ledMaterial.SetShaderParameter("led_color", ActiveNextCyan);
                _ledMaterial.SetShaderParameter("secondary_color", StartFinishGold);
                _ledMaterial.SetShaderParameter("secondary_mix", 0.85f);
                _ledMaterial.SetShaderParameter("emission_strength", 4.2f);
                _ledMaterial.SetShaderParameter("pulse_speed", 6.5f);
                _ledMaterial.SetShaderParameter("pulse_amplitude", 0.45f);
                _ledMaterial.SetShaderParameter("chase_speed", 4.8f);
                break;

            case GateHighlightState.ActiveNext:
                _ledMaterial.SetShaderParameter("led_color", ActiveNextCyan);
                _ledMaterial.SetShaderParameter("secondary_color", ActiveNextCyan);
                _ledMaterial.SetShaderParameter("secondary_mix", 0.0f);
                _ledMaterial.SetShaderParameter("emission_strength", 3.8f);
                _ledMaterial.SetShaderParameter("pulse_speed", 5.5f);
                _ledMaterial.SetShaderParameter("pulse_amplitude", 0.40f);
                _ledMaterial.SetShaderParameter("chase_speed", 3.8f);
                break;

            case GateHighlightState.Passed:
                _ledMaterial.SetShaderParameter("led_color", PassedGreen);
                _ledMaterial.SetShaderParameter("secondary_color", PassedGreen);
                _ledMaterial.SetShaderParameter("secondary_mix", 0.0f);
                _ledMaterial.SetShaderParameter("emission_strength", 1.75f);
                _ledMaterial.SetShaderParameter("pulse_speed", 0.0f);
                _ledMaterial.SetShaderParameter("pulse_amplitude", 0.0f);
                _ledMaterial.SetShaderParameter("chase_speed", 0.0f);
                break;

            case GateHighlightState.StartFinish:
                _ledMaterial.SetShaderParameter("led_color", StartFinishOrangeRed);
                _ledMaterial.SetShaderParameter("secondary_color", StartFinishOrangeRed);
                _ledMaterial.SetShaderParameter("secondary_mix", 0.0f);
                _ledMaterial.SetShaderParameter("emission_strength", 2.65f);
                _ledMaterial.SetShaderParameter("pulse_speed", 2.4f);
                _ledMaterial.SetShaderParameter("pulse_amplitude", 0.22f);
                _ledMaterial.SetShaderParameter("chase_speed", 1.8f);
                break;

            case GateHighlightState.Upcoming:
            default:
                _ledMaterial.SetShaderParameter("led_color", UpcomingWhite);
                _ledMaterial.SetShaderParameter("secondary_color", UpcomingWhite);
                _ledMaterial.SetShaderParameter("secondary_mix", 0.0f);
                _ledMaterial.SetShaderParameter("emission_strength", 0.85f);
                _ledMaterial.SetShaderParameter("pulse_speed", 1.2f);
                _ledMaterial.SetShaderParameter("pulse_amplitude", 0.08f);
                _ledMaterial.SetShaderParameter("chase_speed", 0.5f);
                break;
        }
    }

    private static int ApplyLedMaterialRecursive(Node root, ShaderMaterial ledMaterial)
    {
        int count = 0;

        if (root is MeshInstance3D meshInstance && meshInstance.Mesh is not null)
        {
            meshInstance.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            int surfaceCount = meshInstance.Mesh.GetSurfaceCount();
            for (int s = 0; s < surfaceCount; s++)
            {
                Material? baseMat = meshInstance.Mesh.SurfaceGetMaterial(s);
                Material? activeMat = meshInstance.GetActiveMaterial(s);
                bool isLedSurface = (baseMat is not null && baseMat.ResourceName.Contains(GateLedMaterialName, StringComparison.OrdinalIgnoreCase))
                    || (activeMat is not null && activeMat.ResourceName.Contains(GateLedMaterialName, StringComparison.OrdinalIgnoreCase));
                if (isLedSurface)
                {
                    meshInstance.SetSurfaceOverrideMaterial(s, ledMaterial);
                    count++;
                }
            }
        }

        foreach (Node child in root.GetChildren())
        {
            count += ApplyLedMaterialRecursive(child, ledMaterial);
        }

        return count;
    }
}
