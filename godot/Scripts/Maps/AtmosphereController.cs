using System;
using System.Collections.Generic;
using Godot;
using HolyFpv.Godot.UI;
using GodotEnvironment = Godot.Environment;

namespace HolyFpv.Godot.Maps;

public enum MapId
{
    BandoFactory = 0,
    StadiumArena = 1,
}

public enum TimeOfDayPreset
{
    GoldenHour = 0,
    OvercastWet = 1,
    NightNeon = 2,
}

/// <summary>
/// Reusable per-map Forward+ lighting, atmosphere, sky, puddle-wetness, reflection probe,
/// and night floodlight controller shared across BandoFactory and future arenas (e.g. StadiumArena).
/// </summary>
public partial class AtmosphereController : Node
{
    private readonly List<Light3D> _nightLights = new();
    private readonly List<ReflectionProbe> _reflectionProbes = new();
    private readonly List<ShaderMaterial> _wetGroundMaterials = new();

    private WorldEnvironment? _worldEnv;
    private DirectionalLight3D? _sunLight;
    private DirectionalLight3D? _skyBounceLight;
    private CpuParticles3D? _ambientDustMotes;
    private bool _discovered;
    private TimeOfDayPreset? _lastAppliedTimeOfDay;
    private bool _probeRefreshPending;

    public GraphicsQualityPreset ActiveQuality { get; private set; } = GraphicsQualityPreset.High;

    public TimeOfDayPreset ActiveTimeOfDay { get; private set; } = TimeOfDayPreset.GoldenHour;

    public bool NightLightsEnabled { get; private set; }

    public float ActivePuddleWetness { get; private set; } = 0.62f;

    public int DiscoveredNightLightCount
    {
        get
        {
            EnsureDiscovered();
            return _nightLights.Count;
        }
    }

    public int DiscoveredReflectionProbeCount
    {
        get
        {
            EnsureDiscovered();
            return _reflectionProbes.Count;
        }
    }

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        EnsureDiscovered();
        Apply(ActiveQuality, ActiveTimeOfDay, GetViewport());
    }

    public override void _Process(double delta)
    {
        if (!_probeRefreshPending)
        {
            return;
        }

        _probeRefreshPending = false;
        foreach (ReflectionProbe probe in _reflectionProbes)
        {
            if (GodotObject.IsInstanceValid(probe))
            {
                probe.UpdateMode = ReflectionProbe.UpdateModeEnum.Once;
            }
        }
    }

    /// <summary>
    /// Applies Forward+ graphics quality tier (SSR, SSAO, Volumetric Fog, SDFGI, ACES Glow,
    /// shadows, MSAA/FXAA, 3D render scale) and Time of Day lighting/sky/wetness/floodlights.
    /// </summary>
    public void Apply(GraphicsQualityPreset quality, TimeOfDayPreset timeOfDay, Viewport? viewport = null)
    {
        EnsureDiscovered();
        bool timeOfDayChanged = _lastAppliedTimeOfDay.HasValue && _lastAppliedTimeOfDay.Value != timeOfDay;
        ActiveQuality = quality;
        ActiveTimeOfDay = timeOfDay;
        _lastAppliedTimeOfDay = timeOfDay;

        GodotEnvironment? env = _worldEnv?.Environment;
        ProceduralSkyMaterial? skyMat = env?.Sky?.SkyMaterial as ProceduralSkyMaterial;

        ApplyTimeOfDayLighting(timeOfDay, env, skyMat);
        ApplyQualityTier(quality, timeOfDay, env, viewport ?? (IsInsideTree() ? GetViewport() : null));

        if (timeOfDayChanged)
        {
            TriggerReflectionProbeRefresh();
        }
    }

    private void TriggerReflectionProbeRefresh()
    {
        bool anyRefreshed = false;
        foreach (ReflectionProbe probe in _reflectionProbes)
        {
            if (!GodotObject.IsInstanceValid(probe) || !probe.Visible)
            {
                continue;
            }

            probe.UpdateMode = ReflectionProbe.UpdateModeEnum.Always;
            anyRefreshed = true;
        }

        if (anyRefreshed)
        {
            _probeRefreshPending = true;
        }
    }

    private void ApplyTimeOfDayLighting(
        TimeOfDayPreset timeOfDay,
        GodotEnvironment? env,
        ProceduralSkyMaterial? skyMat)
    {
        float puddleWetness;
        bool enableNightLights;
        float probeMultiplier;

        switch (timeOfDay)
        {
            case TimeOfDayPreset.OvercastWet:
                puddleWetness = 0.92f;
                enableNightLights = false;
                probeMultiplier = 1.15f;

                if (skyMat is not null)
                {
                    skyMat.SkyTopColor = new Color(0.24f, 0.29f, 0.36f);
                    skyMat.SkyHorizonColor = new Color(0.56f, 0.61f, 0.67f);
                    skyMat.SkyCurve = 0.22f;
                    skyMat.GroundBottomColor = new Color(0.11f, 0.13f, 0.15f);
                    skyMat.GroundHorizonColor = new Color(0.36f, 0.40f, 0.45f);
                    skyMat.GroundCurve = 0.10f;
                    skyMat.SunAngleMax = 45f;
                    skyMat.SunCurve = 0.20f;
                }

                if (_sunLight is not null && GodotObject.IsInstanceValid(_sunLight))
                {
                    _sunLight.RotationDegrees = new Vector3(-46f, -38f, 0f);
                    _sunLight.LightColor = new Color(0.84f, 0.90f, 0.98f);
                    _sunLight.LightEnergy = 1.28f;
                }

                if (_skyBounceLight is not null && GodotObject.IsInstanceValid(_skyBounceLight))
                {
                    _skyBounceLight.RotationDegrees = new Vector3(-35f, 140f, 0f);
                    _skyBounceLight.LightColor = new Color(0.58f, 0.66f, 0.76f);
                    _skyBounceLight.LightEnergy = 0.42f;
                }

                if (env is not null)
                {
                    env.AmbientLightSkyContribution = 0.90f;
                    env.AmbientLightEnergy = 0.72f;
                    env.AmbientLightColor = new Color(0.52f, 0.57f, 0.63f);
                    env.TonemapMode = GodotEnvironment.ToneMapper.Aces;
                    env.TonemapExposure = 1.02f;
                    env.TonemapWhite = 6.0f;

                    env.GlowIntensity = 0.48f;
                    env.GlowStrength = 0.80f;
                    env.GlowBloom = 0.10f;
                    env.GlowHdrThreshold = 1.12f;

                    env.FogLightColor = new Color(0.55f, 0.60f, 0.66f);
                    env.FogLightEnergy = 0.68f;
                    env.FogSunScatter = 0.08f;
                    env.FogDensity = 0.0022f;
                    env.FogSkyAffect = 0.48f;

                    env.VolumetricFogDensity = 0.010f;
                    env.VolumetricFogAlbedo = new Color(0.66f, 0.72f, 0.78f);
                    env.VolumetricFogEmission = new Color(0.06f, 0.08f, 0.10f);
                    env.VolumetricFogEmissionEnergy = 0.10f;
                    env.VolumetricFogAnisotropy = 0.35f;
                    env.VolumetricFogLength = 140f;
                    env.VolumetricFogSkyAffect = 0.30f;
                }

                break;

            case TimeOfDayPreset.NightNeon:
                puddleWetness = 0.84f;
                enableNightLights = true;
                probeMultiplier = 1.20f;

                if (skyMat is not null)
                {
                    skyMat.SkyTopColor = new Color(0.022f, 0.038f, 0.082f);
                    skyMat.SkyHorizonColor = new Color(0.095f, 0.16f, 0.28f);
                    skyMat.SkyCurve = 0.20f;
                    skyMat.GroundBottomColor = new Color(0.02f, 0.025f, 0.038f);
                    skyMat.GroundHorizonColor = new Color(0.06f, 0.09f, 0.15f);
                    skyMat.GroundCurve = 0.09f;
                    skyMat.SunAngleMax = 14f;
                    skyMat.SunCurve = 0.05f;
                }

                if (_sunLight is not null && GodotObject.IsInstanceValid(_sunLight))
                {
                    _sunLight.RotationDegrees = new Vector3(-38f, 125f, 0f);
                    _sunLight.LightColor = new Color(0.52f, 0.72f, 1.0f);
                    _sunLight.LightEnergy = 0.56f;
                }

                if (_skyBounceLight is not null && GodotObject.IsInstanceValid(_skyBounceLight))
                {
                    _skyBounceLight.RotationDegrees = new Vector3(-28f, -55f, 0f);
                    _skyBounceLight.LightColor = new Color(0.24f, 0.44f, 0.72f);
                    _skyBounceLight.LightEnergy = 0.24f;
                }

                if (env is not null)
                {
                    env.AmbientLightSkyContribution = 0.62f;
                    env.AmbientLightEnergy = 0.52f;
                    env.AmbientLightColor = new Color(0.14f, 0.22f, 0.36f);
                    env.TonemapMode = GodotEnvironment.ToneMapper.Aces;
                    env.TonemapExposure = 1.24f;
                    env.TonemapWhite = 6.0f;

                    env.GlowIntensity = 0.85f;
                    env.GlowStrength = 1.05f;
                    env.GlowBloom = 0.24f;
                    env.GlowHdrThreshold = 0.92f;

                    env.FogLightColor = new Color(0.07f, 0.12f, 0.22f);
                    env.FogLightEnergy = 0.55f;
                    env.FogSunScatter = 0.05f;
                    env.FogDensity = 0.0020f;
                    env.FogSkyAffect = 0.45f;

                    env.VolumetricFogDensity = 0.0115f;
                    env.VolumetricFogAlbedo = new Color(0.24f, 0.36f, 0.52f);
                    env.VolumetricFogEmission = new Color(0.03f, 0.06f, 0.12f);
                    env.VolumetricFogEmissionEnergy = 0.18f;
                    env.VolumetricFogAnisotropy = 0.58f;
                    env.VolumetricFogLength = 145f;
                    env.VolumetricFogSkyAffect = 0.28f;
                }

                break;

            default: // GoldenHour
                puddleWetness = 0.62f;
                enableNightLights = false;
                probeMultiplier = 1.0f;

                if (skyMat is not null)
                {
                    skyMat.SkyTopColor = new Color(0.11f, 0.24f, 0.46f);
                    skyMat.SkyHorizonColor = new Color(0.96f, 0.56f, 0.28f);
                    skyMat.SkyCurve = 0.14f;
                    skyMat.GroundBottomColor = new Color(0.10f, 0.11f, 0.13f);
                    skyMat.GroundHorizonColor = new Color(0.58f, 0.40f, 0.28f);
                    skyMat.GroundCurve = 0.08f;
                    skyMat.SunAngleMax = 28f;
                    skyMat.SunCurve = 0.08f;
                }

                if (_sunLight is not null && GodotObject.IsInstanceValid(_sunLight))
                {
                    _sunLight.RotationDegrees = new Vector3(-20f, -56f, 0f);
                    _sunLight.LightColor = new Color(1.0f, 0.82f, 0.58f);
                    _sunLight.LightEnergy = 2.35f;
                }

                if (_skyBounceLight is not null && GodotObject.IsInstanceValid(_skyBounceLight))
                {
                    _skyBounceLight.RotationDegrees = new Vector3(-32f, 124f, 0f);
                    _skyBounceLight.LightColor = new Color(0.46f, 0.66f, 0.94f);
                    _skyBounceLight.LightEnergy = 0.30f;
                }

                if (env is not null)
                {
                    env.AmbientLightSkyContribution = 0.82f;
                    env.AmbientLightEnergy = 0.58f;
                    env.AmbientLightColor = new Color(0.32f, 0.34f, 0.38f);
                    env.TonemapMode = GodotEnvironment.ToneMapper.Aces;
                    env.TonemapExposure = 1.05f;
                    env.TonemapWhite = 6.0f;

                    env.GlowIntensity = 0.55f;
                    env.GlowStrength = 0.88f;
                    env.GlowBloom = 0.14f;
                    env.GlowHdrThreshold = 1.10f;

                    env.FogLightColor = new Color(0.90f, 0.64f, 0.44f);
                    env.FogLightEnergy = 0.72f;
                    env.FogSunScatter = 0.35f;
                    env.FogDensity = 0.0014f;
                    env.FogSkyAffect = 0.32f;

                    env.VolumetricFogDensity = 0.0065f;
                    env.VolumetricFogAlbedo = new Color(0.96f, 0.82f, 0.66f);
                    env.VolumetricFogEmission = new Color(0.12f, 0.07f, 0.04f);
                    env.VolumetricFogEmissionEnergy = 0.12f;
                    env.VolumetricFogAnisotropy = 0.62f;
                    env.VolumetricFogLength = 150f;
                    env.VolumetricFogSkyAffect = 0.22f;
                }

                break;
        }

        NightLightsEnabled = enableNightLights;
        ActivePuddleWetness = puddleWetness;

        foreach (Light3D light in _nightLights)
        {
            if (GodotObject.IsInstanceValid(light))
            {
                light.Visible = enableNightLights;
            }
        }

        foreach (ShaderMaterial mat in _wetGroundMaterials)
        {
            if (GodotObject.IsInstanceValid(mat))
            {
                mat.SetShaderParameter("puddle_wetness", puddleWetness);
            }
        }

        foreach (ReflectionProbe probe in _reflectionProbes)
        {
            if (GodotObject.IsInstanceValid(probe))
            {
                probe.Intensity = probeMultiplier;
            }
        }
    }

    private void ApplyQualityTier(
        GraphicsQualityPreset quality,
        TimeOfDayPreset timeOfDay,
        GodotEnvironment? env,
        Viewport? viewport)
    {
        bool shadows;
        DirectionalLight3D.ShadowMode shadowMode;
        bool glow;
        bool ssr;
        int ssrSteps;
        bool ssao;
        float ssaoRadius;
        float ssaoIntensity;
        bool volumetricFog;
        bool sdfgi;
        bool probesVisible;
        float probeQualityBoost;
        bool nightShadows;
        bool dustEnabled;
        Viewport.Msaa msaa;
        Viewport.ScreenSpaceAAEnum ssaa;
        float renderScale;

        switch (quality)
        {
            case GraphicsQualityPreset.Low:
                shadows = false;
                shadowMode = DirectionalLight3D.ShadowMode.Orthogonal;
                glow = false;
                ssr = false;
                ssrSteps = 16;
                ssao = false;
                ssaoRadius = 0.8f;
                ssaoIntensity = 1.0f;
                volumetricFog = false;
                sdfgi = false;
                probesVisible = false;
                probeQualityBoost = 0.0f;
                nightShadows = false;
                dustEnabled = false;
                msaa = Viewport.Msaa.Disabled;
                ssaa = Viewport.ScreenSpaceAAEnum.Disabled;
                renderScale = 0.75f;
                break;

            case GraphicsQualityPreset.Medium:
                shadows = true;
                shadowMode = DirectionalLight3D.ShadowMode.Parallel2Splits;
                glow = true;
                ssr = false;
                ssrSteps = 32;
                ssao = true;
                ssaoRadius = 0.9f;
                ssaoIntensity = 1.25f;
                volumetricFog = false;
                sdfgi = false;
                probesVisible = true;
                probeQualityBoost = 0.90f;
                nightShadows = false;
                dustEnabled = true;
                msaa = Viewport.Msaa.Disabled;
                ssaa = Viewport.ScreenSpaceAAEnum.Fxaa;
                renderScale = 1.0f;
                break;

            case GraphicsQualityPreset.Ultra:
                shadows = true;
                shadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits;
                glow = true;
                ssr = true;
                ssrSteps = 64;
                ssao = true;
                ssaoRadius = 1.25f;
                ssaoIntensity = 1.85f;
                volumetricFog = true;
                sdfgi = true;
                probesVisible = true;
                probeQualityBoost = 1.25f;
                nightShadows = true;
                dustEnabled = true;
                msaa = Viewport.Msaa.Msaa2X;
                ssaa = Viewport.ScreenSpaceAAEnum.Fxaa;
                renderScale = 1.0f;
                break;

            default: // High (Forward+ Default Showcase — tuned for 60+ FPS on Vega 8 iGPU)
                shadows = true;
                shadowMode = DirectionalLight3D.ShadowMode.Parallel2Splits;
                glow = true;
                ssr = true;
                ssrSteps = 20;
                ssao = true;
                ssaoRadius = 1.00f;
                ssaoIntensity = 1.45f;
                volumetricFog = true;
                sdfgi = false;
                probesVisible = true;
                probeQualityBoost = 1.12f;
                nightShadows = true;
                dustEnabled = true;
                msaa = Viewport.Msaa.Disabled;
                ssaa = Viewport.ScreenSpaceAAEnum.Fxaa;
                renderScale = 1.0f;
                break;
        }

        if (_sunLight is not null && GodotObject.IsInstanceValid(_sunLight))
        {
            _sunLight.ShadowEnabled = shadows;
            _sunLight.DirectionalShadowMode = shadowMode;
        }

        if (env is not null)
        {
            env.GlowEnabled = glow;

            env.SsrEnabled = ssr;
            env.SsrMaxSteps = ssrSteps;
            env.SsrFadeIn = 0.15f;
            env.SsrFadeOut = 2.0f;
            env.SsrDepthTolerance = 0.20f;

            env.SsaoEnabled = ssao;
            env.SsaoRadius = ssaoRadius;
            env.SsaoIntensity = ssaoIntensity;
            env.SsaoDetail = 0.55f;

            env.VolumetricFogEnabled = volumetricFog;
            env.FogEnabled = !volumetricFog || quality != GraphicsQualityPreset.Low;

            env.SdfgiEnabled = sdfgi;
            if (sdfgi)
            {
                env.SdfgiUseOcclusion = true;
                env.SdfgiBounceFeedback = 0.50f;
                env.SdfgiCascades = 4;
                env.SdfgiMinCellSize = 0.40f;
                env.SdfgiEnergy = 0.95f;
            }
        }

        float timeProbeMult = timeOfDay switch
        {
            TimeOfDayPreset.OvercastWet => 1.15f,
            TimeOfDayPreset.NightNeon => 1.20f,
            _ => 1.0f,
        };

        foreach (ReflectionProbe probe in _reflectionProbes)
        {
            if (GodotObject.IsInstanceValid(probe))
            {
                probe.Visible = probesVisible;
                probe.Intensity = timeProbeMult * probeQualityBoost;
            }
        }

        foreach (Light3D light in _nightLights)
        {
            if (GodotObject.IsInstanceValid(light))
            {
                light.ShadowEnabled = nightShadows && light is SpotLight3D;
            }
        }

        if (_ambientDustMotes is not null && GodotObject.IsInstanceValid(_ambientDustMotes))
        {
            _ambientDustMotes.Visible = dustEnabled;
            _ambientDustMotes.Emitting = dustEnabled;
        }

        if (viewport is not null && GodotObject.IsInstanceValid(viewport))
        {
            viewport.Msaa3D = msaa;
            viewport.ScreenSpaceAA = ssaa;
            viewport.Scaling3DScale = renderScale;
        }
    }

    private void EnsureDiscovered()
    {
        if (_discovered)
        {
            return;
        }

        _discovered = true;
        Node mapRoot = GetParent() ?? this;

        _worldEnv = mapRoot.GetNodeOrNull<WorldEnvironment>("WorldEnvironment");
        _sunLight = mapRoot.GetNodeOrNull<DirectionalLight3D>("SunLight");
        _skyBounceLight = mapRoot.GetNodeOrNull<DirectionalLight3D>("SkyBounceLight");
        _ambientDustMotes = mapRoot.GetNodeOrNull<CpuParticles3D>("AmbientDustMotes");

        _nightLights.Clear();
        Node? nightContainer = mapRoot.GetNodeOrNull<Node>("NightLights");
        if (nightContainer is not null)
        {
            CollectNodesRecursive(nightContainer, _nightLights);
        }

        _reflectionProbes.Clear();
        CollectNodesRecursive(mapRoot, _reflectionProbes);

        _wetGroundMaterials.Clear();
        CollectWetGroundMaterialsRecursive(mapRoot);
    }

    private static void CollectNodesRecursive<T>(Node root, List<T> results) where T : Node
    {
        if (root is T typed)
        {
            results.Add(typed);
        }

        foreach (Node child in root.GetChildren())
        {
            CollectNodesRecursive(child, results);
        }
    }

    private void CollectWetGroundMaterialsRecursive(Node root)
    {
        if (root is MeshInstance3D meshInstance)
        {
            TryAddWetShaderMaterial(meshInstance.MaterialOverride as ShaderMaterial);

            if (meshInstance.Mesh is not null)
            {
                int surfaceCount = meshInstance.Mesh.GetSurfaceCount();
                for (int s = 0; s < surfaceCount; s++)
                {
                    TryAddWetShaderMaterial(meshInstance.GetSurfaceOverrideMaterial(s) as ShaderMaterial);
                }
            }
        }

        foreach (Node child in root.GetChildren())
        {
            CollectWetGroundMaterialsRecursive(child);
        }
    }

    private void TryAddWetShaderMaterial(ShaderMaterial? shaderMat)
    {
        if (shaderMat?.Shader is null || _wetGroundMaterials.Contains(shaderMat))
        {
            return;
        }

        string path = shaderMat.Shader.ResourcePath ?? string.Empty;
        bool matchesPath = path.Contains("yard_pbr_wet", StringComparison.OrdinalIgnoreCase)
            || path.Contains("stadium_ground", StringComparison.OrdinalIgnoreCase);
        bool hasWetParam = shaderMat.GetShaderParameter("puddle_wetness").VariantType != Variant.Type.Nil;

        if (matchesPath || hasWetParam)
        {
            _wetGroundMaterials.Add(shaderMat);
        }
    }
}
