# Third-Party Audio Licenses & Attribution

HOLY FPV v4.0.0 uses real-world FPV drone, quadrotor, and physical impact field recordings obtained under permissive open licenses (CC0 Public Domain, CC BY 4.0, and MIT), processed into seamless 44.1 kHz 16-bit stereo PCM loops via [`tools/audio/prepare_fpv_audio.py`](tools/audio/prepare_fpv_audio.py).

## Included Real-World Audio Sources

| Local Stem(s) | Original Title / File | Author / Maintainer | Source URL | License | Modifications Made |
| --- | --- | --- | --- | --- | --- |
| `fpv_idle_loop.wav`, `fpv_cruise_loop.wav`, `fpv_scream_loop.wav` | `fpv5/fpv_53_1.wav` (*Public WAV dataset for FPV drone audio classification and detection* — 5-inch FPV drone) | Ralf Saarmets (© 2026) | `https://github.com/saarmets/fpv-drone-audio-classification-dataset/blob/main/fpv5/fpv_53_1.wav` (`https://raw.githubusercontent.com/saarmets/fpv-drone-audio-classification-dataset/main/fpv5/fpv_53_1.wav`) | **CC BY 4.0** (`https://creativecommons.org/licenses/by/4.0/`) | Trimmed to steady flight segments, resampled/EQ-shaped for idle/cruise/scream RPM bands, blended with CC0 quadrotor body, equal-power crossfaded into seamless 44.1 kHz 16-bit loops, RMS-normalized. |
| `fpv_propwash_loop.wav` | `fpv5/fpv_53_8.wav` & `fpv7/fpv_72_4.wav` (*Public WAV dataset for FPV drone audio classification and detection* — 5-inch & 7-inch FPV drones) | Ralf Saarmets (© 2026) | `https://github.com/saarmets/fpv-drone-audio-classification-dataset/blob/main/fpv5/fpv_53_8.wav` and `https://github.com/saarmets/fpv-drone-audio-classification-dataset/blob/main/fpv7/fpv_72_4.wav` | **CC BY 4.0** (`https://creativecommons.org/licenses/by/4.0/`) | Extracted turbulent rotor-wake segments, band-shaped (85–1850 Hz) to isolate propwash buffeting, equal-power crossfaded into a 2.5s seamless loop, RMS-normalized. |
| `fpv_idle_loop.wav`, `fpv_cruise_loop.wav` | **Drone #2** (`detail-3546.html`, `3546.ogg`) — Small quadrotor drone hovering & flight | Joseph SARDIN (BigSoundBank) | `https://bigsoundbank.com/detail-3546.html` (`https://bigsoundbank.com/UPLOAD/ogg/3546.ogg`) | **CC0 1.0 Universal (Public Domain)** (`https://bigsoundbank.com/licenses.html`) | Decoded from 48 kHz OGG to 44.1 kHz PCM, extracted steady hover/cruise slices, EQ-shaped, blended with real 5" FPV recordings, crossfaded into seamless loops. |
| `fpv_scream_loop.wav` | **Drone #8** (`detail-3552.html`, `3552.ogg`) — Quadrotor high-harmonic flight | Joseph SARDIN (BigSoundBank) | `https://bigsoundbank.com/detail-3552.html` (`https://bigsoundbank.com/UPLOAD/ogg/3552.ogg`) | **CC0 1.0 Universal (Public Domain)** (`https://bigsoundbank.com/licenses.html`) | Extracted bright high-harmonic flight segment, pitch-calibrated (`1.15×`), high-shelf EQ'd, blended with 5" FPV punchout harmonics, crossfaded into seamless loop. |
| `fpv_impact_carbon.wav` | **Punch #5** (`punch-5-s2460.html`, `2460.ogg`) & **Knock on a lightweight door** (`knock-on-a-light-door-s0374.html`, `0374.ogg`) | Joseph SARDIN (BigSoundBank) | `https://bigsoundbank.com/UPLOAD/ogg/2460.ogg` and `https://bigsoundbank.com/UPLOAD/ogg/0374.ogg` | **CC0 1.0 Universal (Public Domain)** (`https://bigsoundbank.com/licenses.html`) | Trimmed to transient attack, pitch-shifted knock (`1.55×`) for carbon-plate/polycarbonate prop snap, layered with low-end physical thud, faded cleanly to 0.35s one-shot. |

## Original / Synthesized Stems (MIT License — HOLY FPV Project)

| Local Stem(s) | Description | Author | License |
| --- | --- | --- | --- |
| `blheli_arm_beep.wav` | Synthesized authentic BLHeli_32 / Betaflight 4-motor stator-winding startup & arm confirmation sequence (`D6 → E6 → G6`, `D5 → G6`) | HOLY FPV Simulator (`tools/audio/prepare_fpv_audio.py`) | **MIT License** |
| `blheli_disarm_beep.wav` | Synthesized authentic BLHeli_32 / Betaflight 4-motor disarm descending two-tone (`G6 → D6`) | HOLY FPV Simulator (`tools/audio/prepare_fpv_audio.py`) | **MIT License** |

## Attribution Summary for CC BY 4.0 Compliance

> Incorporates modified real 5-inch and 7-inch FPV drone audio segments from *"Public WAV dataset for FPV drone audio classification and detection"* © 2026 by **Ralf Saarmets** (`https://github.com/saarmets/fpv-drone-audio-classification-dataset`), licensed under **CC BY 4.0** (`https://creativecommons.org/licenses/by/4.0/`). All other real-world source samples are **CC0 Public Domain** recordings by **Joseph SARDIN** (`https://bigsoundbank.com/`).
