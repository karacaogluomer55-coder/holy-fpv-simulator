using System;
using System.Collections.Generic;
using Godot;
using HolyFpv.Core.Physics;

namespace HolyFpv.Godot.Audio;

/// <summary>
/// Hybrid real-sample + procedural FPV quadcopter audio engine.
/// Plays real open-license 5-inch &amp; 7-inch FPV recordings across 4 dynamic looping layers
/// (idle, cruise, high-throttle scream, and turbulent propwash) with real-time RPM, motor-spread,
/// and airframe KV/prop-size pitch modulation, layered with subtle per-motor stereo detune,
/// airspeed wind rush, bent-prop vibration buzz, carbon impact transients, BLHeli_32 arm/disarm
/// motor-coil chimes, and motorsport gate pass chimes.
/// Falls back cleanly to 100% procedural synthesis if WAV stems are unavailable, and stays
/// safely silent in headless/dummy audio environments.
/// </summary>
public partial class PropAudioEngine : Node
{
    private const float SampleRate = 44100f;
    private const float BufferLengthSec = 0.08f;
    private const float TwoPi = MathF.Tau;
    private const float BladeCount = 3f;
    private const int MaxFramesPerFill = 2048;

    private const float SilenceDb = -80f;
    private const float ProceduralBlendWhenSampled = 0.15f;

    private const string IdleStemPath = "res://Assets/Audio/fpv_idle_loop.wav";
    private const string CruiseStemPath = "res://Assets/Audio/fpv_cruise_loop.wav";
    private const string ScreamStemPath = "res://Assets/Audio/fpv_scream_loop.wav";
    private const string PropwashStemPath = "res://Assets/Audio/fpv_propwash_loop.wav";
    private const string ImpactStemPath = "res://Assets/Audio/fpv_impact_carbon.wav";
    private const string ArmBeepStemPath = "res://Assets/Audio/blheli_arm_beep.wav";
    private const string DisarmBeepStemPath = "res://Assets/Audio/blheli_disarm_beep.wav";

    private static readonly float[] MotorDetune = [0.985f, 1.012f, 0.992f, 1.018f];
    private static readonly float[] MotorPan = [-0.22f, 0.22f, -0.18f, 0.18f];
    private static readonly Vector2[] SilenceBuffer = new Vector2[MaxFramesPerFill];

    private sealed class ImpactVoice
    {
        public float Elapsed;
        public float Duration;
        public float Intensity;
        public float Phase;
    }

    private sealed class ChimeVoice
    {
        public float Elapsed;
        public float[] Frequencies = [];
        public float NoteDuration;
        public float Phase;
    }

    private readonly float[] _targetRpms = new float[4];
    private readonly float[] _smoothedRpms = new float[4];
    private readonly float[] _motorPhases = new float[4];
    private readonly Vector2[] _motorBuffer = new Vector2[MaxFramesPerFill];
    private readonly Vector2[] _sfxBuffer = new Vector2[MaxFramesPerFill];
    private readonly List<ImpactVoice> _impactVoices = new();
    private readonly List<ChimeVoice> _chimeVoices = new();

    // Real FPV WAV stem resources
    private AudioStreamWav? _idleStem;
    private AudioStreamWav? _cruiseStem;
    private AudioStreamWav? _screamStem;
    private AudioStreamWav? _propwashStem;
    private AudioStreamWav? _impactStem;
    private AudioStreamWav? _armBeepStem;
    private AudioStreamWav? _disarmBeepStem;

    // Dedicated real-sample AudioStreamPlayers
    private AudioStreamPlayer? _idlePlayer;
    private AudioStreamPlayer? _cruisePlayer;
    private AudioStreamPlayer? _screamPlayer;
    private AudioStreamPlayer? _propwashPlayer;
    private AudioStreamPlayer? _impactSamplePlayer;
    private AudioStreamPlayer? _armBeepPlayer;

    // Procedural stereo-detune / wind / vibration / gate-chime generator players
    private AudioStreamPlayer? _motorPlayer;
    private AudioStreamPlayer? _sfxPlayer;
    private AudioStreamGeneratorPlayback? _motorPlayback;
    private AudioStreamGeneratorPlayback? _sfxPlayback;

    private float _targetPropwash;
    private float _smoothedPropwash;
    private float _targetSpeedMps;
    private float _smoothedSpeedMps;
    private float _targetVibration;
    private float _smoothedVibration;
    private float _targetDescentMps;
    private float _smoothedDescentMps;

    private float _smoothedAvgRpm;
    private float _smoothedSpreadNorm;
    private float _smoothedLayerPropwash;
    private float _airframePitchScale = 1.0f;

    private bool _hasArmedState;
    private bool _wasArmed;

    private float _propwashLfoPhase;
    private float _propwashLpState;
    private float _windLpState;
    private float _windHpState;
    private float _windPrevSample;
    private uint _rngState = 0x9E3779B9u;

    private float _masterVolume = 0.85f;
    private float _motorVolume = 0.80f;
    private float _windVolume = 0.55f;
    private float _sfxVolume = 0.90f;

    private bool _initialized;
    private bool _audioAvailable;

    public float MasterVolume
    {
        get => _masterVolume;
        set => _masterVolume = ClampVolume(value);
    }

    public float MotorVolume
    {
        get => _motorVolume;
        set => _motorVolume = ClampVolume(value);
    }

    public float WindVolume
    {
        get => _windVolume;
        set => _windVolume = ClampVolume(value);
    }

    public float SfxVolume
    {
        get => _sfxVolume;
        set => _sfxVolume = ClampVolume(value);
    }

    public bool IsAudioActive => _audioAvailable;

    /// <summary>
    /// True when the real FPV WAV stems loaded cleanly from <c>res://Assets/Audio/</c>.
    /// </summary>
    public bool UsingRealFpvSamples { get; private set; }

    /// <summary>
    /// Acoustic pitch multiplier configured for the active airframe's motor KV and prop diameter.
    /// Reference 5-inch 1950KV freestyle quad = 1.00x.
    /// </summary>
    public float AirframePitchScale => _airframePitchScale;

    public override void _Ready()
    {
        EnsureInitialized();
    }

    public override void _Process(double delta)
    {
        EnsureInitialized();
        if (!_audioAvailable)
        {
            return;
        }

        FillMotorBuffer();
        FillSfxBuffer();
    }

    /// <summary>
    /// Tunes acoustic pitch scaling to match the active drone's motor KV and propeller size.
    /// Reference targets:
    ///   - 3.5" 3800KV Cinewhoop  -&gt; ~1.22x (tighter ducted buzz)
    ///   - 5.0" 1950KV Freestyle  -&gt;  1.00x (canonical reference)
    ///   - 5.0" 2450KV Screamer   -&gt; ~1.12x (hotter, sharper high-KV pitch)
    ///   - 7.0" 1300KV Long-Range -&gt; ~0.76x (deeper, throaty prop roar)
    /// </summary>
    public void ConfigureAirframeAcoustics(float motorKv, float propDiameterInches)
    {
        float kv = float.IsFinite(motorKv) ? Math.Clamp(motorKv, 800f, 6000f) : 1950f;
        float propIn = float.IsFinite(propDiameterInches) ? Math.Clamp(propDiameterInches, 2.0f, 10.0f) : 5.0f;

        // Soft-knee KV normalization above 2550KV accounts for 4S cinewhoop/micro voltage vs 6S 5"/7" rigs.
        float effectiveKv = kv <= 2550f
            ? kv
            : 2550f + ((kv - 2550f) * 0.08f);

        float kvScale = MathF.Pow(effectiveKv / 1950f, 0.48f);
        float propScale = MathF.Pow(5.0f / propIn, 0.23f);

        _airframePitchScale = Math.Clamp(kvScale * propScale, 0.65f, 1.38f);
    }

    public void UpdateAudio(FlightState? state, float speedMps, float dt)
    {
        EnsureInitialized();

        float safeDt = float.IsFinite(dt) && dt > 0f ? Math.Clamp(dt, 0.0005f, 0.1f) : (1f / 60f);

        if (state is null)
        {
            Array.Clear(_targetRpms);
            _targetPropwash = 0f;
            _targetVibration = 0f;
            _targetDescentMps = 0f;
            _hasArmedState = false;
            _wasArmed = false;
        }
        else
        {
            // Detect arm / disarm transitions and play authentic BLHeli_32 ESC motor-coil tones.
            if (_hasArmedState)
            {
                if (state.IsArmed && !_wasArmed)
                {
                    PlayArmTransitionBeep(armed: true);
                }
                else if (!state.IsArmed && _wasArmed)
                {
                    PlayArmTransitionBeep(armed: false);
                }
            }
            else
            {
                _hasArmedState = true;
            }

            _wasArmed = state.IsArmed;

            for (int i = 0; i < 4; i++)
            {
                float rpm = state.MotorRpms is not null && i < state.MotorRpms.Length
                    ? state.MotorRpms[i]
                    : 0f;
                bool broken = state.MotorBroken is not null && i < state.MotorBroken.Length && state.MotorBroken[i];
                _targetRpms[i] = broken || !float.IsFinite(rpm) ? 0f : Math.Clamp(rpm, 0f, 50000f);
            }

            _targetPropwash = float.IsFinite(state.PropwashLevel) ? Math.Clamp(state.PropwashLevel, 0f, 1f) : 0f;
            _targetVibration = float.IsFinite(state.VibrationLevel) ? Math.Clamp(state.VibrationLevel, 0f, 1f) : 0f;
            float vy = state.LinearVelocity.Y;
            _targetDescentMps = float.IsFinite(vy) ? Math.Clamp(-vy, 0f, 35f) : 0f;
        }

        _targetSpeedMps = float.IsFinite(speedMps) ? Math.Clamp(speedMps, 0f, 120f) : 0f;

        UpdateRealSampleLayers(safeDt);
    }

    public void TriggerImpactSound(float impulseNs)
    {
        EnsureInitialized();
        if (!float.IsFinite(impulseNs) || impulseNs < 0.35f)
        {
            return;
        }

        if (!_audioAvailable)
        {
            return;
        }

        float intensity = Math.Clamp((impulseNs - 0.35f) / 14f, 0.12f, 1f);

        // Layer real carbon-plate + prop clack WAV one-shot with the procedural sub-bass thud.
        if (_impactSamplePlayer is not null && _impactStem is not null)
        {
            float linearGain = _masterVolume * _sfxVolume * (0.35f + (0.65f * intensity));
            if (linearGain > 0.001f)
            {
                float randJitter = NextWhiteNoise() * 0.08f;
                _impactSamplePlayer.PitchScale = Math.Clamp(0.92f + (0.18f * intensity) + randJitter, 0.72f, 1.32f);
                _impactSamplePlayer.VolumeDb = LinearToSafeDb(linearGain);
                _impactSamplePlayer.Play();
            }
        }

        if (_impactVoices.Count >= 6)
        {
            _impactVoices.RemoveAt(0);
        }

        _impactVoices.Add(new ImpactVoice
        {
            Elapsed = 0f,
            Duration = 0.14f + (0.08f * intensity),
            Intensity = UsingRealFpvSamples ? intensity * 0.55f : intensity,
            Phase = 0f,
        });
    }

    public void TriggerGatePassSound(bool isLapOrFinish)
    {
        EnsureInitialized();
        if (!_audioAvailable)
        {
            return;
        }

        if (_chimeVoices.Count >= 4)
        {
            _chimeVoices.RemoveAt(0);
        }

        _chimeVoices.Add(new ChimeVoice
        {
            Elapsed = 0f,
            Frequencies = isLapOrFinish ? [880f, 1174.66f, 1760f] : [880f, 1318.51f],
            NoteDuration = isLapOrFinish ? 0.068f : 0.055f,
            Phase = 0f,
        });
    }

    private void EnsureInitialized()
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;

        // Always attempt to load real FPV WAV stems so automated tests can verify stem availability
        // even when running headless/dummy audio (loading resources touches neither GPU nor audio hardware).
        LoadRealFpvStems();

        bool headless = string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase);
        string driver = AudioServer.GetDriverName();
        bool dummyAudio = string.IsNullOrEmpty(driver) ||
            driver.Contains("Dummy", StringComparison.OrdinalIgnoreCase);

        if (headless || dummyAudio)
        {
            _audioAvailable = false;
            return;
        }

        if (UsingRealFpvSamples)
        {
            _idlePlayer = CreateSamplePlayer("IdleLayerPlayer", _idleStem);
            _cruisePlayer = CreateSamplePlayer("CruiseLayerPlayer", _cruiseStem);
            _screamPlayer = CreateSamplePlayer("ScreamLayerPlayer", _screamStem);
            _propwashPlayer = CreateSamplePlayer("PropwashLayerPlayer", _propwashStem);
        }

        if (_impactStem is not null)
        {
            _impactSamplePlayer = CreateSamplePlayer("ImpactSamplePlayer", _impactStem);
        }

        if (_armBeepStem is not null || _disarmBeepStem is not null)
        {
            _armBeepPlayer = CreateSamplePlayer("ArmBeepPlayer", _armBeepStem ?? _disarmBeepStem);
        }

        _motorPlayer = CreateGeneratorPlayer("MotorAudioPlayer");
        _sfxPlayer = CreateGeneratorPlayer("SfxAudioPlayer");

        _motorPlayer.Play();
        _sfxPlayer.Play();

        _motorPlayback = _motorPlayer.GetStreamPlayback() as AudioStreamGeneratorPlayback;
        _sfxPlayback = _sfxPlayer.GetStreamPlayback() as AudioStreamGeneratorPlayback;
        _audioAvailable = _motorPlayback is not null && _sfxPlayback is not null;
    }

    private void LoadRealFpvStems()
    {
        _idleStem = TryLoadWav(IdleStemPath, loop: true);
        _cruiseStem = TryLoadWav(CruiseStemPath, loop: true);
        _screamStem = TryLoadWav(ScreamStemPath, loop: true);
        _propwashStem = TryLoadWav(PropwashStemPath, loop: true);

        _impactStem = TryLoadWav(ImpactStemPath, loop: false);
        _armBeepStem = TryLoadWav(ArmBeepStemPath, loop: false);
        _disarmBeepStem = TryLoadWav(DisarmBeepStemPath, loop: false);

        UsingRealFpvSamples =
            _idleStem is not null &&
            _cruiseStem is not null &&
            _screamStem is not null &&
            _propwashStem is not null;
    }

    private static AudioStreamWav? TryLoadWav(string resourcePath, bool loop)
    {
        if (!ResourceLoader.Exists(resourcePath))
        {
            return null;
        }

        AudioStreamWav? loaded = ResourceLoader.Load<AudioStreamWav>(resourcePath);
        if (loaded is null || loaded.Data is null || loaded.Data.Length == 0)
        {
            return null;
        }

        AudioStreamWav stream = loaded.Duplicate() as AudioStreamWav ?? loaded;
        if (loop)
        {
            ConfigureLoop(stream);
        }
        else
        {
            stream.LoopMode = AudioStreamWav.LoopModeEnum.Disabled;
        }

        return stream;
    }

    private static void ConfigureLoop(AudioStreamWav wav)
    {
        int bytesPerSample = wav.Format switch
        {
            AudioStreamWav.FormatEnum.Format8Bits => 1,
            AudioStreamWav.FormatEnum.Format16Bits => 2,
            _ => 2,
        };
        int channels = wav.Stereo ? 2 : 1;
        int frameSize = bytesPerSample * channels;
        int frameCount = frameSize > 0 ? wav.Data.Length / frameSize : 0;

        wav.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
        wav.LoopBegin = 0;
        if (frameCount > 0)
        {
            wav.LoopEnd = frameCount;
        }
    }

    private AudioStreamPlayer CreateSamplePlayer(string nodeName, AudioStreamWav? stream)
    {
        var player = new AudioStreamPlayer
        {
            Name = nodeName,
            Stream = stream,
            VolumeDb = SilenceDb,
            PitchScale = 1.0f,
        };
        AddChild(player);
        return player;
    }

    private AudioStreamPlayer CreateGeneratorPlayer(string nodeName)
    {
        var generator = new AudioStreamGenerator
        {
            MixRate = SampleRate,
            BufferLength = BufferLengthSec,
        };

        var player = new AudioStreamPlayer
        {
            Name = nodeName,
            Stream = generator,
            VolumeDb = 0f,
        };
        AddChild(player);
        return player;
    }

    private void PlayArmTransitionBeep(bool armed)
    {
        if (!_audioAvailable || _armBeepPlayer is null)
        {
            return;
        }

        AudioStreamWav? clip = armed ? _armBeepStem : _disarmBeepStem;
        if (clip is null)
        {
            return;
        }

        float linearGain = _masterVolume * _sfxVolume * 0.72f;
        if (linearGain <= 0.001f)
        {
            return;
        }

        _armBeepPlayer.Stop();
        _armBeepPlayer.Stream = clip;
        // Larger 7" motor bells ring slightly lower; compact 3.5" bells ring slightly brighter.
        _armBeepPlayer.PitchScale = Math.Clamp(0.88f + (0.12f * _airframePitchScale), 0.85f, 1.15f);
        _armBeepPlayer.VolumeDb = LinearToSafeDb(linearGain);
        _armBeepPlayer.Play();
    }

    private void UpdateRealSampleLayers(float dt)
    {
        // Compute average RPM and motor differential spread across healthy spinning motors.
        float rpmSum = 0f;
        int activeCount = 0;
        for (int i = 0; i < 4; i++)
        {
            if (_targetRpms[i] > 50f)
            {
                rpmSum += _targetRpms[i];
                activeCount++;
            }
        }

        float avgRpm = activeCount > 0 ? rpmSum / activeCount : 0f;

        float varSum = 0f;
        if (activeCount > 1)
        {
            for (int i = 0; i < 4; i++)
            {
                if (_targetRpms[i] > 50f)
                {
                    float d = _targetRpms[i] - avgRpm;
                    varSum += d * d;
                }
            }
        }

        float rpmStdDev = activeCount > 1 ? MathF.Sqrt(varSum / activeCount) : 0f;
        float spreadNorm = Math.Clamp(rpmStdDev / 4200f, 0f, 1f);

        // Fast exponential smoothing for crisp FPV throttle response without zipper clicks.
        float rpmAlpha = 1f - MathF.Exp(-dt / 0.022f);
        float spreadAlpha = 1f - MathF.Exp(-dt / 0.030f);
        float washAlpha = 1f - MathF.Exp(-dt / 0.045f);

        _smoothedAvgRpm += (avgRpm - _smoothedAvgRpm) * rpmAlpha;
        _smoothedSpreadNorm += (spreadNorm - _smoothedSpreadNorm) * spreadAlpha;
        _smoothedDescentMps += (_targetDescentMps - _smoothedDescentMps) * washAlpha;
        _smoothedLayerPropwash += (_targetPropwash - _smoothedLayerPropwash) * washAlpha;

        if (!_audioAvailable || !UsingRealFpvSamples)
        {
            return;
        }

        float rpm = _smoothedAvgRpm;
        float motorMaster = _masterVolume * _motorVolume;

        if (rpm < 180f || motorMaster <= 0.0005f)
        {
            SetLoopLayer(_idlePlayer, 0f, 1f);
            SetLoopLayer(_cruisePlayer, 0f, 1f);
            SetLoopLayer(_screamPlayer, 0f, 1f);
            SetLoopLayer(_propwashPlayer, 0f, 1f);
            return;
        }

        // Aggressive stick-snap pitch bite & slight loudness boost when motors diverge during acro moves.
        float spreadPitchMod = 1f + (_smoothedSpreadNorm * 0.095f);
        float spreadPresence = 1f + (_smoothedSpreadNorm * 0.18f);
        float airframe = _airframePitchScale;

        // 1. Idle band (1,500 - 14,000 RPM) -> pitch 0.78x .. 1.35x
        float idleFadeIn = SmoothStep(500f, 2200f, rpm);
        float idleFadeOut = 1f - SmoothStep(9500f, 15500f, rpm);
        float idleWeight = idleFadeIn * idleFadeOut;
        float idleT = Math.Clamp((rpm - 1500f) / 12500f, 0f, 1f);
        float idlePitch = Lerp(0.78f, 1.35f, idleT) * airframe * spreadPitchMod;
        SetLoopLayer(_idlePlayer, idleWeight * motorMaster * 0.62f, idlePitch);

        // 2. Cruise band (10,000 - 28,000 RPM) -> pitch 0.72x .. 1.48x
        float cruiseFadeIn = SmoothStep(7500f, 13000f, rpm);
        float cruiseFadeOut = 1f - SmoothStep(23500f, 31500f, rpm);
        float cruiseWeight = cruiseFadeIn * cruiseFadeOut;
        float cruiseT = Math.Clamp((rpm - 10000f) / 18000f, 0f, 1f);
        float cruisePitch = Lerp(0.72f, 1.48f, cruiseT) * airframe * spreadPitchMod;
        SetLoopLayer(_cruisePlayer, cruiseWeight * motorMaster * 0.78f * spreadPresence, cruisePitch);

        // 3. High-throttle scream band (22,000 - 45,000 RPM) -> pitch 0.80x .. 1.55x
        // Also gets a responsive acro-snap bite above 13,000 RPM when motor spread spikes.
        float screamBase = SmoothStep(18500f, 27000f, rpm);
        float screamPunchBoost = SmoothStep(13000f, 22000f, rpm) * _smoothedSpreadNorm * 0.24f;
        float screamWeight = Math.Clamp(screamBase + screamPunchBoost, 0f, 1.15f);
        float screamT = Math.Clamp((rpm - 22000f) / 23000f, 0f, 1f);
        float screamPitch = Lerp(0.80f, 1.55f, screamT) * airframe * spreadPitchMod;
        SetLoopLayer(_screamPlayer, screamWeight * motorMaster * 0.92f * spreadPresence, screamPitch);

        // 4. Turbulent propwash layer (active when PropwashLevel > 0.05 & spinning; boosted on fast descents)
        float propwash = _smoothedLayerPropwash;
        float washWeight = 0f;
        if (propwash > 0.05f && rpm > 1200f)
        {
            float baseWash = Math.Clamp((propwash - 0.05f) / 0.95f, 0f, 1f);
            float descentBoost = Math.Clamp(_smoothedDescentMps / 14f, 0f, 0.35f) * baseWash;
            washWeight = Math.Clamp((baseWash * 0.88f) + descentBoost, 0f, 1.10f);
        }

        float washPitch = (0.86f + (0.24f * propwash) + (0.10f * _smoothedSpreadNorm)) * airframe;
        SetLoopLayer(_propwashPlayer, washWeight * motorMaster * 0.82f, washPitch);
    }

    private static void SetLoopLayer(AudioStreamPlayer? player, float linearGain, float pitchScale)
    {
        if (player is null || player.Stream is null)
        {
            return;
        }

        if (linearGain <= 0.0005f)
        {
            player.VolumeDb = SilenceDb;
            if (player.Playing)
            {
                player.Stop();
            }

            return;
        }

        player.PitchScale = Math.Clamp(pitchScale, 0.25f, 2.50f);
        player.VolumeDb = LinearToSafeDb(linearGain);
        if (!player.Playing)
        {
            player.Play();
        }
    }

    private void FillMotorBuffer()
    {
        if (_motorPlayback is null)
        {
            return;
        }

        int framesAvailable = Math.Min(_motorPlayback.GetFramesAvailable(), MaxFramesPerFill);
        if (framesAvailable <= 0)
        {
            return;
        }

        const float invSampleRate = 1f / SampleRate;
        const float paramSmooth = 0.0045f;

        // When real FPV WAV loops are active, keep the procedural stereo-detune layer subtle (~15%)
        // for left/right roll separation, bent-prop buzz, and clean airspeed wind rush.
        float proceduralMix = UsingRealFpvSamples ? ProceduralBlendWhenSampled : 1.0f;
        float motorGain = _masterVolume * _motorVolume * 0.24f * proceduralMix;
        float propwashGenGain = _masterVolume * _motorVolume * 0.55f * proceduralMix;
        float windGain = _masterVolume * _windVolume * 0.22f;
        float airframe = _airframePitchScale;

        for (int f = 0; f < framesAvailable; f++)
        {
            _smoothedPropwash += (_targetPropwash - _smoothedPropwash) * paramSmooth;
            _smoothedSpeedMps += (_targetSpeedMps - _smoothedSpeedMps) * paramSmooth;
            _smoothedVibration += (_targetVibration - _smoothedVibration) * paramSmooth;

            float left = 0f;
            float right = 0f;
            float rpmSum = 0f;

            for (int m = 0; m < 4; m++)
            {
                _smoothedRpms[m] += (_targetRpms[m] - _smoothedRpms[m]) * paramSmooth;
                float rpm = _smoothedRpms[m];
                rpmSum += rpm;

                if (rpm < 60f)
                {
                    continue;
                }

                float bladePassHz = Math.Clamp((rpm / 60f) * BladeCount * MotorDetune[m] * airframe, 35f, 3800f);
                float phase = _motorPhases[m] + (TwoPi * bladePassHz * invSampleRate);
                if (phase >= TwoPi)
                {
                    phase -= TwoPi;
                }

                _motorPhases[m] = phase;

                float norm = Math.Clamp(rpm / 38000f, 0f, 1f);
                float env = 0.14f + (0.86f * MathF.Sqrt(norm));

                float sample =
                    (0.55f * MathF.Sin(phase)) +
                    (0.28f * MathF.Sin(phase * 2f)) +
                    (0.14f * MathF.Sin(phase * 3f));

                // Bent-prop damage vibration buzz remains clearly audible even when real samples lead.
                if (_smoothedVibration > 0.02f)
                {
                    float vibBoost = UsingRealFpvSamples ? 2.4f : 1.0f;
                    float buzz = (0.35f * MathF.Sin(phase * 0.5f)) + (0.25f * MathF.Sin(phase * 4f));
                    sample += buzz * _smoothedVibration * vibBoost;
                }

                float weighted = sample * env * motorGain;
                float pan = MotorPan[m];
                left += weighted * (1f - pan);
                right += weighted * (1f + pan);
            }

            float white = NextWhiteNoise();

            // Subtle procedural propwash flutter (full strength in procedural fallback, 15% texture under real propwash WAV)
            if (_smoothedPropwash > 0.01f && rpmSum > 200f)
            {
                _propwashLfoPhase += TwoPi * 36f * invSampleRate;
                if (_propwashLfoPhase >= TwoPi)
                {
                    _propwashLfoPhase -= TwoPi;
                }

                _propwashLpState += (white - _propwashLpState) * 0.06f;
                float flutter = 0.55f + (0.45f * MathF.Sin(_propwashLfoPhase));
                float washSample = _propwashLpState * flutter * _smoothedPropwash * propwashGenGain;
                left += washSample;
                right += washSample;
            }

            // Airspeed band-pass wind rush
            float speedNorm = Math.Clamp(_smoothedSpeedMps / 42f, 0f, 1f);
            if (speedNorm > 0.02f)
            {
                float lpAlpha = 0.04f + (0.22f * speedNorm);
                _windLpState += (white - _windLpState) * lpAlpha;
                _windHpState = 0.94f * (_windHpState + _windLpState - _windPrevSample);
                _windPrevSample = _windLpState;

                float windSample = _windHpState * speedNorm * speedNorm * windGain;
                left += windSample;
                right += windSample;
            }

            left = MathF.Tanh(left);
            right = MathF.Tanh(right);
            _motorBuffer[f] = new Vector2(left, right);
        }

        _motorPlayback.PushBuffer(_motorBuffer.AsSpan(0, framesAvailable));
    }

    private void FillSfxBuffer()
    {
        if (_sfxPlayback is null)
        {
            return;
        }

        int framesAvailable = Math.Min(_sfxPlayback.GetFramesAvailable(), MaxFramesPerFill);
        if (framesAvailable <= 0)
        {
            return;
        }

        if (_impactVoices.Count == 0 && _chimeVoices.Count == 0)
        {
            _sfxPlayback.PushBuffer(SilenceBuffer.AsSpan(0, framesAvailable));
            return;
        }

        const float invSampleRate = 1f / SampleRate;
        float sfxGain = _masterVolume * _sfxVolume;

        for (int f = 0; f < framesAvailable; f++)
        {
            float mix = 0f;

            for (int i = _impactVoices.Count - 1; i >= 0; i--)
            {
                ImpactVoice v = _impactVoices[i];
                v.Elapsed += invSampleRate;
                if (v.Elapsed >= v.Duration)
                {
                    _impactVoices.RemoveAt(i);
                    continue;
                }

                float tNorm = v.Elapsed / v.Duration;
                float env = MathF.Exp(-tNorm * 6.5f);
                float freq = 145f - (102f * tNorm);
                v.Phase += TwoPi * freq * invSampleRate;
                if (v.Phase >= TwoPi)
                {
                    v.Phase -= TwoPi;
                }

                float thud = MathF.Sin(v.Phase) * env * 0.72f;
                float clackEnv = v.Elapsed < 0.025f ? (1f - (v.Elapsed / 0.025f)) : 0f;
                float clack = NextWhiteNoise() * clackEnv * 0.45f;
                mix += (thud + clack) * v.Intensity;
            }

            for (int i = _chimeVoices.Count - 1; i >= 0; i--)
            {
                ChimeVoice c = _chimeVoices[i];
                c.Elapsed += invSampleRate;
                float totalDur = c.Frequencies.Length * c.NoteDuration;
                if (c.Elapsed >= totalDur)
                {
                    _chimeVoices.RemoveAt(i);
                    continue;
                }

                int noteIdx = Math.Clamp((int)(c.Elapsed / c.NoteDuration), 0, c.Frequencies.Length - 1);
                float noteLocalT = (c.Elapsed - (noteIdx * c.NoteDuration)) / c.NoteDuration;
                float noteEnv = MathF.Sin(Math.Clamp(noteLocalT, 0f, 1f) * MathF.PI);

                c.Phase += TwoPi * c.Frequencies[noteIdx] * invSampleRate;
                if (c.Phase >= TwoPi)
                {
                    c.Phase -= TwoPi;
                }

                mix += ((0.75f * MathF.Sin(c.Phase)) + (0.25f * MathF.Sin(c.Phase * 2f))) * noteEnv * 0.38f;
            }

            float sample = MathF.Tanh(mix * sfxGain);
            _sfxBuffer[f] = new Vector2(sample, sample);
        }

        _sfxPlayback.PushBuffer(_sfxBuffer.AsSpan(0, framesAvailable));
    }

    private float NextWhiteNoise()
    {
        uint x = _rngState;
        x ^= x << 13;
        x ^= x >> 17;
        x ^= x << 5;
        _rngState = x;
        return ((x & 0x00FFFFFFu) / 8388608f) - 1f;
    }

    private static float ClampVolume(float value) =>
        float.IsFinite(value) ? Math.Clamp(value, 0f, 1f) : 0f;

    private static float Lerp(float a, float b, float t) => a + ((b - a) * t);

    private static float SmoothStep(float edge0, float edge1, float x)
    {
        float t = Math.Clamp((x - edge0) / (edge1 - edge0), 0f, 1f);
        return t * t * (3f - (2f * t));
    }

    private static float LinearToSafeDb(float linear)
    {
        if (!float.IsFinite(linear) || linear <= 0.0001f)
        {
            return SilenceDb;
        }

        return Math.Clamp(Mathf.LinearToDb(linear), SilenceDb, 3.0f);
    }
}
