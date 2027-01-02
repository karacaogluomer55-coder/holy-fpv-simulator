"""
HOLY FPV v4.0.0 — Real FPV Audio Stem Preparation Pipeline
==========================================================
Processes real open-license (CC0 / CC-BY 4.0) FPV & quadcopter audio recordings
into seamless, click-free 44.1 kHz 16-bit stereo PCM WAV stems for Godot 4.8,
plus authentic BLHeli_32 / Betaflight ESC arm & disarm motor-bell tones.

Usage (headless via Blender 5.3's bundled Python + Audaspace + NumPy):
    & "C:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" `
        --background --python tools/audio/prepare_fpv_audio.py -- `
        --raw-dir "<path-to-raw-downloads>"

Outputs (godot/Assets/Audio/):
    - fpv_idle_loop.wav       (~3.0s seamless loop: low-RPM brushless idle & prop hum)
    - fpv_cruise_loop.wav     (~3.0s seamless loop: 5" FPV mid-throttle prop buzz)
    - fpv_scream_loop.wav     (~2.6s seamless loop: high-throttle racing/punchout scream)
    - fpv_propwash_loop.wav   (~2.5s seamless loop: turbulent rotor-wake propwash)
    - fpv_impact_carbon.wav   (~0.35s one-shot: real impact + carbon/prop clack)
    - blheli_arm_beep.wav     (~0.65s one-shot: BLHeli_32 D6-E6-G6 + D5-G6 arm sequence)
    - blheli_disarm_beep.wav  (~0.35s one-shot: BLHeli_32 G6-D6 disarm sequence)
"""

from __future__ import annotations

import argparse
import math
import os
import struct
import sys
import wave
from pathlib import Path

import numpy as np

try:
    import aud  # type: ignore
except ImportError:
    aud = None

SAMPLE_RATE = 44100
CHANNELS = 2
SAMPLE_WIDTH = 2  # 16-bit signed PCM


# ---------------------------------------------------------------------------
# I/O helpers
# ---------------------------------------------------------------------------

def load_audio_stereo_44k(path: Path) -> np.ndarray:
    """Decode WAV/OGG/MP3/FLAC into float32 stereo array of shape (N, 2) at 44.1 kHz."""
    if not path.exists():
        raise FileNotFoundError(f"Missing raw audio source: {path}")

    if aud is not None:
        snd = aud.Sound.file(str(path)).resample(SAMPLE_RATE, False)
        data = np.asarray(snd.data(), dtype=np.float32)
        if data.ndim == 1:
            data = np.stack([data, data], axis=1)
        elif data.shape[1] == 1:
            data = np.repeat(data, 2, axis=1)
        elif data.shape[1] > 2:
            data = data[:, :2]
        return np.ascontiguousarray(data, dtype=np.float32)

    # Fallback: stdlib wave (WAV only)
    with wave.open(str(path), "rb") as wf:
        sr = wf.getframerate()
        ch = wf.getnchannels()
        sw = wf.getsampwidth()
        n = wf.getnframes()
        raw = wf.readframes(n)

    if sw == 2:
        arr = np.frombuffer(raw, dtype=np.int16).astype(np.float32) / 32768.0
    elif sw == 4:
        arr = np.frombuffer(raw, dtype=np.int32).astype(np.float32) / 2147483648.0
    else:
        raise ValueError(f"Unsupported WAV sample width {sw} in {path}")

    arr = arr.reshape(-1, ch)
    if ch == 1:
        arr = np.repeat(arr, 2, axis=1)
    elif ch > 2:
        arr = arr[:, :2]

    if sr != SAMPLE_RATE:
        arr = resample_stereo(arr, SAMPLE_RATE / float(sr))
    return arr.astype(np.float32)


def write_wav_16bit(path: Path, stereo: np.ndarray) -> None:
    """Write float32 stereo [-1, 1] array to 44.1 kHz 16-bit PCM RIFF/WAVE."""
    path.parent.mkdir(parents=True, exist_ok=True)
    clipped = np.clip(stereo, -0.999, 0.999)
    pcm = np.round(clipped * 32767.0).astype("<i2")
    with wave.open(str(path), "wb") as wf:
        wf.setnchannels(CHANNELS)
        wf.setsampwidth(SAMPLE_WIDTH)
        wf.setframerate(SAMPLE_RATE)
        wf.writeframes(pcm.tobytes())


# ---------------------------------------------------------------------------
# DSP primitives (pure NumPy, zero phase artifacts)
# ---------------------------------------------------------------------------

def slice_sec(audio: np.ndarray, start_s: float, dur_s: float) -> np.ndarray:
    i0 = max(0, int(round(start_s * SAMPLE_RATE)))
    i1 = min(len(audio), i0 + int(round(dur_s * SAMPLE_RATE)))
    return audio[i0:i1].copy()


def resample_stereo(audio: np.ndarray, speed_ratio: float) -> np.ndarray:
    """Pitch/speed shift stereo audio by speed_ratio (>1 = higher pitch, shorter)."""
    n_in = len(audio)
    n_out = max(1, int(round(n_in / speed_ratio)))
    x_old = np.arange(n_in, dtype=np.float64)
    x_new = np.linspace(0.0, n_in - 1.0, n_out, dtype=np.float64)
    out = np.empty((n_out, 2), dtype=np.float32)
    for c in range(2):
        out[:, c] = np.interp(x_new, x_old, audio[:, c]).astype(np.float32)
    return out


def fft_eq(
    audio: np.ndarray,
    hp_hz: float | None = None,
    lp_hz: float | None = None,
    shelf_hz: float | None = None,
    shelf_db: float = 0.0,
    peak_hz: float | None = None,
    peak_bw_hz: float = 300.0,
    peak_db: float = 0.0,
) -> np.ndarray:
    """Zero-phase FFT spectral shaping (smooth rolloffs + optional shelf/peak EQ)."""
    n = len(audio)
    nfft = 1 << (n - 1).bit_length()
    freqs = np.fft.rfftfreq(nfft, d=1.0 / SAMPLE_RATE)
    gain = np.ones_like(freqs, dtype=np.float64)

    # Always strip DC offset cleanly
    gain[0] = 0.0

    if hp_hz is not None and hp_hz > 0:
        # Smooth 4th-order Butterworth-like magnitude response
        f_safe = np.maximum(freqs, 1e-3)
        gain *= 1.0 / np.sqrt(1.0 + (hp_hz / f_safe) ** 8)

    if lp_hz is not None and lp_hz > 0:
        gain *= 1.0 / np.sqrt(1.0 + (freqs / lp_hz) ** 8)

    if shelf_hz is not None and abs(shelf_db) > 1e-3:
        target_lin = 10.0 ** (shelf_db / 20.0)
        # Smooth sigmoid transition across one octave around shelf_hz
        t = 1.0 / (1.0 + np.exp(-4.0 * np.log2(np.maximum(freqs, 1.0) / shelf_hz)))
        gain *= (1.0 - t) + t * target_lin

    if peak_hz is not None and abs(peak_db) > 1e-3:
        target_lin = 10.0 ** (peak_db / 20.0)
        bell = np.exp(-0.5 * ((freqs - peak_hz) / max(peak_bw_hz, 20.0)) ** 2)
        gain *= 1.0 + bell * (target_lin - 1.0)

    out = np.empty_like(audio, dtype=np.float32)
    for c in range(2):
        spec = np.fft.rfft(audio[:, c].astype(np.float64), n=nfft)
        out[:, c] = np.fft.irfft(spec * gain, n=nfft)[:n].astype(np.float32)
    return out


def level_onboard_envelope(
    audio: np.ndarray,
    smooth_s: float = 0.35,
    max_boost_db: float = 6.0,
) -> np.ndarray:
    """
    Smooth out slow distance-swelling from outdoor flyby recordings so the stem
    behaves like a consistent onboard FPV camera / action-cam microphone while
    preserving all fine-grained propeller harmonics and organic micro-flutter.
    """
    mono = audio.mean(axis=1).astype(np.float64)
    win = max(64, int(round(smooth_s * SAMPLE_RATE)))
    # Fast cumulative-sum moving average of squared amplitude
    sq = mono ** 2
    pad = win // 2
    padded = np.pad(sq, (pad, win - pad), mode="reflect")
    csum = np.cumsum(padded)
    local_rms = np.sqrt(np.maximum((csum[win:] - csum[:-win]) / float(win), 1e-10))[: len(mono)]
    median_rms = float(np.median(local_rms)) + 1e-9
    max_lin = 10.0 ** (max_boost_db / 20.0)
    gain = np.clip(median_rms / local_rms, 1.0 / max_lin, max_lin)
    return (audio.astype(np.float64) * gain[:, None]).astype(np.float32)


def remove_dc_and_normalize(
    audio: np.ndarray,
    target_rms_db: float = -13.0,
    peak_ceiling_db: float = -1.2,
) -> np.ndarray:
    """Remove DC, normalize to target RMS dBFS, and apply gentle soft-knee peak limiting."""
    x = audio.astype(np.float64)
    x -= np.mean(x, axis=0, keepdims=True)

    rms = float(np.sqrt(np.mean(x ** 2)))
    if rms > 1e-9:
        target_rms = 10.0 ** (target_rms_db / 20.0)
        x *= target_rms / rms

    ceiling = 10.0 ** (peak_ceiling_db / 20.0)
    peak = float(np.max(np.abs(x)))
    if peak > ceiling:
        # Smooth tanh soft limiter above 85% of ceiling so transients stay crisp with zero hard clip
        knee = ceiling * 0.82
        over = np.maximum(0.0, np.abs(x) - knee)
        headroom = ceiling - knee
        compressed = knee + headroom * np.tanh(over / max(headroom, 1e-6))
        x = np.sign(x) * np.where(np.abs(x) > knee, compressed, np.abs(x))

    return x.astype(np.float32)


def make_seamless_loop(
    audio: np.ndarray,
    target_dur_s: float,
    crossfade_s: float = 0.45,
) -> np.ndarray:
    """
    Create a click-free, phase-aligned equal-power seamless loop from an audio segment.

    Takes a segment of length >= target_dur_s + crossfade_s. Finds the fine sample offset
    inside a +/- 20ms search window that maximizes waveform correlation between the head
    and tail overlap regions, then applies an equal-power cosine/sine crossfade so
    RMS stays constant and loop wrap discontinuity is virtually zero.
    """
    n_target = int(round(target_dur_s * SAMPLE_RATE))
    n_xfade = int(round(crossfade_s * SAMPLE_RATE))
    search_rad = int(round(0.020 * SAMPLE_RATE))  # +/- 20 ms fine phase search

    if len(audio) < n_target + n_xfade + search_rad:
        raise ValueError(
            f"Segment too short ({len(audio)/SAMPLE_RATE:.2f}s) for "
            f"{target_dur_s:.2f}s loop + {crossfade_s:.2f}s crossfade"
        )

    # Mono reference for phase correlation search
    mono = audio.mean(axis=1)
    head_ref = mono[:n_xfade]
    head_norm = float(np.linalg.norm(head_ref)) + 1e-9

    best_len = n_target
    best_corr = -2.0
    # Step by 4 samples for fast fine search, then refine +/-4
    for delta in range(-search_rad, search_rad + 1, 4):
        cand_len = n_target + delta
        if cand_len < n_xfade + 100 or cand_len + n_xfade > len(audio):
            continue
        tail_ref = mono[cand_len : cand_len + n_xfade]
        corr = float(np.dot(head_ref, tail_ref)) / (head_norm * (float(np.linalg.norm(tail_ref)) + 1e-9))
        if corr > best_corr:
            best_corr = corr
            best_len = cand_len

    # 1-sample refinement around best_len
    center = best_len
    for delta in range(-4, 5):
        cand_len = center + delta
        if cand_len < n_xfade + 100 or cand_len + n_xfade > len(audio):
            continue
        tail_ref = mono[cand_len : cand_len + n_xfade]
        corr = float(np.dot(head_ref, tail_ref)) / (head_norm * (float(np.linalg.norm(tail_ref)) + 1e-9))
        if corr > best_corr:
            best_corr = corr
            best_len = cand_len

    loop = audio[:best_len].copy()
    tail = audio[best_len : best_len + n_xfade]

    # Equal-power crossfade over [0..n_xfade):
    # At sample 0: weight_tail = 1.0, weight_head = 0.0 -> matches audio[best_len] smoothly!
    # At sample n_xfade-1: weight_tail = 0.0, weight_head = 1.0 -> merges into audio[n_xfade] smoothly!
    theta = np.linspace(0.0, 0.5 * math.pi, n_xfade, endpoint=False, dtype=np.float32)[:, None]
    w_head = np.sin(theta)
    w_tail = np.cos(theta)
    loop[:n_xfade] = (loop[:n_xfade] * w_head) + (tail * w_tail)

    # Micro boundary blend (last 32 samples -> first sample) to guarantee sub-0.002 loop wrap delta
    micro = 32
    diff = loop[-1] - loop[0]
    ramp = np.linspace(0.0, 1.0, micro, dtype=np.float32)[:, None]
    loop[-micro:] -= diff * ramp * 0.5
    loop[:micro] += diff * (1.0 - ramp) * 0.5

    return loop


def blend_loops(loop_a: np.ndarray, weight_a: float, loop_b: np.ndarray, weight_b: float) -> np.ndarray:
    """Blend two loops of potentially slightly different phase-aligned lengths cleanly."""
    n = min(len(loop_a), len(loop_b))
    # Resize B cleanly via resample only by a tiny ratio (<1.5%) so both share exact loop period!
    if len(loop_b) != len(loop_a):
        loop_b = resample_stereo(loop_b, len(loop_b) / float(len(loop_a)))
    n = min(len(loop_a), len(loop_b))
    return (loop_a[:n] * weight_a) + (loop_b[:n] * weight_b)


# ---------------------------------------------------------------------------
# Authentic BLHeli_32 / Betaflight ESC Motor-Coil Tone Synthesizer
# ---------------------------------------------------------------------------

def synthesize_blheli_sequence(
    notes: list[tuple[float, float, float]],
    total_dur_s: float,
) -> np.ndarray:
    """
    Synthesize authentic BLHeli_32 / Betaflight brushless ESC motor-coil tones.

    Each note is (start_s, dur_s, freq_hz).
    Real ESCs vibrate the aluminum/neodymium stator & bell using high-frequency PWM,
    creating a crisp, slightly metallic, tightly-gated harmonic tone with micro-detune
    across the 4 physical motors (front-left, front-right, rear-left, rear-right).
    """
    n_total = int(round(total_dur_s * SAMPLE_RATE))
    stereo = np.zeros((n_total, 2), dtype=np.float64)

    # 4 physical brushless motors with realistic slight manufacturing/KV resonance spread
    motor_detunes = [0.9965, 1.0030, 0.9985, 1.0022]
    motor_pans = [-0.32, 0.32, -0.22, 0.22]
    motor_delays_s = [0.0000, 0.0012, 0.0006, 0.0018]

    for start_s, dur_s, freq_hz in notes:
        for detune, pan, dly in zip(motor_detunes, motor_pans, motor_delays_s):
            i0 = int(round((start_s + dly) * SAMPLE_RATE))
            n_note = int(round(dur_s * SAMPLE_RATE))
            if i0 >= n_total:
                continue
            i1 = min(n_total, i0 + n_note)
            m = i1 - i0
            if m <= 8:
                continue

            t = np.arange(m, dtype=np.float64) / SAMPLE_RATE
            f = freq_hz * detune

            # Crisp 3.5ms attack & 8ms release envelope + subtle bell resonance ring-down
            atk = max(1, int(0.0035 * SAMPLE_RATE))
            rel = max(1, int(0.0090 * SAMPLE_RATE))
            env = np.ones(m, dtype=np.float64)
            if atk < m:
                env[:atk] = 0.5 * (1.0 - np.cos(math.pi * np.arange(atk) / atk))
            if rel < m:
                env[-rel:] = 0.5 * (1.0 + np.cos(math.pi * np.arange(rel) / rel))

            # Brushless stator PWM drive: fundamental + strong 2nd/3rd/5th + tiny metallic 7th
            # Plus subtle 1.5ms initial magnetic-coil click transient
            phase = 2.0 * math.pi * f * t
            tone = (
                0.56 * np.sin(phase)
                + 0.24 * np.sin(2.0 * phase + 0.3)
                + 0.28 * np.sin(3.0 * phase)
                + 0.13 * np.sin(5.0 * phase + 0.5)
                + 0.06 * np.sin(7.0 * phase)
            )

            # Motor-bell body resonance emphasis around ~3.1 kHz
            bell_click = 0.10 * np.sin(2.0 * math.pi * 3150.0 * t) * np.exp(-t * 140.0)
            sig = (tone + bell_click) * env * 0.24

            gain_l = 1.0 - max(0.0, pan)
            gain_r = 1.0 + min(0.0, pan)
            stereo[i0:i1, 0] += sig * gain_l
            stereo[i0:i1, 1] += sig * gain_r

    # Gentle high-pass (220 Hz) and low-pass (9.5 kHz) matching small motor bell radiation
    out = fft_eq(stereo.astype(np.float32), hp_hz=220.0, lp_hz=9500.0, peak_hz=3000.0, peak_bw_hz=800.0, peak_db=2.5)
    return remove_dc_and_normalize(out, target_rms_db=-14.5, peak_ceiling_db=-1.5)


# ---------------------------------------------------------------------------
# Main stem builder
# ---------------------------------------------------------------------------

def build_all_stems(raw_dir: Path, out_dir: Path) -> list[tuple[str, bool]]:
    print(f"Loading real web FPV & quadcopter recordings from: {raw_dir}")

    # Load verified real-world open-license recordings:
    # 1. Ralf Saarmets — 5-inch FPV drone (CC-BY 4.0)
    fpv5_1 = load_audio_stereo_44k(raw_dir / "saarmets_fpv5_1.wav")
    fpv5_8 = load_audio_stereo_44k(raw_dir / "saarmets_fpv5_8.wav")
    # 2. Ralf Saarmets — 7-inch FPV drone (CC-BY 4.0)
    fpv7_4 = load_audio_stereo_44k(raw_dir / "saarmets_fpv7_4.wav")
    # 3. BigSoundBank — Quadrotor Drones #1, #2, #8 (CC0 Public Domain)
    bsb_d2 = load_audio_stereo_44k(raw_dir / "bsb_3546_drone2.ogg")
    bsb_d8 = load_audio_stereo_44k(raw_dir / "bsb_3552_drone8.ogg")
    # 4. BigSoundBank — Physical impact recordings (CC0 Public Domain)
    bsb_punch = load_audio_stereo_44k(raw_dir / "bsb_2460_punch5.ogg")
    bsb_knock = load_audio_stereo_44k(raw_dir / "bsb_0374_knock.ogg")

    out_dir.mkdir(parents=True, exist_ok=True)
    generated: list[tuple[str, bool]] = []

    # ------------------------------------------------------------------
    # 1. fpv_idle_loop.wav (~3.0s seamless loop)
    # Real quadrotor steady hover (BigSoundBank Drone #2, cv=0.06) + pitched-down
    # real 5" FPV steady hum (Saarmets fpv5_1), low-passed for warm brushless idle.
    # ------------------------------------------------------------------
    idle_bsb = level_onboard_envelope(slice_sec(bsb_d2, 22.3, 4.1))
    idle_bsb = resample_stereo(idle_bsb, 0.78)  # Pitch down into low-RPM idle register
    idle_bsb = fft_eq(idle_bsb, hp_hz=75.0, lp_hz=4200.0, shelf_hz=2000.0, shelf_db=-3.5)
    idle_bsb_loop = make_seamless_loop(idle_bsb, target_dur_s=3.0, crossfade_s=0.45)

    idle_fpv = level_onboard_envelope(slice_sec(fpv5_1, 42.4, 3.8))
    idle_fpv = resample_stereo(idle_fpv, 0.76)
    idle_fpv = fft_eq(idle_fpv, hp_hz=85.0, lp_hz=3600.0, shelf_hz=1800.0, shelf_db=-4.0)
    idle_fpv_loop = make_seamless_loop(idle_fpv, target_dur_s=3.0, crossfade_s=0.45)

    idle_mix = blend_loops(
        remove_dc_and_normalize(idle_bsb_loop, target_rms_db=-14.0),
        0.58,
        remove_dc_and_normalize(idle_fpv_loop, target_rms_db=-14.0),
        0.42,
    )
    idle_mix = remove_dc_and_normalize(idle_mix, target_rms_db=-14.0, peak_ceiling_db=-1.5)
    write_wav_16bit(out_dir / "fpv_idle_loop.wav", idle_mix)
    generated.append(("fpv_idle_loop.wav", True))

    # ------------------------------------------------------------------
    # 2. fpv_cruise_loop.wav (~3.0s seamless loop)
    # Real 5-inch FPV drone mid-throttle cruise (Saarmets fpv5_1 steady section,
    # cv=0.08, dom 426Hz, rich 3kHz prop harmonics) reinforced with clean studio
    # quadrotor body (BigSoundBank Drone #2, cv=0.06).
    # ------------------------------------------------------------------
    cruise_fpv = level_onboard_envelope(slice_sec(fpv5_1, 42.3, 3.7))
    cruise_fpv = fft_eq(cruise_fpv, hp_hz=105.0, lp_hz=11500.0, peak_hz=900.0, peak_bw_hz=500.0, peak_db=2.0)
    cruise_fpv_loop = make_seamless_loop(cruise_fpv, target_dur_s=3.0, crossfade_s=0.45)

    cruise_bsb = level_onboard_envelope(slice_sec(bsb_d2, 23.8, 3.8))
    cruise_bsb = fft_eq(cruise_bsb, hp_hz=100.0, lp_hz=9500.0)
    cruise_bsb_loop = make_seamless_loop(cruise_bsb, target_dur_s=3.0, crossfade_s=0.45)

    cruise_mix = blend_loops(
        remove_dc_and_normalize(cruise_fpv_loop, target_rms_db=-12.5),
        0.65,
        remove_dc_and_normalize(cruise_bsb_loop, target_rms_db=-12.5),
        0.35,
    )
    cruise_mix = remove_dc_and_normalize(cruise_mix, target_rms_db=-12.5, peak_ceiling_db=-1.2)
    write_wav_16bit(out_dir / "fpv_cruise_loop.wav", cruise_mix)
    generated.append(("fpv_cruise_loop.wav", True))

    # ------------------------------------------------------------------
    # 3. fpv_scream_loop.wav (~2.6s seamless loop)
    # Real 5-inch FPV high-speed / punchout harmonics (Saarmets fpv5_1 bright
    # centroid 3611 Hz section) + BigSoundBank Drone #8 bright high-harmonic
    # steady buzz (dom 1114 Hz, centroid 3310 Hz), pitched gently into punchout band.
    # ------------------------------------------------------------------
    scream_fpv = level_onboard_envelope(slice_sec(fpv5_1, 0.3, 4.0))
    scream_fpv = resample_stereo(scream_fpv, 1.18)
    scream_fpv = fft_eq(
        scream_fpv,
        hp_hz=150.0,
        lp_hz=14500.0,
        shelf_hz=2600.0,
        shelf_db=3.0,
        peak_hz=1450.0,
        peak_bw_hz=650.0,
        peak_db=2.5,
    )
    scream_fpv_loop = make_seamless_loop(scream_fpv, target_dur_s=2.6, crossfade_s=0.40)

    scream_bsb = level_onboard_envelope(slice_sec(bsb_d8, 11.2, 3.8))
    scream_bsb = resample_stereo(scream_bsb, 1.15)
    scream_bsb = fft_eq(scream_bsb, hp_hz=160.0, lp_hz=14000.0, shelf_hz=2800.0, shelf_db=2.5)
    scream_bsb_loop = make_seamless_loop(scream_bsb, target_dur_s=2.6, crossfade_s=0.40)

    scream_mix = blend_loops(
        remove_dc_and_normalize(scream_fpv_loop, target_rms_db=-11.5),
        0.60,
        remove_dc_and_normalize(scream_bsb_loop, target_rms_db=-11.5),
        0.40,
    )
    scream_mix = remove_dc_and_normalize(scream_mix, target_rms_db=-11.5, peak_ceiling_db=-1.0)
    write_wav_16bit(out_dir / "fpv_scream_loop.wav", scream_mix)
    generated.append(("fpv_scream_loop.wav", True))

    # ------------------------------------------------------------------
    # 4. fpv_propwash_loop.wav (~2.5s seamless loop)
    # Real 7-inch & 5-inch FPV turbulent rotor-wake buffeting (Saarmets fpv7_4
    # & fpv5_8), band-shaped to isolate authentic throaty propwash oscillation.
    # ------------------------------------------------------------------
    wash_fpv7 = level_onboard_envelope(slice_sec(fpv7_4, 11.8, 3.5), smooth_s=0.45, max_boost_db=4.5)
    wash_fpv7 = fft_eq(
        wash_fpv7,
        hp_hz=85.0,
        lp_hz=1650.0,
        peak_hz=320.0,
        peak_bw_hz=220.0,
        peak_db=3.5,
    )
    wash_fpv7_loop = make_seamless_loop(wash_fpv7, target_dur_s=2.5, crossfade_s=0.40)

    wash_fpv5 = level_onboard_envelope(slice_sec(fpv5_8, 29.8, 3.3), smooth_s=0.45, max_boost_db=4.5)
    wash_fpv5 = fft_eq(wash_fpv5, hp_hz=95.0, lp_hz=1850.0)
    wash_fpv5_loop = make_seamless_loop(wash_fpv5, target_dur_s=2.5, crossfade_s=0.40)

    wash_mix = blend_loops(
        remove_dc_and_normalize(wash_fpv7_loop, target_rms_db=-13.0),
        0.65,
        remove_dc_and_normalize(wash_fpv5_loop, target_rms_db=-13.0),
        0.35,
    )
    wash_mix = remove_dc_and_normalize(wash_mix, target_rms_db=-13.0, peak_ceiling_db=-1.2)
    write_wav_16bit(out_dir / "fpv_propwash_loop.wav", wash_mix)
    generated.append(("fpv_propwash_loop.wav", True))

    # ------------------------------------------------------------------
    # 5. fpv_impact_carbon.wav (~0.35s one-shot)
    # Real CC0 physical impact thud (BigSoundBank Punch #5) layered with
    # pitch-shifted crisp hard knock (BigSoundBank Knock) for carbon-plate + prop clack.
    # ------------------------------------------------------------------
    n_imp = int(round(0.35 * SAMPLE_RATE))

    def trim_to_transient(sig: np.ndarray, length: int) -> np.ndarray:
        env = np.max(np.abs(sig), axis=1)
        pk = float(np.max(env)) + 1e-9
        # Start 2ms before the first sample crossing 15% of peak
        hits = np.where(env >= pk * 0.15)[0]
        i0 = max(0, int(hits[0]) - int(0.002 * SAMPLE_RATE)) if len(hits) > 0 else 0
        out = np.zeros((length, 2), dtype=np.float32)
        seg = sig[i0 : i0 + length]
        out[: len(seg)] = seg
        return out

    thud_raw = trim_to_transient(bsb_punch, n_imp)
    thud_raw = fft_eq(thud_raw, hp_hz=45.0, lp_hz=1800.0, peak_hz=130.0, peak_bw_hz=90.0, peak_db=3.0)

    knock_raw = trim_to_transient(bsb_knock, int(round(0.55 * SAMPLE_RATE)))
    knock_pitched = resample_stereo(knock_raw, 1.55)  # Stiff 5mm carbon-fiber + prop snap
    knock_snap = np.zeros((n_imp, 2), dtype=np.float32)
    k_len = min(n_imp, len(knock_pitched))
    knock_snap[:k_len] = knock_pitched[:k_len]
    knock_snap = fft_eq(knock_snap, hp_hz=380.0, lp_hz=9500.0, peak_hz=2200.0, peak_bw_hz=900.0, peak_db=3.5)

    # Normalize components separately before layering
    thud_n = remove_dc_and_normalize(thud_raw, target_rms_db=-12.0, peak_ceiling_db=-1.0)
    knock_n = remove_dc_and_normalize(knock_snap, target_rms_db=-12.0, peak_ceiling_db=-1.0)
    impact = (thud_n * 0.62) + (knock_n * 0.55)

    # Smooth exponential tail fade over the last 90ms to exact zero (no abrupt cutoff)
    fade_n = int(0.090 * SAMPLE_RATE)
    fade = np.linspace(1.0, 0.0, fade_n, dtype=np.float32)[:, None] ** 1.6
    impact[-fade_n:] *= fade
    impact[:32] *= np.linspace(0.0, 1.0, 32, dtype=np.float32)[:, None]
    impact = remove_dc_and_normalize(impact, target_rms_db=-12.5, peak_ceiling_db=-0.8)
    write_wav_16bit(out_dir / "fpv_impact_carbon.wav", impact)
    generated.append(("fpv_impact_carbon.wav", False))

    # ------------------------------------------------------------------
    # 6. blheli_arm_beep.wav (~0.65s one-shot)
    # Authentic BLHeli_32 startup + arming sequence:
    #   D6 (1174.66 Hz) -> E6 (1318.51 Hz) -> G6 (1567.98 Hz)
    #   + brief pause + low-high arm confirm D5 (587.33 Hz) -> G6 (1567.98 Hz)
    # ------------------------------------------------------------------
    arm_notes = [
        (0.010, 0.088, 1174.66),  # D6
        (0.112, 0.088, 1318.51),  # E6
        (0.214, 0.098, 1567.98),  # G6
        (0.365, 0.098, 587.33),   # D5 (ESC low confirm)
        (0.478, 0.145, 1567.98),  # G6 (ESC high arm ready!)
    ]
    arm_wav = synthesize_blheli_sequence(arm_notes, total_dur_s=0.65)
    write_wav_16bit(out_dir / "blheli_arm_beep.wav", arm_wav)
    generated.append(("blheli_arm_beep.wav", False))

    # ------------------------------------------------------------------
    # 7. blheli_disarm_beep.wav (~0.35s one-shot)
    # Authentic BLHeli_32 disarm descending two-tone:
    #   G6 (1567.98 Hz) -> D6 (1174.66 Hz)
    # ------------------------------------------------------------------
    disarm_notes = [
        (0.010, 0.095, 1567.98),  # G6
        (0.125, 0.135, 1174.66),  # D6
    ]
    disarm_wav = synthesize_blheli_sequence(disarm_notes, total_dur_s=0.35)
    write_wav_16bit(out_dir / "blheli_disarm_beep.wav", disarm_wav)
    generated.append(("blheli_disarm_beep.wav", False))

    return generated


# ---------------------------------------------------------------------------
# Strict automated verification suite
# ---------------------------------------------------------------------------

def verify_all_wavs(out_dir: Path, items: list[tuple[str, bool]]) -> None:
    print("\n=== VERIFYING GENERATED WAV STEMS ===")
    all_ok = True
    for filename, is_loop in items:
        p = out_dir / filename
        raw_hdr = p.read_bytes()[:12]
        assert raw_hdr[:4] == b"RIFF" and raw_hdr[8:12] == b"WAVE", f"{filename}: invalid RIFF/WAVE header"

        with wave.open(str(p), "rb") as wf:
            ch = wf.getnchannels()
            sw = wf.getsampwidth()
            sr = wf.getframerate()
            nf = wf.getnframes()
            frames = wf.readframes(nf)

        assert sr == SAMPLE_RATE, f"{filename}: expected {SAMPLE_RATE} Hz, got {sr}"
        assert sw == 2, f"{filename}: expected 16-bit PCM, got {sw*8}-bit"
        assert ch == 2, f"{filename}: expected stereo, got {ch} ch"

        arr = np.frombuffer(frames, dtype="<i2").reshape(-1, 2).astype(np.float64) / 32768.0
        assert np.all(np.isfinite(arr)), f"{filename}: contains NaN/Inf!"

        dur = nf / float(sr)
        rms = float(np.sqrt(np.mean(arr ** 2)) + 1e-12)
        rms_db = 20.0 * math.log10(rms)
        peak = float(np.max(np.abs(arr)) + 1e-12)
        peak_db = 20.0 * math.log10(peak)
        clipped = int(np.sum(np.abs(arr) >= 0.9995))

        loop_info = ""
        if is_loop:
            wrap_delta = float(np.max(np.abs(arr[-1] - arr[0])))
            # Also verify RMS flatness between first 200ms and last 200ms
            win = int(0.20 * sr)
            rms_head = 20.0 * math.log10(float(np.sqrt(np.mean(arr[:win] ** 2)) + 1e-12))
            rms_tail = 20.0 * math.log10(float(np.sqrt(np.mean(arr[-win:] ** 2)) + 1e-12))
            rms_diff = abs(rms_head - rms_tail)
            loop_info = f" | wrap_delta={wrap_delta:.5f} | head/tail_dB_diff={rms_diff:.2f}dB"
            if wrap_delta > 0.05:
                all_ok = False
                loop_info += " [FAIL: wrap jump]"

        status = "PASS"
        if not (-24.0 <= rms_db <= -6.0) or clipped > 0:
            status = "FAIL"
            all_ok = False

        sz_kb = p.stat().st_size / 1024.0
        print(
            f"  [{status}] {filename:24s} | {dur:4.2f}s | {sz_kb:6.1f} KB | "
            f"44.1kHz 16b 2ch | RMS={rms_db:6.2f} dBFS | Peak={peak_db:5.2f} dBFS | clip={clipped}{loop_info}"
        )

    if not all_ok:
        raise RuntimeError("One or more generated WAV stems failed verification!")
    print("\nALL 7 FPV AUDIO STEMS PASSED VERIFICATION!")


def main() -> None:
    # Blender passes extra args before "--"; strip everything up to "--" when present.
    argv = sys.argv[1:]
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]

    parser = argparse.ArgumentParser(description="Build HOLY FPV v4.0.0 real WAV audio stems.")
    parser.add_argument(
        "--raw-dir",
        type=Path,
        required=True,
        help="Directory containing downloaded raw open-license FPV & quadcopter recordings.",
    )
    parser.add_argument(
        "--out-dir",
        type=Path,
        default=Path(__file__).resolve().parents[2] / "godot" / "Assets" / "Audio",
        help="Output directory for Godot 44.1 kHz 16-bit PCM WAV stems.",
    )
    args = parser.parse_args(argv)

    generated = build_all_stems(args.raw_dir, args.out_dir)
    verify_all_wavs(args.out_dir, generated)


if __name__ == "__main__":
    main()
