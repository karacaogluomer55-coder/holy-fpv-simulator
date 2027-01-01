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

public enum RenderScaleMode
{
    Native100 = 0,
    FsrQuality80 = 1,
    FsrPerformance67 = 2,
}

/// <summary>
/// Reusable per-map Forward+ lighting, atmosphere, sky, puddle-wetness, reflection probe,
/// and night floodlight controller shared across BandoFactory and future arenas (e.g. StadiumArena).
/// </summary>
public partial class AtmosphereController : Node
{
    private readonly List<Light3D> _nightLights = new();
    private readonly List<Light3D> _interiorFillLights = new();
    private readonly List<ReflectionProbe> _reflectionProbes = new();
    private readonly List<ShaderMaterial> _wetGroundMaterials = new();
    private readonly List<MeshInstance3D> _skylightGodRays = new();

    private WorldEnvironment? _worldEnv;
    private DirectionalLight3D? _sunLight;
    private DirectionalLight3D? _skyBounceLight;
    private CpuParticles3D? _ambientDustMotes;
    private bool _discovered;
    private TimeOfDayPreset? _lastAppliedTimeOfDay;
    private bool _probeRefreshPending;

    public GraphicsQualityPreset ActiveQuality { get; private set; } = GraphicsQualityPreset.High;

    public TimeOfDayPreset ActiveTimeOfDay { get; private set; } = TimeOfDayPreset.GoldenHour;

    public RenderScaleMode ActiveRenderScaleMode { get; private set; } = RenderScaleMode.Native100;

    public bool NightLightsEnabled { get; private set; }

    public float ActivePuddleWetness { get; private set; } = 0.62f;

    /// <summary>
    /// Normalized world-space vector pointing toward the active directional sun/moon disc.
    /// </summary>
    public Vector3 ActiveSunDirection { get; private set; } = new Vector3(-0.779f, 0.342f, 0.525f).Normalized();

    /// <summary>
    /// Optical sun lens glare base intensity for the current Time of Day (0 in NightNeon).
    /// </summary>
    public float ActiveSunGlareIntensity { get; private set; } = 0.82f;

    /// <summary>
    /// Optical sun lens glare tint color for the current Time of Day.
    /// </summary>
    public Color ActiveSunGlareColor { get; private set; } = new(1.0f, 0.78f, 0.44f);

    public bool HasPhysicalSkyShader
    {
        get
        {
            EnsureDiscovered();
            if (_worldEnv?.Environment?.Sky?.SkyMaterial is ShaderMaterial sm && sm.Shader is not null)
            {
                return sm.Shader.ResourcePath.Contains("realistic_sky", StringComparison.OrdinalIgnoreCase);
            }

            return false;
        }
    }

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
        Apply(ActiveQuality, ActiveTimeOfDay, GetViewport(), ActiveRenderScaleMode);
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
    /// shadows, MSAA/FXAA, FSR 1.0 3D render scale) and Time of Day lighting/sky/wetness/floodlights.
    /// </summary>
    public void Apply(
        GraphicsQualityPreset quality,
        TimeOfDayPreset timeOfDay,
        Viewport? viewport = null,
        RenderScaleMode renderScaleMode = RenderScaleMode.Native100)
    {
        EnsureDiscovered();
        bool timeOfDayChanged = _lastAppliedTimeOfDay.HasValue && _lastAppliedTimeOfDay.Value != timeOfDay;
        ActiveQuality = quality;
        ActiveTimeOfDay = timeOfDay;
        ActiveRenderScaleMode = renderScaleMode;
        _lastAppliedTimeOfDay = timeOfDay;

        GodotEnvironment? env = _worldEnv?.Environment;
        Material? rawSkyMat = env?.Sky?.SkyMaterial;
        ShaderMaterial? skyShaderMat = rawSkyMat as ShaderMaterial;
        ProceduralSkyMaterial? skyProcMat = rawSkyMat as ProceduralSkyMaterial;

        ApplyTimeOfDayLighting(timeOfDay, env, skyShaderMat, skyProcMat);
        ApplyQualityTier(quality, timeOfDay, renderScaleMode, env, viewport ?? (IsInsideTree() ? GetViewport() : null));
        ApplySkylightGodRays(timeOfDay, quality);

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
        ShaderMaterial? skyShaderMat,
        ProceduralSkyMaterial? skyMat)
    {
        float puddleWetness;
        bool enableNightLights;
        float probeMultiplier;
        float interiorFillEnergy;

        switch (timeOfDay)
        {
            case TimeOfDayPreset.OvercastWet:
                puddleWetness = 0.92f;
                enableNightLights = false;
                probeMultiplier = 1.15f;
                interiorFillEnergy = 6.5f;
                ActiveSunGlareIntensity = 0.14f;
                ActiveSunGlareColor = new Color(0.86f, 0.91f, 0.98f);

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
                interiorFillEnergy = 9.5f;
                ActiveSunGlareIntensity = 0.0f;
                ActiveSunGlareColor = Colors.Black;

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
                interiorFillEnergy = 6.2f;
                ActiveSunGlareIntensity = 0.82f;
                ActiveSunGlareColor = new Color(1.0f, 0.78f, 0.44f);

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
                    env.FogSkyAffect = 0.16f;

                    env.VolumetricFogDensity = 0.0065f;
                    env.VolumetricFogAlbedo = new Color(0.96f, 0.82f, 0.66f);
                    env.VolumetricFogEmission = new Color(0.12f, 0.07f, 0.04f);
                    env.VolumetricFogEmissionEnergy = 0.12f;
                    env.VolumetricFogAnisotropy = 0.62f;
                    env.VolumetricFogLength = 110f;
                    env.VolumetricFogSkyAffect = 0.10f;
                }

                break;
        }

        // DirectionalLight3D shines along -Z, so +Z points directly toward the sun/moon in the sky
        if (_sunLight is not null && GodotObject.IsInstanceValid(_sunLight))
        {
            Vector3 towardLight = (_sunLight.IsInsideTree() ? _sunLight.GlobalBasis.Z : _sunLight.Basis.Z);
            if (towardLight.LengthSquared() > 1e-6f)
            {
                ActiveSunDirection = towardLight.Normalized();
            }
        }

        if (skyShaderMat is not null && GodotObject.IsInstanceValid(skyShaderMat))
        {
            ApplyPhysicalSkyUniforms(skyShaderMat, timeOfDay, ActiveSunDirection);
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

        foreach (Light3D fillLight in _interiorFillLights)
        {
            if (GodotObject.IsInstanceValid(fillLight))
            {
                fillLight.LightEnergy = interiorFillEnergy;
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

    private static void ApplyPhysicalSkyUniforms(ShaderMaterial skyMat, TimeOfDayPreset timeOfDay, Vector3 sunDir)
    {
        skyMat.SetShaderParameter("sun_dir", sunDir);

        switch (timeOfDay)
        {
            case TimeOfDayPreset.OvercastWet:
                skyMat.SetShaderParameter("sky_tint", new Color(0.24f, 0.29f, 0.36f));
                skyMat.SetShaderParameter("horizon_tint", new Color(0.56f, 0.61f, 0.68f));
                skyMat.SetShaderParameter("ground_tint", new Color(0.11f, 0.13f, 0.15f));
                skyMat.SetShaderParameter("sun_color", new Color(0.86f, 0.91f, 0.98f));
                skyMat.SetShaderParameter("sun_energy", 0.26f);
                skyMat.SetShaderParameter("cloud_coverage", 0.84f);
                skyMat.SetShaderParameter("cloud_density", 1.18f);
                skyMat.SetShaderParameter("cloud_speed", 0.018f);
                skyMat.SetShaderParameter("cloud_lit_color", new Color(0.76f, 0.81f, 0.87f));
                skyMat.SetShaderParameter("cloud_shadow_color", new Color(0.24f, 0.28f, 0.34f));
                skyMat.SetShaderParameter("star_intensity", 0.0f);
                skyMat.SetShaderParameter("moon_intensity", 0.0f);
                break;

            case TimeOfDayPreset.NightNeon:
                skyMat.SetShaderParameter("moon_dir", sunDir);
                skyMat.SetShaderParameter("sky_tint", new Color(0.016f, 0.030f, 0.072f));
                skyMat.SetShaderParameter("horizon_tint", new Color(0.085f, 0.145f, 0.265f));
                skyMat.SetShaderParameter("ground_tint", new Color(0.018f, 0.022f, 0.036f));
                skyMat.SetShaderParameter("sun_color", new Color(0.58f, 0.76f, 1.0f));
                skyMat.SetShaderParameter("sun_energy", 0.0f);
                skyMat.SetShaderParameter("cloud_coverage", 0.36f);
                skyMat.SetShaderParameter("cloud_density", 0.68f);
                skyMat.SetShaderParameter("cloud_speed", 0.010f);
                skyMat.SetShaderParameter("cloud_lit_color", new Color(0.22f, 0.34f, 0.54f));
                skyMat.SetShaderParameter("cloud_shadow_color", new Color(0.04f, 0.06f, 0.11f));
                skyMat.SetShaderParameter("star_intensity", 1.25f);
                skyMat.SetShaderParameter("moon_intensity", 1.15f);
                break;

            default: // GoldenHour
                skyMat.SetShaderParameter("sky_tint", new Color(0.10f, 0.24f, 0.50f));
                skyMat.SetShaderParameter("horizon_tint", new Color(0.98f, 0.54f, 0.25f));
                skyMat.SetShaderParameter("ground_tint", new Color(0.10f, 0.11f, 0.13f));
                skyMat.SetShaderParameter("sun_color", new Color(1.0f, 0.84f, 0.56f));
                skyMat.SetShaderParameter("sun_energy", 1.05f);
                skyMat.SetShaderParameter("cloud_coverage", 0.50f);
                skyMat.SetShaderParameter("cloud_density", 0.92f);
                skyMat.SetShaderParameter("cloud_speed", 0.012f);
                skyMat.SetShaderParameter("cloud_lit_color", new Color(1.0f, 0.84f, 0.60f));
                skyMat.SetShaderParameter("cloud_shadow_color", new Color(0.26f, 0.28f, 0.42f));
                skyMat.SetShaderParameter("star_intensity", 0.0f);
                skyMat.SetShaderParameter("moon_intensity", 0.0f);
                break;
        }
    }

    private void ApplyQualityTier(
        GraphicsQualityPreset quality,
        TimeOfDayPreset timeOfDay,
        RenderScaleMode renderScaleMode,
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

            default: // High (Forward+ Default Showcase — tuned for 75+ FPS on Vega 8 iGPU)
                shadows = true;
                shadowMode = DirectionalLight3D.ShadowMode.Parallel2Splits;
                glow = true;
                ssr = true;
                ssrSteps = 12;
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
            ApplyRenderScaleToViewport(viewport, renderScaleMode, renderScale);
        }
    }

    public static void ApplyRenderScaleToViewport(
        Viewport viewport,
        RenderScaleMode renderScaleMode,
        float qualityFallbackScale = 1.0f)
    {
        switch (renderScaleMode)
        {
            case RenderScaleMode.FsrQuality80:
                viewport.Scaling3DMode = Viewport.Scaling3DModeEnum.Fsr;
                viewport.Scaling3DScale = 0.80f;
                viewport.FsrSharpness = 0.35f;
                break;

            case RenderScaleMode.FsrPerformance67:
                viewport.Scaling3DMode = Viewport.Scaling3DModeEnum.Fsr;
                viewport.Scaling3DScale = 0.67f;
                viewport.FsrSharpness = 0.35f;
                break;

            default: // Native100 — honor explicit 100% native resolution across all quality tiers
                _ = qualityFallbackScale;
                viewport.Scaling3DMode = Viewport.Scaling3DModeEnum.Bilinear;
                viewport.Scaling3DScale = 1.0f;
                break;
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

        _interiorFillLights.Clear();
        Node? interiorContainer = mapRoot.GetNodeOrNull<Node>("FactoryInteriorLights");
        if (interiorContainer is not null)
        {
            CollectNodesRecursive(interiorContainer, _interiorFillLights);
        }

        // Disable shadow casting on distant outdoor horizon ring meshes (zero shadow map cost!)
        Node? horizonRing = mapRoot.GetNodeOrNull<Node>("BandoHorizonRing");
        if (horizonRing is not null)
        {
            DisableShadowsRecursive(horizonRing);
        }

        // Configure v4.0 WorldPolishDecor (shadowless weeds/distant trees/cables + skylight sunbeam god-rays)
        _skylightGodRays.Clear();
        Node? worldPolish = mapRoot.GetNodeOrNull<Node>("WorldPolishDecor");
        if (worldPolish is not null)
        {
            DisableShadowsRecursive(worldPolish);

            Node? weeds = worldPolish.GetNodeOrNull<Node>("Weeds");
            if (weeds is not null)
            {
                ConfigureVisibilityRangeRecursive(weeds, 95f);
            }

            Node? distantTrees = worldPolish.GetNodeOrNull<Node>("DistantTrees");
            if (distantTrees is not null)
            {
                ConfigureVisibilityRangeRecursive(distantTrees, 180f);
            }

            Node? godRays = worldPolish.GetNodeOrNull<Node>("SkylightGodRays");
            if (godRays is not null)
            {
                CollectNodesRecursive(godRays, _skylightGodRays);
            }
        }

        _reflectionProbes.Clear();
        CollectNodesRecursive(mapRoot, _reflectionProbes);

        _wetGroundMaterials.Clear();
        CollectWetGroundMaterialsRecursive(mapRoot);
    }

    private void ApplySkylightGodRays(TimeOfDayPreset timeOfDay, GraphicsQualityPreset quality)
    {
        if (_skylightGodRays.Count == 0)
        {
            return;
        }

        bool showBeams = timeOfDay != TimeOfDayPreset.NightNeon && quality != GraphicsQualityPreset.Low;
        float intensity = timeOfDay == TimeOfDayPreset.OvercastWet ? 0.065f : 0.22f;
        Color color = timeOfDay == TimeOfDayPreset.OvercastWet
            ? new Color(0.76f, 0.84f, 0.94f)
            : new Color(1.0f, 0.80f, 0.48f);

        foreach (MeshInstance3D beam in _skylightGodRays)
        {
            if (!GodotObject.IsInstanceValid(beam))
            {
                continue;
            }

            beam.Visible = showBeams;
            if (beam.MaterialOverride is ShaderMaterial sm && GodotObject.IsInstanceValid(sm))
            {
                sm.SetShaderParameter("beam_intensity", intensity);
                sm.SetShaderParameter("beam_color", color);
            }
        }
    }

    private static void ConfigureVisibilityRangeRecursive(Node root, float rangeEndM)
    {
        if (root is GeometryInstance3D geom)
        {
            geom.VisibilityRangeEnd = rangeEndM;
            geom.VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Disabled;
        }

        foreach (Node child in root.GetChildren())
        {
            ConfigureVisibilityRangeRecursive(child, rangeEndM);
        }
    }

    private static void DisableShadowsRecursive(Node root)
    {
        if (root is GeometryInstance3D geom)
        {
            geom.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        }

        foreach (Node child in root.GetChildren())
        {
            DisableShadowsRecursive(child);
        }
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
