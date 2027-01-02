using System;
using System.Collections.Generic;
using Godot;

namespace HolyFpv.Godot.Maps;

/// <summary>
/// Generates exact triangle-mesh StaticBody3D colliders for all imported GLB obstacle meshes
/// under this node AND upgrades industrial concrete, rusted corrugated steel, timber, and carbon
/// surfaces with 1024px PBR albedo/normal/roughness maps while keeping GateLedMaterial,
/// Launchpad markings, hazard stripes, and foliage colors untouched.
/// </summary>
public partial class BandoMapColliders : Node3D
{
    private const string ConcreteAlbedoPath = "res://Assets/Textures/concrete_industrial_albedo.png";
    private const string ConcreteNormalPath = "res://Assets/Textures/concrete_industrial_normal.png";
    private const string ConcreteRoughnessPath = "res://Assets/Textures/concrete_industrial_roughness.png";

    private const string RustAlbedoPath = "res://Assets/Textures/rust_corrugated_albedo.png";
    private const string RustNormalPath = "res://Assets/Textures/rust_corrugated_normal.png";
    private const string RustRoughnessPath = "res://Assets/Textures/rust_corrugated_roughness.png";

    private const string WoodAlbedoPath = "res://Assets/Textures/wood_crate_albedo.png";
    private const string WoodNormalPath = "res://Assets/Textures/wood_crate_normal.png";
    private const string WoodRoughnessPath = "res://Assets/Textures/wood_crate_roughness.png";

    private const string CarbonAlbedoPath = "res://Assets/Textures/carbon_weave_albedo.png";
    private const string CarbonNormalPath = "res://Assets/Textures/carbon_weave_normal.png";
    private const string CarbonRoughnessPath = "res://Assets/Textures/carbon_weave_roughness.png";

    private const string GravelAlbedoPath = "res://Assets/Textures/gravel_rally_albedo.png";
    private const string GravelNormalPath = "res://Assets/Textures/gravel_rally_normal.png";
    private const string GravelRoughnessPath = "res://Assets/Textures/gravel_rally_roughness.png";

    private readonly Dictionary<string, StandardMaterial3D> _pbrMaterialCache = new(StringComparer.OrdinalIgnoreCase);

    private Texture2D? _concreteAlbedo;
    private Texture2D? _concreteNormal;
    private Texture2D? _concreteRoughness;

    private Texture2D? _rustAlbedo;
    private Texture2D? _rustNormal;
    private Texture2D? _rustRoughness;

    private Texture2D? _woodAlbedo;
    private Texture2D? _woodNormal;
    private Texture2D? _woodRoughness;

    private Texture2D? _carbonAlbedo;
    private Texture2D? _carbonNormal;
    private Texture2D? _carbonRoughness;

    private Texture2D? _gravelAlbedo;
    private Texture2D? _gravelNormal;
    private Texture2D? _gravelRoughness;

    private bool _texturesLoaded;
    private PhysicsMaterial? _solidPhysicsMaterial;

    private const float SmallPropVisibilityRangeEndM = 115f;

    public int GeneratedColliderCount { get; private set; }

    public int UpgradedPbrSurfaceCount { get; private set; }

    public int LodConfiguredMeshCount { get; private set; }

    public override void _Ready()
    {
        EnsureCollidersGenerated();
    }

    public void EnsureCollidersGenerated()
    {
        if (GeneratedColliderCount > 0)
        {
            return;
        }

        LoadPbrTextures();
        GeneratedColliderCount = ProcessRecursive(this, skipPbr: false, isSmallProp: false, disableShadows: false);
    }

    private int ProcessRecursive(Node root, bool skipPbr, bool isSmallProp, bool disableShadows)
    {
        int created = 0;

        foreach (Node child in root.GetChildren())
        {
            string childName = child.Name.ToString();
            string scenePath = child.SceneFilePath ?? string.Empty;

            bool childSkipPbr = skipPbr
                || string.Equals(childName, "Launchpad", StringComparison.OrdinalIgnoreCase)
                || childName.Contains("Gate", StringComparison.OrdinalIgnoreCase);

            bool childIsSmallProp = isSmallProp || IsSmallYardProp(childName, scenePath);
            bool childDisableShadows = disableShadows || IsShadowlessDecorativeProp(childName, scenePath);

            if (child is MeshInstance3D meshInstance && meshInstance.Mesh is not null)
            {
                if (!HasExistingStaticBody(meshInstance))
                {
                    meshInstance.CreateTrimeshCollision();
                    created++;
                }

                ConfigureCreatedStaticBody(meshInstance);

                if (!childSkipPbr)
                {
                    UpgradedPbrSurfaceCount += ApplyPbrMaterialsToMesh(meshInstance);
                }

                if (childIsSmallProp)
                {
                    meshInstance.VisibilityRangeEnd = SmallPropVisibilityRangeEndM;
                    meshInstance.VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Disabled;
                    LodConfiguredMeshCount++;
                }

                if (childDisableShadows)
                {
                    meshInstance.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
                }
            }

            created += ProcessRecursive(child, childSkipPbr, childIsSmallProp, childDisableShadows);
        }

        return created;
    }

    private static bool IsSmallYardProp(string nodeName, string scenePath) =>
        scenePath.Contains("prop_jersey_barrier", StringComparison.OrdinalIgnoreCase)
        || scenePath.Contains("prop_tire_stack", StringComparison.OrdinalIgnoreCase)
        || scenePath.Contains("prop_rust_barrel", StringComparison.OrdinalIgnoreCase)
        || scenePath.Contains("prop_hvac_unit", StringComparison.OrdinalIgnoreCase)
        || scenePath.Contains("prop_chainlink_fence", StringComparison.OrdinalIgnoreCase)
        || nodeName.StartsWith("Barrier_", StringComparison.OrdinalIgnoreCase)
        || nodeName.StartsWith("TireStack_", StringComparison.OrdinalIgnoreCase)
        || nodeName.StartsWith("Barrel_", StringComparison.OrdinalIgnoreCase)
        || nodeName.StartsWith("Hvac", StringComparison.OrdinalIgnoreCase)
        || nodeName.StartsWith("Fence_", StringComparison.OrdinalIgnoreCase);

    private static bool IsShadowlessDecorativeProp(string nodeName, string scenePath) =>
        scenePath.Contains("prop_chainlink_fence", StringComparison.OrdinalIgnoreCase)
        || scenePath.Contains("prop_rust_barrel", StringComparison.OrdinalIgnoreCase)
        || scenePath.Contains("prop_tire_stack", StringComparison.OrdinalIgnoreCase)
        || scenePath.Contains("prop_jersey_barrier", StringComparison.OrdinalIgnoreCase)
        || scenePath.Contains("prop_hvac_unit", StringComparison.OrdinalIgnoreCase)
        || scenePath.Contains("prop_industrial_tree", StringComparison.OrdinalIgnoreCase)
        || scenePath.Contains("prop_rally_berm", StringComparison.OrdinalIgnoreCase)
        || scenePath.Contains("bando_horizon_ring", StringComparison.OrdinalIgnoreCase)
        || nodeName.StartsWith("Fence_", StringComparison.OrdinalIgnoreCase)
        || nodeName.StartsWith("Barrel_", StringComparison.OrdinalIgnoreCase)
        || nodeName.StartsWith("TireStack_", StringComparison.OrdinalIgnoreCase)
        || nodeName.StartsWith("Barrier_", StringComparison.OrdinalIgnoreCase)
        || nodeName.StartsWith("Hvac", StringComparison.OrdinalIgnoreCase)
        || nodeName.StartsWith("Tree_", StringComparison.OrdinalIgnoreCase)
        || nodeName.Contains("HorizonRing", StringComparison.OrdinalIgnoreCase);

    private int ApplyPbrMaterialsToMesh(MeshInstance3D meshInstance)
    {
        Mesh? mesh = meshInstance.Mesh;
        if (mesh is null)
        {
            return 0;
        }

        int upgraded = 0;
        int surfaceCount = mesh.GetSurfaceCount();
        for (int s = 0; s < surfaceCount; s++)
        {
            Material? existing = meshInstance.GetSurfaceOverrideMaterial(s) ?? mesh.SurfaceGetMaterial(s);
            if (existing is not StandardMaterial3D stdMat)
            {
                continue;
            }

            string matName = stdMat.ResourceName ?? string.Empty;
            if (string.IsNullOrWhiteSpace(matName) || ShouldPreserveOriginalMaterial(matName))
            {
                continue;
            }

            StandardMaterial3D? pbrMat = GetOrBuildPbrMaterial(matName, stdMat);
            if (pbrMat is null)
            {
                continue;
            }

            meshInstance.SetSurfaceOverrideMaterial(s, pbrMat);
            upgraded++;
        }

        return upgraded;
    }

    private StandardMaterial3D? GetOrBuildPbrMaterial(string matName, StandardMaterial3D source)
    {
        if (_pbrMaterialCache.TryGetValue(matName, out StandardMaterial3D? cached))
        {
            return cached;
        }

        StandardMaterial3D? built = matName switch
        {
            "ConcreteMain" => BuildTriplanarPbr(
                source, _concreteAlbedo, _concreteNormal, _concreteRoughness,
                albedoTint: new Color(0.98f, 0.96f, 0.93f),
                metallic: 0.0f, roughness: 0.90f, normalScale: 1.10f,
                uvScale: new Vector3(0.22f, 0.22f, 0.22f), worldTriplanar: true),

            "ConcreteDark" => BuildTriplanarPbr(
                source, _concreteAlbedo, _concreteNormal, _concreteRoughness,
                albedoTint: new Color(0.74f, 0.72f, 0.70f),
                metallic: 0.0f, roughness: 0.94f, normalScale: 1.15f,
                uvScale: new Vector3(0.22f, 0.22f, 0.22f), worldTriplanar: true),

            "ConcreteLight" => BuildTriplanarPbr(
                source, _concreteAlbedo, _concreteNormal, _concreteRoughness,
                albedoTint: new Color(1.12f, 1.09f, 1.04f),
                metallic: 0.0f, roughness: 0.86f, normalScale: 1.00f,
                uvScale: new Vector3(0.22f, 0.22f, 0.22f), worldTriplanar: true),

            "ConcreteFloor" => BuildTriplanarPbr(
                source, _concreteAlbedo, _concreteNormal, _concreteRoughness,
                albedoTint: new Color(0.84f, 0.82f, 0.78f),
                metallic: 0.0f, roughness: 0.84f, normalScale: 0.90f,
                uvScale: new Vector3(0.20f, 0.20f, 0.20f), worldTriplanar: true),

            "RustedSteel" => BuildTriplanarPbr(
                source, _rustAlbedo, _rustNormal, _rustRoughness,
                albedoTint: new Color(0.98f, 0.80f, 0.70f),
                metallic: 0.52f, roughness: 0.74f, normalScale: 1.20f,
                uvScale: new Vector3(0.45f, 0.45f, 0.45f), worldTriplanar: false),

            "RustSteel" => BuildTriplanarPbr(
                source, _rustAlbedo, _rustNormal, _rustRoughness,
                albedoTint: new Color(0.96f, 0.78f, 0.68f),
                metallic: 0.50f, roughness: 0.74f, normalScale: 1.18f,
                uvScale: new Vector3(0.36f, 0.36f, 0.36f), worldTriplanar: true),

            "WeatheredSteelDark" => BuildTriplanarPbr(
                source, _rustAlbedo, _rustNormal, _rustRoughness,
                albedoTint: new Color(0.34f, 0.36f, 0.40f),
                metallic: 0.66f, roughness: 0.56f, normalScale: 0.95f,
                uvScale: new Vector3(0.42f, 0.42f, 0.42f), worldTriplanar: false),

            "PipeIndustrial" => BuildTriplanarPbr(
                source, _rustAlbedo, _rustNormal, _rustRoughness,
                albedoTint: new Color(0.64f, 0.70f, 0.74f),
                metallic: 0.62f, roughness: 0.54f, normalScale: 0.90f,
                uvScale: new Vector3(0.48f, 0.48f, 0.48f), worldTriplanar: false),

            "ContainerRust" => BuildTriplanarPbr(
                source, _rustAlbedo, _rustNormal, _rustRoughness,
                albedoTint: new Color(0.94f, 0.74f, 0.62f),
                metallic: 0.48f, roughness: 0.76f, normalScale: 1.25f,
                uvScale: new Vector3(0.55f, 0.55f, 0.55f), worldTriplanar: false),

            "ContainerBlue" => BuildTriplanarPbr(
                source, _rustAlbedo, _rustNormal, _rustRoughness,
                albedoTint: new Color(0.44f, 0.70f, 0.92f),
                metallic: 0.44f, roughness: 0.62f, normalScale: 1.20f,
                uvScale: new Vector3(0.55f, 0.55f, 0.55f), worldTriplanar: false),

            "BarrelRustDark" => BuildTriplanarPbr(
                source, _rustAlbedo, _rustNormal, _rustRoughness,
                albedoTint: new Color(0.76f, 0.56f, 0.48f),
                metallic: 0.46f, roughness: 0.78f, normalScale: 1.10f,
                uvScale: new Vector3(1.1f, 1.1f, 1.1f), worldTriplanar: false),

            "BarrelRustOrange" => BuildTriplanarPbr(
                source, _rustAlbedo, _rustNormal, _rustRoughness,
                albedoTint: new Color(1.08f, 0.76f, 0.54f),
                metallic: 0.40f, roughness: 0.72f, normalScale: 1.10f,
                uvScale: new Vector3(1.1f, 1.1f, 1.1f), worldTriplanar: false),

            "ContainerFloor" => BuildTriplanarPbr(
                source, _woodAlbedo, _woodNormal, _woodRoughness,
                albedoTint: new Color(0.86f, 0.78f, 0.68f),
                metallic: 0.0f, roughness: 0.88f, normalScale: 1.00f,
                uvScale: new Vector3(0.55f, 0.55f, 0.55f), worldTriplanar: false),

            "CarbonFiber" or "CarbonMatte" => BuildTriplanarPbr(
                source, _carbonAlbedo, _carbonNormal, _carbonRoughness,
                albedoTint: new Color(0.90f, 0.92f, 0.96f),
                metallic: 0.20f, roughness: 0.36f, normalScale: 0.85f,
                uvScale: new Vector3(2.0f, 2.0f, 2.0f), worldTriplanar: false),

            "GravelBerm" => BuildTriplanarPbr(
                source, _gravelAlbedo, _gravelNormal, _gravelRoughness,
                albedoTint: new Color(0.92f, 0.88f, 0.82f),
                metallic: 0.0f, roughness: 0.92f, normalScale: 1.25f,
                uvScale: new Vector3(0.18f, 0.18f, 0.18f), worldTriplanar: true),

            _ => null,
        };

        if (built is not null)
        {
            built.ResourceName = matName + "_PBR";
            _pbrMaterialCache[matName] = built;
        }

        return built;
    }

    private static StandardMaterial3D? BuildTriplanarPbr(
        StandardMaterial3D source,
        Texture2D? albedo,
        Texture2D? normal,
        Texture2D? roughnessTex,
        Color albedoTint,
        float metallic,
        float roughness,
        float normalScale,
        Vector3 uvScale,
        bool worldTriplanar)
    {
        if (albedo is null && normal is null && roughnessTex is null)
        {
            return null;
        }

        var mat = (StandardMaterial3D)source.Duplicate();
        mat.AlbedoColor = albedoTint;
        mat.AlbedoTexture = albedo;
        mat.Metallic = metallic;
        mat.Roughness = roughness;
        if (roughnessTex is not null)
        {
            mat.RoughnessTexture = roughnessTex;
            mat.RoughnessTextureChannel = BaseMaterial3D.TextureChannel.Red;
        }

        if (normal is not null)
        {
            mat.NormalEnabled = true;
            mat.NormalTexture = normal;
            mat.NormalScale = normalScale;
        }

        mat.Uv1Triplanar = true;
        mat.Uv1WorldTriplanar = worldTriplanar;
        mat.Uv1Scale = uvScale;
        mat.TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic;
        return mat;
    }

    private static bool ShouldPreserveOriginalMaterial(string matName) =>
        matName.Contains("GateLed", StringComparison.OrdinalIgnoreCase)
        || matName.Contains("PadMarker", StringComparison.OrdinalIgnoreCase)
        || matName.Contains("MStripe", StringComparison.OrdinalIgnoreCase)
        || matName.Contains("PaintWhite", StringComparison.OrdinalIgnoreCase)
        || matName.Contains("Hazard", StringComparison.OrdinalIgnoreCase)
        || matName.Contains("CraneYellow", StringComparison.OrdinalIgnoreCase)
        || matName.Contains("HighBayLamp", StringComparison.OrdinalIgnoreCase)
        || matName.Contains("TreeFoliage", StringComparison.OrdinalIgnoreCase)
        || matName.Contains("RubberTire", StringComparison.OrdinalIgnoreCase)
        || matName.Contains("StadiumLamp", StringComparison.OrdinalIgnoreCase)
        || matName.Contains("Scoreboard", StringComparison.OrdinalIgnoreCase);

    private void LoadPbrTextures()
    {
        if (_texturesLoaded)
        {
            return;
        }

        _texturesLoaded = true;
        _concreteAlbedo = TryLoadTexture(ConcreteAlbedoPath);
        _concreteNormal = TryLoadTexture(ConcreteNormalPath);
        _concreteRoughness = TryLoadTexture(ConcreteRoughnessPath);

        _rustAlbedo = TryLoadTexture(RustAlbedoPath);
        _rustNormal = TryLoadTexture(RustNormalPath);
        _rustRoughness = TryLoadTexture(RustRoughnessPath);

        _woodAlbedo = TryLoadTexture(WoodAlbedoPath);
        _woodNormal = TryLoadTexture(WoodNormalPath);
        _woodRoughness = TryLoadTexture(WoodRoughnessPath);

        _carbonAlbedo = TryLoadTexture(CarbonAlbedoPath);
        _carbonNormal = TryLoadTexture(CarbonNormalPath);
        _carbonRoughness = TryLoadTexture(CarbonRoughnessPath);

        _gravelAlbedo = TryLoadTexture(GravelAlbedoPath);
        _gravelNormal = TryLoadTexture(GravelNormalPath);
        _gravelRoughness = TryLoadTexture(GravelRoughnessPath);
    }

    private static Texture2D? TryLoadTexture(string path) =>
        ResourceLoader.Exists(path) ? ResourceLoader.Load<Texture2D>(path) : null;

    private static bool HasExistingStaticBody(Node node)
    {
        foreach (Node child in node.GetChildren())
        {
            if (child is StaticBody3D)
            {
                return true;
            }
        }

        return false;
    }

    private void ConfigureCreatedStaticBody(MeshInstance3D meshInstance)
    {
        _solidPhysicsMaterial ??= new PhysicsMaterial
        {
            Friction = 0.70f,
            Bounce = 0.20f,
        };

        foreach (Node child in meshInstance.GetChildren())
        {
            if (child is not StaticBody3D body)
            {
                continue;
            }

            body.CollisionLayer = 1;
            body.CollisionMask = 1;
            body.PhysicsMaterialOverride ??= _solidPhysicsMaterial;

            foreach (Node shapeNode in body.GetChildren())
            {
                if (shapeNode is not CollisionShape3D collisionShape)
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
}
