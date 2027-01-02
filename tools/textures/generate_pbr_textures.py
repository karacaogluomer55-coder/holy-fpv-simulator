"""
HOLY FPV v3.2 — Deterministic Seamless 1024x1024 Procedural PBR Texture Generator.

Generates 9 complete seamless PBR texture sets (27 PNG files) in godot/Assets/Textures/:
  1. asphalt_wet_{albedo,normal,roughness}.png
  2. concrete_industrial_{albedo,normal,roughness}.png
  3. rust_corrugated_{albedo,normal,roughness}.png
  4. stadium_turf_{albedo,normal,roughness}.png
  5. dirt_track_{albedo,normal,roughness}.png
  6. carbon_weave_{albedo,normal,roughness}.png
  7. wood_crate_{albedo,normal,roughness}.png
  8. gravel_rally_{albedo,normal,roughness}.png        (v3.2)
  9. concrete_patched_{albedo,normal,roughness}.png    (v3.2)

Conventions:
  - 1024x1024, mathematically seamless (periodic wrapping in X and Y)
  - Albedo: 8-bit RGB (sRGB)
  - Normal: 8-bit RGB tangent-space OpenGL (+Y green-up, Godot 4 standard)
  - Roughness: 8-bit Grayscale (linear, 0=mirror glossy, 255=fully matte)

Usage:
  "C:\\Program Files\\Blender Foundation\\Blender 5.3\\5.3\\python\\bin\\python.exe" tools/textures/generate_pbr_textures.py [--only-v32]
"""

from __future__ import annotations

import math
import os
import struct
import sys
import time
import zlib

import numpy as np


SIZE = 1024
SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
REPO_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
OUT_DIR = os.path.join(REPO_ROOT, "godot", "Assets", "Textures")


# ==============================================================================
# Fast Vectorized PNG Writer (RGB + Grayscale, Sub Filter)
# ==============================================================================

def _png_chunk(tag: bytes, payload: bytes) -> bytes:
    crc = zlib.crc32(tag + payload) & 0xFFFFFFFF
    return struct.pack(">I", len(payload)) + tag + payload + struct.pack(">I", crc)


def save_png(filepath: str, arr: np.ndarray) -> int:
    """Save uint8 HxW (grayscale) or HxWx3 (RGB) numpy array as PNG using fast Sub filter."""
    os.makedirs(os.path.dirname(filepath), exist_ok=True)
    if arr.ndim == 2:
        h, w = arr.shape
        color_type = 0  # Grayscale
        bpp = 1
        rows = arr.astype(np.uint8, copy=False)
        filtered = np.empty((h, w + 1), dtype=np.uint8)
        filtered[:, 0] = 1  # Sub filter
        filtered[:, 1] = rows[:, 0]
        filtered[:, 2:] = (rows[:, 1:].astype(np.int16) - rows[:, :-1].astype(np.int16)) & 0xFF
    elif arr.ndim == 3 and arr.shape[2] == 3:
        h, w, _ = arr.shape
        color_type = 2  # RGB
        bpp = 3
        rows = arr.astype(np.uint8, copy=False).reshape(h, w * 3)
        filtered = np.empty((h, w * 3 + 1), dtype=np.uint8)
        filtered[:, 0] = 1  # Sub filter
        filtered[:, 1 : 1 + bpp] = rows[:, :bpp]
        filtered[:, 1 + bpp :] = (rows[:, bpp:].astype(np.int16) - rows[:, :-bpp].astype(np.int16)) & 0xFF
    else:
        raise ValueError(f"Unsupported array shape for PNG: {arr.shape}")

    compressed = zlib.compress(filtered.tobytes(), level=6)
    ihdr = struct.pack(">IIBBBBB", w, h, 8, color_type, 0, 0, 0)
    png_bytes = (
        b"\x89PNG\r\n\x1a\n"
        + _png_chunk(b"IHDR", ihdr)
        + _png_chunk(b"IDAT", compressed)
        + _png_chunk(b"IEND", b"")
    )
    with open(filepath, "wb") as f:
        f.write(png_bytes)
    return len(png_bytes)


# ==============================================================================
# Seamless Periodic Noise & Height-to-Normal Primitives
# ==============================================================================

def _fade(t: np.ndarray) -> np.ndarray:
    return t * t * t * (t * (t * 6.0 - 15.0) + 10.0)


def _clamp01(x: np.ndarray) -> np.ndarray:
    return np.clip(x, 0.0, 1.0)


def _smoothstep(e0: float, e1: float, x: np.ndarray) -> np.ndarray:
    t = np.clip((x - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def value_noise_periodic(
    size: int,
    freq_x: int,
    freq_y: int,
    seed: int,
    u_grid: np.ndarray | None = None,
    v_grid: np.ndarray | None = None,
) -> np.ndarray:
    """Strictly periodic 2D value noise in [0, 1] with quintic interpolation."""
    rng = np.random.default_rng(seed)
    grid = rng.random((freq_y, freq_x), dtype=np.float32)

    if u_grid is None or v_grid is None:
        xs = (np.arange(size, dtype=np.float32) / size) * freq_x
        ys = (np.arange(size, dtype=np.float32) / size) * freq_y
        x0 = np.floor(xs).astype(np.int32) % freq_x
        y0 = np.floor(ys).astype(np.int32) % freq_y
        x1 = (x0 + 1) % freq_x
        y1 = (y0 + 1) % freq_y
        fx = _fade(xs - np.floor(xs))[None, :]
        fy = _fade(ys - np.floor(ys))[:, None]

        c00 = grid[y0[:, None], x0[None, :]]
        c10 = grid[y0[:, None], x1[None, :]]
        c01 = grid[y1[:, None], x0[None, :]]
        c11 = grid[y1[:, None], x1[None, :]]
    else:
        xs = (u_grid % 1.0) * freq_x
        ys = (v_grid % 1.0) * freq_y
        x0 = np.floor(xs).astype(np.int32) % freq_x
        y0 = np.floor(ys).astype(np.int32) % freq_y
        x1 = (x0 + 1) % freq_x
        y1 = (y0 + 1) % freq_y
        fx = _fade(xs - np.floor(xs))
        fy = _fade(ys - np.floor(ys))

        c00 = grid[y0, x0]
        c10 = grid[y0, x1]
        c01 = grid[y1, x0]
        c11 = grid[y1, x1]

    nx0 = c00 * (1.0 - fx) + c10 * fx
    nx1 = c01 * (1.0 - fx) + c11 * fx
    return nx0 * (1.0 - fy) + nx1 * fy


def fbm_periodic(
    size: int,
    base_fx: int,
    base_fy: int | None = None,
    octaves: int = 5,
    gain: float = 0.5,
    seed: int = 0,
    u_grid: np.ndarray | None = None,
    v_grid: np.ndarray | None = None,
) -> np.ndarray:
    """Strictly periodic multi-octave FBM normalized to [0, 1]."""
    if base_fy is None:
        base_fy = base_fx
    acc = np.zeros((size, size), dtype=np.float32)
    amp = 1.0
    amp_sum = 0.0
    fx, fy = base_fx, base_fy
    for o in range(octaves):
        if fx > size // 2 and fy > size // 2:
            break
        acc += amp * value_noise_periodic(
            size,
            min(fx, size // 2),
            min(fy, size // 2),
            seed + o * 1013,
            u_grid=u_grid,
            v_grid=v_grid,
        )
        amp_sum += amp
        amp *= gain
        fx *= 2
        fy *= 2
    return acc / max(amp_sum, 1e-6)


def voronoi_periodic(
    size: int,
    cells_x: int,
    cells_y: int | None = None,
    seed: int = 0,
    jitter: float = 0.85,
    u_grid: np.ndarray | None = None,
    v_grid: np.ndarray | None = None,
) -> tuple[np.ndarray, np.ndarray, np.ndarray]:
    """
    Strictly periodic 2D Worley/Voronoi noise.
    Returns (f1_dist, f2_minus_f1, cell_value) all in ~[0, 1].
    """
    if cells_y is None:
        cells_y = cells_x
    rng = np.random.default_rng(seed)
    px = rng.uniform(0.5 - jitter * 0.5, 0.5 + jitter * 0.5, (cells_y, cells_x)).astype(np.float32)
    py = rng.uniform(0.5 - jitter * 0.5, 0.5 + jitter * 0.5, (cells_y, cells_x)).astype(np.float32)
    cval = rng.random((cells_y, cells_x), dtype=np.float32)

    if u_grid is None or v_grid is None:
        gx = (np.arange(size, dtype=np.float32) / size) * cells_x
        gy = (np.arange(size, dtype=np.float32) / size) * cells_y
        gx, gy = np.meshgrid(gx, gy)
    else:
        gx = (u_grid % 1.0) * cells_x
        gy = (v_grid % 1.0) * cells_y

    ix = np.floor(gx).astype(np.int32)
    iy = np.floor(gy).astype(np.int32)
    fx = gx - ix
    fy = gy - iy

    f1 = np.full((size, size), 1e9, dtype=np.float32)
    f2 = np.full((size, size), 1e9, dtype=np.float32)
    best_val = np.zeros((size, size), dtype=np.float32)

    for dy in (-1, 0, 1):
        ny = (iy + dy) % cells_y
        for dx in (-1, 0, 1):
            nx = (ix + dx) % cells_x
            rx = dx + px[ny, nx] - fx
            ry = dy + py[ny, nx] - fy
            d2 = rx * rx + ry * ry
            closer1 = d2 < f1
            closer2 = (~closer1) & (d2 < f2)
            f2 = np.where(closer1, f1, np.where(closer2, d2, f2))
            f1 = np.where(closer1, d2, f1)
            best_val = np.where(closer1, cval[ny, nx], best_val)

    f1 = np.sqrt(f1)
    f2 = np.sqrt(f2)
    return f1, f2 - f1, best_val


def height_to_normal_opengl(height: np.ndarray, strength: float = 4.0) -> np.ndarray:
    """
    Convert a periodic height map in [0, 1] into a tangent-space OpenGL (+Y green-up) normal map (uint8 RGB).
    Uses periodic Scharr 3x3 gradient operator for crisp isotropic derivatives without edge seams.
    """
    h = height.astype(np.float32)
    # Periodic Scharr kernel weights: [3, 10, 3] / 32
    tl = np.roll(np.roll(h, 1, axis=0), 1, axis=1)
    tc = np.roll(h, 1, axis=0)
    tr = np.roll(np.roll(h, 1, axis=0), -1, axis=1)
    ml = np.roll(h, 1, axis=1)
    mr = np.roll(h, -1, axis=1)
    bl = np.roll(np.roll(h, -1, axis=0), 1, axis=1)
    bc = np.roll(h, -1, axis=0)
    br = np.roll(np.roll(h, -1, axis=0), -1, axis=1)

    dh_dx = ((3.0 * tr + 10.0 * mr + 3.0 * br) - (3.0 * tl + 10.0 * ml + 3.0 * bl)) / 32.0
    dh_drow = ((3.0 * bl + 10.0 * bc + 3.0 * br) - (3.0 * tl + 10.0 * tc + 3.0 * tr)) / 32.0

    # OpenGL +Y green-up:
    # +X right -> nx = -dh_dx * strength
    # +Y up (= -row) -> ny = +dh_drow * strength
    nx = -dh_dx * strength
    ny = +dh_drow * strength
    nz = np.ones_like(nx, dtype=np.float32)
    inv_len = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz)
    nx *= inv_len
    ny *= inv_len
    nz *= inv_len

    rgb = np.empty((h.shape[0], h.shape[1], 3), dtype=np.uint8)
    rgb[:, :, 0] = np.clip((nx * 0.5 + 0.5) * 255.0 + 0.5, 0, 255).astype(np.uint8)
    rgb[:, :, 1] = np.clip((ny * 0.5 + 0.5) * 255.0 + 0.5, 0, 255).astype(np.uint8)
    rgb[:, :, 2] = np.clip((nz * 0.5 + 0.5) * 255.0 + 0.5, 0, 255).astype(np.uint8)
    return rgb


def mix_rgb(c0: tuple[float, float, float], c1: tuple[float, float, float], t: np.ndarray) -> np.ndarray:
    t3 = _clamp01(t)[:, :, None]
    a = np.array(c0, dtype=np.float32)[None, None, :]
    b = np.array(c1, dtype=np.float32)[None, None, :]
    return a * (1.0 - t3) + b * t3


def to_u8_rgb(arr: np.ndarray) -> np.ndarray:
    return np.clip(arr * 255.0 + 0.5, 0, 255).astype(np.uint8)


def to_u8_gray(arr: np.ndarray) -> np.ndarray:
    return np.clip(arr * 255.0 + 0.5, 0, 255).astype(np.uint8)


def make_uv_grids(size: int) -> tuple[np.ndarray, np.ndarray]:
    lin = np.arange(size, dtype=np.float32) / size
    return np.meshgrid(lin, lin)


# ==============================================================================
# Texture 1: asphalt_wet (Cracked Wet Industrial Asphalt + Glossy Puddles)
# ==============================================================================

def gen_asphalt_wet() -> tuple[np.ndarray, np.ndarray, np.ndarray]:
    u, v = make_uv_grids(SIZE)

    # Multi-scale tarmac aggregate & subtle bitumen mottling (crisp high-freq angular grit, never polka-dots!)
    macro = fbm_periodic(SIZE, 4, 4, octaves=4, seed=101)
    mid = fbm_periodic(SIZE, 16, 16, octaves=4, seed=102)
    fine_agg = fbm_periodic(SIZE, 96, 96, octaves=3, seed=103)
    # Angular crushed stone aggregate via domain-warped high-freq Voronoi
    au = u + (fbm_periodic(SIZE, 64, 64, octaves=2, seed=114) - 0.5) * 0.012
    av = v + (fbm_periodic(SIZE, 64, 64, octaves=2, seed=115) - 0.5) * 0.012
    agg_f1, agg_edge, agg_val = voronoi_periodic(SIZE, 180, 180, seed=104, jitter=0.95, u_grid=au, v_grid=av)
    agg_stone = _smoothstep(0.03, 0.22, agg_edge)  # Crisp angular facets between packed crushed stones

    rng = np.random.default_rng(105)
    micro_grit = rng.normal(0.0, 1.0, (SIZE, SIZE)).astype(np.float32)
    # Subtle tire-track wear polish along Y
    tire_polish = np.sin(u * 2.0 * math.pi * 2.0 + (macro - 0.5) * 1.2) * 0.5 + 0.5

    # Localized organic bitumen cracks (gated so they form natural fractured veins, not a uniform web)
    warp_u = u + (fbm_periodic(SIZE, 6, 6, octaves=4, seed=106) - 0.5) * 0.11
    warp_v = v + (fbm_periodic(SIZE, 6, 6, octaves=4, seed=107) - 0.5) * 0.11
    _, crack_edge_lg, _ = voronoi_periodic(SIZE, 4, 4, seed=108, jitter=0.92, u_grid=warp_u, v_grid=warp_v)
    _, crack_edge_sm, _ = voronoi_periodic(SIZE, 10, 10, seed=109, jitter=0.92, u_grid=warp_u, v_grid=warp_v)
    crack_zone = _smoothstep(0.36, 0.64, fbm_periodic(SIZE, 3, 3, octaves=3, seed=116))
    crack_main = (1.0 - _smoothstep(0.0, 0.018, crack_edge_lg)) * (0.35 + 0.65 * crack_zone)
    crack_branch = (1.0 - _smoothstep(0.0, 0.012, crack_edge_sm)) * _smoothstep(0.50, 0.78, crack_zone)
    cracks = np.maximum(crack_main, crack_branch * 0.65)

    # Wet puddle mask: organic low-lying pools (~32% coverage) with realistic damp meniscus halo
    pw_u = u + (fbm_periodic(SIZE, 4, 4, octaves=3, seed=110) - 0.5) * 0.14
    pw_v = v + (fbm_periodic(SIZE, 4, 4, octaves=3, seed=111) - 0.5) * 0.14
    puddle_field = fbm_periodic(SIZE, 3, 3, octaves=4, seed=112, u_grid=pw_u, v_grid=pw_v)
    puddle_mask = _smoothstep(0.54, 0.60, puddle_field)
    damp_halo = _smoothstep(0.44, 0.55, puddle_field)

    # Height map: dense packed angular tarmac aggregate - cracks, FLATTENED inside standing water!
    dry_height = (
        0.50
        + (macro - 0.5) * 0.10
        + (mid - 0.5) * 0.08
        + (agg_stone - 0.5) * 0.24
        + (fine_agg - 0.5) * 0.18
        + np.clip(micro_grit, -2.5, 2.5) * 0.032
        - cracks * 0.42
    )
    water_level = 0.56
    height = dry_height * (1.0 - puddle_mask * 0.95) + water_level * (puddle_mask * 0.95)

    # Albedo: dark charcoal-slate tarmac with realistic fine mineral salt-and-pepper aggregate
    base_col = mix_rgb((0.155, 0.160, 0.172), (0.245, 0.250, 0.260), macro * 0.55 + mid * 0.30 + tire_polish * 0.15)
    # Packed angular stones subtly vary in mineral shade (no isolated polka dots)
    stone_shade = (agg_val - 0.5) * 0.075 * agg_stone + (fine_agg - 0.5) * 0.055
    albedo = base_col + stone_shade[:, :, None]
    # Subtle warm/cool mineral tint on individual crushed stones
    mineral_warm = _smoothstep(0.72, 0.95, agg_val) * agg_stone * 0.045
    albedo += mineral_warm[:, :, None] * np.array([1.0, 0.92, 0.80], dtype=np.float32)
    albedo += (np.clip(micro_grit, -2.2, 2.2) * 0.014)[:, :, None]
    # Darken cracks (bitumen tar / shadow inside)
    albedo *= (1.0 - cracks[:, :, None] * 0.72)
    # Wet darkening physics: damp halo darkens ~22%, standing puddle darkens ~42%
    wet_darken = 1.0 - damp_halo * 0.22 - puddle_mask * 0.24
    albedo *= wet_darken[:, :, None]
    albedo += (puddle_mask * 0.016)[:, :, None] * np.array([0.75, 0.88, 1.0], dtype=np.float32)

    # Roughness: dry aggregate (0.78..0.93) -> damp rim (0.36..0.52) -> mirror-glossy puddle (0.06..0.11)
    dry_rough = 0.82 + (1.0 - agg_stone) * 0.09 - tire_polish * 0.06 + (fine_agg - 0.5) * 0.08 + cracks * 0.10
    rough = dry_rough * (1.0 - damp_halo * 0.46)
    rough = rough * (1.0 - puddle_mask) + (0.065 + fine_agg * 0.032) * puddle_mask
    rough = _clamp01(rough)

    normal = height_to_normal_opengl(height, strength=5.0)
    return to_u8_rgb(albedo), normal, to_u8_gray(rough)


# ==============================================================================
# Texture 2: concrete_industrial (Brutalist Formwork Panels, Tie Holes & Grime)
# ==============================================================================

def gen_concrete_industrial() -> tuple[np.ndarray, np.ndarray, np.ndarray]:
    u, v = make_uv_grids(SIZE)

    # 2x4 poured concrete formwork panels
    cols, rows = 2, 4
    pu = (u * cols) % 1.0
    pv = (v * rows) % 1.0
    col_id = np.floor(u * cols).astype(np.int32)
    row_id = np.floor(v * rows).astype(np.int32)
    panel_hash = ((col_id * 37 + row_id * 91) % 17) / 16.0

    # Recessed bevel formwork seam grooves (slightly weathered/chipped edges)
    edge_jitter = (fbm_periodic(SIZE, 48, 48, octaves=2, seed=209) - 0.5) * 1.4
    seam_x = np.minimum(pu, 1.0 - pu) * (SIZE / cols) + edge_jitter
    seam_y = np.minimum(pv, 1.0 - pv) * (SIZE / rows) + edge_jitter
    seam_mask = np.maximum(1.0 - _smoothstep(1.2, 5.2, seam_x), 1.0 - _smoothstep(1.2, 5.2, seam_y))

    # Recessed tie-rod cone holes (2 per panel at pu=0.25, 0.75 and pv=0.5)
    tie_holes = np.zeros((SIZE, SIZE), dtype=np.float32)
    drip_streaks = np.zeros((SIZE, SIZE), dtype=np.float32)
    streak_noise = fbm_periodic(SIZE, 32, 8, octaves=4, seed=201)
    for tx in (0.25, 0.75):
        dx = (pu - tx) * (SIZE / cols)
        dy = (pv - 0.50) * (SIZE / rows)
        dist = np.sqrt(dx * dx + dy * dy)
        hole = 1.0 - _smoothstep(4.2, 9.0, dist)
        tie_holes = np.maximum(tie_holes, hole)
        below = np.where(pv >= 0.50, pv - 0.50, 1.0)
        drip_w = np.exp(-((dx / 12.0) ** 2))
        drip_len = np.exp(-below * 4.2) * (pv >= 0.50)
        drip_streaks = np.maximum(drip_streaks, drip_w * drip_len * (0.45 + 0.55 * streak_noise))

    # Multi-scale concrete mottling, formwork shuttering imprint, micro-grain & subtle irregular bug-holes
    macro = fbm_periodic(SIZE, 4, 4, octaves=5, seed=202)
    mid = fbm_periodic(SIZE, 16, 16, octaves=4, seed=203)
    fine = fbm_periodic(SIZE, 96, 96, octaves=3, seed=204)
    form_grain = fbm_periodic(SIZE, 12, 96, octaves=3, seed=207)  # Subtle horizontal board-form impression
    bu = u + (fine - 0.5) * 0.008
    bv = v + (fine - 0.5) * 0.008
    pin_f1, _, pin_val = voronoi_periodic(SIZE, 96, 96, seed=205, jitter=0.95, u_grid=bu, v_grid=bv)
    pinholes = (1.0 - _smoothstep(0.03, 0.13, pin_f1)) * _smoothstep(0.84, 0.96, pin_val)
    rng = np.random.default_rng(208)
    micro_sand = rng.normal(0.0, 1.0, (SIZE, SIZE)).astype(np.float32)

    # Vertical water-weathering streaks from horizontal panel seams
    seam_drip = np.exp(-pv * 5.2) * fbm_periodic(SIZE, 28, 6, octaves=4, seed=206)

    height = (
        0.62
        + (macro - 0.5) * 0.12
        + (mid - 0.5) * 0.08
        + (fine - 0.5) * 0.07
        + (form_grain - 0.5) * 0.04
        + np.clip(micro_sand, -2.0, 2.0) * 0.015
        - seam_mask * 0.34
        - tie_holes * 0.44
        - pinholes * 0.22
    )

    # Albedo: authentic warm-cool brutalist poured concrete (#686660 .. #918e86)
    albedo = mix_rgb((0.39, 0.385, 0.370), (0.57, 0.558, 0.532), macro * 0.50 + mid * 0.28 + panel_hash * 0.14 + form_grain * 0.08)
    albedo += ((fine - 0.5) * 0.045 + np.clip(micro_sand, -2.0, 2.0) * 0.008)[:, :, None]
    albedo *= (1.0 - seam_mask[:, :, None] * 0.44)
    albedo *= (1.0 - tie_holes[:, :, None] * 0.60)
    albedo *= (1.0 - pinholes[:, :, None] * 0.34)
    albedo = albedo * (1.0 - drip_streaks[:, :, None] * 0.38) + (drip_streaks[:, :, None] * 0.38) * np.array([0.24, 0.17, 0.12], dtype=np.float32)
    albedo *= (1.0 - seam_drip[:, :, None] * 0.24)

    # Roughness: mostly matte 0.72-0.94 with smoother troweled patches & slightly damp water streaks
    trowel_smooth = _smoothstep(0.54, 0.80, macro)
    rough = (
        0.84
        - trowel_smooth * 0.15
        + (fine - 0.5) * 0.08
        + seam_mask * 0.10
        + pinholes * 0.10
        - seam_drip * 0.10
    )
    rough = _clamp01(rough)

    normal = height_to_normal_opengl(height, strength=4.8)
    return to_u8_rgb(albedo), normal, to_u8_gray(rough)


# ==============================================================================
# Texture 3: rust_corrugated (Corrugated Steel Ribs, Rust Streaks & Rivets)
# ==============================================================================

def gen_rust_corrugated() -> tuple[np.ndarray, np.ndarray, np.ndarray]:
    u, v = make_uv_grids(SIZE)

    # 16 vertical corrugated ribs (trapezoidal-sinusoidal industrial cladding profile)
    rib_freq = 16.0
    rib_phase = np.sin(u * 2.0 * math.pi * rib_freq)
    rib_profile = np.tanh(rib_phase * 1.85) / math.tanh(1.85)
    rib_01 = rib_profile * 0.5 + 0.5

    # Horizontal overlapping sheet seam at v = 0.0 and v = 0.5
    lap_v = (v * 2.0) % 1.0
    lap_step = _smoothstep(0.0, 0.015, lap_v)
    lap_shadow = 1.0 - _smoothstep(0.0, 0.032, lap_v)

    # Small rivets along the lap seam (at each rib crest)
    rivet_u = ((u * rib_freq - 0.25) % 1.0) - 0.5
    rivet_v = lap_v - 0.032
    rivet_d = np.sqrt((rivet_u * (SIZE / rib_freq)) ** 2 + (rivet_v * (SIZE / 2.0)) ** 2)
    rivets = 1.0 - _smoothstep(3.2, 6.2, rivet_d)

    # Multi-scale rust, vertical oxidation streaks & crisp flaking scale micro-detail
    streak_n = fbm_periodic(SIZE, 32, 4, octaves=5, seed=301)
    rust_patch = fbm_periodic(SIZE, 6, 6, octaves=5, seed=302)
    rust_detail = fbm_periodic(SIZE, 64, 64, octaves=4, seed=303)
    brushed = fbm_periodic(SIZE, 192, 16, octaves=2, seed=305)
    rng = np.random.default_rng(306)
    flake_grit = rng.normal(0.0, 1.0, (SIZE, SIZE)).astype(np.float32)

    rust_drive = (
        rust_patch * 0.60
        + streak_n * 0.30
        + (1.0 - rib_01) * 0.22
        + lap_shadow * 0.38
        + (rust_detail - 0.5) * 0.22
    )
    rust_mask = _smoothstep(0.47, 0.66, rust_drive)
    heavy_rust = _smoothstep(0.62, 0.80, rust_drive)

    height = (
        0.35
        + rib_01 * 0.44
        + lap_step * 0.05
        + rivets * 0.14
        + rust_mask * ((rust_detail - 0.5) * 0.14 + np.clip(flake_grit, -2.0, 2.0) * 0.025)
        - heavy_rust * 0.04
    )

    steel_col = mix_rgb((0.23, 0.26, 0.295), (0.37, 0.40, 0.435), fbm_periodic(SIZE, 12, 12, octaves=4, seed=304) * 0.7 + brushed * 0.3)
    steel_col += (rib_01 * 0.055)[:, :, None]
    rust_col = mix_rgb((0.28, 0.125, 0.060), (0.62, 0.265, 0.100), rust_detail * 0.65 + streak_n * 0.35)
    ochre_col = np.array([0.70, 0.36, 0.13], dtype=np.float32)[None, None, :]
    rust_col = rust_col * (1.0 - heavy_rust[:, :, None] * 0.36) + ochre_col * (heavy_rust[:, :, None] * 0.36)
    rust_col += (np.clip(flake_grit, -2.0, 2.0) * 0.018)[:, :, None]

    albedo = steel_col * (1.0 - rust_mask[:, :, None]) + rust_col * rust_mask[:, :, None]
    albedo *= (1.0 - lap_shadow[:, :, None] * 0.45)
    albedo = albedo * (1.0 - rivets[:, :, None] * 0.35) + rivets[:, :, None] * np.array([0.22, 0.20, 0.18], dtype=np.float32)

    steel_rough = 0.32 + (1.0 - rib_01) * 0.10 + (brushed - 0.5) * 0.08
    rust_rough = 0.80 + rust_detail * 0.15
    rough = steel_rough * (1.0 - rust_mask) + rust_rough * rust_mask + lap_shadow * 0.12
    rough = _clamp01(rough)

    normal = height_to_normal_opengl(height, strength=6.8)
    return to_u8_rgb(albedo), normal, to_u8_gray(rough)


# ==============================================================================
# Texture 4: stadium_turf (Mowed Pro Stadium Grass Bands + Micro-Blade Normal)
# ==============================================================================

def gen_stadium_turf() -> tuple[np.ndarray, np.ndarray, np.ndarray]:
    u, v = make_uv_grids(SIZE)

    # 4 crisp alternating stadium mowing bands along X (2 full periodic cycles, soft mower edge)
    stripe_wave = np.sin(u * 2.0 * math.pi * 2.0)
    stripe = _smoothstep(-0.14, 0.14, stripe_wave)

    # Organic turf health variation
    macro = fbm_periodic(SIZE, 4, 4, octaves=4, seed=401)
    mid = fbm_periodic(SIZE, 16, 16, octaves=4, seed=402)

    # Ultra-dense multi-angle grass blade strokes (fine high-frequency anisotropic fibers)
    b1 = fbm_periodic(SIZE, 192, 48, octaves=3, seed=403)
    b2 = fbm_periodic(SIZE, 48, 192, octaves=3, seed=404)
    # Diagonal blade pass via periodic sheared UVs
    b3 = fbm_periodic(SIZE, 160, 48, octaves=3, seed=405, u_grid=(u + v) % 1.0, v_grid=(v - u) % 1.0)
    b4 = fbm_periodic(SIZE, 160, 48, octaves=3, seed=406, u_grid=(u - v) % 1.0, v_grid=(v + u) % 1.0)
    rng = np.random.default_rng(407)
    blade_spark = rng.normal(0.0, 1.0, (SIZE, SIZE)).astype(np.float32)

    blade_mix = b1 * 0.28 + b2 * 0.28 + b3 * 0.22 + b4 * 0.22
    # Crisp individual blade tips & tiny deep canopy shadow between dense blades (no spotty blobs!)
    blade_sharp = _clamp01((blade_mix - 0.5) * 1.9 + 0.5 + np.clip(blade_spark, -2.0, 2.0) * 0.12)

    height = (
        0.48
        + (macro - 0.5) * 0.06
        + (mid - 0.5) * 0.06
        + (blade_sharp - 0.5) * 0.52
    )

    # Albedo: lush broadcast-quality pro stadium turf (deep emerald dark stripe vs crisp sunlit light stripe)
    dark_band = mix_rgb((0.105, 0.245, 0.075), (0.205, 0.395, 0.118), blade_sharp * 0.72 + macro * 0.28)
    light_band = mix_rgb((0.195, 0.385, 0.112), (0.335, 0.545, 0.165), blade_sharp * 0.72 + macro * 0.28)
    albedo = dark_band * (1.0 - stripe[:, :, None]) + light_band * stripe[:, :, None]

    # Warm sunlit blade tips & tiny organic clover/dry-blade accents
    tip_hl = _smoothstep(0.70, 0.94, blade_sharp)
    albedo += tip_hl[:, :, None] * np.array([0.055, 0.065, 0.014], dtype=np.float32)
    deep_shadow = 1.0 - _smoothstep(0.08, 0.28, blade_sharp)
    albedo *= (1.0 - deep_shadow[:, :, None] * 0.30)

    # Roughness: mowing nap shifts specular sheen between alternating bands (0.66..0.90)
    rough = 0.85 - stripe * 0.10 - tip_hl * 0.07 + deep_shadow * 0.08 + (blade_sharp - 0.5) * 0.06
    rough = _clamp01(rough)

    normal = height_to_normal_opengl(height, strength=4.8)
    return to_u8_rgb(albedo), normal, to_u8_gray(rough)


# ==============================================================================
# Texture 5: dirt_track (Compacted Clay/Gravel FPV Dirt Track with Ruts & Stones)
# ==============================================================================

def gen_dirt_track() -> tuple[np.ndarray, np.ndarray, np.ndarray]:
    u, v = make_uv_grids(SIZE)

    # Organic compacted racing ruts meandering softly along Y (seamless!)
    rut_shift = (fbm_periodic(SIZE, 2, 2, octaves=3, seed=501) - 0.5) * 0.12
    rut_u = (u + rut_shift) % 1.0
    d_rut1 = np.abs(((rut_u - 0.28 + 0.5) % 1.0) - 0.5)
    d_rut2 = np.abs(((rut_u - 0.72 + 0.5) % 1.0) - 0.5)
    rut_depth = np.maximum(np.exp(-((d_rut1 / 0.09) ** 2)), np.exp(-((d_rut2 / 0.09) ** 2)))
    berm = np.maximum(
        np.exp(-(((d_rut1 - 0.12) / 0.05) ** 2)),
        np.exp(-(((d_rut2 - 0.12) / 0.05) ** 2)),
    )
    # Fine longitudinal tire/skid striations inside ruts
    rut_striations = fbm_periodic(SIZE, 96, 8, octaves=3, seed=508) * rut_depth

    macro = fbm_periodic(SIZE, 4, 4, octaves=5, seed=502)
    mid = fbm_periodic(SIZE, 16, 16, octaves=4, seed=503)
    grit = fbm_periodic(SIZE, 96, 96, octaves=3, seed=504)
    rng = np.random.default_rng(509)
    sand_grain = rng.normal(0.0, 1.0, (SIZE, SIZE)).astype(np.float32)

    # Jagged angular crushed gravel pebbles (heavily domain-warped Voronoi -> irregular rocky facets, NOT circles!)
    wu = u + (fbm_periodic(SIZE, 24, 24, octaves=3, seed=510) - 0.5) * 0.028
    wv = v + (fbm_periodic(SIZE, 24, 24, octaves=3, seed=511) - 0.5) * 0.028
    s1_f1, s1_edge, s1_val = voronoi_periodic(SIZE, 36, 36, seed=505, jitter=0.95, u_grid=wu, v_grid=wv)
    # Only angular rocky facets embedded in the loose berm/shoulder (fewer inside packed rut center)
    stone_med = (1.0 - _smoothstep(0.10, 0.24, s1_f1)) * _smoothstep(0.76, 0.90, s1_val) * (1.0 - rut_depth * 0.65)
    s2_f1, _, s2_val = voronoi_periodic(SIZE, 96, 96, seed=506, jitter=0.95, u_grid=wu, v_grid=wv)
    stone_sm = (1.0 - _smoothstep(0.12, 0.26, s2_f1)) * _smoothstep(0.68, 0.86, s2_val)

    # Subtle dried-clay cracks on sun-baked shoulders
    cw_u = u + (fbm_periodic(SIZE, 8, 8, octaves=3, seed=512) - 0.5) * 0.04
    cw_v = v + (fbm_periodic(SIZE, 8, 8, octaves=3, seed=513) - 0.5) * 0.04
    _, clay_edge, _ = voronoi_periodic(SIZE, 14, 14, seed=507, jitter=0.92, u_grid=cw_u, v_grid=cw_v)
    clay_crack = (1.0 - _smoothstep(0.0, 0.022, clay_edge)) * (1.0 - rut_depth * 0.85) * _smoothstep(0.50, 0.78, macro)

    height = (
        0.52
        - rut_depth * 0.22
        + berm * 0.12
        + (rut_striations - 0.5 * rut_depth) * 0.08
        + (macro - 0.5) * 0.16
        + (mid - 0.5) * 0.11
        + (grit - 0.5) * 0.12
        + np.clip(sand_grain, -2.2, 2.2) * 0.024
        + stone_med * 0.20
        + stone_sm * 0.10
        - clay_crack * 0.16
    )

    # Albedo: rich compacted reddish-ochre clay, darker moist packed ruts, dusty earth-toned angular gravel
    clay_dry = mix_rgb((0.37, 0.265, 0.175), (0.56, 0.425, 0.290), macro * 0.50 + mid * 0.30 + grit * 0.20)
    clay_damp = mix_rgb((0.23, 0.160, 0.105), (0.34, 0.240, 0.155), mid * 0.55 + grit * 0.45)
    albedo = clay_dry * (1.0 - rut_depth[:, :, None] * 0.65) + clay_damp * (rut_depth[:, :, None] * 0.65)
    albedo += (np.clip(sand_grain, -2.0, 2.0) * 0.015)[:, :, None]

    # Earth-blended dusty angular rock tones (not bright white dots)
    stone_col = mix_rgb((0.32, 0.275, 0.225), (0.52, 0.455, 0.375), s1_val)
    stone_sm_col = mix_rgb((0.28, 0.235, 0.190), (0.48, 0.415, 0.340), s2_val)
    albedo = albedo * (1.0 - stone_med[:, :, None] * 0.72) + stone_col * (stone_med[:, :, None] * 0.72)
    albedo = albedo * (1.0 - stone_sm[:, :, None] * 0.52) + stone_sm_col * (stone_sm[:, :, None] * 0.52)
    albedo *= (1.0 - clay_crack[:, :, None] * 0.42)

    # Roughness: dry dusty earth (0.85..0.96), slicker compacted clay ruts (0.56..0.72)
    rough = 0.89 - rut_depth * 0.26 - stone_med * 0.08 + (grit - 0.5) * 0.08 + clay_crack * 0.08
    rough = _clamp01(rough)

    normal = height_to_normal_opengl(height, strength=5.4)
    return to_u8_rgb(albedo), normal, to_u8_gray(rough)


# ==============================================================================
# Texture 6: carbon_weave (Crisp 2x2 Twill Carbon Fiber Weave)
# ==============================================================================

def gen_carbon_weave() -> tuple[np.ndarray, np.ndarray, np.ndarray]:
    u, v = make_uv_grids(SIZE)

    # 32 full 2x2 twill repeats across 1024px -> 128 individual tow cells (8px per tow, crisp & unmistakable!)
    tows = 128
    gu = u * tows
    gv = v * tows
    ix = np.floor(gu).astype(np.int32)
    iy = np.floor(gv).astype(np.int32)
    fu = gu - ix  # [0, 1) within tow cell
    fv = gv - iy  # [0, 1) within tow cell

    # 2x2 twill pattern: (ix + iy) % 4 < 2 => horizontal (weft) tow on top, else vertical (warp) tow on top
    phase = (ix + iy) % 4
    is_horiz = (phase < 2).astype(np.float32)

    # Position along the 2-cell exposed span of each tow (for gentle arched weaving profile)
    # Horizontal tow spans 2 cells along X: sub-index 0 (phase==0) and 1 (phase==1)
    h_along = np.where(phase == 0, fu * 0.5, 0.5 + fu * 0.5)
    h_across = fv  # 0..1 across tow width
    # Vertical tow spans 2 cells along Y: sub-index 0 (phase==2) and 1 (phase==3)
    v_along = np.where(phase == 2, fv * 0.5, 0.5 + fv * 0.5)
    v_across = fu

    # Smooth domed pillow profile for each tow + dip at crossing edges
    h_arch = np.sin(h_along * math.pi) * (0.45 + 0.55 * np.sin(h_across * math.pi))
    v_arch = np.sin(v_along * math.pi) * (0.45 + 0.55 * np.sin(v_across * math.pi))

    # Fine carbon micro-filaments running lengthwise along each tow
    h_filaments = 0.5 + 0.5 * np.sin(h_across * 2.0 * math.pi * 5.0)
    v_filaments = 0.5 + 0.5 * np.sin(v_across * 2.0 * math.pi * 5.0)

    arch = np.where(is_horiz > 0.5, h_arch, v_arch)
    filaments = np.where(is_horiz > 0.5, h_filaments, v_filaments)
    # Subtle resin micro-variation across full sheet
    sheet_var = fbm_periodic(SIZE, 8, 8, octaves=3, seed=601)

    height = 0.25 + arch * 0.65 + (filaments - 0.5) * 0.06 + (sheet_var - 0.5) * 0.03

    # Albedo: high-craft anisotropic sheen contrast between warp & weft tows (deep graphite #12151a .. #2e343e)
    h_tone = 0.085 + arch * 0.115 + (filaments - 0.5) * 0.015
    v_tone = 0.055 + arch * 0.075 + (filaments - 0.5) * 0.012
    tone = np.where(is_horiz > 0.5, h_tone, v_tone) + (sheet_var - 0.5) * 0.012
    albedo = np.stack([tone * 0.94, tone * 0.99, tone * 1.08], axis=-1)

    # Roughness: glossy epoxy clearcoat on crests (0.18..0.28), slightly higher in weave valleys (0.38..0.48)
    rough = 0.42 - arch * 0.21 + (1.0 - is_horiz) * 0.04 + (sheet_var - 0.5) * 0.03
    rough = _clamp01(rough)

    normal = height_to_normal_opengl(height, strength=3.4)
    return to_u8_rgb(albedo), normal, to_u8_gray(rough)


# ==============================================================================
# Texture 7: wood_crate (Weathered Plywood/Timber Crate Planks + Wood Grain)
# ==============================================================================

def gen_wood_crate() -> tuple[np.ndarray, np.ndarray, np.ndarray]:
    u, v = make_uv_grids(SIZE)

    # 6 horizontal timber crate planks across V (170.6px each), staggered vertical butt joints
    n_planks = 6
    plank_id = np.floor(v * n_planks).astype(np.int32)
    pv = (v * n_planks) % 1.0

    # Staggered butt joint per plank (seamless in X!)
    joint_offsets = np.array([0.18, 0.62, 0.35, 0.81, 0.47, 0.08], dtype=np.float32)
    pu_shift = (u - joint_offsets[plank_id]) % 1.0

    # Plank seams (horizontal between planks + vertical butt joint)
    h_edge_px = np.minimum(pv, 1.0 - pv) * (SIZE / n_planks)
    v_edge_px = np.minimum(pu_shift, 1.0 - pu_shift) * SIZE
    h_seam = 1.0 - _smoothstep(1.8, 5.5, h_edge_px)
    v_seam = 1.0 - _smoothstep(1.4, 4.5, v_edge_px)
    seam = np.maximum(h_seam, v_seam)

    # Iron nail heads paired near each butt joint (2 nails on each side of the joint)
    nails = np.zeros((SIZE, SIZE), dtype=np.float32)
    for nu in (0.022, 0.978):
        for nv in (0.28, 0.72):
            du = (((pu_shift - nu + 0.5) % 1.0) - 0.5) * SIZE
            dv = (pv - nv) * (SIZE / n_planks)
            nd = np.sqrt(du * du + dv * dv)
            nails = np.maximum(nails, 1.0 - _smoothstep(2.8, 5.2, nd))

    # Per-plank offset so wood grain never aligns artificially across adjacent planks!
    rng = np.random.default_rng(701)
    plank_u_off = rng.random(n_planks).astype(np.float32)[plank_id]
    plank_v_off = rng.random(n_planks).astype(np.float32)[plank_id]
    plank_tone = rng.uniform(0.84, 1.14, n_planks).astype(np.float32)[plank_id]

    wu = (u + plank_u_off) % 1.0
    wv = (v + plank_v_off) % 1.0

    # Domain-warped timber growth rings + fine longitudinal wood fiber streaks
    warp = fbm_periodic(SIZE, 4, 12, octaves=4, seed=702, u_grid=wu, v_grid=wv)
    ring_coord = (wv * 14.0 + warp * 2.8)
    rings = 0.5 + 0.5 * np.sin(ring_coord * 2.0 * math.pi)
    rings = rings ** 0.72  # Sharper dark latewood bands
    fibers = fbm_periodic(SIZE, 16, 128, octaves=3, seed=703, u_grid=wu, v_grid=wv)
    fine_pores = fbm_periodic(SIZE, 32, 256, octaves=2, seed=704, u_grid=wu, v_grid=wv)
    grime = fbm_periodic(SIZE, 6, 6, octaves=4, seed=705)

    # Height: plank bevels, wood grain ridges, fine fiber pores, recessed nail heads
    height = (
        0.60
        + (rings - 0.5) * 0.14
        + (fibers - 0.5) * 0.14
        + (fine_pores - 0.5) * 0.06
        - seam * 0.44
        - nails * 0.22
    )

    # Albedo: warm weathered shipping timber/pine planks with grain & industrial wear
    early_wood = np.array([0.56, 0.425, 0.275], dtype=np.float32)[None, None, :]
    late_wood = np.array([0.34, 0.235, 0.140], dtype=np.float32)[None, None, :]
    grain_t = _clamp01(rings * 0.68 + fibers * 0.32)
    albedo = late_wood * (1.0 - grain_t[:, :, None]) + early_wood * grain_t[:, :, None]
    albedo *= plank_tone[:, :, None]
    albedo += ((fine_pores - 0.5) * 0.04)[:, :, None]
    # Industrial grime & darkened plank crevices
    albedo *= (1.0 - (1.0 - grime[:, :, None]) * 0.18)
    albedo *= (1.0 - seam[:, :, None] * 0.68)
    # Dark oxidized iron nails
    nail_col = np.array([0.16, 0.14, 0.13], dtype=np.float32)[None, None, :]
    albedo = albedo * (1.0 - nails[:, :, None] * 0.85) + nail_col * (nails[:, :, None] * 0.85)

    # Roughness: raw weathered timber (0.68..0.88), matte crevices (0.95), slightly metallic nails (0.45)
    rough = 0.72 + (1.0 - rings) * 0.10 + (1.0 - fibers) * 0.08 + seam * 0.22
    rough = rough * (1.0 - nails) + 0.44 * nails
    rough = _clamp01(rough)

    normal = height_to_normal_opengl(height, strength=4.5)
    return to_u8_rgb(albedo), normal, to_u8_gray(rough)


# ==============================================================================
# Texture 8: gravel_rally (Coarse Compacted Gravel/Dirt Rally Surface)
# ==============================================================================

def gen_gravel_rally() -> tuple[np.ndarray, np.ndarray, np.ndarray]:
    u, v = make_uv_grids(SIZE)

    # Sweeping rally tire ruts meandering gently along Y (mathematically periodic)
    rut_wobble = (fbm_periodic(SIZE, 2, 2, octaves=3, seed=801) - 0.5) * 0.14
    rut_u = (u + rut_wobble) % 1.0
    d_rut1 = np.abs(((rut_u - 0.26 + 0.5) % 1.0) - 0.5)
    d_rut2 = np.abs(((rut_u - 0.74 + 0.5) % 1.0) - 0.5)
    rut_mask = np.maximum(np.exp(-((d_rut1 / 0.105) ** 2)), np.exp(-((d_rut2 / 0.105) ** 2)))
    shoulder_berm = np.maximum(
        np.exp(-(((d_rut1 - 0.14) / 0.055) ** 2)),
        np.exp(-(((d_rut2 - 0.14) / 0.055) ** 2)),
    )
    # Longitudinal rally tread/skid striations packed into the tire ruts
    rut_scour = fbm_periodic(SIZE, 112, 10, octaves=3, seed=802) * rut_mask

    macro = fbm_periodic(SIZE, 4, 4, octaves=5, seed=803)
    mid = fbm_periodic(SIZE, 16, 16, octaves=4, seed=804)
    grit = fbm_periodic(SIZE, 96, 96, octaves=3, seed=805)
    rng = np.random.default_rng(806)
    sand_micro = rng.normal(0.0, 1.0, (SIZE, SIZE)).astype(np.float32)

    # Multi-scale angular crushed gravel pebbles (domain-warped Voronoi -> crisp fractured stones)
    wu1 = u + (fbm_periodic(SIZE, 28, 28, octaves=3, seed=807) - 0.5) * 0.032
    wv1 = v + (fbm_periodic(SIZE, 28, 28, octaves=3, seed=808) - 0.5) * 0.032
    p1_f1, p1_edge, p1_val = voronoi_periodic(SIZE, 42, 42, seed=809, jitter=0.96, u_grid=wu1, v_grid=wv1)
    # Coarse angular gravel pushed mostly onto shoulders & center crown, sparser inside deep tire ruts
    coarse_pebble = (
        _smoothstep(0.03, 0.20, p1_edge)
        * (1.0 - _smoothstep(0.16, 0.34, p1_f1))
        * _smoothstep(0.45, 0.72, p1_val)
        * (1.0 - rut_mask * 0.55)
    )

    wu2 = u + (fbm_periodic(SIZE, 48, 48, octaves=2, seed=810) - 0.5) * 0.016
    wv2 = v + (fbm_periodic(SIZE, 48, 48, octaves=2, seed=811) - 0.5) * 0.016
    p2_f1, p2_edge, p2_val = voronoi_periodic(SIZE, 110, 110, seed=812, jitter=0.95, u_grid=wu2, v_grid=wv2)
    med_pebble = _smoothstep(0.04, 0.24, p2_edge) * (1.0 - _smoothstep(0.18, 0.38, p2_f1)) * _smoothstep(0.32, 0.65, p2_val)

    p3_f1, p3_edge, p3_val = voronoi_periodic(SIZE, 220, 220, seed=813, jitter=0.95, u_grid=wu2, v_grid=wv2)
    fine_pebble = _smoothstep(0.05, 0.25, p3_edge) * (0.45 + 0.55 * p3_val)

    height = (
        0.50
        - rut_mask * 0.20
        + shoulder_berm * 0.13
        + (rut_scour - 0.5 * rut_mask) * 0.09
        + (macro - 0.5) * 0.14
        + (mid - 0.5) * 0.10
        + (grit - 0.5) * 0.10
        + coarse_pebble * 0.24
        + med_pebble * 0.15
        + (fine_pebble - 0.5) * 0.12
        + np.clip(sand_micro, -2.3, 2.3) * 0.028
    )

    # Albedo: compacted gravelly earth base with warm limestone/slate/ochre angular gravel stones
    dirt_base = mix_rgb((0.30, 0.255, 0.205), (0.49, 0.425, 0.340), macro * 0.50 + mid * 0.30 + grit * 0.20)
    rut_packed = mix_rgb((0.20, 0.168, 0.135), (0.31, 0.260, 0.205), mid * 0.55 + rut_scour * 0.45)
    albedo = dirt_base * (1.0 - rut_mask[:, :, None] * 0.60) + rut_packed * (rut_mask[:, :, None] * 0.60)

    # Multi-tone crushed mineral gravel (warm granite, pale limestone, dark slate)
    stone_c1 = mix_rgb((0.34, 0.325, 0.300), (0.58, 0.535, 0.465), p1_val)
    stone_c2 = mix_rgb((0.27, 0.255, 0.235), (0.53, 0.485, 0.415), p2_val)
    albedo = albedo * (1.0 - coarse_pebble[:, :, None] * 0.78) + stone_c1 * (coarse_pebble[:, :, None] * 0.78)
    albedo = albedo * (1.0 - med_pebble[:, :, None] * 0.58) + stone_c2 * (med_pebble[:, :, None] * 0.58)
    albedo += ((fine_pebble - 0.5) * 0.065 + np.clip(sand_micro, -2.2, 2.2) * 0.016)[:, :, None]

    # Roughness: loose dry gravel matte (0.86..0.96), packed tire ruts slightly slicker (0.64..0.76), stone facets (0.74..0.84)
    rough = (
        0.90
        - rut_mask * 0.22
        - coarse_pebble * 0.12
        - med_pebble * 0.06
        + (grit - 0.5) * 0.08
    )
    rough = _clamp01(rough)

    normal = height_to_normal_opengl(height, strength=5.8)
    return to_u8_rgb(albedo), normal, to_u8_gray(rough)


# ==============================================================================
# Texture 9: concrete_patched (Weathered Patched Industrial Concrete Slabs)
# ==============================================================================

def gen_concrete_patched() -> tuple[np.ndarray, np.ndarray, np.ndarray]:
    u, v = make_uv_grids(SIZE)

    # 2x2 poured apron slab grid with recessed bitumen tar expansion joints
    cols, rows = 2, 2
    pu = (u * cols) % 1.0
    pv = (v * rows) % 1.0
    col_id = np.floor(u * cols).astype(np.int32)
    row_id = np.floor(v * rows).astype(np.int32)
    slab_hash = ((col_id * 53 + row_id * 97) % 13) / 12.0

    # Organic chipped edges along the expansion tar joints
    chip_n = (fbm_periodic(SIZE, 48, 48, octaves=3, seed=901) - 0.5) * 2.2
    seam_x_px = np.minimum(pu, 1.0 - pu) * (SIZE / cols) + chip_n
    seam_y_px = np.minimum(pv, 1.0 - pv) * (SIZE / rows) + chip_n
    tar_seam = np.maximum(1.0 - _smoothstep(2.0, 6.2, seam_x_px), 1.0 - _smoothstep(2.0, 6.2, seam_y_px))
    spall_rim = np.maximum(
        _smoothstep(3.5, 6.5, seam_x_px) * (1.0 - _smoothstep(7.0, 14.0, seam_x_px)),
        _smoothstep(3.5, 6.5, seam_y_px) * (1.0 - _smoothstep(7.0, 14.0, seam_y_px)),
    ) * _smoothstep(0.45, 0.78, fbm_periodic(SIZE, 24, 24, octaves=3, seed=902))

    # Multi-scale slab surface weathering, broom-sweep streaks & aggregate grit
    macro = fbm_periodic(SIZE, 4, 4, octaves=5, seed=903)
    mid = fbm_periodic(SIZE, 16, 16, octaves=4, seed=904)
    fine = fbm_periodic(SIZE, 96, 96, octaves=3, seed=905)
    broom = fbm_periodic(SIZE, 16, 160, octaves=2, seed=906)
    rng = np.random.default_rng(907)
    agg_grit = rng.normal(0.0, 1.0, (SIZE, SIZE)).astype(np.float32)

    # Irregular repaired concrete pour patches (contrasting cement tone + troweled edge ridge)
    patch_u = u + (fbm_periodic(SIZE, 6, 6, octaves=3, seed=908) - 0.5) * 0.08
    patch_v = v + (fbm_periodic(SIZE, 6, 6, octaves=3, seed=909) - 0.5) * 0.08
    patch_field = fbm_periodic(SIZE, 3, 3, octaves=4, seed=910, u_grid=patch_u, v_grid=patch_v)
    patch_mask = _smoothstep(0.56, 0.62, patch_field) * (1.0 - tar_seam)
    patch_border = _smoothstep(0.53, 0.58, patch_field) * (1.0 - _smoothstep(0.59, 0.64, patch_field))

    # Subtle weathered hairline cracks across older concrete
    cw_u = u + (fbm_periodic(SIZE, 8, 8, octaves=3, seed=911) - 0.5) * 0.09
    cw_v = v + (fbm_periodic(SIZE, 8, 8, octaves=3, seed=912) - 0.5) * 0.09
    _, crack_edge, _ = voronoi_periodic(SIZE, 5, 5, seed=913, jitter=0.92, u_grid=cw_u, v_grid=cw_v)
    crack_gate = _smoothstep(0.42, 0.72, fbm_periodic(SIZE, 3, 3, octaves=2, seed=914))
    cracks = (1.0 - _smoothstep(0.0, 0.014, crack_edge)) * crack_gate * (1.0 - patch_mask * 0.85)

    # Exposed crushed aggregate grit in worn/spalled areas
    _, agg_edge, agg_val = voronoi_periodic(SIZE, 160, 160, seed=915, jitter=0.95)
    agg_stone = _smoothstep(0.04, 0.22, agg_edge)
    wear_zone = _smoothstep(0.52, 0.80, fbm_periodic(SIZE, 8, 8, octaves=3, seed=916))

    # Subtle worn industrial paint patina (faded weathered off-white/ochre scuffs near slab centers)
    paint_field = fbm_periodic(SIZE, 10, 10, octaves=4, seed=917)
    paint_fleck = _smoothstep(0.68, 0.82, paint_field) * _smoothstep(0.48, 0.72, fine) * (1.0 - patch_mask) * (1.0 - tar_seam) * 0.28

    height = (
        0.58
        + (macro - 0.5) * 0.09
        + (mid - 0.5) * 0.07
        + (fine - 0.5) * 0.07
        + (broom - 0.5) * 0.045
        + patch_mask * 0.035
        - patch_border * 0.06
        - spall_rim * 0.14
        + (agg_stone - 0.5) * 0.14 * (0.35 + 0.65 * wear_zone)
        + np.clip(agg_grit, -2.2, 2.2) * 0.020
        - tar_seam * 0.36
        - cracks * 0.28
    )

    # Albedo: weathered grey-buff old concrete + slightly cooler/lighter patched mortar + dark tar seams
    old_conc = mix_rgb((0.365, 0.358, 0.340), (0.535, 0.520, 0.492), macro * 0.48 + mid * 0.28 + slab_hash * 0.16 + broom * 0.08)
    patch_conc = mix_rgb((0.445, 0.452, 0.448), (0.585, 0.588, 0.578), mid * 0.55 + fine * 0.45)
    albedo = old_conc * (1.0 - patch_mask[:, :, None]) + patch_conc * patch_mask[:, :, None]

    # Exposed aggregate salt-and-pepper grit & spalled joint edges
    albedo += ((agg_val - 0.5) * 0.065 * agg_stone * (0.35 + 0.65 * wear_zone))[:, :, None]
    albedo += (np.clip(agg_grit, -2.0, 2.0) * 0.012)[:, :, None]
    albedo *= (1.0 - spall_rim[:, :, None] * 0.24)
    albedo *= (1.0 - patch_border[:, :, None] * 0.22)
    # Subtle worn weathered industrial paint patina
    albedo = albedo * (1.0 - paint_fleck[:, :, None]) + paint_fleck[:, :, None] * np.array([0.66, 0.60, 0.46], dtype=np.float32)
    # Darken cracks & fill expansion joints with dark bitumen tar
    albedo *= (1.0 - cracks[:, :, None] * 0.62)
    tar_col = np.array([0.105, 0.108, 0.116], dtype=np.float32)[None, None, :]
    albedo = albedo * (1.0 - tar_seam[:, :, None] * 0.88) + tar_col * (tar_seam[:, :, None] * 0.88)

    # Roughness: aged concrete (0.76..0.92), smoother troweled patch (0.60..0.72), satin bitumen tar (0.44)
    rough = (
        0.84
        - patch_mask * 0.16
        + wear_zone * 0.07
        + spall_rim * 0.09
        + (fine - 0.5) * 0.08
        + cracks * 0.10
    )
    rough = rough * (1.0 - tar_seam) + (0.44 + fine * 0.08) * tar_seam
    rough = _clamp01(rough)

    normal = height_to_normal_opengl(height, strength=4.8)
    return to_u8_rgb(albedo), normal, to_u8_gray(rough)


# ==============================================================================
# Runner
# ==============================================================================

GENERATORS = [
    ("asphalt_wet", gen_asphalt_wet),
    ("concrete_industrial", gen_concrete_industrial),
    ("rust_corrugated", gen_rust_corrugated),
    ("stadium_turf", gen_stadium_turf),
    ("dirt_track", gen_dirt_track),
    ("carbon_weave", gen_carbon_weave),
    ("wood_crate", gen_wood_crate),
    ("gravel_rally", gen_gravel_rally),
    ("concrete_patched", gen_concrete_patched),
]

V32_NAMES = {"gravel_rally", "concrete_patched"}


def main() -> None:
    os.makedirs(OUT_DIR, exist_ok=True)
    only_v32 = "--only-v32" in sys.argv
    selected = [(n, fn) for n, fn in GENERATORS if (not only_v32 or n in V32_NAMES)]

    t_all = time.perf_counter()
    total_bytes = 0
    print("=" * 84)
    print(f"HOLY FPV v3.2 — Generating {len(selected)} Seamless {SIZE}x{SIZE} PBR Texture Sets ({len(selected)*3} PNGs)")
    print(f"Output: {OUT_DIR}")
    print("=" * 84)

    for name, fn in selected:
        t0 = time.perf_counter()
        albedo, normal, rough = fn()
        assert albedo.shape == (SIZE, SIZE, 3) and albedo.dtype == np.uint8
        assert normal.shape == (SIZE, SIZE, 3) and normal.dtype == np.uint8
        assert rough.shape == (SIZE, SIZE) and rough.dtype == np.uint8

        p_alb = os.path.join(OUT_DIR, f"{name}_albedo.png")
        p_nrm = os.path.join(OUT_DIR, f"{name}_normal.png")
        p_rgh = os.path.join(OUT_DIR, f"{name}_roughness.png")

        b_alb = save_png(p_alb, albedo)
        b_nrm = save_png(p_nrm, normal)
        b_rgh = save_png(p_rgh, rough)
        set_bytes = b_alb + b_nrm + b_rgh
        total_bytes += set_bytes

        # Sanity stats
        r_min, r_mean, r_max = rough.min() / 255.0, rough.mean() / 255.0, rough.max() / 255.0
        nz_mean = normal[:, :, 2].mean()
        dt = time.perf_counter() - t0
        print(
            f"[{name:<20}] {dt:4.2f}s | alb={b_alb/1024:6.1f}KB  nrm={b_nrm/1024:6.1f}KB  rgh={b_rgh/1024:6.1f}KB | "
            f"rough=[{r_min:.2f}..{r_mean:.2f}..{r_max:.2f}]  nrmZ_avg={nz_mean:.1f}"
        )

    total_mb = total_bytes / (1024 * 1024)
    budget_mb = 12.0 if only_v32 else 36.0
    print("=" * 84)
    print(f"DONE in {time.perf_counter() - t_all:.2f}s | {len(selected)*3} PNGs | Total size: {total_mb:.2f} MB (budget < {budget_mb:.0f} MB)")
    print("=" * 84)
    assert total_mb < budget_mb, f"Texture pack exceeded {budget_mb:.0f} MB budget: {total_mb:.2f} MB"


if __name__ == "__main__":
    main()
