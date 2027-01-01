using System;
using System.Collections.Generic;
using Godot;
using HolyFpv.Core.Physics;

namespace HolyFpv.Godot.Audio;

/// <summary>
/// Real-time procedural 4-motor FPV quadcopter audio synthesizer using <see cref="AudioStreamGenerator"/>.
/// Synthesizes per-motor tri-blade harmonics, propwash flutter, airspeed wind rush, damaged-prop buzz,
/// impact thuds, and motorsport gate pass chimes with graceful silent fallback in headless/dummy mode.
/// </summary>
public partial class PropAudioEngine : Node
{
    private const float SampleRate = 44100f;
    private const float BufferLengthSec = 0.08f;
    private const float TwoPi = MathF.Tau;
    private const float BladeCount = 3f;
    private const int MaxFramesPerFill = 2048;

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

    public void UpdateAudio(FlightState? state, float speedMps, float dt)
    {
        EnsureInitialized();

        if (state is null)
        {
            Array.Clear(_targetRpms);
            _targetPropwash = 0f;
            _targetVibration = 0f;
        }
        else
        {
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
        }

        _targetSpeedMps = float.IsFinite(speedMps) ? Math.Clamp(speedMps, 0f, 120f) : 0f;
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
        if (_impactVoices.Count >= 6)
        {
            _impactVoices.RemoveAt(0);
        }

        _impactVoices.Add(new ImpactVoice
        {
            Elapsed = 0f,
            Duration = 0.14f + (0.08f * intensity),
            Intensity = intensity,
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

        bool headless = string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase);
        string driver = AudioServer.GetDriverName();
        bool dummyAudio = string.IsNullOrEmpty(driver) ||
            driver.Contains("Dummy", StringComparison.OrdinalIgnoreCase);

        if (headless || dummyAudio)
        {
            _audioAvailable = false;
            return;
        }

        _motorPlayer = CreateGeneratorPlayer("MotorAudioPlayer");
        _sfxPlayer = CreateGeneratorPlayer("SfxAudioPlayer");

        _motorPlayer.Play();
        _sfxPlayer.Play();

        _motorPlayback = _motorPlayer.GetStreamPlayback() as AudioStreamGeneratorPlayback;
        _sfxPlayback = _sfxPlayer.GetStreamPlayback() as AudioStreamGeneratorPlayback;
        _audioAvailable = _motorPlayback is not null && _sfxPlayback is not null;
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
        float motorGain = _masterVolume * _motorVolume * 0.24f;
        float windGain = _masterVolume * _windVolume * 0.22f;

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

                float bladePassHz = Math.Clamp((rpm / 60f) * BladeCount * MotorDetune[m], 35f, 3400f);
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

                if (_smoothedVibration > 0.02f)
                {
                    float buzz = (0.35f * MathF.Sin(phase * 0.5f)) + (0.25f * MathF.Sin(phase * 4f));
                    sample += buzz * _smoothedVibration;
                }

                float weighted = sample * env * motorGain;
                float pan = MotorPan[m];
                left += weighted * (1f - pan);
                right += weighted * (1f + pan);
            }

            float white = NextWhiteNoise();

            // Propwash low-mid gritty flutter scaled by propwash intensity and active rotor spin
            if (_smoothedPropwash > 0.01f && rpmSum > 200f)
            {
                _propwashLfoPhase += TwoPi * 36f * invSampleRate;
                if (_propwashLfoPhase >= TwoPi)
                {
                    _propwashLfoPhase -= TwoPi;
                }

                _propwashLpState += (white - _propwashLpState) * 0.06f;
                float flutter = 0.55f + (0.45f * MathF.Sin(_propwashLfoPhase));
                float washSample = _propwashLpState * flutter * _smoothedPropwash * _masterVolume * _motorVolume * 0.55f;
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
}
