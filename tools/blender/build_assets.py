"""
HOLY FPV — Reproducible Blender 5.3 3D Asset Pipeline.

Generates all 10 production-ready PBR .glb assets into godot/Assets/Models/:
  1. drone_freestyle_5in.glb    (5" Freestyle 6S, 0.23m wheelbase, Prop_FL/FR/RL/RR)
  2. drone_race_5in.glb         (5" Race 6S, 0.22m stretched-X, Prop_FL/FR/RL/RR)
  3. drone_cinewhoop_35in.glb   (3.5" Cinewhoop 4S, 0.15m ducted, Prop_FL/FR/RL/RR)
  4. bando_factory_hall.glb     (60m x 35m x 16m industrial bando aligned to BandoCourseData.cs)
  5. bando_silo_tower.glb       (38m tapered concrete silo/chimney with catwalk rings & cage)
  6. yard_container.glb         (12m x 2.6m x 2.9m corrugated open-ended container)
  7. yard_pipe_tunnel.glb       (10m culvert tunnel, 4.2m inner diameter, concrete cradles)
  8. launchpad.glb              (4m x 4m x 0.25m helipad with H mark & BMW M tricolor strip)
  9. race_gate.glb              (FPV truss gate >= 4.6m x 3.6m clear, GateLedMaterial)
 10. start_finish_arch.glb      (Start/Finish arch >= 6.2m x 4.6m clear, GateLedMaterial)

Usage:
  "C:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python tools/blender/build_assets.py
"""

import json
import math
import os
import struct
import sys

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector


SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
REPO_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
OUTPUT_DIR = os.path.join(REPO_ROOT, "godot", "Assets", "Models")


# ==============================================================================
# Coordinate Conversion: Godot (Y-up, -Z forward) <-> Blender (Z-up, +Y forward)
# ==============================================================================
# With Blender glTF export_yup=True:
#   Blender (bx, by, bz) -> glTF/Godot (bx, bz, -by)
# Therefore:
#   Godot (gx, gy, gz)   -> Blender (gx, -gz, gy)

def g2b(x: float, y: float, z: float) -> Vector:
    """Convert Godot (X right, Y up, Z back/-Z forward) to Blender (X, Y, Z)."""
    return Vector((x, -z, y))


def g2b_size(sx: float, sy: float, sz: float) -> tuple[float, float, float]:
    """Convert Godot dimensions (width X, height Y, depth Z) to Blender (X, Y, Z)."""
    return (sx, sz, sy)


def srgb_to_linear_channel(c: float) -> float:
    if c <= 0.04045:
        return c / 12.92
    return ((c + 0.055) / 1.055) ** 2.4


def hex_rgba(hex_str: str, alpha: float = 1.0) -> tuple[float, float, float, float]:
    h = hex_str.lstrip("#")
    r = int(h[0:2], 16) / 255.0
    g = int(h[2:4], 16) / 255.0
    b = int(h[4:6], 16) / 255.0
    return (
        srgb_to_linear_channel(r),
        srgb_to_linear_channel(g),
        srgb_to_linear_channel(b),
        alpha,
    )


# ==============================================================================
# Scene & Material Utilities
# ==============================================================================

def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_material(
    name: str,
    color_hex: str,
    metallic: float = 0.0,
    roughness: float = 0.5,
    coat_weight: float = 0.0,
    coat_roughness: float = 0.15,
    emission_hex: str | None = None,
    emission_strength: float = 0.0,
    alpha: float = 1.0,
) -> bpy.types.Material:
    mat = bpy.data.materials.get(name)
    if mat is not None:
        return mat
    mat = bpy.data.materials.new(name=name)
    if mat.node_tree is None:
        mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf is None:
        bsdf = mat.node_tree.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Base Color"].default_value = hex_rgba(color_hex, alpha)
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    if "Coat Weight" in bsdf.inputs:
        bsdf.inputs["Coat Weight"].default_value = coat_weight
    if "Coat Roughness" in bsdf.inputs:
        bsdf.inputs["Coat Roughness"].default_value = coat_roughness
    if "Alpha" in bsdf.inputs:
        bsdf.inputs["Alpha"].default_value = alpha
    if emission_hex is not None and emission_strength > 0.0:
        if "Emission Color" in bsdf.inputs:
            bsdf.inputs["Emission Color"].default_value = hex_rgba(emission_hex, 1.0)
        if "Emission Strength" in bsdf.inputs:
            bsdf.inputs["Emission Strength"].default_value = emission_strength
    return mat


def create_palette() -> dict[str, bpy.types.Material]:
    return {
        # Drone & motorsport materials
        "carbon": make_material("CarbonFiber", "#1d1f24", metallic=0.18, roughness=0.34, coat_weight=0.25, coat_roughness=0.18),
        "carbon_matte": make_material("CarbonMatte", "#15171b", metallic=0.10, roughness=0.48),
        "alu_dark": make_material("DarkAluminum", "#272a30", metallic=0.86, roughness=0.30),
        "alu_blue": make_material("AnodizedBlue", "#0066b1", metallic=0.88, roughness=0.24),
        "alu_red": make_material("AnodizedRed", "#e22718", metallic=0.88, roughness=0.24),
        "alu_cyan": make_material("AnodizedCyan", "#00b4d8", metallic=0.78, roughness=0.24),
        "titanium": make_material("TitaniumShaft", "#b6bcc4", metallic=0.95, roughness=0.18),
        "copper": make_material("CopperWinding", "#c4622d", metallic=0.92, roughness=0.28),
        "tpu_dark": make_material("TpuDark", "#202328", metallic=0.0, roughness=0.62),
        "tpu_red": make_material("TpuRed", "#c9251c", metallic=0.0, roughness=0.52),
        "tpu_blue": make_material("TpuBlue", "#1c69d4", metallic=0.0, roughness=0.52),
        "battery_wrap": make_material("BatteryWrap", "#191d26", metallic=0.08, roughness=0.42),
        "battery_label": make_material("BatteryLabel", "#e22718", metallic=0.15, roughness=0.35),
        "camera_body": make_material("CameraBody", "#23262c", metallic=0.20, roughness=0.45),
        "camera_lens": make_material("CameraGlass", "#0a0e18", metallic=0.15, roughness=0.05, coat_weight=1.0, coat_roughness=0.02),
        "prop_smoke": make_material("PropSmoke", "#1f232b", metallic=0.08, roughness=0.22, coat_weight=0.35),
        "prop_red": make_material("PropRaceRed", "#d9261c", metallic=0.08, roughness=0.20, coat_weight=0.40),
        "prop_cyan": make_material("PropCineCyan", "#1498b8", metallic=0.08, roughness=0.22, coat_weight=0.35),
        # Industrial & architecture materials (authentic subtle weathered concrete & oxidized steel)
        "concrete_main": make_material("ConcreteMain", "#7e7b74", metallic=0.0, roughness=0.88),
        "concrete_dark": make_material("ConcreteDark", "#64615b", metallic=0.0, roughness=0.92),
        "concrete_light": make_material("ConcreteLight", "#928e85", metallic=0.0, roughness=0.84),
        "concrete_floor": make_material("ConcreteFloor", "#6d6a64", metallic=0.0, roughness=0.86),
        "rust_steel": make_material("RustedSteel", "#6f3c24", metallic=0.55, roughness=0.72),
        "dark_steel": make_material("WeatheredSteelDark", "#2f3338", metallic=0.72, roughness=0.55),
        "hazard_yellow": make_material("HazardYellow", "#c98b1c", metallic=0.25, roughness=0.52),
        "container_blue": make_material("ContainerBlue", "#284862", metallic=0.45, roughness=0.60),
        "container_rust": make_material("ContainerRust", "#633825", metallic=0.50, roughness=0.75),
        "wood_floor": make_material("ContainerFloor", "#4c3f34", metallic=0.0, roughness=0.90),
        # Launchpad & Motorsport Gate materials
        "asphalt": make_material("AsphaltDark", "#23252a", metallic=0.0, roughness=0.86),
        "paint_white": make_material("PaintWhite", "#e4e7ec", metallic=0.0, roughness=0.50),
        "m_light_blue": make_material("MStripeLightBlue", "#0066b1", metallic=0.15, roughness=0.36),
        "m_dark_blue": make_material("MStripeDarkBlue", "#1c69d4", metallic=0.15, roughness=0.36),
        "m_red": make_material("MStripeRed", "#e22718", metallic=0.15, roughness=0.36),
        "gate_truss": make_material("GateTrussBlack", "#1c1f25", metallic=0.65, roughness=0.36),
        "gate_banner": make_material("GateBannerFabric", "#161920", metallic=0.10, roughness=0.60),
        "gate_led": make_material(
            "GateLedMaterial",
            "#14e8ff",
            metallic=0.0,
            roughness=0.15,
            emission_hex="#14e8ff",
            emission_strength=4.5,
        ),
        "pad_led": make_material(
            "PadMarkerLed",
            "#14e8ff",
            metallic=0.0,
            roughness=0.20,
            emission_hex="#14e8ff",
            emission_strength=3.0,
        ),
    }


# ==============================================================================
# BMesh Geometry Builder (Godot Coordinate Friendly)
# ==============================================================================

class MeshBuilder:
    """Accumulates clean hard-surface / curved geometry with per-face materials & cubic UVs."""

    def __init__(self, name: str):
        self.name = name
        self.bm = bmesh.new()
        self.materials: list[bpy.types.Material] = []
        self.mat_index_map: dict[str, int] = {}

    def mat_idx(self, mat: bpy.types.Material) -> int:
        if mat.name not in self.mat_index_map:
            self.mat_index_map[mat.name] = len(self.materials)
            self.materials.append(mat)
        return self.mat_index_map[mat.name]

    def _tag_faces(self, faces, mat: bpy.types.Material, smooth: bool = False):
        idx = self.mat_idx(mat)
        for f in faces:
            f.material_index = idx
            f.smooth = smooth

    def add_box(
        self,
        center_g: tuple[float, float, float],
        size_g: tuple[float, float, float],
        mat: bpy.types.Material,
        rot_g_deg: tuple[float, float, float] = (0.0, 0.0, 0.0),
        bevel: float = 0.0,
        bevel_segs: int = 1,
    ):
        """Add an axis-aligned or rotated box specified in Godot (X, Y, Z) coordinates."""
        sx, sy, sz = size_g
        if sx <= 1e-6 or sy <= 1e-6 or sz <= 1e-6:
            return
        bx, by, bz = g2b_size(sx, sy, sz)
        # Convert Godot Euler (pitch X, yaw Y, roll Z) into Blender rotation matrix
        rx, ry, rz = [math.radians(a) for a in rot_g_deg]
        # Godot rotation around (X, Y, Z) corresponds to Blender rotation around (X, Z, -Y)
        rot_mat = (
            Matrix.Rotation(ry, 4, "Z")
            @ Matrix.Rotation(rx, 4, "X")
            @ Matrix.Rotation(-rz, 4, "Y")
        )
        loc_mat = Matrix.Translation(g2b(*center_g))
        scale_mat = Matrix.Diagonal((bx, by, bz, 1.0))

        ret = bmesh.ops.create_cube(self.bm, size=1.0)
        verts = ret["verts"]
        # Scale first in local space so bevel is uniform in meters
        bmesh.ops.transform(self.bm, matrix=scale_mat, verts=verts)

        if bevel > 0.0:
            max_b = min(bx, by, bz) * 0.35
            b_amt = min(bevel, max_b)
            vert_set = set(verts)
            edges = [e for e in self.bm.edges if e.verts[0] in vert_set and e.verts[1] in vert_set]
            bev = bmesh.ops.bevel(
                self.bm,
                geom=edges,
                offset=b_amt,
                offset_type="OFFSET",
                segments=bevel_segs,
                profile=0.5,
                affect="EDGES",
                clamp_overlap=True,
            )
            verts = [v for v in (vert_set | set(bev.get("verts", []))) if v.is_valid]

        bmesh.ops.transform(self.bm, matrix=loc_mat @ rot_mat, verts=verts)
        vert_set = set(verts)
        faces = [f for f in self.bm.faces if all(v in vert_set for v in f.verts)]
        self._tag_faces(faces, mat, smooth=False)

    def add_box_bounds(
        self,
        x0: float,
        x1: float,
        y0: float,
        y1: float,
        z0: float,
        z1: float,
        mat: bpy.types.Material,
        bevel: float = 0.0,
    ):
        """Add box from Godot bounds [x0,x1] x [y0,y1] x [z0,z1]."""
        if x1 <= x0 + 1e-5 or y1 <= y0 + 1e-5 or z1 <= z0 + 1e-5:
            return
        cx = 0.5 * (x0 + x1)
        cy = 0.5 * (y0 + y1)
        cz = 0.5 * (z0 + z1)
        self.add_box((cx, cy, cz), (x1 - x0, y1 - y0, z1 - z0), mat, bevel=bevel)

    def add_cylinder(
        self,
        center_g: tuple[float, float, float],
        radius_bottom: float,
        radius_top: float,
        height: float,
        mat: bpy.types.Material,
        segments: int = 20,
        axis_g: str = "Y",
        cap_ends: bool = True,
        smooth: bool = True,
        rot_g_deg: tuple[float, float, float] = (0.0, 0.0, 0.0),
    ):
        """Add cylinder/cone centered at center_g along Godot axis ('Y' up, 'X' right, 'Z' forward/back)."""
        ret = bmesh.ops.create_cone(
            self.bm,
            cap_ends=cap_ends,
            cap_tris=False,
            segments=segments,
            radius1=radius_bottom,
            radius2=radius_top,
            depth=height,
        )
        verts = ret["verts"]
        # Blender create_cone aligns height along Blender Z (= Godot Y)
        axis_mat = Matrix.Identity(4)
        if axis_g == "X":
            axis_mat = Matrix.Rotation(math.radians(90.0), 4, "Y")
        elif axis_g == "Z":
            axis_mat = Matrix.Rotation(math.radians(90.0), 4, "X")

        rx, ry, rz = [math.radians(a) for a in rot_g_deg]
        rot_mat = (
            Matrix.Rotation(ry, 4, "Z")
            @ Matrix.Rotation(rx, 4, "X")
            @ Matrix.Rotation(-rz, 4, "Y")
        )
        loc_mat = Matrix.Translation(g2b(*center_g))
        bmesh.ops.transform(self.bm, matrix=loc_mat @ rot_mat @ axis_mat, verts=verts)

        vert_set = set(verts)
        faces = [f for f in self.bm.faces if all(v in vert_set for v in f.verts)]
        self._tag_faces(faces, mat, smooth=smooth)
        # Keep flat end caps crisp
        if cap_ends and smooth:
            for f in faces:
                if len(f.verts) > 4:
                    f.smooth = False

    def add_hollow_tube(
        self,
        center_g: tuple[float, float, float],
        r_inner_bottom: float,
        r_outer_bottom: float,
        r_inner_top: float,
        r_outer_top: float,
        height: float,
        mat: bpy.types.Material,
        segments: int = 24,
        axis_g: str = "Y",
        smooth: bool = True,
    ):
        """Create a closed hollow cylindrical/conical tube with inner & outer walls and rim caps."""
        half_h = height * 0.5
        rings = []
        # 4 rings: 0=outer_bot, 1=outer_top, 2=inner_top, 3=inner_bot
        specs = [
            (r_outer_bottom, -half_h),
            (r_outer_top, +half_h),
            (r_inner_top, +half_h),
            (r_inner_bottom, -half_h),
        ]
        all_verts = []
        for r, z_bl in specs:
            ring = []
            for i in range(segments):
                ang = (2.0 * math.pi * i) / segments
                v = self.bm.verts.new((r * math.cos(ang), r * math.sin(ang), z_bl))
                ring.append(v)
                all_verts.append(v)
            rings.append(ring)

        new_faces = []
        idx = self.mat_idx(mat)
        for i in range(segments):
            j = (i + 1) % segments
            # Outer wall
            f_out = self.bm.faces.new((rings[0][i], rings[0][j], rings[1][j], rings[1][i]))
            f_out.material_index = idx
            f_out.smooth = smooth
            new_faces.append(f_out)
            # Top rim
            f_top = self.bm.faces.new((rings[1][i], rings[1][j], rings[2][j], rings[2][i]))
            f_top.material_index = idx
            f_top.smooth = False
            new_faces.append(f_top)
            # Inner wall
            f_in = self.bm.faces.new((rings[2][i], rings[2][j], rings[3][j], rings[3][i]))
            f_in.material_index = idx
            f_in.smooth = smooth
            new_faces.append(f_in)
            # Bottom rim
            f_bot = self.bm.faces.new((rings[3][i], rings[3][j], rings[0][j], rings[0][i]))
            f_bot.material_index = idx
            f_bot.smooth = False
            new_faces.append(f_bot)

        axis_mat = Matrix.Identity(4)
        if axis_g == "X":
            axis_mat = Matrix.Rotation(math.radians(90.0), 4, "Y")
        elif axis_g == "Z":
            axis_mat = Matrix.Rotation(math.radians(90.0), 4, "X")
        loc_mat = Matrix.Translation(g2b(*center_g))
        bmesh.ops.transform(self.bm, matrix=loc_mat @ axis_mat, verts=all_verts)

    def add_beam(
        self,
        p0_g: tuple[float, float, float],
        p1_g: tuple[float, float, float],
        width: float,
        height: float,
        mat: bpy.types.Material,
    ):
        """Add a rectangular structural strut from Godot point p0_g to p1_g."""
        a = g2b(*p0_g)
        b = g2b(*p1_g)
        d = b - a
        length = d.length
        if length < 1e-5:
            return
        mid = 0.5 * (a + b)
        quat = d.normalized().to_track_quat("Z", "Y")
        rot_mat = quat.to_matrix().to_4x4()
        ret = bmesh.ops.create_cube(self.bm, size=1.0)
        verts = ret["verts"]
        scale_mat = Matrix.Diagonal((width, height, length, 1.0))
        bmesh.ops.transform(self.bm, matrix=Matrix.Translation(mid) @ rot_mat @ scale_mat, verts=verts)
        vert_set = set(verts)
        faces = [f for f in self.bm.faces if all(v in vert_set for v in f.verts)]
        self._tag_faces(faces, mat, smooth=False)

    def add_prism_xz(
        self,
        points_xz: list[tuple[float, float]],
        y0: float,
        y1: float,
        mat: bpy.types.Material,
    ):
        """Extrude a 2D polygon in Godot XZ plane from y0 to y1."""
        n = len(points_xz)
        bot = [self.bm.verts.new(g2b(x, y0, z)) for x, z in points_xz]
        top = [self.bm.verts.new(g2b(x, y1, z)) for x, z in points_xz]
        idx = self.mat_idx(mat)
        f_bot = self.bm.faces.new(list(reversed(bot)))
        f_top = self.bm.faces.new(top)
        f_bot.material_index = idx
        f_top.material_index = idx
        for i in range(n):
            j = (i + 1) % n
            f = self.bm.faces.new((bot[i], bot[j], top[j], top[i]))
            f.material_index = idx

    def add_ramp_z(
        self,
        x0: float,
        x1: float,
        z_low: float,
        z_high: float,
        y_base: float,
        y_top: float,
        mat: bpy.types.Material,
    ):
        """Add a triangular-profile concrete ramp rising along Z from (z_low, y_base) to (z_high, y_top)."""
        # 6 vertices: left side (x0) and right side (x1)
        l_low = self.bm.verts.new(g2b(x0, y_base, z_low))
        l_high_b = self.bm.verts.new(g2b(x0, y_base, z_high))
        l_high_t = self.bm.verts.new(g2b(x0, y_top, z_high))
        r_low = self.bm.verts.new(g2b(x1, y_base, z_low))
        r_high_b = self.bm.verts.new(g2b(x1, y_base, z_high))
        r_high_t = self.bm.verts.new(g2b(x1, y_top, z_high))
        idx = self.mat_idx(mat)
        faces = [
            self.bm.faces.new((l_low, l_high_b, l_high_t)),
            self.bm.faces.new((r_low, r_high_t, r_high_b)),
            self.bm.faces.new((l_low, r_low, r_high_t, l_high_t)),
            self.bm.faces.new((l_high_b, r_high_b, r_high_t, l_high_t)),
            self.bm.faces.new((l_low, l_high_b, r_high_b, r_low)),
        ]
        for f in faces:
            f.material_index = idx
            f.smooth = False

    def finalize(self, location_g: tuple[float, float, float] = (0.0, 0.0, 0.0), uv_scale: float = 1.0) -> bpy.types.Object:
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)
        # Generate deterministic box-projected UVs
        uv_layer = self.bm.loops.layers.uv.verify()
        for f in self.bm.faces:
            n = f.normal
            ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
            for loop in f.loops:
                co = loop.vert.co
                if az >= ax and az >= ay:
                    u, v = co.x * uv_scale, co.y * uv_scale
                elif ax >= ay and ax >= az:
                    u, v = co.y * uv_scale, co.z * uv_scale
                else:
                    u, v = co.x * uv_scale, co.z * uv_scale
                loop[uv_layer].uv = (u, v)

        mesh = bpy.data.meshes.new(self.name + "_Mesh")
        self.bm.to_mesh(mesh)
        self.bm.free()
        for mat in self.materials:
            mesh.materials.append(mat)
        obj = bpy.data.objects.new(self.name, mesh)
        obj.location = g2b(*location_g)
        bpy.context.collection.objects.link(obj)
        return obj


# ==============================================================================
# Reusable FPV Drone Components
# ==============================================================================

def build_propeller_object(
    name: str,
    location_g: tuple[float, float, float],
    radius: float,
    num_blades: int,
    cw: bool,
    mat_blade: bpy.types.Material,
    mat_hub: bpy.types.Material,
    pitch_deg: float = 24.0,
    chord_scale: float = 1.0,
) -> bpy.types.Object:
    """
    Create a separate propeller mesh object whose local origin (0,0,0) is centered on its motor shaft.
    Rotating around Godot local Y (Blender local Z) spins the prop cleanly without wobble.
    """
    mb = MeshBuilder(name)
    hub_r = max(0.0045, radius * 0.115)
    hub_h = max(0.0045, radius * 0.095)
    mb.add_cylinder((0.0, 0.0, 0.0), hub_r, hub_r * 0.92, hub_h, mat_hub, segments=14, axis_g="Y", smooth=True)

    sign = 1.0 if cw else -1.0
    pitch_rad = math.radians(pitch_deg) * sign

    # Build tapered, twisted airfoil-like blades with 3 span stations
    stations = [
        (hub_r * 0.85, 0.0055 * chord_scale, 0.0020, 0.7),
        (radius * 0.42, 0.0125 * chord_scale, 0.0014, 1.05),
        (radius * 0.78, 0.0108 * chord_scale, 0.0010, 0.95),
        (radius * 1.00, 0.0048 * chord_scale, 0.0007, 0.85),
    ]
    idx = mb.mat_idx(mat_blade)

    for b in range(num_blades):
        az = (2.0 * math.pi * b) / num_blades
        ca, sa = math.cos(az), math.sin(az)
        rings = []
        for r_pos, chord, thick, p_mult in stations:
            ang = pitch_rad * p_mult
            cp, sp = math.cos(ang), math.sin(ang)
            hw = chord * 0.5
            ht = thick * 0.5
            # Cross-section in blade-local (radial, tangent, vertical)
            # Leading/trailing diamond-hex profile (4 verts per station)
            sweep = (r_pos / radius) ** 2 * radius * 0.06 * sign
            profile = [
                (hw * cp, hw * sp),
                (0.0, ht),
                (-hw * cp, -hw * sp),
                (0.0, -ht),
            ]
            ring = []
            for t_off, y_off in profile:
                t_total = t_off + sweep
                # Convert radial/tangent in Godot XZ plane -> Blender XY
                gx = r_pos * ca - t_total * sa
                gz = r_pos * sa + t_total * ca
                gy = y_off
                ring.append(mb.bm.verts.new(g2b(gx, gy, gz)))
            rings.append(ring)

        for s in range(len(rings) - 1):
            r0, r1 = rings[s], rings[s + 1]
            for k in range(4):
                kn = (k + 1) % 4
                f = mb.bm.faces.new((r0[k], r0[kn], r1[kn], r1[k]))
                f.material_index = idx
                f.smooth = True
        # Tip cap
        f_tip = mb.bm.faces.new(rings[-1])
        f_tip.material_index = idx
        f_tip.smooth = False

    return mb.finalize(location_g=location_g, uv_scale=8.0)


def add_brushless_motor(
    mb: MeshBuilder,
    mx: float,
    my_base: float,
    mz: float,
    bell_r: float,
    bell_h: float,
    mat_bell: bpy.types.Material,
    mat_copper: bpy.types.Material,
    mat_shaft: bpy.types.Material,
    mat_nut: bpy.types.Material,
):
    # Motor base mounting collar
    mb.add_cylinder((mx, my_base + 0.0015, mz), bell_r * 0.96, bell_r * 0.96, 0.003, mat_bell, segments=16, axis_g="Y")
    # Copper stator core visible through slots
    mb.add_cylinder((mx, my_base + 0.003 + bell_h * 0.42, mz), bell_r * 0.80, bell_r * 0.80, bell_h * 0.65, mat_copper, segments=14, axis_g="Y")
    # Slotted outer motor bell
    mb.add_cylinder((mx, my_base + 0.003 + bell_h * 0.50, mz), bell_r, bell_r * 0.97, bell_h, mat_bell, segments=16, axis_g="Y")
    # Titanium M5 shaft
    shaft_y = my_base + 0.003 + bell_h
    mb.add_cylinder((mx, shaft_y + 0.005, mz), bell_r * 0.19, bell_r * 0.19, 0.010, mat_shaft, segments=10, axis_g="Y")
    # Anodized locknut at shaft top
    mb.add_cylinder((mx, shaft_y + 0.0105, mz), bell_r * 0.34, bell_r * 0.28, 0.0042, mat_nut, segments=6, axis_g="Y", smooth=False)


# ==============================================================================
# Asset 1: drone_freestyle_5in.glb
# ==============================================================================

def build_drone_freestyle_5in(pal: dict[str, bpy.types.Material]):
    mb = MeshBuilder("Drone_Freestyle_5in")
    # ArmLengthM = 0.115 -> motor coords (+/-0.0813, Y, +/-0.0813)
    arm_xy = 0.115 / math.sqrt(2.0)  # 0.081317 m
    motors = [
        ("Prop_FL", -arm_xy, -arm_xy, True),
        ("Prop_FR", +arm_xy, -arm_xy, False),
        ("Prop_RL", -arm_xy, +arm_xy, False),
        ("Prop_RR", +arm_xy, +arm_xy, True),
    ]

    # Bottom carbon plate + center stack housing
    mb.add_box((0.0, -0.012, 0.0), (0.048, 0.004, 0.148), pal["carbon"], bevel=0.0012)
    mb.add_box((0.0, -0.006, 0.0), (0.036, 0.008, 0.068), pal["alu_dark"], bevel=0.001)  # ESC/FC stack
    # Top carbon plate
    mb.add_box((0.0, +0.016, 0.004), (0.046, 0.003, 0.138), pal["carbon"], bevel=0.001)
    # Anti-slip battery silicone pad
    mb.add_box((0.0, +0.0185, 0.018), (0.038, 0.002, 0.072), pal["tpu_dark"])

    # 4 heavy 5mm carbon arms + motor pads + TPU skids
    for _, mx, mz, _ in motors:
        mb.add_beam((mx * 0.20, -0.010, mz * 0.20), (mx, -0.010, mz), 0.014, 0.005, pal["carbon"])
        mb.add_cylinder((mx, -0.010, mz), 0.0155, 0.0155, 0.005, pal["carbon"], segments=14, axis_g="Y", smooth=False)
        # TPU arm guard / landing skid
        mb.add_cylinder((mx, -0.017, mz), 0.012, 0.0145, 0.009, pal["tpu_dark"], segments=12, axis_g="Y")
        # 2207 brushless motor
        add_brushless_motor(
            mb, mx, -0.0075, mz,
            bell_r=0.0138, bell_h=0.014,
            mat_bell=pal["alu_dark"], mat_copper=pal["copper"],
            mat_shaft=pal["titanium"], mat_nut=pal["alu_red"],
        )

    # 6 anodized standoffs (front blue, mid/rear red)
    standoffs = [
        (-0.019, -0.056, pal["alu_blue"]),
        (+0.019, -0.056, pal["alu_blue"]),
        (-0.019, -0.010, pal["alu_red"]),
        (+0.019, -0.010, pal["alu_red"]),
        (-0.019, +0.058, pal["alu_red"]),
        (+0.019, +0.058, pal["alu_red"]),
    ]
    for sx, sz, smat in standoffs:
        mb.add_cylinder((sx, +0.002, sz), 0.0028, 0.0028, 0.026, smat, segments=8, axis_g="Y", smooth=False)

    # Front anodized aluminum camera side cages
    for side in (-1.0, 1.0):
        mb.add_box((side * 0.018, +0.002, -0.064), (0.003, 0.026, 0.022), pal["alu_blue"], bevel=0.0006)
    # Front micro FPV camera (25 deg uptilt)
    mb.add_box((0.0, +0.002, -0.066), (0.021, 0.020, 0.018), pal["camera_body"], rot_g_deg=(25.0, 0.0, 0.0), bevel=0.0015)
    mb.add_cylinder((0.0, +0.006, -0.075), 0.0072, 0.0068, 0.010, pal["alu_dark"], segments=14, axis_g="Z", rot_g_deg=(25.0, 0.0, 0.0))
    mb.add_cylinder((0.0, +0.007, -0.0795), 0.0056, 0.0056, 0.002, pal["camera_lens"], segments=14, axis_g="Z", rot_g_deg=(25.0, 0.0, 0.0))

    # Top-mounted 6S 1300mAh LiPo battery pack + red straps + XT60 connector
    mb.add_box((0.0, +0.036, +0.018), (0.036, 0.034, 0.072), pal["battery_wrap"], bevel=0.0025)
    mb.add_box((0.0, +0.036, +0.018), (0.0372, 0.012, 0.044), pal["battery_label"], bevel=0.001)
    for sz in (+0.002, +0.036):
        mb.add_box((0.0, +0.035, sz), (0.041, 0.039, 0.011), pal["tpu_red"], bevel=0.001)
    mb.add_box((0.012, +0.024, +0.060), (0.012, 0.009, 0.014), pal["hazard_yellow"], bevel=0.001)

    # GoPro-style action camera on 25 deg TPU wedge mount at nose
    mb.add_box((0.0, +0.024, -0.044), (0.042, 0.014, 0.032), pal["tpu_dark"], rot_g_deg=(25.0, 0.0, 0.0), bevel=0.0015)
    mb.add_box((0.0, +0.040, -0.048), (0.052, 0.036, 0.025), pal["camera_body"], rot_g_deg=(25.0, 0.0, 0.0), bevel=0.003)
    mb.add_box((-0.012, +0.046, -0.060), (0.019, 0.019, 0.009), pal["alu_dark"], rot_g_deg=(25.0, 0.0, 0.0), bevel=0.0015)
    mb.add_cylinder((-0.012, +0.047, -0.0645), 0.0072, 0.0072, 0.003, pal["camera_lens"], segments=14, axis_g="Z", rot_g_deg=(25.0, 0.0, 0.0))

    # Rear SMA VTX lollipop antenna + ELRS Immortal-T dipole
    mb.add_beam((0.0, +0.014, +0.068), (0.0, +0.056, +0.112), 0.0036, 0.0036, pal["tpu_dark"])
    mb.add_cylinder((0.0, +0.060, +0.116), 0.009, 0.009, 0.014, pal["alu_red"], segments=14, axis_g="Y", rot_g_deg=(-45.0, 0.0, 0.0))
    mb.add_box((0.0, -0.002, +0.078), (0.088, 0.004, 0.004), pal["tpu_dark"])  # Immortal-T bar

    body = mb.finalize(uv_scale=10.0)

    # 4 separate 5" (0.127m diameter) 3-blade propellers
    prop_y = +0.0155
    for pname, mx, mz, cw in motors:
        p = build_propeller_object(
            pname, (mx, prop_y, mz),
            radius=0.0635, num_blades=3, cw=cw,
            mat_blade=pal["prop_smoke"], mat_hub=pal["alu_dark"],
            pitch_deg=23.0, chord_scale=1.0,
        )
        p.parent = body


# ==============================================================================
# Asset 2: drone_race_5in.glb
# ==============================================================================

def build_drone_race_5in(pal: dict[str, bpy.types.Material]):
    mb = MeshBuilder("Drone_Race_5in")
    # ArmLengthM = 0.110, stretched-X race footprint (narrower X, longer Z)
    ax, az = 0.073, 0.082  # sqrt(0.073^2 + 0.082^2) = 0.1098m -> 0.220m wheelbase
    motors = [
        ("Prop_FL", -ax, -az, True),
        ("Prop_FR", +ax, -az, False),
        ("Prop_RL", -ax, +az, False),
        ("Prop_RR", +ax, +az, True),
    ]

    # Ultra-low stretched-X carbon chassis
    mb.add_box((0.0, -0.006, 0.0), (0.040, 0.0035, 0.118), pal["carbon"], bevel=0.001)
    mb.add_box((0.0, +0.002, 0.0), (0.032, 0.010, 0.056), pal["alu_dark"], bevel=0.001)

    # Slim vertical-stiffened race arms + high-KV blue motors
    for _, mx, mz, _ in motors:
        mb.add_beam((mx * 0.18, -0.005, mz * 0.18), (mx, -0.005, mz), 0.0105, 0.0055, pal["carbon"])
        mb.add_cylinder((mx, -0.005, mz), 0.0145, 0.0145, 0.005, pal["carbon"], segments=14, axis_g="Y", smooth=False)
        add_brushless_motor(
            mb, mx, -0.0025, mz,
            bell_r=0.0135, bell_h=0.0135,
            mat_bell=pal["alu_blue"], mat_copper=pal["copper"],
            mat_shaft=pal["titanium"], mat_nut=pal["alu_red"],
        )

    # Aerodynamic sleek race canopy pod with motorsport blue & red accents
    mb.add_box((0.0, +0.019, +0.004), (0.038, 0.022, 0.094), pal["carbon"], bevel=0.006, bevel_segs=2)
    mb.add_box((0.0, +0.028, +0.010), (0.028, 0.014, 0.072), pal["carbon_matte"], bevel=0.004, bevel_segs=2)
    # Motorsport blue & red stripes running along canopy spine
    mb.add_box((-0.006, +0.0355, +0.010), (0.005, 0.0022, 0.068), pal["m_light_blue"])
    mb.add_box((0.0, +0.0355, +0.010), (0.005, 0.0022, 0.068), pal["m_dark_blue"])
    mb.add_box((+0.006, +0.0355, +0.010), (0.005, 0.0022, 0.068), pal["m_red"])
    # Dorsal aero turtle-mode fin
    mb.add_box((0.0, +0.044, +0.024), (0.004, 0.018, 0.042), pal["alu_red"], rot_g_deg=(-18.0, 0.0, 0.0), bevel=0.0008)

    # Steep 40 deg race FPV camera hood & lens
    mb.add_box((0.0, +0.024, -0.044), (0.026, 0.024, 0.024), pal["alu_dark"], rot_g_deg=(40.0, 0.0, 0.0), bevel=0.003)
    mb.add_cylinder((0.0, +0.031, -0.055), 0.008, 0.0072, 0.010, pal["alu_red"], segments=14, axis_g="Z", rot_g_deg=(40.0, 0.0, 0.0))
    mb.add_cylinder((0.0, +0.033, -0.059), 0.006, 0.006, 0.002, pal["camera_lens"], segments=14, axis_g="Z", rot_g_deg=(40.0, 0.0, 0.0))

    # Bottom-slung slim 6S 1100mAh race LiPo pack (true race CG!)
    mb.add_box((0.0, -0.022, +0.002), (0.034, 0.026, 0.068), pal["battery_wrap"], bevel=0.002)
    mb.add_box((0.0, -0.022, +0.002), (0.037, 0.029, 0.016), pal["tpu_blue"], bevel=0.001)

    # Short stubby rear VTX antenna
    mb.add_beam((0.0, +0.018, +0.048), (0.0, +0.036, +0.072), 0.0032, 0.0032, pal["tpu_dark"])
    mb.add_cylinder((0.0, +0.040, +0.076), 0.008, 0.008, 0.011, pal["alu_blue"], segments=14, axis_g="Y", rot_g_deg=(-40.0, 0.0, 0.0))

    body = mb.finalize(uv_scale=10.0)

    # 4 separate sharp 3-blade race props (0.129m diameter, aggressive 28 deg pitch)
    prop_y = +0.0195
    for pname, mx, mz, cw in motors:
        p = build_propeller_object(
            pname, (mx, prop_y, mz),
            radius=0.0645, num_blades=3, cw=cw,
            mat_blade=pal["prop_red"], mat_hub=pal["alu_dark"],
            pitch_deg=28.0, chord_scale=0.92,
        )
        p.parent = body


# ==============================================================================
# Asset 3: drone_cinewhoop_35in.glb
# ==============================================================================

def build_drone_cinewhoop_35in(pal: dict[str, bpy.types.Material]):
    mb = MeshBuilder("Drone_Cinewhoop_35in")
    # ArmLengthM = 0.075 -> (+/-0.053, Y, +/-0.053), wheelbase 0.150m
    arm_xy = 0.075 / math.sqrt(2.0)  # 0.05303 m
    motors = [
        ("Prop_FL", -arm_xy, -arm_xy, True),
        ("Prop_FR", +arm_xy, -arm_xy, False),
        ("Prop_RL", -arm_xy, +arm_xy, False),
        ("Prop_RR", +arm_xy, +arm_xy, True),
    ]

    # Compact carbon sandwich frame plates
    mb.add_box((0.0, -0.005, 0.0), (0.046, 0.003, 0.112), pal["carbon"], bevel=0.0012)
    mb.add_box((0.0, +0.017, 0.0), (0.044, 0.0025, 0.106), pal["carbon"], bevel=0.001)
    mb.add_box((0.0, +0.005, 0.0), (0.032, 0.014, 0.046), pal["alu_dark"], bevel=0.001)

    # 4 anodized cyan standoffs
    for sx in (-0.017, +0.017):
        for sz in (-0.044, +0.044):
            mb.add_cylinder((sx, +0.006, sz), 0.0024, 0.0024, 0.020, pal["alu_cyan"], segments=8, axis_g="Y", smooth=False)

    # 4 molded protective circular prop ducts + cyan/white accent rims + pancake motors
    duct_r_in = 0.0465
    duct_r_out = 0.0510
    duct_h = 0.026
    for _, mx, mz, _ in motors:
        # Carbon sub-arm
        mb.add_beam((0.0, -0.004, 0.0), (mx, -0.004, mz), 0.010, 0.0035, pal["carbon"])
        # Main dark graphite molded duct
        mb.add_hollow_tube(
            (mx, +0.007, mz),
            r_inner_bottom=duct_r_in, r_outer_bottom=duct_r_out,
            r_inner_top=duct_r_in, r_outer_top=duct_r_out * 1.015,
            height=duct_h, mat=pal["tpu_dark"], segments=24, axis_g="Y", smooth=True,
        )
        # Cyan/white top accent trim ring
        mb.add_hollow_tube(
            (mx, +0.0212, mz),
            r_inner_bottom=duct_r_in * 1.005, r_outer_bottom=duct_r_out * 1.015,
            r_inner_top=duct_r_in * 1.005, r_outer_top=duct_r_out * 1.015,
            height=0.0028, mat=pal["alu_cyan"], segments=24, axis_g="Y", smooth=True,
        )
        # 3 radial stator support struts at duct bottom
        for k in range(3):
            ang = math.radians(k * 120.0 + 30.0)
            mb.add_beam(
                (mx, -0.004, mz),
                (mx + duct_r_in * math.cos(ang), -0.004, mz + duct_r_in * math.sin(ang)),
                0.004, 0.003, pal["tpu_dark"],
            )
        # Compact 2004 pancake brushless motor
        add_brushless_motor(
            mb, mx, -0.003, mz,
            bell_r=0.0115, bell_h=0.009,
            mat_bell=pal["alu_dark"], mat_copper=pal["copper"],
            mat_shaft=pal["titanium"], mat_nut=pal["alu_cyan"],
        )

    # Molded bumper bridges tying adjacent ducts together
    mb.add_box((0.0, +0.007, -arm_xy), (0.018, 0.022, 0.010), pal["tpu_dark"], bevel=0.001)
    mb.add_box((0.0, +0.007, +arm_xy), (0.018, 0.022, 0.010), pal["tpu_dark"], bevel=0.001)
    mb.add_box((-arm_xy, +0.007, 0.0), (0.010, 0.022, 0.018), pal["tpu_dark"], bevel=0.001)
    mb.add_box((+arm_xy, +0.007, 0.0), (0.010, 0.022, 0.018), pal["tpu_dark"], bevel=0.001)

    # Front micro FPV camera (15 deg uptilt)
    mb.add_box((0.0, +0.006, -0.056), (0.018, 0.016, 0.015), pal["camera_body"], rot_g_deg=(15.0, 0.0, 0.0), bevel=0.0012)
    mb.add_cylinder((0.0, +0.008, -0.064), 0.0052, 0.0052, 0.004, pal["camera_lens"], segments=12, axis_g="Z", rot_g_deg=(15.0, 0.0, 0.0))

    # Compact naked action camera on damped top plate mount (15 deg uptilt)
    mb.add_box((0.0, +0.022, -0.028), (0.036, 0.008, 0.018), pal["tpu_dark"], bevel=0.001)
    mb.add_box((0.0, +0.036, -0.030), (0.048, 0.032, 0.014), pal["camera_body"], rot_g_deg=(15.0, 0.0, 0.0), bevel=0.002)
    mb.add_cylinder((-0.011, +0.039, -0.039), 0.007, 0.0068, 0.006, pal["alu_cyan"], segments=14, axis_g="Z", rot_g_deg=(15.0, 0.0, 0.0))
    mb.add_cylinder((-0.011, +0.040, -0.042), 0.0054, 0.0054, 0.002, pal["camera_lens"], segments=14, axis_g="Z", rot_g_deg=(15.0, 0.0, 0.0))

    # Rear compact 4S 850mAh LiPo pack + strap + stubby VTX antenna
    mb.add_box((0.0, +0.031, +0.022), (0.030, 0.024, 0.056), pal["battery_wrap"], bevel=0.002)
    mb.add_box((0.0, +0.031, +0.022), (0.033, 0.027, 0.012), pal["alu_cyan"], bevel=0.001)
    mb.add_beam((0.0, +0.016, +0.052), (0.0, +0.042, +0.072), 0.0028, 0.0028, pal["tpu_dark"])
    mb.add_cylinder((0.0, +0.045, +0.074), 0.0065, 0.0065, 0.009, pal["alu_cyan"], segments=12, axis_g="Y", rot_g_deg=(-35.0, 0.0, 0.0))

    body = mb.finalize(uv_scale=12.0)

    # 4 separate 5-blade 3.5" micro props (0.089m diameter -> radius 0.0445m, 2mm clear inside 0.0465m duct!)
    prop_y = +0.0135
    for pname, mx, mz, cw in motors:
        p = build_propeller_object(
            pname, (mx, prop_y, mz),
            radius=0.0445, num_blades=5, cw=cw,
            mat_blade=pal["prop_cyan"], mat_hub=pal["alu_dark"],
            pitch_deg=22.0, chord_scale=0.82,
        )
        p.parent = body


# ==============================================================================
# Asset 4: bando_factory_hall.glb
# ==============================================================================

def add_wall_with_openings_z(
    mb: MeshBuilder,
    z_center: float,
    thickness: float,
    x_min: float,
    x_max: float,
    y_min: float,
    y_max: float,
    openings: list[tuple[float, float, float, float]],
    pal: dict[str, bpy.types.Material],
):
    """Build a solid wall along X at z_center by subtracting rectangular openings (x0,x1,y0,y1)."""
    xs = sorted({x_min, x_max} | {v for op in openings for v in (op[0], op[1]) if x_min <= v <= x_max})
    ys = sorted({y_min, y_max} | {v for op in openings for v in (op[2], op[3]) if y_min <= v <= y_max})
    z0, z1 = z_center - thickness * 0.5, z_center + thickness * 0.5

    for ix in range(len(xs) - 1):
        xa, xb = xs[ix], xs[ix + 1]
        mx = 0.5 * (xa + xb)
        for iy in range(len(ys) - 1):
            ya, yb = ys[iy], ys[iy + 1]
            my = 0.5 * (ya + yb)
            if any(op[0] <= mx <= op[1] and op[2] <= my <= op[3] for op in openings):
                continue
            # Weathering contrast: darker lower concrete dado, lighter upper cornice
            if yb <= 2.4:
                mat = pal["concrete_dark"]
            elif ya >= 13.8:
                mat = pal["concrete_light"]
            else:
                mat = pal["concrete_main"] if (ix + iy) % 2 == 0 else pal["concrete_light"]
            mb.add_box_bounds(xa, xb, ya, yb, z0, z1, mat)


def add_wall_with_openings_x(
    mb: MeshBuilder,
    x_center: float,
    thickness: float,
    z_min: float,
    z_max: float,
    y_min: float,
    y_max: float,
    openings: list[tuple[float, float, float, float]],
    pal: dict[str, bpy.types.Material],
):
    """Build a solid wall along Z at x_center by subtracting rectangular openings (z0,z1,y0,y1)."""
    zs = sorted({z_min, z_max} | {v for op in openings for v in (op[0], op[1]) if z_min <= v <= z_max})
    ys = sorted({y_min, y_max} | {v for op in openings for v in (op[2], op[3]) if y_min <= v <= y_max})
    x0, x1 = x_center - thickness * 0.5, x_center + thickness * 0.5

    for iz in range(len(zs) - 1):
        za, zb = zs[iz], zs[iz + 1]
        mz = 0.5 * (za + zb)
        for iy in range(len(ys) - 1):
            ya, yb = ys[iy], ys[iy + 1]
            my = 0.5 * (ya + yb)
            if any(op[0] <= mz <= op[1] and op[2] <= my <= op[3] for op in openings):
                continue
            if yb <= 2.4:
                mat = pal["concrete_dark"]
            elif ya >= 13.8:
                mat = pal["concrete_light"]
            else:
                mat = pal["concrete_main"] if (iz + iy) % 2 == 0 else pal["concrete_light"]
            mb.add_box_bounds(x0, x1, ya, yb, za, zb, mat)


def add_i_beam(
    mb: MeshBuilder,
    p0_g: tuple[float, float, float],
    p1_g: tuple[float, float, float],
    depth: float,
    flange_w: float,
    mat: bpy.types.Material,
):
    """Add an I-beam spanning horizontally along X or Z."""
    x0, y0, z0 = p0_g
    x1, y1, z1 = p1_g
    t_f = depth * 0.14
    t_w = flange_w * 0.20
    if abs(x1 - x0) >= abs(z1 - z0):
        xa, xb = min(x0, x1), max(x0, x1)
        mb.add_box_bounds(xa, xb, y0 - depth * 0.5, y0 - depth * 0.5 + t_f, z0 - flange_w * 0.5, z0 + flange_w * 0.5, mat)
        mb.add_box_bounds(xa, xb, y0 + depth * 0.5 - t_f, y0 + depth * 0.5, z0 - flange_w * 0.5, z0 + flange_w * 0.5, mat)
        mb.add_box_bounds(xa, xb, y0 - depth * 0.5 + t_f, y0 + depth * 0.5 - t_f, z0 - t_w * 0.5, z0 + t_w * 0.5, mat)
    else:
        za, zb = min(z0, z1), max(z0, z1)
        mb.add_box_bounds(x0 - flange_w * 0.5, x0 + flange_w * 0.5, y0 - depth * 0.5, y0 - depth * 0.5 + t_f, za, zb, mat)
        mb.add_box_bounds(x0 - flange_w * 0.5, x0 + flange_w * 0.5, y0 + depth * 0.5 - t_f, y0 + depth * 0.5, za, zb, mat)
        mb.add_box_bounds(x0 - t_w * 0.5, x0 + t_w * 0.5, y0 - depth * 0.5 + t_f, y0 + depth * 0.5 - t_f, za, zb, mat)


def build_bando_factory_hall(pal: dict[str, bpy.types.Material]):
    """
    60m (X: -30..+30) x 35m (Z: -17.5..+17.5) x 16m (Y: 0..16) weathered concrete factory hall.
    Aligned 100% with BandoCourseData.cs (placed at World (0, 0, -45)):
      - Gate 2 local: (0, 3.2, +17.5)  -> South bay X[-8,+8] Y[0,8]
      - Gate 3 local: (-4, 5.2, -2.0)  -> Open central hall, west columns at X=-15
      - Gate 4 local: (12, 8.2, -11.0) -> Beneath collapsed skylight X[-12,+14] Z[-11.5,+6.5]
      - Gate 5 local: (30, 8.2, 0.0)   -> East blown-out portal Z[-7,+7] Y[0,12.5]
    """
    mb = MeshBuilder("Bando_Factory_Hall")
    wall_t = 0.65

    # Floor slab (Y = -0.35 .. 0.0) + subtle concrete expansion grid
    mb.add_box_bounds(-30.0, 30.0, -0.35, 0.0, -17.5, 17.5, pal["concrete_floor"])
    for x in (-20.0, -10.0, 0.0, 10.0, 20.0):
        mb.add_box_bounds(x - 0.08, x + 0.08, -0.005, 0.015, -17.2, 17.2, pal["concrete_dark"])

    # --- SOUTH WALL (Z = +17.5, center at +17.175) ---
    south_openings = [
        (-8.0, +8.0, 0.0, 8.0),       # Main 16m x 8m drive-in bay (Gate 2!)
        (-25.0, -15.0, 0.0, 5.6),     # West freestyle drive-in bay
        (+15.0, +25.0, 0.0, 5.6),     # East freestyle drive-in bay
        (-25.5, -14.0, 8.6, 13.8),    # 2nd-floor broken window W (11.5m x 5.2m)
        (+14.0, +25.5, 8.6, 13.8),    # 2nd-floor broken window E (11.5m x 5.2m)
        (-6.0, +6.0, 9.4, 14.0),      # 2nd-floor upper center window (12m x 4.6m)
    ]
    add_wall_with_openings_z(mb, +17.175, wall_t, -30.0, 30.0, 0.0, 16.0, south_openings, pal)

    # --- NORTH WALL (Z = -17.5, center at -17.175) ---
    north_openings = [
        (-8.0, +8.0, 0.0, 8.0),       # Main 16m x 8m drive-in bay
        (-25.0, -15.0, 0.0, 5.6),     # West bay
        (+15.0, +25.0, 0.0, 5.6),     # East bay
        (-25.5, -14.0, 8.6, 13.8),    # 2nd-floor window W
        (+14.0, +25.5, 8.6, 13.8),    # 2nd-floor window E
        (-6.0, +6.0, 9.4, 14.0),      # Upper center window
    ]
    add_wall_with_openings_z(mb, -17.175, wall_t, -30.0, 30.0, 0.0, 16.0, north_openings, pal)

    # --- EAST WALL (X = +30.0, center at +29.675) ---
    east_openings = [
        (-7.0, +7.0, 0.0, 12.6),      # Blown-out 14m x 12.6m full-height portal (Gate 5 at Y=8.2, Z=0!)
        (-15.2, -9.2, 6.2, 12.2),     # North 2nd-floor window (6m x 6m)
        (+9.2, +15.2, 6.2, 12.2),     # South 2nd-floor window (6m x 6m)
    ]
    add_wall_with_openings_x(mb, +29.675, wall_t, -17.5, 17.5, 0.0, 16.0, east_openings, pal)

    # --- WEST WALL (X = -30.0, center at -29.675) ---
    west_openings = [
        (-7.0, +7.0, 0.0, 7.6),       # 14m x 7.6m ground drive-in bay
        (-14.5, -3.5, 8.6, 13.8),     # 11m x 5.2m 2nd-floor portal N
        (+3.5, +14.5, 8.6, 13.8),     # 11m x 5.2m 2nd-floor portal S
    ]
    add_wall_with_openings_x(mb, -29.675, wall_t, -17.5, 17.5, 0.0, 16.0, west_openings, pal)

    # Structural pilasters / exterior concrete buttress ribs (outside all openings)
    for x in (-29.6, -11.0, +11.0, +29.6):
        mb.add_box_bounds(x - 0.45, x + 0.45, 0.0, 16.5, +17.35, +18.0, pal["concrete_dark"])
        mb.add_box_bounds(x - 0.45, x + 0.45, 0.0, 16.5, -18.0, -17.35, pal["concrete_dark"])
    for z in (-17.1, -8.0, +8.0, +17.1):
        mb.add_box_bounds(-30.0, -29.35, 0.0, 16.5, z - 0.45, z + 0.45, pal["concrete_dark"])
        mb.add_box_bounds(+29.35, +30.0, 0.0, 16.5, z - 0.45, z + 0.45, pal["concrete_dark"])

    # Rooftop parapet rim (Y = 16.0 .. 16.75)
    mb.add_box_bounds(-30.0, 30.0, 16.0, 16.75, +16.9, +17.5, pal["concrete_dark"])
    mb.add_box_bounds(-30.0, 30.0, 16.0, 16.75, -17.5, -16.9, pal["concrete_dark"])
    mb.add_box_bounds(-30.0, -29.4, 16.0, 16.75, -16.9, +16.9, pal["concrete_dark"])
    mb.add_box_bounds(+29.4, +30.0, 16.0, 16.75, -16.9, +16.9, pal["concrete_dark"])

    # Steel header lintels above main drive-in portals
    add_i_beam(mb, (-8.5, 8.2, +17.15), (+8.5, 8.2, +17.15), 0.42, 0.36, pal["rust_steel"])
    add_i_beam(mb, (-8.5, 8.2, -17.15), (+8.5, 8.2, -17.15), 0.42, 0.36, pal["rust_steel"])
    add_i_beam(mb, (+29.65, 12.85, -7.6), (+29.65, 12.85, +7.6), 0.48, 0.38, pal["rust_steel"])
    add_i_beam(mb, (-29.65, 7.85, -7.6), (-29.65, 7.85, +7.6), 0.42, 0.36, pal["rust_steel"])

    # --- ROOF SLAB WITH HUGE COLLAPSED CENTRAL SKYLIGHT ---
    # Skylight opening: X in [-12.0, +14.0] (26m) x Z in [-11.5, +6.5] (18m)
    # Completely unobstructed vertical dive above Gate 3 & Gate 4!
    sky_x0, sky_x1 = -12.0, +14.0
    sky_z0, sky_z1 = -11.5, +6.5
    mb.add_box_bounds(-29.5, sky_x0, 15.5, 16.0, -17.0, +17.0, pal["concrete_dark"])  # West roof
    mb.add_box_bounds(sky_x1, +29.5, 15.5, 16.0, -17.0, +17.0, pal["concrete_dark"])  # East roof
    mb.add_box_bounds(sky_x0, sky_x1, 15.5, 16.0, -17.0, sky_z0, pal["concrete_main"])  # North roof strip
    mb.add_box_bounds(sky_x0, sky_x1, 15.5, 16.0, sky_z1, +17.0, pal["concrete_main"])  # South roof strip

    # Rusty steel skylight curb frame & roof girders (strictly outside skylight hole!)
    add_i_beam(mb, (sky_x0 - 0.25, 15.1, -16.9), (sky_x0 - 0.25, 15.1, +16.9), 0.65, 0.40, pal["rust_steel"])
    add_i_beam(mb, (sky_x1 + 0.25, 15.1, -16.9), (sky_x1 + 0.25, 15.1, +16.9), 0.65, 0.40, pal["rust_steel"])
    add_i_beam(mb, (sky_x0, 15.1, sky_z0 - 0.25), (sky_x1, 15.1, sky_z0 - 0.25), 0.65, 0.40, pal["rust_steel"])
    add_i_beam(mb, (sky_x0, 15.1, sky_z1 + 0.25), (sky_x1, 15.1, sky_z1 + 0.25), 0.65, 0.40, pal["rust_steel"])
    for gx in (-24.0, -18.0, +20.0, +25.5):
        add_i_beam(mb, (gx, 15.1, -16.9), (gx, 15.1, +16.9), 0.55, 0.34, pal["rust_steel"])
    # Broken jagged concrete roof ledge stubs at outer skylight rim (max 0.55m overhang)
    mb.add_box_bounds(sky_x0, sky_x0 + 0.55, 15.55, 15.95, -8.0, -2.5, pal["concrete_light"])
    mb.add_box_bounds(sky_x1 - 0.50, sky_x1, 15.55, 15.95, +0.5, +5.0, pal["concrete_light"])

    # --- INTERIOR CONCRETE COLUMNS (positioned well clear of Gate 2->3->4->5 flight corridor!) ---
    columns = [
        (-15.0, -10.0),
        (-15.0, 0.0),
        (-15.0, +10.0),
        (+15.0, +10.0),
    ]
    for cx, cz in columns:
        # Column plinth base
        mb.add_box_bounds(cx - 0.65, cx + 0.65, 0.0, 1.2, cz - 0.65, cz + 0.65, pal["concrete_dark"])
        # Main reinforced concrete shaft
        mb.add_box_bounds(cx - 0.45, cx + 0.45, 1.2, 14.6, cz - 0.45, cz + 0.45, pal["concrete_main"])
        # Flared column capital supporting roof girder
        mb.add_box_bounds(cx - 0.72, cx + 0.72, 14.6, 15.5, cz - 0.72, cz + 0.72, pal["concrete_dark"])

    # --- WEST BROKEN CONCRETE MEZZANINE LEDGE (X in [-29.3, -20.5], Y = 5.4..5.9) ---
    # Split into North & South wings with an 8m freestyle dive gap in the center (Z in [-4, +4])
    for z_lo, z_hi in ((-16.8, -4.0), (+4.0, +16.8)):
        mb.add_box_bounds(-29.3, -20.5, 5.4, 5.9, z_lo, z_hi, pal["concrete_light"])
        add_i_beam(mb, (-20.7, 5.1, z_lo), (-20.7, 5.1, z_hi), 0.45, 0.30, pal["rust_steel"])
        # Support columns under mezzanine inner edge
        for cz in (z_lo + 1.2, z_hi - 1.2):
            mb.add_box_bounds(-21.0, -20.4, 0.0, 5.4, cz - 0.3, cz + 0.3, pal["concrete_dark"])
        # Guardrail posts + broken rails
        mb.add_box_bounds(-20.65, -20.55, 6.85, 6.95, z_lo + 0.5, z_hi - 0.5, pal["dark_steel"])
        for pz in (z_lo + 0.5, 0.5 * (z_lo + z_hi), z_hi - 0.5):
            mb.add_box_bounds(-20.65, -20.55, 5.9, 6.95, pz - 0.04, pz + 0.04, pal["dark_steel"])

    # --- INTERIOR CONCRETE LOADING RAMP (South-West quadrant, clear of Gate 2->3) ---
    mb.add_ramp_z(-24.0, -18.5, +14.2, +5.2, 0.0, 3.4, pal["concrete_main"])
    mb.add_box_bounds(-24.0, -18.5, 0.0, 3.4, +3.6, +5.2, pal["concrete_dark"])  # Flat top landing
    # Concrete wheel curbs along ramp edges
    mb.add_beam((-23.85, 0.2, +14.2), (-23.85, 3.6, +5.2), 0.22, 0.28, pal["concrete_light"])
    mb.add_beam((-18.65, 0.2, +14.2), (-18.65, 3.6, +5.2), 0.22, 0.28, pal["concrete_light"])

    # --- OVERHEAD STEEL CATWALKS (high up along South & North interior walls) ---
    catwalks = [
        (+14.4, +16.7, 11.4, +14.45),  # South catwalk (well above Gate 2 top Y=4.95!)
        (-16.7, -14.4, 12.0, -14.45),  # North catwalk (well above Gate 4 top Y=9.95!)
    ]
    for z0, z1, y_deck, z_rail in catwalks:
        mb.add_box_bounds(-29.2, +29.2, y_deck - 0.14, y_deck, z0, z1, pal["dark_steel"])
        add_i_beam(mb, (-29.2, y_deck - 0.32, z_rail), (+29.2, y_deck - 0.32, z_rail), 0.34, 0.22, pal["rust_steel"])
        # Top & mid safety rail
        mb.add_box_bounds(-29.2, +29.2, y_deck + 1.02, y_deck + 1.10, z_rail - 0.04, z_rail + 0.04, pal["dark_steel"])
        mb.add_box_bounds(-29.2, +29.2, y_deck + 0.52, y_deck + 0.58, z_rail - 0.03, z_rail + 0.03, pal["dark_steel"])
        for px in range(-28, 30, 7):
            mb.add_box_bounds(px - 0.04, px + 0.04, y_deck, y_deck + 1.10, z_rail - 0.04, z_rail + 0.04, pal["dark_steel"])

    # --- OVERHEAD INDUSTRIAL BRIDGE CRANE (Hazard Yellow, high on West side at X=-18..-16, Y=13.5..14.4) ---
    # Longitudinal crane runway rails
    add_i_beam(mb, (-29.2, 13.1, +16.4), (+29.2, 13.1, +16.4), 0.36, 0.24, pal["rust_steel"])
    add_i_beam(mb, (-29.2, 13.1, -16.4), (+29.2, 13.1, -16.4), 0.36, 0.24, pal["rust_steel"])
    # Twin bridge girders spanning North-South at X = -18.8 and X = -16.8
    for cx in (-18.8, -16.8):
        mb.add_box_bounds(cx - 0.28, cx + 0.28, 13.45, 14.35, -16.6, +16.6, pal["hazard_yellow"])
    # End trucks & hoist trolley
    mb.add_box_bounds(-19.4, -16.2, 13.28, 13.85, -16.7, -15.6, pal["dark_steel"])
    mb.add_box_bounds(-19.4, -16.2, 13.28, 13.85, +15.6, +16.7, pal["dark_steel"])
    mb.add_box_bounds(-19.1, -16.5, 12.95, 14.55, -2.2, +0.4, pal["dark_steel"])  # Hoist trolley
    mb.add_cylinder((-17.8, 12.55, -0.9), 0.28, 0.28, 0.65, pal["hazard_yellow"], segments=12, axis_g="X")

    mb.finalize(uv_scale=0.25)


# ==============================================================================
# Asset 5: bando_silo_tower.glb
# ==============================================================================

def build_bando_silo_tower(pal: dict[str, bpy.types.Material]):
    """
    38m tall weathered concrete chimney/cooling silo (base R=4.5m -> top R=3.5m),
    rusted steel tension bands, maintenance catwalk rings at 16m & 32m, vertical truss ladder cage.
    """
    mb = MeshBuilder("Bando_Silo_Tower")

    def silo_radius(y: float) -> float:
        t = max(0.0, min(1.0, (y - 2.0) / 35.0))
        return 4.5 - 1.0 * t

    # Ground concrete foundation plinth (Y = 0 .. 2.2m)
    mb.add_cylinder((0.0, 1.1, 0.0), 4.95, 4.55, 2.2, pal["concrete_dark"], segments=22, axis_g="Y", smooth=True)

    # Slip-formed concrete shaft rings (Y = 2.2 .. 36.2m) with weathered band contrast
    ring_heights = [2.2, 7.0, 12.0, 17.0, 22.0, 27.0, 32.0, 36.2]
    ring_mats = [
        pal["concrete_main"], pal["concrete_dark"], pal["concrete_main"],
        pal["concrete_light"], pal["concrete_main"], pal["concrete_dark"], pal["concrete_light"],
    ]
    for i in range(len(ring_heights) - 1):
        y0, y1 = ring_heights[i], ring_heights[i + 1]
        r0, r1 = silo_radius(y0), silo_radius(y1)
        mb.add_cylinder((0.0, 0.5 * (y0 + y1), 0.0), r0, r1, y1 - y0, ring_mats[i], segments=22, axis_g="Y", cap_ends=False, smooth=True)

    # Hollow top chimney crown (Y = 36.2 .. 38.0m) so top-down dives see a real open rim
    mb.add_hollow_tube(
        (0.0, 37.1, 0.0),
        r_inner_bottom=2.95, r_outer_bottom=3.68,
        r_inner_top=2.95, r_outer_top=3.78,
        height=1.8, mat=pal["concrete_dark"], segments=22, axis_g="Y", smooth=True,
    )
    # Dark interior cap deep inside top (at Y = 34.5m) so chimney isn't transparent looking down
    mb.add_cylinder((0.0, 34.4, 0.0), 3.05, 3.05, 0.3, pal["concrete_dark"], segments=16, axis_g="Y")

    # Rusted steel compression tension bands encircling the tower
    for by in (6.5, 11.5, 21.5, 26.5, 36.0):
        r = silo_radius(by)
        mb.add_hollow_tube(
            (0.0, by, 0.0),
            r_inner_bottom=r - 0.02, r_outer_bottom=r + 0.16,
            r_inner_top=r - 0.02, r_outer_top=r + 0.16,
            height=0.38, mat=pal["rust_steel"], segments=22, axis_g="Y", smooth=True,
        )

    # Elevated steel maintenance platform rings at 16m and 32m
    for py, overhang in ((16.0, 1.35), (32.0, 1.25)):
        r_wall = silo_radius(py)
        r_out = r_wall + overhang
        # Catwalk ring deck
        mb.add_hollow_tube(
            (0.0, py, 0.0),
            r_inner_bottom=r_wall - 0.08, r_outer_bottom=r_out,
            r_inner_top=r_wall - 0.08, r_outer_top=r_out,
            height=0.22, mat=pal["dark_steel"], segments=20, axis_g="Y", smooth=False,
        )
        # Safety handrail rings (mid + top)
        for ry in (py + 0.62, py + 1.15):
            mb.add_hollow_tube(
                (0.0, ry, 0.0),
                r_inner_bottom=r_out - 0.08, r_outer_bottom=r_out,
                r_inner_top=r_out - 0.08, r_outer_top=r_out,
                height=0.07, mat=pal["rust_steel"], segments=20, axis_g="Y", smooth=False,
            )
        # 10 diagonal brackets + handrail stanchions around the ring
        for k in range(10):
            ang = (2.0 * math.pi * k) / 10.0
            ca, sa = math.cos(ang), math.sin(ang)
            mb.add_beam(
                (r_wall * ca, py - 1.35, r_wall * sa),
                ((r_out - 0.12) * ca, py - 0.08, (r_out - 0.12) * sa),
                0.14, 0.14, pal["rust_steel"],
            )
            mb.add_beam(
                ((r_out - 0.05) * ca, py + 0.08, (r_out - 0.05) * sa),
                ((r_out - 0.05) * ca, py + 1.18, (r_out - 0.05) * sa),
                0.07, 0.07, pal["dark_steel"],
            )

    # Vertical steel truss ladder cage running up the -X face (Y = 0 .. 37.2m)
    cage_top_x = -silo_radius(37.2) - 0.45
    cage_bot_x = -silo_radius(0.5) - 0.45
    for dz in (-0.38, +0.38):
        mb.add_beam((cage_bot_x, 0.0, dz), (cage_top_x, 37.2, dz), 0.09, 0.09, pal["rust_steel"])
        mb.add_beam((cage_bot_x - 0.72, 2.5, dz), (cage_top_x - 0.72, 37.2, dz), 0.07, 0.07, pal["rust_steel"])
    # Horizontal rungs / cage hoops every 3.0m
    for hy in range(3, 38, 3):
        rx = -silo_radius(float(hy)) - 0.45
        mb.add_box_bounds(rx - 0.76, rx + 0.28, hy - 0.04, hy + 0.04, -0.44, -0.34, pal["dark_steel"])
        mb.add_box_bounds(rx - 0.76, rx + 0.28, hy - 0.04, hy + 0.04, +0.34, +0.44, pal["dark_steel"])
        mb.add_box_bounds(rx - 0.76, rx - 0.68, hy - 0.04, hy + 0.04, -0.44, +0.44, pal["dark_steel"])
        mb.add_box_bounds(rx - 0.04, rx + 0.04, hy - 0.04, hy + 0.04, -0.38, +0.38, pal["dark_steel"])

    # Ground utility hatch door at +Z base
    mb.add_box((0.0, 1.35, +4.75), (1.35, 2.3, 0.42), pal["dark_steel"], bevel=0.04)

    mb.finalize(uv_scale=0.2)


# ==============================================================================
# Asset 6: yard_container.glb
# ==============================================================================

def build_yard_container(pal: dict[str, bpy.types.Material]):
    """
    12.0m (Z: -6..+6) x 2.6m (X: -1.3..+1.3) x 2.9m (Y: 0..2.9) corrugated weathered steel
    shipping container with OPEN pass-through ends & swung-back cargo doors!
    """
    mb = MeshBuilder("Yard_Container")
    half_w = 1.30
    height = 2.90
    half_l = 6.00

    # Bottom heavy structural base frame & interior timber floor (Y = 0 .. 0.14m)
    mb.add_box_bounds(-half_w, +half_w, 0.0, 0.14, -half_l, +half_l, pal["wood_floor"])
    mb.add_box_bounds(-half_w, -half_w + 0.14, 0.0, 0.22, -half_l, +half_l, pal["container_rust"])
    mb.add_box_bounds(+half_w - 0.14, +half_w, 0.0, 0.22, -half_l, +half_l, pal["container_rust"])

    # Top structural side & end header rails (Y = 2.72 .. 2.90m)
    mb.add_box_bounds(-half_w, -half_w + 0.14, height - 0.18, height, -half_l, +half_l, pal["container_blue"])
    mb.add_box_bounds(+half_w - 0.14, +half_w, height - 0.18, height, -half_l, +half_l, pal["container_blue"])
    mb.add_box_bounds(-half_w, +half_w, height - 0.18, height, -half_l, -half_l + 0.16, pal["container_rust"])
    mb.add_box_bounds(-half_w, +half_w, height - 0.18, height, +half_l - 0.16, +half_l, pal["container_rust"])

    # 4 vertical ISO corner posts + 8 ISO corner casting blocks
    for sx in (-1.0, 1.0):
        for sz in (-1.0, 1.0):
            px = sx * (half_w - 0.08)
            pz = sz * (half_l - 0.08)
            mb.add_box((px, height * 0.5, pz), (0.16, height, 0.16), pal["container_rust"])
            mb.add_box((px, 0.11, pz), (0.20, 0.22, 0.20), pal["dark_steel"])
            mb.add_box((px, height - 0.11, pz), (0.20, 0.22, 0.20), pal["dark_steel"])

    # Corrugated side walls (visible both outside and inside as pilot flies through!)
    # Base steel skin + 14 bold full-depth corrugation ribs protruding inside & outside
    mb.add_box_bounds(-half_w + 0.04, -half_w + 0.09, 0.20, height - 0.16, -half_l + 0.16, +half_l - 0.16, pal["container_blue"])
    mb.add_box_bounds(+half_w - 0.09, +half_w - 0.04, 0.20, height - 0.16, -half_l + 0.16, +half_l - 0.16, pal["container_blue"])

    num_ribs = 14
    z_start = -half_l + 0.35
    z_span = (half_l - 0.35) * 2.0
    step = z_span / num_ribs
    for i in range(num_ribs):
        zc = z_start + (i + 0.5) * step
        rib_mat = pal["container_blue"] if i % 4 != 2 else pal["container_rust"]
        # Full-thickness rib (protrudes both outside & inside for clean corrugated silhouette)
        mb.add_box((-half_w + 0.065, height * 0.5, zc), (0.125, height - 0.38, step * 0.44), rib_mat)
        mb.add_box((+half_w - 0.065, height * 0.5, zc), (0.125, height - 0.38, step * 0.44), rib_mat)

    # Corrugated roof panel (Y = 2.74 .. 2.86m)
    mb.add_box_bounds(-half_w + 0.10, +half_w - 0.10, height - 0.14, height - 0.06, -half_l + 0.14, +half_l - 0.14, pal["container_blue"])
    for i in range(0, num_ribs, 2):
        zc = z_start + (i + 0.5) * step
        mb.add_box((0.0, height - 0.03, zc), (2.34, 0.06, step * 0.46), pal["container_rust"])

    # Open cargo doors folded 270 deg flat back against the outer side walls (leaves ends 100% open!)
    for sz in (-1.0, 1.0):
        door_z = sz * (half_l - 0.68)
        for sx in (-1.0, 1.0):
            dx = sx * (half_w + 0.05)
            mb.add_box((dx, height * 0.5, door_z), (0.06, height - 0.34, 1.15), pal["container_blue"])
            # Locking rod bars
            mb.add_box((dx + sx * 0.04, height * 0.5, door_z - sz * 0.25), (0.03, height - 0.45, 0.035), pal["dark_steel"])

    mb.finalize(uv_scale=0.5)


# ==============================================================================
# Asset 7: yard_pipe_tunnel.glb
# ==============================================================================

def build_yard_pipe_tunnel(pal: dict[str, bpy.types.Material]):
    """
    10.0m long concrete industrial drainage culvert / pipe tunnel (inner diameter 4.2m)
    resting on 3 heavy concrete cradles. Pass-through axis along Z (-5..+5).
    """
    mb = MeshBuilder("Yard_Pipe_Tunnel")
    r_in = 2.10       # Inner diameter = 4.20m
    r_out = 2.42      # 0.32m precast reinforced concrete wall
    cy = 2.45         # Inner floor at Y=0.35m, inner roof at Y=4.55m

    # 2 joined precast concrete culvert sections (5.0m each = 10.0m total)
    section_mats = [pal["concrete_main"], pal["concrete_light"]]
    for i in range(2):
        zc = -2.50 + i * 5.00
        mb.add_hollow_tube(
            (0.0, cy, zc),
            r_inner_bottom=r_in, r_outer_bottom=r_out,
            r_inner_top=r_in, r_outer_top=r_out,
            height=4.98, mat=section_mats[i], segments=20, axis_g="Z", smooth=True,
        )

    # Bell-and-spigot joint reinforcement collars between segments + end rims
    for jz in (-4.88, 0.0, +4.88):
        mb.add_hollow_tube(
            (0.0, cy, jz),
            r_inner_bottom=r_out - 0.02, r_outer_bottom=r_out + 0.14,
            r_inner_top=r_out - 0.02, r_outer_top=r_out + 0.14,
            height=0.28, mat=pal["concrete_dark"], segments=20, axis_g="Z", smooth=True,
        )

    # 3 heavy concrete saddle cradles resting flush on ground Y = 0 (strictly outside pipe inner bore r_in=2.10m!)
    # Pipe center at Y=2.45, r_out=2.42 -> at Y=0.45 x_out=1.36m, at Y=1.25 x_out=2.10m, at Y=1.90 x_out=2.36m
    for cz in (-3.6, 0.0, +3.6):
        # Ground footing pad beneath pipe belly (Y = 0.0 .. 0.14m, strictly below inner floor Y=0.35m)
        mb.add_box_bounds(-2.75, +2.75, 0.0, 0.14, cz - 0.42, cz + 0.42, pal["concrete_dark"])
        # Stepped saddle cheeks hugging the exterior cylinder without ever intruding into r_in=2.10m
        for sx in (-1.0, 1.0):
            mb.add_box_bounds(
                min(sx * 1.45, sx * 2.72), max(sx * 1.45, sx * 2.72),
                0.14, 0.50, cz - 0.40, cz + 0.40,
                pal["concrete_dark"],
            )
            mb.add_box_bounds(
                min(sx * 2.15, sx * 2.70), max(sx * 2.15, sx * 2.70),
                0.50, 1.25, cz - 0.36, cz + 0.36,
                pal["concrete_dark"],
            )
            mb.add_box_bounds(
                min(sx * 2.40, sx * 2.70), max(sx * 2.40, sx * 2.70),
                1.25, 1.92, cz - 0.32, cz + 0.32,
                pal["concrete_main"],
            )
        # Rusted steel tie-down band over the pipe at each cradle
        mb.add_hollow_tube(
            (0.0, cy, cz),
            r_inner_bottom=r_out + 0.12, r_outer_bottom=r_out + 0.18,
            r_inner_top=r_out + 0.12, r_outer_top=r_out + 0.18,
            height=0.14, mat=pal["rust_steel"], segments=20, axis_g="Z", smooth=True,
        )

    mb.finalize(uv_scale=0.35)


# ==============================================================================
# Asset 8: launchpad.glb
# ==============================================================================

def build_launchpad(pal: dict[str, bpy.types.Material]):
    """
    4.0m x 4.0m x 0.25m concrete helipad slab with dark asphalt top, crisp white H & border,
    and BMW M tricolor edge accent strip (#0066b1, #1c69d4, #e22718). Top flush at Y = 0.25m!
    """
    mb = MeshBuilder("Launchpad")

    # Beveled concrete base slab (4.0m x 4.0m, Y = 0.0 .. 0.21m)
    mb.add_box_bounds(-2.0, +2.0, 0.0, 0.21, -2.0, +2.0, pal["concrete_main"], bevel=0.04)
    # Recessed dark asphalt pad top deck (3.70m x 3.70m, Y = 0.20 .. 0.25m)
    mb.add_box_bounds(-1.85, +1.85, 0.20, 0.25, -1.85, +1.85, pal["asphalt"], bevel=0.015)

    # Crisp white helipad framing border (flush just above asphalt at Y = 0.250 .. 0.254m)
    y0, y1 = 0.250, 0.254
    border_r = 1.62
    bw = 0.09
    mb.add_box_bounds(-border_r, +border_r, y0, y1, -border_r, -border_r + bw, pal["paint_white"])
    mb.add_box_bounds(-border_r, +border_r, y0, y1, +border_r - bw, +border_r, pal["paint_white"])
    mb.add_box_bounds(-border_r, -border_r + bw, y0, y1, -border_r + bw, +border_r - bw, pal["paint_white"])
    mb.add_box_bounds(+border_r - bw, +border_r, y0, y1, -border_r + bw, +border_r - bw, pal["paint_white"])

    # Centered crisp white 'H' helipad emblem
    mb.add_box_bounds(-0.56, -0.36, y0, y1, -0.78, +0.78, pal["paint_white"])  # Left vertical bar
    mb.add_box_bounds(+0.36, +0.56, y0, y1, -0.78, +0.78, pal["paint_white"])  # Right vertical bar
    mb.add_box_bounds(-0.36, +0.36, y0, y1, -0.10, +0.10, pal["paint_white"])  # Crossbar

    # Forward (-Z) launch direction chevron arrow
    mb.add_beam((-0.34, 0.252, -1.06), (0.0, 0.252, -1.36), 0.08, 0.005, pal["paint_white"])
    mb.add_beam((+0.34, 0.252, -1.06), (0.0, 0.252, -1.36), 0.08, 0.005, pal["paint_white"])

    # BMW M tricolor motorsport accent strip (#0066b1, #1c69d4, #e22718)
    # Along front (-Z) & rear (+Z) chamfered edges + inlaid top accent bar near front edge
    m_stripes = [
        (-1.45, -0.50, pal["m_light_blue"]),
        (-0.50, +0.48, pal["m_dark_blue"]),
        (+0.48, +1.45, pal["m_red"]),
    ]
    for x0, x1, smat in m_stripes:
        # Front edge face (-Z) & top edge accent
        mb.add_box_bounds(x0, x1, 0.14, 0.23, -2.01, -1.95, smat)
        mb.add_box_bounds(x0, x1, 0.250, 0.254, -1.82, -1.70, smat)
        # Rear edge face (+Z) & top edge accent
        mb.add_box_bounds(x0, x1, 0.14, 0.23, +1.95, +2.01, smat)
        mb.add_box_bounds(x0, x1, 0.250, 0.254, +1.70, +1.82, smat)

    # 4 low-profile corner LED beacon pucks
    for sx in (-1.78, +1.78):
        for sz in (-1.78, +1.78):
            mb.add_cylinder((sx, 0.258, sz), 0.075, 0.065, 0.018, pal["alu_dark"], segments=12, axis_g="Y")
            mb.add_cylinder((sx, 0.268, sz), 0.048, 0.048, 0.008, pal["pad_led"], segments=12, axis_g="Y")

    mb.finalize(uv_scale=0.5)


# ==============================================================================
# Asset 9: race_gate.glb
# ==============================================================================

def add_truss_segment(
    mb: MeshBuilder,
    p0: tuple[float, float, float],
    p1: tuple[float, float, float],
    normal_out: tuple[float, float, float],
    truss_w: float,
    truss_d: float,
    bays: int,
    mat: bpy.types.Material,
):
    """Build a crisp 3D 4-chord aluminum box truss between p0 and p1 (offset outward by normal_out)."""
    a = Vector(p0)
    b = Vector(p1)
    n = Vector(normal_out).normalized()
    z_vec = Vector((0.0, 0.0, 1.0))
    hd = truss_d * 0.5
    chord_r = 0.042
    web_r = 0.026

    # 4 longitudinal chords (2 inner, 2 outer, front & back in Z)
    c_offsets = [
        z_vec * (-hd),
        z_vec * (+hd),
        n * truss_w + z_vec * (-hd),
        n * truss_w + z_vec * (+hd),
    ]
    for off in c_offsets:
        mb.add_beam(tuple(a + off), tuple(b + off), chord_r, chord_r, mat)

    # Diagonal & transverse lattice bracing (clean low-poly motorsport truss)
    for i in range(bays):
        t0 = i / bays
        t1 = (i + 1) / bays
        q0 = a.lerp(b, t0)
        q1 = a.lerp(b, t1)
        # Front & back face zig-zag diagonals
        for sz in (-hd, +hd):
            zv = z_vec * sz
            if i % 2 == 0:
                mb.add_beam(tuple(q0 + zv), tuple(q1 + n * truss_w + zv), web_r, web_r, mat)
            else:
                mb.add_beam(tuple(q0 + n * truss_w + zv), tuple(q1 + zv), web_r, web_r, mat)
        # Transverse tie rung at every second station
        if i > 0 and i % 2 == 0:
            mb.add_beam(tuple(q0 - z_vec * hd), tuple(q0 + z_vec * hd), web_r, web_r, mat)
            mb.add_beam(tuple(q0 + n * truss_w - z_vec * hd), tuple(q0 + n * truss_w + z_vec * hd), web_r, web_r, mat)


def build_race_gate(pal: dict[str, bpy.types.Material]):
    """
    FPV carbon/aluminum truss race gate centered at (0, 0, 0), facing -Z.
    Inner clear opening = 4.70m wide (X: -2.35..+2.35) x 3.70m tall (Y: -1.85..+1.85)
    (> 4.6m x 3.6m required to clear StandardGateHalfWidth=2.25m, HalfHeight=1.75m!).
    Inner continuous LED tube strip uses exact material 'GateLedMaterial'.
    """
    mb = MeshBuilder("Race_Gate")
    clear_hx = 2.35   # 4.70m inner clear width
    clear_hy = 1.85   # 3.70m inner clear height
    led_t = 0.08
    frame_hx = clear_hx + led_t   # 2.43m
    frame_hy = clear_hy + led_t   # 1.93m
    truss_w = 0.34
    truss_d = 0.32

    # 4 box-truss sides (crisp lattice, iGPU-friendly for 13+ instanced gates)
    add_truss_segment(mb, (-frame_hx, -frame_hy, 0.0), (-frame_hx, +frame_hy, 0.0), (-1, 0, 0), truss_w, truss_d, 4, pal["gate_truss"])
    add_truss_segment(mb, (+frame_hx, -frame_hy, 0.0), (+frame_hx, +frame_hy, 0.0), (+1, 0, 0), truss_w, truss_d, 4, pal["gate_truss"])
    add_truss_segment(mb, (-frame_hx, +frame_hy, 0.0), (+frame_hx, +frame_hy, 0.0), (0, +1, 0), truss_w, truss_d, 5, pal["gate_truss"])
    add_truss_segment(mb, (-frame_hx, -frame_hy, 0.0), (+frame_hx, -frame_hy, 0.0), (0, -1, 0), truss_w, truss_d, 5, pal["gate_truss"])

    # 4 reinforced corner gusset blocks + motorsport anodized corner accents
    for sx in (-1.0, 1.0):
        for sy in (-1.0, 1.0):
            cx = sx * (frame_hx + truss_w * 0.5)
            cy = sy * (frame_hy + truss_w * 0.5)
            mb.add_box((cx, cy, 0.0), (truss_w + 0.06, truss_w + 0.06, truss_d + 0.06), pal["gate_truss"])
            accent = pal["alu_blue"] if sy > 0 else pal["alu_red"]
            mb.add_box((cx, cy, 0.0), (truss_w * 0.65, truss_w * 0.65, truss_d + 0.09), accent)

    # Compact T-stabilizer feet at bottom corners (sleek enough for both grounded & floating gates)
    for sx in (-1.0, 1.0):
        fx = sx * (frame_hx + truss_w * 0.5)
        mb.add_box((fx, -(frame_hy + truss_w + 0.05), 0.0), (0.42, 0.10, 0.96), pal["alu_dark"])

    # Continuous inner LED diffuser tube strip using EXACT material 'GateLedMaterial'
    # Innermost faces sit at exactly X = +/-2.35m, Y = +/-1.85m!
    led_d = 0.24
    mb.add_box_bounds(-frame_hx, -clear_hx, -clear_hy, +clear_hy, -led_d * 0.5, +led_d * 0.5, pal["gate_led"])  # Left
    mb.add_box_bounds(+clear_hx, +frame_hx, -clear_hy, +clear_hy, -led_d * 0.5, +led_d * 0.5, pal["gate_led"])  # Right
    mb.add_box_bounds(-frame_hx, +frame_hx, +clear_hy, +frame_hy, -led_d * 0.5, +led_d * 0.5, pal["gate_led"])  # Top
    mb.add_box_bounds(-frame_hx, +frame_hx, -frame_hy, -clear_hy, -led_d * 0.5, +led_d * 0.5, pal["gate_led"])  # Bottom

    mb.finalize(uv_scale=0.5)


# ==============================================================================
# Asset 10: start_finish_arch.glb
# ==============================================================================

def build_start_finish_arch(pal: dict[str, bpy.types.Material]):
    """
    Monumental motorsport FPV Start/Finish truss arch centered at (0, 0, 0) (World Y=2.5m at Gate 0).
    Inner clear opening = 6.30m wide (X: -3.15..+3.15) x 4.85m tall (Y: -2.50..+2.35)
    (> 6.2m x 4.6m required to clear StartFinishHalfWidth=3.0m, HalfHeight=2.25m!).
    Grounded cleanly at Y_local = -2.50m (World Y=0). Dedicated 'GateLedMaterial' inner arch strip!
    """
    mb = MeshBuilder("Start_Finish_Arch")
    clear_hx = 3.15     # 6.30m clear width
    clear_top_y = 2.35  # 4.85m clear height from Y=-2.50 to Y=+2.35
    ground_y = -2.50
    led_t = 0.10
    pillar_in_x = clear_hx + led_t   # 3.25m
    pillar_w = 0.62
    pillar_d = 0.62
    header_bot_y = clear_top_y + led_t  # 2.45m
    header_h = 1.15                     # Top of arch at Y = +3.60m (6.10m above ground!)

    # Heavy left & right vertical box-truss gantry towers
    add_truss_segment(mb, (-pillar_in_x, ground_y + 0.25, 0.0), (-pillar_in_x, header_bot_y, 0.0), (-1, 0, 0), pillar_w, pillar_d, 6, pal["gate_truss"])
    add_truss_segment(mb, (+pillar_in_x, ground_y + 0.25, 0.0), (+pillar_in_x, header_bot_y, 0.0), (+1, 0, 0), pillar_w, pillar_d, 6, pal["gate_truss"])

    # Heavy steel/concrete ground ballast bases (flush at Y = -2.50m, strictly outside clear opening |X| >= 3.18m)
    for sx in (-1.0, 1.0):
        bx = sx * (pillar_in_x + pillar_w * 0.5 + 0.14)
        mb.add_box((bx, ground_y + 0.14, 0.0), (1.00, 0.28, 1.75), pal["concrete_dark"], bevel=0.03)
        mb.add_box((sx * (pillar_in_x + pillar_w * 0.5 + 0.04), ground_y + 0.30, 0.0), (0.74, 0.08, 0.95), pal["alu_dark"], bevel=0.015)

    # Overhead gantry truss beam spanning full width
    outer_hx = pillar_in_x + pillar_w
    add_truss_segment(mb, (-outer_hx, header_bot_y, 0.0), (+outer_hx, header_bot_y, 0.0), (0, +1, 0), header_h, pillar_d, 8, pal["gate_truss"])

    # Front & rear motorsport overhead banner fascia panels
    banner_y0 = header_bot_y + 0.12
    banner_y1 = header_bot_y + header_h - 0.12
    for sz in (-1.0, 1.0):
        bz = sz * (pillar_d * 0.5 + 0.05)
        mb.add_box((0.0, 0.5 * (banner_y0 + banner_y1), bz), (outer_hx * 2.0 + 0.12, banner_y1 - banner_y0, 0.08), pal["gate_banner"], bevel=0.015)
        # BMW M tricolor slash stripes on left & right of banner fascia
        stripe_z = bz + sz * 0.045
        for side in (-1.0, 1.0):
            base_x = side * 2.55
            mb.add_box((base_x - 0.28, 0.5 * (banner_y0 + banner_y1), stripe_z), (0.20, 0.78, 0.015), pal["m_light_blue"], rot_g_deg=(0.0, 0.0, -18.0))
            mb.add_box((base_x, 0.5 * (banner_y0 + banner_y1), stripe_z), (0.20, 0.78, 0.015), pal["m_dark_blue"], rot_g_deg=(0.0, 0.0, -18.0))
            mb.add_box((base_x + 0.28, 0.5 * (banner_y0 + banner_y1), stripe_z), (0.20, 0.78, 0.015), pal["m_red"], rot_g_deg=(0.0, 0.0, -18.0))
        # Subtle motorsport checkered start/finish blocks across banner center
        for col in range(-5, 6):
            for row in range(2):
                if (col + row) % 2 == 0:
                    mb.add_box((col * 0.24, banner_y0 + 0.22 + row * 0.22, stripe_z), (0.22, 0.20, 0.015), pal["paint_white"])

    # Corner gantry shoulder caps
    for sx in (-1.0, 1.0):
        cx = sx * (pillar_in_x + pillar_w * 0.5)
        mb.add_box((cx, header_bot_y + header_h * 0.5, 0.0), (pillar_w + 0.14, header_h + 0.12, pillar_d + 0.14), pal["gate_truss"], bevel=0.03)

    # Continuous inner LED arch tube strip using EXACT material 'GateLedMaterial'
    # Innermost edges strictly at |X| = 3.15m (6.30m wide) and Y = +2.35m (4.85m clear height!)
    led_d = 0.34
    mb.add_box_bounds(-pillar_in_x, -clear_hx, ground_y + 0.28, header_bot_y, -led_d * 0.5, +led_d * 0.5, pal["gate_led"])  # Left
    mb.add_box_bounds(+clear_hx, +pillar_in_x, ground_y + 0.28, header_bot_y, -led_d * 0.5, +led_d * 0.5, pal["gate_led"])  # Right
    mb.add_box_bounds(-pillar_in_x, +pillar_in_x, clear_top_y, header_bot_y, -led_d * 0.5, +led_d * 0.5, pal["gate_led"])  # Top
    # Top crown eyebrow LED strip for dramatic silhouette visibility from across the yard
    mb.add_box_bounds(-outer_hx + 0.2, +outer_hx - 0.2, header_bot_y + header_h + 0.02, header_bot_y + header_h + 0.11, -0.14, +0.14, pal["gate_led"])

    mb.finalize(uv_scale=0.5)


# ==============================================================================
# Export + Binary GLB Inspection & Bando Hall Clearance Verification
# ==============================================================================

def export_glb(filepath: str):
    os.makedirs(os.path.dirname(filepath), exist_ok=True)
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.gltf(
        filepath=filepath,
        export_format="GLB",
        export_yup=True,
        export_apply=True,
        export_texcoords=True,
        export_normals=True,
        export_materials="EXPORT",
        use_selection=True,
        export_animations=False,
    )


def inspect_glb(filepath: str) -> dict:
    """Parse exported GLB JSON chunk directly to verify exact Godot/glTF nodes, tris, bounds & materials."""
    with open(filepath, "rb") as f:
        data = f.read()
    magic, version, length = struct.unpack_from("<III", data, 0)
    assert magic == 0x46546C67, f"Invalid GLB magic in {filepath}"
    chunk_len, chunk_type = struct.unpack_from("<II", data, 12)
    assert chunk_type == 0x4E4F534A, f"First GLB chunk not JSON in {filepath}"
    gltf = json.loads(data[20 : 20 + chunk_len].decode("utf-8"))

    accessors = gltf.get("accessors", [])
    meshes = gltf.get("meshes", [])
    nodes = gltf.get("nodes", [])
    materials = [m.get("name", "") for m in gltf.get("materials", [])]

    total_tris = 0
    gmin = [float("inf")] * 3
    gmax = [float("-inf")] * 3
    node_info = []

    for node in nodes:
        t = node.get("translation", [0.0, 0.0, 0.0])
        node_info.append((node.get("name", ""), [round(v, 4) for v in t]))
        if "mesh" in node:
            mesh = meshes[node["mesh"]]
            for prim in mesh.get("primitives", []):
                if "indices" in prim:
                    total_tris += accessors[prim["indices"]]["count"] // 3
                pos_idx = prim.get("attributes", {}).get("POSITION")
                if pos_idx is not None:
                    acc = accessors[pos_idx]
                    pmin = acc.get("min")
                    pmax = acc.get("max")
                    if pmin and pmax:
                        for ax in range(3):
                            gmin[ax] = min(gmin[ax], pmin[ax] + t[ax])
                            gmax[ax] = max(gmax[ax], pmax[ax] + t[ax])

    size = [round(gmax[i] - gmin[i], 3) for i in range(3)]
    return {
        "file": os.path.basename(filepath),
        "bytes": os.path.getsize(filepath),
        "tris": total_tris,
        "min": [round(v, 3) for v in gmin],
        "max": [round(v, 3) for v in gmax],
        "size": size,
        "nodes": node_info,
        "materials": materials,
    }


def verify_mesh_box_clear(obj_name: str, bx0: float, bx1: float, by0: float, by1: float, bz0: float, bz1: float) -> str | None:
    """Verify no triangle of Blender object `obj_name` intrudes into Godot AABB [bx0..bx1, by0..by1, bz0..bz1]."""
    obj = bpy.data.objects.get(obj_name)
    assert obj is not None
    mesh = obj.data
    mesh.calc_loop_triangles()
    for tri in mesh.loop_triangles:
        gpts = [(mesh.vertices[vi].co.x, mesh.vertices[vi].co.z, -mesh.vertices[vi].co.y) for vi in tri.vertices]
        tx0, tx1 = min(p[0] for p in gpts), max(p[0] for p in gpts)
        ty0, ty1 = min(p[1] for p in gpts), max(p[1] for p in gpts)
        tz0, tz1 = min(p[2] for p in gpts), max(p[2] for p in gpts)
        if tx1 > bx0 and tx0 < bx1 and ty1 > by0 and ty0 < by1 and tz1 > bz0 and tz0 < bz1:
            return (
                f"INTRUSION [{obj_name}]: clear zone ({bx0:.2f}..{bx1:.2f}, {by0:.2f}..{by1:.2f}, {bz0:.2f}..{bz1:.2f}) "
                f"hit tri ({tx0:.2f}..{tx1:.2f}, {ty0:.2f}..{ty1:.2f}, {tz0:.2f}..{tz1:.2f})"
            )
    return None


def verify_bando_hall_clearance() -> list[str]:
    """
    Test all BandoCourseData.cs gates and flight corridors intersecting the Factory Hall
    against every triangle of the generated Bando_Factory_Hall mesh!
    Returns list of any violations (empty = 100% PASS).
    """
    obj = bpy.data.objects.get("Bando_Factory_Hall")
    assert obj is not None
    mesh = obj.data
    mesh.calc_loop_triangles()

    # Convert all triangle AABBs into Godot local coordinates (bx, bz, -by)
    tri_boxes = []
    for tri in mesh.loop_triangles:
        pts = [mesh.vertices[vi].co for vi in tri.vertices]
        gpts = [(p.x, p.z, -p.y) for p in pts]
        tri_boxes.append((
            min(p[0] for p in gpts), max(p[0] for p in gpts),
            min(p[1] for p in gpts), max(p[1] for p in gpts),
            min(p[2] for p in gpts), max(p[2] for p in gpts),
        ))

    def check_box_clear(label: str, bx0, bx1, by0, by1, bz0, bz1) -> str | None:
        for tx0, tx1, ty0, ty1, tz0, tz1 in tri_boxes:
            if tx1 > bx0 and tx0 < bx1 and ty1 > by0 and ty0 < by1 and tz1 > bz0 and tz0 < bz1:
                return (
                    f"COLLISION [{label}]: probe ({bx0:.1f}..{bx1:.1f}, {by0:.1f}..{by1:.1f}, {bz0:.1f}..{bz1:.1f}) "
                    f"hit mesh tri ({tx0:.2f}..{tx1:.2f}, {ty0:.2f}..{ty1:.2f}, {tz0:.2f}..{tz1:.2f})"
                )
        return None

    # Hall local = World - (0, 0, -45)
    # Gate 2: (0, 3.2, +17.5), Gate 3: (-4, 5.2, -2.0), Gate 4: (12, 8.2, -11.0), Gate 5: (30, 8.2, 0.0)
    probes = [
        ("Gate 2 South Portal", -2.5, +2.5, 1.3, 5.1, +16.2, +18.8),
        ("Gate 3 Interior", -6.5, -1.5, 3.3, 7.1, -3.5, -0.5),
        ("Gate 4 Upper NE", +10.5, +13.5, 6.3, 10.1, -13.5, -8.5),
        ("Gate 5 East 2F Portal", +28.5, +31.5, 6.3, 10.1, -2.5, +2.5),
        ("Skylight Dive Shaft (16x12m)", -8.0, +8.0, 1.0, 20.0, -8.5, +3.5),
    ]

    # Sample flight path corridors between consecutive gates (2.0m clearance radius around centerline)
    waypoints = [
        ("1->2", (0.0, 3.0, +37.0), (0.0, 3.2, +17.5)),
        ("2->3", (0.0, 3.2, +17.5), (-4.0, 5.2, -2.0)),
        ("3->4", (-4.0, 5.2, -2.0), (+12.0, 8.2, -11.0)),
        ("4->5", (+12.0, 8.2, -11.0), (+30.0, 8.2, 0.0)),
        ("5->6", (+30.0, 8.2, 0.0), (+51.0, 10.5, +3.0)),
    ]
    for seg_name, p0, p1 in waypoints:
        for i in range(11):
            t = i / 10.0
            px = p0[0] + (p1[0] - p0[0]) * t
            py = p0[1] + (p1[1] - p0[1]) * t
            pz = p0[2] + (p1[2] - p0[2]) * t
            r = 2.0
            probes.append((f"Path {seg_name} t={t:.1f}", px - r, px + r, py - r, py + r, pz - r, pz + r))

    violations = []
    for label, x0, x1, y0, y1, z0, z1 in probes:
        err = check_box_clear(label, x0, x1, y0, y1, z0, z1)
        if err:
            violations.append(err)
    return violations


# ==============================================================================
# Main Pipeline Runner
# ==============================================================================

ASSETS = [
    ("drone_freestyle_5in.glb", build_drone_freestyle_5in),
    ("drone_race_5in.glb", build_drone_race_5in),
    ("drone_cinewhoop_35in.glb", build_drone_cinewhoop_35in),
    ("bando_factory_hall.glb", build_bando_factory_hall),
    ("bando_silo_tower.glb", build_bando_silo_tower),
    ("yard_container.glb", build_yard_container),
    ("yard_pipe_tunnel.glb", build_yard_pipe_tunnel),
    ("launchpad.glb", build_launchpad),
    ("race_gate.glb", build_race_gate),
    ("start_finish_arch.glb", build_start_finish_arch),
]


def main():
    os.makedirs(OUTPUT_DIR, exist_ok=True)
    results = []
    errors = []

    print("=" * 88)
    print("HOLY FPV — Blender 5.3 Asset Pipeline")
    print(f"Output directory: {OUTPUT_DIR}")
    print("=" * 88)

    for filename, builder_fn in ASSETS:
        clear_scene()
        pal = create_palette()
        builder_fn(pal)

        if filename == "bando_factory_hall.glb":
            violations = verify_bando_hall_clearance()
            if violations:
                for v in violations:
                    print(f"  [ERROR] {v}")
                errors.extend(violations)
            else:
                print("  [PASS] bando_factory_hall.glb: 100% unobstructed across Gates 2-5, Skylight & Flight Path!")
        elif filename == "yard_container.glb":
            err = verify_mesh_box_clear("Yard_Container", -1.10, +1.10, 0.20, 2.68, -6.5, +6.5)
            if err:
                errors.append(err)
            else:
                print("  [PASS] yard_container.glb: open pass-through interior (2.20m x 2.48m x 12m) verified!")
        elif filename == "yard_pipe_tunnel.glb":
            # Verify EVERY vertex of Yard_Pipe_Tunnel lies strictly outside inner circular bore r >= 2.09m (4.18m+ bore)
            obj = bpy.data.objects.get("Yard_Pipe_Tunnel")
            min_r = min(math.hypot(v.co.x, v.co.z - 2.45) for v in obj.data.vertices)
            if min_r < 2.08:
                errors.append(f"Yard_Pipe_Tunnel: vertex intrudes into 4.2m bore (min_r={min_r:.3f}m < 2.08m)")
            else:
                print(f"  [PASS] yard_pipe_tunnel.glb: 4.20m inner circular bore 100% unobstructed (min_r={min_r:.3f}m)!")
        elif filename == "race_gate.glb":
            err = verify_mesh_box_clear("Race_Gate", -2.30, +2.30, -1.80, +1.80, -2.0, +2.0)
            if err:
                errors.append(err)
            else:
                print("  [PASS] race_gate.glb: inner clear opening >= 4.60m x 3.60m verified!")
        elif filename == "start_finish_arch.glb":
            err = verify_mesh_box_clear("Start_Finish_Arch", -3.10, +3.10, -2.30, +2.30, -2.0, +2.0)
            if err:
                errors.append(err)
            else:
                print("  [PASS] start_finish_arch.glb: inner clear opening >= 6.20m x 4.60m verified!")

        out_path = os.path.join(OUTPUT_DIR, filename)
        export_glb(out_path)
        info = inspect_glb(out_path)
        results.append(info)

        # Contract assertions
        if filename.startswith("drone_"):
            node_names = {n for n, _ in info["nodes"]}
            required_props = {"Prop_FL", "Prop_FR", "Prop_RL", "Prop_RR"}
            missing = required_props - node_names
            if missing:
                errors.append(f"{filename}: missing prop nodes {missing}")
        if filename in ("race_gate.glb", "start_finish_arch.glb"):
            if "GateLedMaterial" not in info["materials"]:
                errors.append(f"{filename}: missing GateLedMaterial")

        print(
            f"[EXPORTED] {info['file']:<26} | {info['bytes']:>7} B | {info['tris']:>5} tris | "
            f"size(m)=({info['size'][0]:>5.2f} x {info['size'][1]:>5.2f} x {info['size'][2]:>5.2f}) | "
            f"nodes={[n for n, _ in info['nodes']]}"
        )
        if filename.startswith("drone_"):
            for n, pos in info["nodes"]:
                if n.startswith("Prop_"):
                    print(f"           -> {n}: glTF pos = {pos}")
        if filename in ("race_gate.glb", "start_finish_arch.glb"):
            print(f"           -> materials = {info['materials']}")

    print("=" * 88)
    total_unique_tris = sum(r["tris"] for r in results)
    # Estimate full Bando map total (1 hall + 1 silo + 6 containers + 2 pipes + 1 pad + 13 gates + 1 arch + 1 drone)
    by_name = {r["file"]: r["tris"] for r in results}
    map_est_tris = (
        by_name["bando_factory_hall.glb"]
        + by_name["bando_silo_tower.glb"]
        + 6 * by_name["yard_container.glb"]
        + 2 * by_name["yard_pipe_tunnel.glb"]
        + by_name["launchpad.glb"]
        + 13 * by_name["race_gate.glb"]
        + by_name["start_finish_arch.glb"]
        + max(by_name["drone_freestyle_5in.glb"], by_name["drone_race_5in.glb"], by_name["drone_cinewhoop_35in.glb"])
    )
    print(f"Total unique asset triangles (all 10 GLBs): {total_unique_tris:,}")
    print(f"Estimated full Bando map instanced triangles: {map_est_tris:,} (budget < 50,000)")
    print("=" * 88)

    if map_est_tris >= 50000:
        errors.append(f"Full map estimated tris {map_est_tris} exceeds 50,000 iGPU budget!")

    if errors:
        print("PIPELINE ERRORS:")
        for e in errors:
            print("  -", e)
        sys.exit(1)

    print("ALL 10 GLB ASSETS BUILT AND VERIFIED SUCCESSFULLY.")


if __name__ == "__main__":
    main()
