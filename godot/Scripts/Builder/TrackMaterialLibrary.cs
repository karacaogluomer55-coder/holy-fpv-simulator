using System;
using System.Collections.Generic;
using Godot;
using HolyFpv.Core.Builder;

namespace HolyFpv.Godot.Builder;

/// <summary>
/// Loads seamless 1024px PBR textures from <c>res://Assets/Textures/</c> and builds
/// cached reusable <see cref="StandardMaterial3D"/> instances for all 9 <see cref="TrackMaterialId"/>
/// options plus ghost-placement and selection-highlight materials.
/// </summary>
public sealed class TrackMaterialLibrary
{
    private const string ConcreteAlbedoPath = "res://Assets/Textures/concrete_industrial_albedo.png";
    private const string ConcreteNormalPath = "res://Assets/Textures/concrete_industrial_normal.png";
    private const string ConcreteRoughnessPath = "res://Assets/Textures/concrete_industrial_roughness.png";

    private const string RustAlbedoPath = "res://Assets/Textures/rust_corrugated_albedo.png";
    private const string RustNormalPath = "res://Assets/Textures/rust_corrugated_normal.png";
    private const string RustRoughnessPath = "res://Assets/Textures/rust_corrugated_roughness.png";

    private const string CarbonAlbedoPath = "res://Assets/Textures/carbon_weave_albedo.png";
    private const string CarbonNormalPath = "res://Assets/Textures/carbon_weave_normal.png";
    private const string CarbonRoughnessPath = "res://Assets/Textures/carbon_weave_roughness.png";

    private const string WoodAlbedoPath = "res://Assets/Textures/wood_crate_albedo.png";
    private const string WoodNormalPath = "res://Assets/Textures/wood_crate_normal.png";
    private const string WoodRoughnessPath = "res://Assets/Textures/wood_crate_roughness.png";

    private readonly Dictionary<TrackMaterialId, StandardMaterial3D?> _cache = new();
    private StandardMaterial3D? _ghostValidMaterial;
    private StandardMaterial3D? _ghostInvalidMaterial;

    public StandardMaterial3D? GetMaterial(TrackMaterialId materialId)
    {
        if (materialId == TrackMaterialId.Default)
        {
            return null;
        }

        if (_cache.TryGetValue(materialId, out StandardMaterial3D? cached))
        {
            return cached;
        }

        StandardMaterial3D? created = materialId switch
        {
            TrackMaterialId.WeatheredConcrete => BuildPbrMaterial(
                "TrackMat_WeatheredConcrete",
                ConcreteAlbedoPath, ConcreteNormalPath, ConcreteRoughnessPath,
                albedoTint: new Color(0.95f, 0.93f, 0.90f),
                metallic: 0.0f, roughness: 0.88f, normalScale: 1.10f,
                uvScale: new Vector3(0.32f, 0.32f, 0.32f)),

            TrackMaterialId.RustedSteel => BuildPbrMaterial(
                "TrackMat_RustedSteel",
                RustAlbedoPath, RustNormalPath, RustRoughnessPath,
                albedoTint: new Color(0.98f, 0.82f, 0.72f),
                metallic: 0.52f, roughness: 0.72f, normalScale: 1.20f,
                uvScale: new Vector3(0.45f, 0.45f, 0.45f)),

            TrackMaterialId.CarbonFiber => BuildPbrMaterial(
                "TrackMat_CarbonFiber",
                CarbonAlbedoPath, CarbonNormalPath, CarbonRoughnessPath,
                albedoTint: new Color(0.92f, 0.94f, 0.98f),
                metallic: 0.25f, roughness: 0.34f, normalScale: 0.85f,
                uvScale: new Vector3(1.6f, 1.6f, 1.6f)),

            TrackMaterialId.WoodCrate => BuildPbrMaterial(
                "TrackMat_WoodCrate",
                WoodAlbedoPath, WoodNormalPath, WoodRoughnessPath,
                albedoTint: new Color(0.96f, 0.90f, 0.82f),
                metallic: 0.0f, roughness: 0.86f, normalScale: 1.05f,
                uvScale: new Vector3(0.45f, 0.45f, 0.45f)),

            TrackMaterialId.MirrorMetal => new StandardMaterial3D
            {
                ResourceName = "TrackMat_MirrorMetal",
                AlbedoColor = new Color(0.84f, 0.87f, 0.91f),
                Metallic = 0.96f,
                Roughness = 0.12f,
            },

            TrackMaterialId.NeonCyan => BuildNeonMaterial(
                "TrackMat_NeonCyan",
                albedo: new Color(0.06f, 0.24f, 0.30f),
                emission: Color.FromHtml("#00e5ff"),
                energy: 2.8f),

            TrackMaterialId.NeonOrange => BuildNeonMaterial(
                "TrackMat_NeonOrange",
                albedo: new Color(0.30f, 0.14f, 0.04f),
                emission: Color.FromHtml("#ff7b1c"),
                energy: 2.8f),

            TrackMaterialId.NeonRed => BuildNeonMaterial(
                "TrackMat_NeonRed",
                albedo: new Color(0.30f, 0.05f, 0.06f),
                emission: Color.FromHtml("#ff2030"),
                energy: 2.8f),

            _ => null,
        };

        _cache[materialId] = created;
        return created;
    }

    public StandardMaterial3D GetGhostMaterial(bool valid = true)
    {
        if (valid)
        {
            _ghostValidMaterial ??= new StandardMaterial3D
            {
                ResourceName = "TrackBuilder_GhostValid",
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                AlbedoColor = new Color(0.0f, 0.88f, 1.0f, 0.34f),
                EmissionEnabled = true,
                Emission = new Color(0.0f, 0.85f, 1.0f),
                EmissionEnergyMultiplier = 1.6f,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                NoDepthTest = false,
            };
            return _ghostValidMaterial;
        }

        _ghostInvalidMaterial ??= new StandardMaterial3D
        {
            ResourceName = "TrackBuilder_GhostInvalid",
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            AlbedoColor = new Color(1.0f, 0.18f, 0.16f, 0.38f),
            EmissionEnabled = true,
            Emission = new Color(1.0f, 0.18f, 0.16f),
            EmissionEnergyMultiplier = 1.6f,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        return _ghostInvalidMaterial;
    }

    /// <summary>
    /// Applies a <see cref="TrackMaterialId"/> override to all structural surfaces under <paramref name="root"/>,
    /// preserving <c>GateLedMaterial</c> on gate openings unless the chosen material is a Neon emitter
    /// (which recolors the LED strip as well!). Passing <see cref="TrackMaterialId.Default"/> restores original GLB materials.
    /// </summary>
    public void ApplyMaterialOverride(Node root, TrackMaterialId materialId)
    {
        StandardMaterial3D? overrideMat = GetMaterial(materialId);
        bool isNeon = materialId is TrackMaterialId.NeonCyan or TrackMaterialId.NeonOrange or TrackMaterialId.NeonRed;
        ApplyMaterialRecursive(root, overrideMat, overrideGateLed: isNeon);
    }

    /// <summary>
    /// Applies translucent ghost preview material across every surface of a preview mesh hierarchy.
    /// </summary>
    public void ApplyGhostOverride(Node root, bool valid = true)
    {
        StandardMaterial3D ghost = GetGhostMaterial(valid);
        ApplyMaterialRecursive(root, ghost, overrideGateLed: true);
    }

    private static void ApplyMaterialRecursive(Node node, Material? mat, bool overrideGateLed)
    {
        if (node is MeshInstance3D meshInstance && meshInstance.Mesh is not null)
        {
            int surfaceCount = meshInstance.Mesh.GetSurfaceCount();
            for (int s = 0; s < surfaceCount; s++)
            {
                if (mat is null)
                {
                    meshInstance.SetSurfaceOverrideMaterial(s, null);
                    continue;
                }

                Material? baseMat = meshInstance.Mesh.SurfaceGetMaterial(s);
                string baseName = baseMat?.ResourceName ?? string.Empty;
                if (!overrideGateLed && baseName.Contains("GateLed", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                meshInstance.SetSurfaceOverrideMaterial(s, mat);
            }
        }

        foreach (Node child in node.GetChildren())
        {
            ApplyMaterialRecursive(child, mat, overrideGateLed);
        }
    }

    private static StandardMaterial3D BuildPbrMaterial(
        string name,
        string albedoPath,
        string normalPath,
        string roughnessPath,
        Color albedoTint,
        float metallic,
        float roughness,
        float normalScale,
        Vector3 uvScale)
    {
        var mat = new StandardMaterial3D
        {
            ResourceName = name,
            AlbedoColor = albedoTint,
            Metallic = metallic,
            Roughness = roughness,
            Uv1Triplanar = true,
            Uv1WorldTriplanar = false,
            Uv1Scale = uvScale,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
        };

        Texture2D? albedo = TryLoadTexture(albedoPath);
        if (albedo is not null)
        {
            mat.AlbedoTexture = albedo;
        }

        Texture2D? normal = TryLoadTexture(normalPath);
        if (normal is not null)
        {
            mat.NormalEnabled = true;
            mat.NormalTexture = normal;
            mat.NormalScale = normalScale;
        }

        Texture2D? roughTex = TryLoadTexture(roughnessPath);
        if (roughTex is not null)
        {
            mat.RoughnessTexture = roughTex;
            mat.RoughnessTextureChannel = BaseMaterial3D.TextureChannel.Red;
        }

        return mat;
    }

    private static StandardMaterial3D BuildNeonMaterial(string name, Color albedo, Color emission, float energy) =>
        new()
        {
            ResourceName = name,
            AlbedoColor = albedo,
            Metallic = 0.35f,
            Roughness = 0.22f,
            EmissionEnabled = true,
            Emission = emission,
            EmissionEnergyMultiplier = energy,
        };

    private static Texture2D? TryLoadTexture(string path) =>
        ResourceLoader.Exists(path) ? ResourceLoader.Load<Texture2D>(path) : null;
}
