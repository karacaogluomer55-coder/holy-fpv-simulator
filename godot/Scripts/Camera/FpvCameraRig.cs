using System;
using Godot;
using HolyFpv.Core.Presets;
using HolyFpv.Core.Video;
using HolyFpv.Godot.Maps;
using HolyFpv.Godot.Simulation;

namespace HolyFpv.Godot.Camera;

public enum CameraViewMode
{
    Fpv,
    Chase,
    LineOfSight,
}

/// <summary>
/// Manages FPV nose-mounted camera (with configurable uptilt, FOV, micro-shake, barrel distortion,
/// and 5.8 GHz Analog VTX / Digital HD / Clean goggle feed shader), smooth spring-damped Chase camera,
/// and launchpad Line-of-Sight tracking camera.
/// </summary>
public partial class FpvCameraRig : Node3D
{
    private const string LensShaderPath = "res://Assets/Shaders/fpv_lens.gdshader";
    private const float MinUptiltDeg = 0f;
    private const float MaxUptiltDeg = 60f;
    private const float MinFovDeg = 85f;
    private const float MaxFovDeg = 145f;
    private const float ChaseBackDistanceM = 1.35f;
    private const float ChaseHeightOffsetM = 0.45f;
    private const float ChaseFovDeg = 82f;
    private const float ChaseSnapDistanceM = 12f;
    private const float SunOcclusionRaycastIntervalSec = 1f / 30f;
    private const float SunOcclusionRayDistanceM = 350f;
    private const float SunVisibilitySmoothTauSec = 0.08f;

    private static readonly Vector3 FpvNoseLocalOffset = new(0f, 0.052f, -0.095f);
    private static readonly Vector3 DefaultLosOrigin = new(0f, 1.8f, 22.5f);

    private CameraViewMode _viewMode = CameraViewMode.Fpv;
    private VideoFeedMode _videoMode = VideoFeedMode.AnalogVtx;
    private float _analogStaticScale = 1.0f;
    private float _uptiltDeg = 25f;
    private float _fovDeg = 115f;
    private bool _fisheyeEnabled = true;
    private bool _sunGlareEnabled = true;
    private bool _analogGoggleMaskEnabled = true;
    private bool _overlaySuppressed;

    private Camera3D? _camera;
    private CanvasLayer? _lensLayer;
    private ColorRect? _lensRect;
    private ShaderMaterial? _lensMaterial;
    private AtmosphereController? _atmosphere;

    private VtxSignalState _lastVtxSignal;
    private Vector3 _chasePosition = new(0f, 0.85f, 21.35f);
    private Vector3 _chaseForward = Vector3.Forward;
    private bool _chaseInitialized;
    private float _shakePhase;
    private bool _initialized;

    // Raycast-occluded sun lens glare state (30 Hz zero-alloc cached query)
    private PhysicsRayQueryParameters3D? _sunRayQuery;
    private global::Godot.Collections.Array<Rid>? _sunExcludeArray;
    private float _sunRayAccumSec = SunOcclusionRaycastIntervalSec;
    private bool _sunUnobstructed;
    private float _sunVisibility;
    private float _currentSunGlareStrength;

    public CameraViewMode ViewMode
    {
        get => _viewMode;
        set
        {
            _viewMode = value;
            if (_viewMode == CameraViewMode.Chase)
            {
                _chaseInitialized = false;
            }

            UpdateLensOverlayVisibility();
        }
    }

    public VideoFeedMode VideoMode
    {
        get => _videoMode;
        set
        {
            _videoMode = value;
            SyncVideoUniforms();
            UpdateLensOverlayVisibility();
        }
    }

    public float AnalogStaticScale
    {
        get => _analogStaticScale;
        set
        {
            _analogStaticScale = float.IsFinite(value) ? Math.Clamp(value, 0f, 1.5f) : 1.0f;
            SyncVideoUniforms();
        }
    }

    public float UptiltDeg
    {
        get => _uptiltDeg;
        set => _uptiltDeg = Math.Clamp(float.IsFinite(value) ? value : 25f, MinUptiltDeg, MaxUptiltDeg);
    }

    public float FovDeg
    {
        get => _fovDeg;
        set
        {
            _fovDeg = Math.Clamp(float.IsFinite(value) ? value : 115f, MinFovDeg, MaxFovDeg);
            if (_camera is not null && _viewMode == CameraViewMode.Fpv)
            {
                _camera.Fov = _fovDeg;
            }
        }
    }

    public bool FisheyeEnabled
    {
        get => _fisheyeEnabled;
        set
        {
            _fisheyeEnabled = value;
            SyncVideoUniforms();
            UpdateLensOverlayVisibility();
        }
    }

    public bool SunGlareEnabled
    {
        get => _sunGlareEnabled;
        set
        {
            _sunGlareEnabled = value;
            if (!_sunGlareEnabled)
            {
                ClearSunLensGlare();
            }

            UpdateLensOverlayVisibility();
        }
    }

    public bool AnalogGoggleMaskEnabled
    {
        get => _analogGoggleMaskEnabled;
        set
        {
            _analogGoggleMaskEnabled = value;
            SyncVideoUniforms();
            UpdateLensOverlayVisibility();
        }
    }

    public bool AnalogGoggleMask
    {
        get => AnalogGoggleMaskEnabled;
        set => AnalogGoggleMaskEnabled = value;
    }

    /// <summary>
    /// Suppresses the FPV lens/analog goggle overlay while an external camera (e.g., Main Menu orbit) is active.
    /// </summary>
    public bool OverlaySuppressed
    {
        get => _overlaySuppressed;
        set
        {
            _overlaySuppressed = value;
            UpdateLensOverlayVisibility();
        }
    }

    public bool IsLensOverlayVisible => _lensLayer is not null && _lensLayer.Visible;

    public VtxSignalState LastVtxSignal => _lastVtxSignal;

    public float SunVisibility => _sunVisibility;

    public float SunGlareStrength => _currentSunGlareStrength;

    public bool IsSunUnobstructed => _sunUnobstructed;

    public Vector3 LineOfSightOrigin { get; set; } = DefaultLosOrigin;

    public Camera3D ActiveCamera
    {
        get
        {
            EnsureInitialized();
            return _camera!;
        }
    }

    public override void _Ready()
    {
        EnsureInitialized();
    }

    public void SetAtmosphere(AtmosphereController? atmosphere)
    {
        _atmosphere = atmosphere;
    }

    public void ApplyDroneCameraSettings(QuadParameters quad)
    {
        ArgumentNullException.ThrowIfNull(quad);
        EnsureInitialized();
        UptiltDeg = quad.CameraUptiltDeg;
        FovDeg = quad.CameraFovDeg;
    }

    public void ApplyVtxSignal(VtxSignalState signal)
    {
        EnsureInitialized();
        _lastVtxSignal = signal;
        SyncVideoUniforms();
        UpdateLensOverlayVisibility();
    }

    public void AdjustUptilt(float deltaDeg)
    {
        if (!float.IsFinite(deltaDeg))
        {
            return;
        }

        UptiltDeg = Math.Clamp(_uptiltDeg + deltaDeg, MinUptiltDeg, MaxUptiltDeg);
    }

    public CameraViewMode CycleViewMode()
    {
        ViewMode = _viewMode switch
        {
            CameraViewMode.Fpv => CameraViewMode.Chase,
            CameraViewMode.Chase => CameraViewMode.LineOfSight,
            _ => CameraViewMode.Fpv,
        };
        return ViewMode;
    }

    public void UpdateCamera(DroneRig drone, float shakeIntensity, float speedMps, float dt)
    {
        if (drone is null)
        {
            return;
        }

        EnsureInitialized();
        float safeDt = float.IsFinite(dt) && dt > 0f ? Math.Clamp(dt, 0f, 0.1f) : 1f / 60f;
        float clampedShake = float.IsFinite(shakeIntensity) ? Math.Clamp(shakeIntensity, 0f, 1f) : 0f;
        float safeSpeed = float.IsFinite(speedMps) ? MathF.Max(0f, speedMps) : 0f;

        Transform3D droneTf = drone.GlobalTransform;

        switch (_viewMode)
        {
            case CameraViewMode.Fpv:
                UpdateFpvCamera(droneTf, clampedShake, safeSpeed, safeDt);
                UpdateSunLensGlare(drone, safeDt);
                break;

            case CameraViewMode.Chase:
                UpdateChaseCamera(droneTf, safeDt);
                ClearSunLensGlare();
                break;

            case CameraViewMode.LineOfSight:
                UpdateLineOfSightCamera(droneTf.Origin);
                ClearSunLensGlare();
                break;
        }

        UpdateLensOverlayVisibility();
    }

    private void UpdateFpvCamera(Transform3D droneTf, float shakeIntensity, float speedMps, float dt)
    {
        Vector3 worldPos = droneTf * FpvNoseLocalOffset;
        Basis droneRot = droneTf.Basis.Orthonormalized();
        Basis uptiltBasis = Basis.FromEuler(new Vector3(Mathf.DegToRad(_uptiltDeg), 0f, 0f));

        _shakePhase += dt * 55f;
        if (_shakePhase > Mathf.Tau * 100f)
        {
            _shakePhase -= Mathf.Tau * 100f;
        }

        float shakeAmpRad = shakeIntensity * 0.018f;
        Basis shakeBasis = shakeAmpRad > 1e-5f
            ? Basis.FromEuler(new Vector3(
                MathF.Sin(_shakePhase) * shakeAmpRad,
                MathF.Sin((_shakePhase * 1.73f) + 1.1f) * shakeAmpRad * 0.7f,
                MathF.Sin((_shakePhase * 2.41f) + 2.3f) * shakeAmpRad))
            : Basis.Identity;

        _camera!.GlobalTransform = new Transform3D(droneRot * uptiltBasis * shakeBasis, worldPos);
        _camera.Fov = _fovDeg;

        if (_lensMaterial is not null)
        {
            float speedFactor = Math.Clamp(speedMps / 45f, 0f, 1f);
            _lensMaterial.SetShaderParameter("speed_factor", speedFactor);
        }
    }

    private void UpdateChaseCamera(Transform3D droneTf, float dt)
    {
        Vector3 dronePos = droneTf.Origin;
        Vector3 droneForward = -droneTf.Basis.Z;
        Vector3 flatForward = new(droneForward.X, 0f, droneForward.Z);

        if (flatForward.LengthSquared() > 0.04f)
        {
            Vector3 normalizedFlat = flatForward.Normalized();
            if (!_chaseInitialized)
            {
                _chaseForward = normalizedFlat;
            }
            else
            {
                float yawAlpha = 1f - MathF.Exp(-7.5f * dt);
                Vector3 blended = _chaseForward.Lerp(normalizedFlat, yawAlpha);
                if (blended.LengthSquared() > 1e-4f)
                {
                    _chaseForward = blended.Normalized();
                }
            }
        }

        Vector3 desiredPos = dronePos - (_chaseForward * ChaseBackDistanceM) + new Vector3(0f, ChaseHeightOffsetM, 0f);
        if (desiredPos.Y < 0.25f)
        {
            desiredPos.Y = 0.25f;
        }

        if (!_chaseInitialized || _chasePosition.DistanceTo(desiredPos) > ChaseSnapDistanceM)
        {
            _chasePosition = desiredPos;
            _chaseInitialized = true;
        }
        else
        {
            float posAlpha = 1f - MathF.Exp(-10.5f * dt);
            _chasePosition = _chasePosition.Lerp(desiredPos, posAlpha);
        }

        Vector3 targetPos = dronePos + new Vector3(0f, 0.08f, 0f);
        SafeLookAtFromPosition(_camera!, _chasePosition, targetPos);
        _camera!.Fov = ChaseFovDeg;
    }

    private void UpdateLineOfSightCamera(Vector3 dronePos)
    {
        float dist = LineOfSightOrigin.DistanceTo(dronePos);
        float zoomFov = Math.Clamp(62f - ((dist - 10f) * 0.65f), 22f, 68f);

        SafeLookAtFromPosition(_camera!, LineOfSightOrigin, dronePos);
        _camera!.Fov = zoomFov;
    }

    private void ClearSunLensGlare()
    {
        _sunVisibility = 0f;
        _currentSunGlareStrength = 0f;
        _sunUnobstructed = false;
        _lensMaterial?.SetShaderParameter("sun_glare_strength", 0f);
    }

    private AtmosphereController? ResolveAtmosphere()
    {
        if (_atmosphere is not null && GodotObject.IsInstanceValid(_atmosphere))
        {
            return _atmosphere;
        }

        if (!IsInsideTree())
        {
            return null;
        }

        Node? root = GetTree()?.CurrentScene;
        if (root is not null)
        {
            _atmosphere = FindAtmosphereRecursive(root);
        }

        return _atmosphere;
    }

    private static AtmosphereController? FindAtmosphereRecursive(Node node)
    {
        if (node is AtmosphereController atmo)
        {
            return atmo;
        }

        foreach (Node child in node.GetChildren())
        {
            AtmosphereController? found = FindAtmosphereRecursive(child);
            if (found is not null)
            {
                return found;
            }
        }

        return null;
    }

    private void UpdateSunLensGlare(DroneRig drone, float dt)
    {
        if (!_sunGlareEnabled || _lensMaterial is null || _camera is null || _overlaySuppressed || _videoMode == VideoFeedMode.Clean)
        {
            ClearSunLensGlare();
            return;
        }

        AtmosphereController? atmo = ResolveAtmosphere();
        float baseIntensity = atmo?.ActiveSunGlareIntensity ?? 0f;
        if (baseIntensity <= 0.001f)
        {
            ClearSunLensGlare();
            return;
        }

        Vector3 sunDir = atmo!.ActiveSunDirection;
        if (sunDir.LengthSquared() < 1e-6f)
        {
            ClearSunLensGlare();
            return;
        }

        Vector3 camPos = _camera.GlobalPosition;
        Vector3 camFwd = -_camera.GlobalBasis.Z;
        float sunDot = camFwd.Dot(sunDir);

        if (sunDot <= 0.12f)
        {
            _sunUnobstructed = false;
            float fadeAlpha = 1f - MathF.Exp(-dt / SunVisibilitySmoothTauSec);
            _sunVisibility = MathF.Max(0f, _sunVisibility * (1f - fadeAlpha));
            _currentSunGlareStrength = 0f;
            _lensMaterial.SetShaderParameter("sun_glare_strength", 0f);
            return;
        }

        // Single 30 Hz zero-alloc occlusion raycast from camera toward the sun (350m, excluding drone RID)
        _sunRayAccumSec += dt;
        if (_sunRayAccumSec >= SunOcclusionRaycastIntervalSec)
        {
            _sunRayAccumSec = 0f;
            _sunUnobstructed = CheckSunUnobstructed(drone, camPos, sunDir);
        }

        float targetVis = _sunUnobstructed ? 1f : 0f;
        float alpha = 1f - MathF.Exp(-dt / SunVisibilitySmoothTauSec);
        _sunVisibility += (targetVis - _sunVisibility) * alpha;

        Viewport? vp = GetViewport();
        Vector2 vpSize = vp is not null ? vp.GetVisibleRect().Size : new Vector2(1280f, 720f);
        if (vpSize.X < 1f || vpSize.Y < 1f)
        {
            vpSize = new Vector2(1280f, 720f);
        }

        Vector3 sunWorldPoint = camPos + (sunDir * 100f);
        if (_camera.IsPositionBehind(sunWorldPoint))
        {
            _currentSunGlareStrength = 0f;
            _lensMaterial.SetShaderParameter("sun_glare_strength", 0f);
            return;
        }

        Vector2 screenPx = _camera.UnprojectPosition(sunWorldPoint);
        Vector2 sunUv = new(screenPx.X / vpSize.X, screenPx.Y / vpSize.Y);

        // Smooth edge rolloff so flare enters/exits naturally near viewport borders
        float edgeDist = MathF.Max(MathF.Abs(sunUv.X - 0.5f), MathF.Abs(sunUv.Y - 0.5f));
        float screenFade = 1f - Mathf.SmoothStep(0.45f, 0.78f, edgeDist);
        float angleFade = Mathf.SmoothStep(0.15f, 0.88f, sunDot);
        float glareStrength = Math.Clamp(baseIntensity * _sunVisibility * screenFade * angleFade, 0f, 1.5f);

        _currentSunGlareStrength = glareStrength;
        _lensMaterial.SetShaderParameter("sun_screen_uv", sunUv);
        _lensMaterial.SetShaderParameter("sun_glare_strength", glareStrength);
        _lensMaterial.SetShaderParameter("sun_glare_color", atmo.ActiveSunGlareColor);
    }

    private bool CheckSunUnobstructed(DroneRig drone, Vector3 camPos, Vector3 sunDir)
    {
        if (!IsInsideTree())
        {
            return false;
        }

        PhysicsDirectSpaceState3D? spaceState = GetWorld3D()?.DirectSpaceState;
        if (spaceState is null)
        {
            return false;
        }

        bool excludeChanged = false;
        _sunExcludeArray ??= new global::Godot.Collections.Array<Rid>();
        Rid droneRid = drone.GetRid();
        if (droneRid.IsValid)
        {
            if (_sunExcludeArray.Count == 0)
            {
                _sunExcludeArray.Add(droneRid);
                excludeChanged = true;
            }
            else if (_sunExcludeArray[0] != droneRid)
            {
                _sunExcludeArray[0] = droneRid;
                excludeChanged = true;
            }
        }

        if (_sunRayQuery is null)
        {
            _sunRayQuery = new PhysicsRayQueryParameters3D
            {
                CollisionMask = 1,
                CollideWithBodies = true,
                CollideWithAreas = false,
                HitFromInside = false,
                Exclude = _sunExcludeArray,
            };
        }
        else if (excludeChanged)
        {
            _sunRayQuery.Exclude = _sunExcludeArray;
        }

        _sunRayQuery.From = camPos;
        _sunRayQuery.To = camPos + (sunDir * SunOcclusionRayDistanceM);

        global::Godot.Collections.Dictionary hit = spaceState.IntersectRay(_sunRayQuery);
        return hit.Count == 0;
    }

    private static void SafeLookAtFromPosition(Camera3D camera, Vector3 from, Vector3 target)
    {
        Vector3 toTarget = target - from;
        if (toTarget.LengthSquared() < 1e-6f)
        {
            camera.GlobalPosition = from;
            return;
        }

        Vector3 dir = toTarget.Normalized();
        Vector3 up = MathF.Abs(dir.Dot(Vector3.Up)) > 0.99f ? Vector3.Forward : Vector3.Up;
        camera.LookAtFromPosition(from, target, up);
    }

    private void EnsureInitialized()
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;

        _camera = GetNodeOrNull<Camera3D>("Camera3D");
        if (_camera is null)
        {
            _camera = new Camera3D
            {
                Name = "Camera3D",
                Near = 0.05f,
                Far = 600f,
                Fov = _fovDeg,
                Current = true,
            };
            AddChild(_camera);
        }

        _camera.TopLevel = true;
        _camera.Current = true;

        _lensLayer = GetNodeOrNull<CanvasLayer>("FpvLensLayer");
        if (_lensLayer is null)
        {
            _lensLayer = new CanvasLayer
            {
                Name = "FpvLensLayer",
                Layer = 1,
            };
            AddChild(_lensLayer);
        }

        _lensRect = _lensLayer.GetNodeOrNull<ColorRect>("FpvLensRect");
        if (_lensRect is null)
        {
            _lensRect = new ColorRect
            {
                Name = "FpvLensRect",
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Color = Colors.White,
            };
            _lensRect.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            _lensRect.OffsetLeft = 0f;
            _lensRect.OffsetTop = 0f;
            _lensRect.OffsetRight = 0f;
            _lensRect.OffsetBottom = 0f;
            _lensLayer.AddChild(_lensRect);
        }

        Shader? shader = ResourceLoader.Load<Shader>(LensShaderPath);
        if (shader is not null)
        {
            _lensMaterial = new ShaderMaterial { Shader = shader };
            _lensMaterial.SetShaderParameter("distortion_k", 0.14f);
            _lensMaterial.SetShaderParameter("chromatic_strength", 0.0022f);
            _lensMaterial.SetShaderParameter("vignette_strength", 0.16f);
            _lensMaterial.SetShaderParameter("speed_factor", 0f);
            _lensRect.Material = _lensMaterial;
            SyncVideoUniforms();
        }

        UpdateLensOverlayVisibility();
    }

    private void SyncVideoUniforms()
    {
        if (_lensMaterial is null)
        {
            return;
        }

        bool isAnalog = _videoMode == VideoFeedMode.AnalogVtx;
        float scanlines = isAnalog ? Math.Clamp(0.14f * _analogStaticScale, 0f, 0.35f) : 0f;

        _lensMaterial.SetShaderParameter("video_mode", (int)_videoMode);
        _lensMaterial.SetShaderParameter("fisheye_enabled", _fisheyeEnabled);
        _lensMaterial.SetShaderParameter("goggle_mask_enabled", (isAnalog && _analogGoggleMaskEnabled) ? 1.0f : 0.0f);
        _lensMaterial.SetShaderParameter("static_intensity", isAnalog ? Math.Clamp(_lastVtxSignal.StaticIntensity, 0f, 1f) : 0f);
        _lensMaterial.SetShaderParameter("rolling_glitch", isAnalog ? Math.Clamp(_lastVtxSignal.RollingGlitch, 0f, 1f) : 0f);
        _lensMaterial.SetShaderParameter("chroma_bleed", isAnalog ? Math.Clamp(_lastVtxSignal.ChromaBleed, 0f, 1f) : 0f);
        _lensMaterial.SetShaderParameter("impact_breakout", isAnalog ? Math.Clamp(_lastVtxSignal.ImpactBreakout, 0f, 1f) : 0f);
        _lensMaterial.SetShaderParameter("scanline_strength", scanlines);
    }

    private void UpdateLensOverlayVisibility()
    {
        if (_lensLayer is null || _lensRect is null)
        {
            return;
        }

        bool showLens = !_overlaySuppressed
            && _viewMode == CameraViewMode.Fpv
            && (_fisheyeEnabled
                || _videoMode == VideoFeedMode.AnalogVtx
                || (_videoMode == VideoFeedMode.DigitalHd && _currentSunGlareStrength > 0.002f))
            && _lensMaterial is not null;

        _lensLayer.Visible = showLens;
        _lensRect.Visible = showLens;
    }
}
