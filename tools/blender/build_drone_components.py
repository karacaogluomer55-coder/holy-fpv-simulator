"""
HOLY FPV v4.0.0 — Modular Drone Component 3D Asset Generator (Blender 5.3).

Generates all 23 individual modular FPV hardware component .glb files into:
  godot/Assets/Models/DroneParts/

Coordinate system:
  Godot right-handed Y-up (-Z forward, +Y up, +X right).
  With Blender glTF export_yup=True: Godot (gx, gy, gz) -> Blender (gx, -gz, gy).

Usage (strictly headless / background — never opens a GUI window):
  "C:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python tools/blender/build_drone_components.py
"""

import json
import math
import os
import struct
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector


SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
REPO_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
OUTPUT_DIR = os.path.join(REPO_ROOT, "godot", "Assets", "Models", "DroneParts")


# ==============================================================================
# Coordinate & Color Helpers
# ==============================================================================

def g2b(x: float, y: float, z: float) -> Vector:
    """Convert Godot (X right, Y up, Z back/-Z forward) to Blender (X, Y, Z)."""
    return Vector((x, -z, y))


def g2b_size(sx: float, sy: float, sz: float) -> tuple[float, float, float]:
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
    bsdf.inputs["Base Color"].default_value = hex_rgba(color_hex, 1.0)
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    if "Coat Weight" in bsdf.inputs:
        bsdf.inputs["Coat Weight"].default_value = coat_weight
    if "Coat Roughness" in bsdf.inputs:
        bsdf.inputs["Coat Roughness"].default_value = coat_roughness
    if emission_hex is not None and emission_strength > 0.0:
        if "Emission Color" in bsdf.inputs:
            bsdf.inputs["Emission Color"].default_value = hex_rgba(emission_hex, 1.0)
        if "Emission Strength" in bsdf.inputs:
            bsdf.inputs["Emission Strength"].default_value = emission_strength
    return mat


def create_palette() -> dict[str, bpy.types.Material]:
    return {
        # Carbon & Frame hardware
        "carbon": make_material("Carbon3K", "#1b1e23", metallic=0.20, roughness=0.32, coat_weight=0.30, coat_roughness=0.16),
        "carbon_matte": make_material("CarbonMatte", "#15171c", metallic=0.12, roughness=0.46),
        "foam_pad": make_material("BatteryFoamPad", "#111317", metallic=0.0, roughness=0.88),
        "tpu_dark": make_material("TpuGraphite", "#20242a", metallic=0.0, roughness=0.62),
        "tpu_red": make_material("TpuMotorsportRed", "#c9251c", metallic=0.0, roughness=0.52),
        "tpu_blue": make_material("TpuMotorsportBlue", "#1762c4", metallic=0.0, roughness=0.52),
        "tpu_cyan": make_material("TpuCineCyan", "#1194b4", metallic=0.0, roughness=0.54),
        # CNC Metals
        "alu_dark": make_material("CncGunmetal", "#2c3139", metallic=0.88, roughness=0.26),
        "alu_silver": make_material("CncSilver", "#bfc5cd", metallic=0.94, roughness=0.20),
        "alu_blue": make_material("AnodizedBlue", "#0066b1", metallic=0.88, roughness=0.22),
        "alu_red": make_material("AnodizedRed", "#e22718", metallic=0.88, roughness=0.22),
        "alu_cyan": make_material("AnodizedCyan", "#00b4d8", metallic=0.84, roughness=0.22),
        "alu_gold": make_material("AnodizedGold", "#d4a024", metallic=0.90, roughness=0.24),
        "brass": make_material("BrassSma", "#d4a83c", metallic=0.94, roughness=0.22),
        "titanium": make_material("TitaniumShaft", "#c2c8d0", metallic=0.96, roughness=0.16),
        "copper": make_material("CopperWinding", "#cc6228", metallic=0.94, roughness=0.26),
        # Electronics / PCBs
        "pcb_black": make_material("PcbMatteBlack", "#12151a", metallic=0.08, roughness=0.40, coat_weight=0.20),
        "pcb_blue": make_material("PcbRaceBlue", "#0d356b", metallic=0.08, roughness=0.38, coat_weight=0.22),
        "pcb_red": make_material("PcbCrimson", "#7a1418", metallic=0.08, roughness=0.38, coat_weight=0.22),
        "pcb_esc": make_material("PcbEscDark", "#161a18", metallic=0.10, roughness=0.42),
        "ic_chip": make_material("SiliconIc", "#1c1e22", metallic=0.05, roughness=0.34),
        "solder_gold": make_material("SolderGoldPad", "#e0b342", metallic=0.92, roughness=0.22),
        "xt60_yellow": make_material("Xt60Yellow", "#e8b410", metallic=0.0, roughness=0.38),
        "wire_red": make_material("SiliconeWireRed", "#d92218", metallic=0.0, roughness=0.55),
        "wire_black": make_material("SiliconeWireBlack", "#181a1e", metallic=0.0, roughness=0.58),
        "nylon_white": make_material("NylonWhite", "#e4e7ec", metallic=0.0, roughness=0.48),
        "cap_black": make_material("CapacitorSleeve", "#14161a", metallic=0.15, roughness=0.30, coat_weight=0.25),
        "led_green": make_material("LedStatusGreen", "#18f068", metallic=0.0, roughness=0.15, emission_hex="#18f068", emission_strength=4.5),
        "led_cyan": make_material("LedStatusCyan", "#14e8ff", metallic=0.0, roughness=0.15, emission_hex="#14e8ff", emission_strength=4.5),
        "led_red": make_material("LedStatusRed", "#ff2820", metallic=0.0, roughness=0.15, emission_hex="#ff2820", emission_strength=4.5),
        # Propellers
        "prop_smoke": make_material("PropPolySmoke", "#232830", metallic=0.08, roughness=0.18, coat_weight=0.45),
        "prop_cyan": make_material("PropRaceCyan", "#00b4e6", metallic=0.06, roughness=0.18, coat_weight=0.45),
        "prop_orange": make_material("PropCineOrange", "#ff5a14", metallic=0.06, roughness=0.20, coat_weight=0.42),
        "prop_carbon": make_material("PropLrCarbon", "#17191e", metallic=0.22, roughness=0.28, coat_weight=0.30),
        # Batteries
        "bat_wrap_dark": make_material("LipoWrapDark", "#181c24", metallic=0.08, roughness=0.38, coat_weight=0.18),
        "bat_wrap_liion": make_material("LiIonWrapTeal", "#145478", metallic=0.12, roughness=0.30, coat_weight=0.35),
        "velcro": make_material("VelcroStrap", "#141518", metallic=0.0, roughness=0.90),
        "label_red": make_material("LabelRaceRed", "#e22718", metallic=0.12, roughness=0.34),
        "label_blue": make_material("LabelMBlue", "#0072ce", metallic=0.12, roughness=0.34),
        "label_cyan": make_material("LabelCineCyan", "#00b4d8", metallic=0.12, roughness=0.34),
        "label_gold": make_material("LabelLrGold", "#d89c1e", metallic=0.18, roughness=0.32),
        # Cameras & Optics
        "cam_body": make_material("CameraHousing", "#202329", metallic=0.22, roughness=0.42),
        "cam_glass": make_material("OpticalGlass", "#080d18", metallic=0.18, roughness=0.04, coat_weight=1.0, coat_roughness=0.02),
        "gps_ceramic": make_material("GpsCeramic", "#d8cdb4", metallic=0.0, roughness=0.35),
        # Motorsport stripes
        "m_light_blue": make_material("MStripeLightBlue", "#0066b1", metallic=0.15, roughness=0.34),
        "m_dark_blue": make_material("MStripeDarkBlue", "#1c69d4", metallic=0.15, roughness=0.34),
        "m_red": make_material("MStripeRed", "#e22718", metallic=0.15, roughness=0.34),
    }


# ==============================================================================
# Clean BMesh Builder (Godot Coordinate Space)
# ==============================================================================

class MeshBuilder:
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
        sx, sy, sz = size_g
        if sx <= 1e-6 or sy <= 1e-6 or sz <= 1e-6:
            return
        bx, by, bz = g2b_size(sx, sy, sz)
        rx, ry, rz = [math.radians(a) for a in rot_g_deg]
        rot_mat = (
            Matrix.Rotation(ry, 4, "Z")
            @ Matrix.Rotation(rx, 4, "X")
            @ Matrix.Rotation(-rz, 4, "Y")
        )
        loc_mat = Matrix.Translation(g2b(*center_g))
        scale_mat = Matrix.Diagonal((bx, by, bz, 1.0))

        ret = bmesh.ops.create_cube(self.bm, size=1.0)
        verts = ret["verts"]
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

    def add_cylinder(
        self,
        center_g: tuple[float, float, float],
        radius_bottom: float,
        radius_top: float,
        height: float,
        mat: bpy.types.Material,
        segments: int = 16,
        axis_g: str = "Y",
        cap_ends: bool = True,
        smooth: bool = True,
        rot_g_deg: tuple[float, float, float] = (0.0, 0.0, 0.0),
    ):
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
        segments: int = 20,
        axis_g: str = "Y",
        smooth: bool = True,
    ):
        half_h = height * 0.5
        rings = []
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

        idx = self.mat_idx(mat)
        for i in range(segments):
            j = (i + 1) % segments
            f_out = self.bm.faces.new((rings[0][i], rings[0][j], rings[1][j], rings[1][i]))
            f_out.material_index = idx
            f_out.smooth = smooth
            f_top = self.bm.faces.new((rings[1][i], rings[1][j], rings[2][j], rings[2][i]))
            f_top.material_index = idx
            f_top.smooth = False
            f_in = self.bm.faces.new((rings[2][i], rings[2][j], rings[3][j], rings[3][i]))
            f_in.material_index = idx
            f_in.smooth = smooth
            f_bot = self.bm.faces.new((rings[3][i], rings[3][j], rings[0][j], rings[0][i]))
            f_bot.material_index = idx
            f_bot.smooth = False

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

    def finalize(self, location_g: tuple[float, float, float] = (0.0, 0.0, 0.0), uv_scale: float = 12.0) -> bpy.types.Object:
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)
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
# 1. FRAMES (4)
# ==============================================================================

def _add_motor_pad_bolts(mb: MeshBuilder, mx: float, y_top: float, mz: float, bolt_r: float, mat_bolt: bpy.types.Material):
    for k in range(4):
        ang = math.radians(k * 90.0 + 45.0)
        bx = mx + bolt_r * math.cos(ang)
        bz = mz + bolt_r * math.sin(ang)
        mb.add_cylinder((bx, y_top - 0.0005, bz), 0.0014, 0.0014, 0.0018, mat_bolt, segments=6, axis_g="Y", smooth=False)


def build_frame_freestyle_5in(pal: dict[str, bpy.types.Material]):
    mb = MeshBuilder("Part_Frame_Freestyle_5in")
    arm_xy = 0.115 / math.sqrt(2.0)  # 0.081317 m
    corners = [(-arm_xy, -arm_xy), (+arm_xy, -arm_xy), (-arm_xy, +arm_xy), (+arm_xy, +arm_xy)]

    # Bottom plate (top at StackMountY = -0.010) & sandwich reinforcement brace
    mb.add_box((0.0, -0.012, 0.0), (0.048, 0.004, 0.148), pal["carbon"], bevel=0.0012)
    mb.add_box((0.0, -0.0148, 0.0), (0.042, 0.0022, 0.068), pal["carbon_matte"], bevel=0.0008)
    # Top plate (Y=+0.016) + anti-slip silicone battery pad (top at BatteryMountY = +0.0195)
    mb.add_box((0.0, +0.016, +0.003), (0.046, 0.003, 0.140), pal["carbon"], bevel=0.0010)
    mb.add_box((0.0, +0.0185, +0.014), (0.038, 0.002, 0.076), pal["foam_pad"])

    # 4 heavy 5mm carbon arms terminating at MotorMountY = -0.0075
    for mx, mz in corners:
        mb.add_beam((mx * 0.18, -0.010, mz * 0.18), (mx, -0.010, mz), 0.0145, 0.005, pal["carbon"])
        mb.add_cylinder((mx, -0.010, mz), 0.0155, 0.0155, 0.005, pal["carbon"], segments=14, axis_g="Y", smooth=False)
        mb.add_cylinder((mx, -0.0165, mz), 0.0115, 0.0140, 0.008, pal["tpu_dark"], segments=10, axis_g="Y")
        _add_motor_pad_bolts(mb, mx, -0.0075, mz, 0.0082, pal["alu_silver"])

    # 6 anodized CNC standoffs (front M-blue, mid/rear M-red)
    for sx, sz, mat in [
        (-0.019, -0.056, pal["alu_blue"]), (+0.019, -0.056, pal["alu_blue"]),
        (-0.019, -0.008, pal["alu_red"]),  (+0.019, -0.008, pal["alu_red"]),
        (-0.019, +0.058, pal["alu_red"]),  (+0.019, +0.058, pal["alu_red"]),
    ]:
        mb.add_cylinder((sx, +0.0022, sz), 0.0027, 0.0027, 0.025, mat, segments=8, axis_g="Y", smooth=False)

    # CNC blue aluminum camera side plates at CameraMountZ = -0.064
    for side in (-1.0, 1.0):
        mb.add_box((side * 0.0185, +0.002, -0.064), (0.0028, 0.026, 0.022), pal["alu_blue"], bevel=0.0006)
    # Rear TPU Immortal-T RX dipole mount
    mb.add_box((0.0, -0.003, +0.075), (0.022, 0.012, 0.012), pal["tpu_dark"], bevel=0.001)
    mb.add_box((0.0, -0.003, +0.081), (0.086, 0.0035, 0.0035), pal["tpu_dark"])
    mb.finalize(uv_scale=12.0)


def build_frame_race_5in(pal: dict[str, bpy.types.Material]):
    mb = MeshBuilder("Part_Frame_Race_5in")
    arm_xy = 0.110 / math.sqrt(2.0)  # 0.077782 m
    corners = [(-arm_xy, -arm_xy), (+arm_xy, -arm_xy), (-arm_xy, +arm_xy), (+arm_xy, +arm_xy)]

    # Featherweight narrow bottom X-plate (top at StackMountY = -0.006)
    mb.add_box((0.0, -0.00775, 0.0), (0.038, 0.0035, 0.116), pal["carbon"], bevel=0.0010)
    mb.add_box((0.0, -0.00775, 0.0), (0.056, 0.0035, 0.044), pal["carbon"], bevel=0.0010)

    # Slim high-stiffness vertical-profile race arms (top of pad at MotorMountY = -0.0035)
    for mx, mz in corners:
        mb.add_beam((mx * 0.16, -0.0062, mz * 0.16), (mx, -0.0062, mz), 0.0095, 0.0054, pal["carbon"])
        mb.add_cylinder((mx, -0.0062, mz), 0.0142, 0.0142, 0.0054, pal["carbon"], segments=12, axis_g="Y", smooth=False)
        _add_motor_pad_bolts(mb, mx, -0.0035, mz, 0.0080, pal["titanium"])

    # Sleek minimalist race top deck (top of grip pad at BatteryMountY = +0.0195)
    mb.add_box((0.0, +0.0172, 0.0), (0.034, 0.0025, 0.106), pal["carbon"], bevel=0.0008)
    mb.add_box((0.0, +0.0190, +0.006), (0.028, 0.0010, 0.062), pal["foam_pad"])
    # Motorsport tricolor racing stripes along forward nose deck
    mb.add_box((-0.005, +0.0188, -0.038), (0.004, 0.0012, 0.024), pal["m_light_blue"])
    mb.add_box((0.000, +0.0188, -0.038), (0.004, 0.0012, 0.024), pal["m_dark_blue"])
    mb.add_box((+0.005, +0.0188, -0.038), (0.004, 0.0012, 0.024), pal["m_red"])

    # 4 lightweight M-red hexagonal standoffs
    for sx in (-0.0155, +0.0155):
        for sz in (-0.042, +0.042):
            mb.add_cylinder((sx, +0.0055, sz), 0.0023, 0.0023, 0.023, pal["alu_red"], segments=6, axis_g="Y", smooth=False)

    # Steep-angle CNC red camera side plates at CameraMountZ = -0.054, Y = +0.006
    for side in (-1.0, 1.0):
        mb.add_box((side * 0.0145, +0.006, -0.054), (0.0024, 0.023, 0.019), pal["alu_red"], bevel=0.0005)
    # Rear compact turtle-mode aero skid fin
    mb.add_box((0.0, +0.006, +0.055), (0.003, 0.020, 0.016), pal["alu_red"], bevel=0.0005)
    mb.finalize(uv_scale=12.0)


def build_frame_cinewhoop_35in(pal: dict[str, bpy.types.Material]):
    mb = MeshBuilder("Part_Frame_Cinewhoop_35in")
    arm_xy = 0.075 / math.sqrt(2.0)  # 0.053033 m
    corners = [(-arm_xy, -arm_xy), (+arm_xy, -arm_xy), (-arm_xy, +arm_xy), (+arm_xy, +arm_xy)]

    # Compact carbon sandwich plates (StackMountY = -0.0045, BatteryMountY = +0.0185)
    mb.add_box((0.0, -0.006, 0.0), (0.044, 0.003, 0.106), pal["carbon"], bevel=0.0010)
    mb.add_box((0.0, +0.0165, 0.0), (0.042, 0.0025, 0.100), pal["carbon"], bevel=0.0008)
    mb.add_box((0.0, +0.0181, +0.010), (0.032, 0.0010, 0.054), pal["foam_pad"])

    # 4 anodized cyan standoffs
    for sx in (-0.016, +0.016):
        for sz in (-0.039, +0.039):
            mb.add_cylinder((sx, +0.0055, sz), 0.0023, 0.0023, 0.020, pal["alu_cyan"], segments=8, axis_g="Y", smooth=False)

    # 4 full protective molded prop ducts (inner r=0.0465 > 3.5" prop r=0.0445!)
    duct_r_in = 0.0465
    duct_r_out = 0.0508
    for mx, mz in corners:
        mb.add_beam((0.0, -0.0045, 0.0), (mx, -0.0045, mz), 0.009, 0.0035, pal["carbon"])
        mb.add_cylinder((mx, -0.0042, mz), 0.0110, 0.0110, 0.0035, pal["carbon"], segments=12, axis_g="Y", smooth=False)
        _add_motor_pad_bolts(mb, mx, -0.0025, mz, 0.0060, pal["alu_silver"])

        mb.add_hollow_tube(
            (mx, +0.0070, mz),
            r_inner_bottom=duct_r_in, r_outer_bottom=duct_r_out,
            r_inner_top=duct_r_in, r_outer_top=duct_r_out * 1.015,
            height=0.024, mat=pal["tpu_dark"], segments=22, axis_g="Y", smooth=True,
        )
        # Cyan top trim ring
        mb.add_hollow_tube(
            (mx, +0.0202, mz),
            r_inner_bottom=duct_r_in * 1.005, r_outer_bottom=duct_r_out * 1.015,
            r_inner_top=duct_r_in * 1.005, r_outer_top=duct_r_out * 1.015,
            height=0.0026, mat=pal["alu_cyan"], segments=22, axis_g="Y", smooth=True,
        )
        # 3 radial stator struts anchoring duct to motor pad
        for k in range(3):
            ang = math.radians(k * 120.0 + 30.0)
            mb.add_beam(
                (mx, -0.0042, mz),
                (mx + duct_r_in * math.cos(ang), -0.0042, mz + duct_r_in * math.sin(ang)),
                0.0036, 0.0028, pal["tpu_dark"],
            )

    # Inter-duct molded bumper bridges
    mb.add_box((0.0, +0.007, -arm_xy), (0.016, 0.020, 0.009), pal["tpu_dark"], bevel=0.001)
    mb.add_box((0.0, +0.007, +arm_xy), (0.016, 0.020, 0.009), pal["tpu_dark"], bevel=0.001)
    mb.add_box((-arm_xy, +0.007, 0.0), (0.009, 0.020, 0.016), pal["tpu_dark"], bevel=0.001)
    mb.add_box((+arm_xy, +0.007, 0.0), (0.009, 0.020, 0.016), pal["tpu_dark"], bevel=0.001)

    # Front cyan camera brackets at CameraMountZ = -0.050, Y = +0.006
    for side in (-1.0, 1.0):
        mb.add_box((side * 0.0155, +0.006, -0.050), (0.0024, 0.020, 0.016), pal["alu_cyan"], bevel=0.0005)
    mb.finalize(uv_scale=12.0)


def build_frame_longrange_7in(pal: dict[str, bpy.types.Material]):
    mb = MeshBuilder("Part_Frame_LongRange_7in")
    arm_xy = 0.162 / math.sqrt(2.0)  # 0.114551 m
    corners = [(-arm_xy, -arm_xy), (+arm_xy, -arm_xy), (-arm_xy, +arm_xy), (+arm_xy, +arm_xy)]

    # Elongated deadcat fuselage bottom & top plates (StackMountY = -0.011, BatteryMountY = +0.0195)
    mb.add_box((0.0, -0.013, 0.0), (0.052, 0.004, 0.194), pal["carbon"], bevel=0.0012)
    mb.add_box((0.0, -0.0158, 0.0), (0.046, 0.0024, 0.096), pal["carbon_matte"], bevel=0.0008)
    mb.add_box((0.0, +0.0170, 0.0), (0.048, 0.003, 0.186), pal["carbon"], bevel=0.0010)
    mb.add_box((0.0, +0.0189, +0.008), (0.042, 0.0014, 0.106), pal["foam_pad"])

    # Heavy 6mm carbon deadcat-braced arms terminating at (±0.114551, MotorMountY=-0.007, ±0.114551)
    for mx, mz in corners:
        # Deadcat-style offset root attachment for rigid long-range geometry
        root_z = -0.052 if mz < 0.0 else +0.056
        root_x = math.copysign(0.022, mx)
        mb.add_beam((root_x, -0.010, root_z), (mx, -0.010, mz), 0.0165, 0.006, pal["carbon"])
        # Secondary triangular diagonal brace strut for stiffness
        brace_z = -0.014 if mz < 0.0 else +0.018
        mb.add_beam((root_x, -0.010, brace_z), (mx * 0.55, -0.010, mz * 0.62), 0.007, 0.0045, pal["carbon_matte"])
        mb.add_cylinder((mx, -0.010, mz), 0.0185, 0.0185, 0.006, pal["carbon"], segments=14, axis_g="Y", smooth=False)
        mb.add_cylinder((mx, -0.0175, mz), 0.0135, 0.0160, 0.009, pal["tpu_dark"], segments=10, axis_g="Y")
        _add_motor_pad_bolts(mb, mx, -0.0070, mz, 0.0095, pal["alu_gold"])

    # 6 anodized gold CNC standoffs
    for sx in (-0.020, +0.020):
        for sz in (-0.076, 0.0, +0.078):
            mb.add_cylinder((sx, +0.0022, sz), 0.0028, 0.0028, 0.027, pal["alu_gold"], segments=8, axis_g="Y", smooth=False)

    # Gold CNC front camera side plates at CameraMountZ = -0.088, Y = +0.003
    for side in (-1.0, 1.0):
        mb.add_box((side * 0.0195, +0.003, -0.088), (0.0030, 0.027, 0.024), pal["alu_gold"], bevel=0.0006)

    # Rear TPU GPS mast & ceramic patch GPS module + long-range 915MHz dipole
    mb.add_beam((0.0, +0.017, +0.088), (0.0, +0.042, +0.106), 0.008, 0.008, pal["tpu_dark"])
    mb.add_box((0.0, +0.044, +0.108), (0.024, 0.008, 0.024), pal["tpu_dark"], rot_g_deg=(-18.0, 0.0, 0.0), bevel=0.0012)
    mb.add_box((0.0, +0.048, +0.107), (0.018, 0.003, 0.018), pal["gps_ceramic"], rot_g_deg=(-18.0, 0.0, 0.0))
    mb.add_box((0.0, -0.004, +0.104), (0.128, 0.004, 0.004), pal["tpu_dark"])
    mb.finalize(uv_scale=10.0)


# ==============================================================================
# 2. FC + 4-IN-1 ESC STACKS (3)
# ==============================================================================

def _build_fc_esc_stack(
    name: str,
    pal: dict[str, bpy.types.Material],
    board_mm: float,
    mount_mm: float,
    fc_mat: bpy.types.Material,
    led_mat: bpy.types.Material,
    tall_race_heatsink: bool = False,
):
    """
    Origin (0, 0, 0) sits flush at bottom of stack standoffs (StackMountY), growing along +Y.
    Features lower 4-in-1 ESC PCB (12 MOSFETs, 12 gold motor pads, rear electrolytic cap, XT60 leads)
    and upper FC PCB (STM32/H7 MCU, gyro IC, USB-C port, gold pads, glowing status LED).
    """
    mb = MeshBuilder(name)
    w = board_mm * 0.001
    m_off = (mount_mm * 0.5) * 0.001
    is_micro = mount_mm <= 22.0
    esc_y = 0.0040 if not is_micro else 0.0034
    fc_y = 0.0118 if not is_micro else 0.0096
    stack_h = 0.0155 if not is_micro else 0.0128

    # 4 nylon corner standoffs + gummy spacers
    for sx in (-m_off, +m_off):
        for sz in (-m_off, +m_off):
            mb.add_cylinder((sx, stack_h * 0.5, sz), 0.0020, 0.0020, stack_h, pal["nylon_white"], segments=8, axis_g="Y", smooth=False)
            mb.add_cylinder((sx, esc_y, sz), 0.0028, 0.0028, 0.0032, pal["tpu_dark"], segments=8, axis_g="Y")
            mb.add_cylinder((sx, fc_y, sz), 0.0028, 0.0028, 0.0030, pal["tpu_dark"], segments=8, axis_g="Y")

    # --- Lower PCB: 4-in-1 ESC ---
    mb.add_box((0.0, esc_y, 0.0), (w, 0.0018, w * 1.06), pal["pcb_esc"], bevel=0.0004)
    # 12 metallic MOSFET packages arranged in 4x3 power stages
    mos_span = w * 0.30
    for row in (-1, 1):
        for col in (-1, 0, 1):
            mx = col * (w * 0.21)
            mz = row * mos_span
            mb.add_box((mx, esc_y + 0.0015, mz), (w * 0.13, 0.0012, w * 0.13), pal["alu_dark"])
    # Optional CNC race heatsink plate on 65A Race Pro ESC
    if tall_race_heatsink:
        mb.add_box((0.0, esc_y + 0.0024, 0.0), (w * 0.62, 0.0014, w * 0.68), pal["alu_blue"], bevel=0.0003)

    # 12 copper/gold motor solder pads along left & right edges (6 per side)
    for side in (-1.0, 1.0):
        for k in range(6):
            pz = -w * 0.38 + k * (w * 0.76 / 5.0)
            mb.add_box((side * (w * 0.45), esc_y + 0.0011, pz), (w * 0.10, 0.0005, w * 0.09), pal["solder_gold"])

    # Rear low-ESR black & gold electrolytic capacitor sticking out +Z
    cap_r = 0.0042 if not is_micro else 0.0032
    cap_l = 0.0135 if not is_micro else 0.0105
    cap_z = w * 0.53 + cap_l * 0.52
    mb.add_cylinder((0.0, esc_y + 0.0015, cap_z), cap_r, cap_r, cap_l, pal["cap_black"], segments=12, axis_g="Z", smooth=True)
    mb.add_cylinder((0.0, esc_y + 0.0015, cap_z + cap_l * 0.28), cap_r * 1.02, cap_r * 1.02, cap_l * 0.22, pal["solder_gold"], segments=12, axis_g="Z", smooth=True)
    mb.add_cylinder((0.0, esc_y + 0.0015, cap_z + cap_l * 0.51), cap_r * 0.88, cap_r * 0.88, 0.0008, pal["alu_silver"], segments=12, axis_g="Z", smooth=False)

    # Twin AWG12 red/black silicone battery leads + Yellow XT60 connector
    xt_x = w * 0.32
    xt_z = w * 0.53 + 0.019
    mb.add_beam((+0.004, esc_y + 0.001, w * 0.48), (xt_x + 0.003, esc_y + 0.004, xt_z - 0.006), 0.0032, 0.0032, pal["wire_red"])
    mb.add_beam((-0.004, esc_y + 0.001, w * 0.48), (xt_x - 0.003, esc_y + 0.004, xt_z - 0.006), 0.0032, 0.0032, pal["wire_black"])
    mb.add_box((xt_x, esc_y + 0.0045, xt_z), (0.014, 0.0085, 0.013), pal["xt60_yellow"], bevel=0.0008)
    mb.add_cylinder((xt_x - 0.0032, esc_y + 0.0045, xt_z + 0.0068), 0.0018, 0.0018, 0.0016, pal["solder_gold"], segments=8, axis_g="Z")
    mb.add_cylinder((xt_x + 0.0032, esc_y + 0.0045, xt_z + 0.0068), 0.0018, 0.0018, 0.0016, pal["solder_gold"], segments=8, axis_g="Z")

    # --- Upper PCB: Flight Controller ---
    mb.add_box((0.0, fc_y, 0.0), (w, 0.0016, w), fc_mat, bevel=0.0004)
    # Central STM32/H7 MCU chip rotated 45 deg with metallic pin halo
    mcu_s = w * 0.29
    mb.add_box((0.0, fc_y + 0.0012, 0.0), (mcu_s * 1.12, 0.0006, mcu_s * 1.12), pal["alu_silver"], rot_g_deg=(0.0, 45.0, 0.0))
    mb.add_box((0.0, fc_y + 0.0018, 0.0), (mcu_s, 0.0015, mcu_s), pal["ic_chip"], rot_g_deg=(0.0, 45.0, 0.0))
    # Gyro IC & OSD chip
    mb.add_box((-w * 0.26, fc_y + 0.0014, -w * 0.16), (w * 0.12, 0.0011, w * 0.12), pal["ic_chip"])
    mb.add_box((-w * 0.22, fc_y + 0.0014, +w * 0.22), (w * 0.14, 0.0011, w * 0.10), pal["ic_chip"])
    # Metallic USB-C port on right edge (+X)
    mb.add_box((w * 0.48, fc_y + 0.0024, 0.0), (0.0075, 0.0032, 0.0088), pal["alu_silver"], bevel=0.0005)
    mb.add_box((w * 0.57, fc_y + 0.0024, 0.0), (0.0010, 0.0018, 0.0066), pal["ic_chip"])
    # Gold UART / RX solder pads along front (-Z) edge
    for k in range(5):
        px = -w * 0.28 + k * (w * 0.56 / 4.0)
        mb.add_box((px, fc_y + 0.0010, -w * 0.43), (w * 0.07, 0.0004, w * 0.09), pal["solder_gold"])
    # Bright emissive status LED
    mb.add_box((+w * 0.24, fc_y + 0.0015, -w * 0.26), (0.0028, 0.0014, 0.0028), led_mat)

    mb.finalize(uv_scale=20.0)


def build_stack_f7_55a(pal):
    _build_fc_esc_stack("Part_Stack_F7_55A", pal, board_mm=36.0, mount_mm=30.5, fc_mat=pal["pcb_black"], led_mat=pal["led_green"])


def build_stack_h7_65a(pal):
    _build_fc_esc_stack("Part_Stack_H7_65A", pal, board_mm=36.0, mount_mm=30.5, fc_mat=pal["pcb_blue"], led_mat=pal["led_cyan"], tall_race_heatsink=True)


def build_stack_f4_40a(pal):
    _build_fc_esc_stack("Part_Stack_F4_40A", pal, board_mm=26.5, mount_mm=20.0, fc_mat=pal["pcb_red"], led_mat=pal["led_red"])


# ==============================================================================
# 3. BRUSHLESS MOTORS (5) — Visible Copper Windings Through Slotted CNC Bells!
# ==============================================================================

def _build_brushless_motor(
    name: str,
    pal: dict[str, bpy.types.Material],
    bell_r: float,
    bell_h: float,
    shaft_h: float,
    mat_bell: bpy.types.Material,
    mat_crown: bpy.types.Material,
    mat_nut: bpy.types.Material,
):
    """
    Origin (0, 0, 0) sits flush on the arm motor mounting pad (MotorMountY), growing along +Y.
    Uses a slotted bell cage so the wound copper stator core is clearly visible from outside!
    """
    mb = MeshBuilder(name)
    base_h = 0.0028 if bell_r > 0.011 else 0.0020

    # Machined aluminum mounting base + radial base cooling arms
    mb.add_cylinder((0.0, base_h * 0.5, 0.0), bell_r * 0.94, bell_r * 0.96, base_h, pal["alu_dark"], segments=16, axis_g="Y")
    # Wound copper stator core + 8 protruding copper coil lobes visible through bell slots
    stator_y = base_h + bell_h * 0.44
    stator_h = bell_h * 0.68
    stator_r = bell_r * 0.78
    mb.add_cylinder((0.0, stator_y, 0.0), stator_r, stator_r, stator_h, pal["copper"], segments=14, axis_g="Y")
    for k in range(8):
        ang = (2.0 * math.pi * k) / 8.0
        cx = stator_r * 0.86 * math.cos(ang)
        cz = stator_r * 0.86 * math.sin(ang)
        mb.add_cylinder((cx, stator_y, cz), bell_r * 0.20, bell_r * 0.20, stator_h * 0.92, pal["copper"], segments=8, axis_g="Y")

    # Open-slotted CNC bell: lower flux ring + upper crown ring + 6 vertical slotted bell ribs
    ring_h = bell_h * 0.24
    mb.add_hollow_tube(
        (0.0, base_h + ring_h * 0.55, 0.0),
        bell_r * 0.86, bell_r, bell_r * 0.86, bell_r,
        ring_h, mat_bell, segments=18, axis_g="Y", smooth=True,
    )
    mb.add_hollow_tube(
        (0.0, base_h + bell_h - ring_h * 0.45, 0.0),
        bell_r * 0.84, bell_r * 0.98, bell_r * 0.84, bell_r * 0.95,
        ring_h, mat_crown, segments=18, axis_g="Y", smooth=True,
    )
    # 6 vertical bell pillars leaving 6 wide cooling windows showing copper windings!
    mid_h = bell_h - ring_h * 1.6
    mid_y = base_h + bell_h * 0.50
    for k in range(6):
        ang = (2.0 * math.pi * k) / 6.0
        px = bell_r * 0.92 * math.cos(ang)
        pz = bell_r * 0.92 * math.sin(ang)
        mb.add_box(
            (px, mid_y, pz),
            (bell_r * 0.24, max(0.002, mid_h), bell_r * 0.14),
            mat_bell,
            rot_g_deg=(0.0, -math.degrees(ang) + 90.0, 0.0),
        )

    # Top machined bell hub + 4 spoked crown arms
    top_y = base_h + bell_h
    mb.add_cylinder((0.0, top_y - 0.0012, 0.0), bell_r * 0.42, bell_r * 0.38, 0.0026, mat_crown, segments=14, axis_g="Y")
    for k in range(4):
        ang = math.radians(k * 90.0 + 45.0)
        mb.add_beam(
            (0.0, top_y - 0.0012, 0.0),
            (bell_r * 0.90 * math.cos(ang), top_y - 0.0012, bell_r * 0.90 * math.sin(ang)),
            bell_r * 0.18, 0.0020, mat_crown,
        )

    # Machined titanium prop shaft + anodized M5 hex locknut
    shaft_r = max(0.0015, bell_r * 0.18)
    mb.add_cylinder((0.0, top_y + shaft_h * 0.5, 0.0), shaft_r, shaft_r, shaft_h, pal["titanium"], segments=10, axis_g="Y")
    nut_h = 0.0040 if bell_r > 0.011 else 0.0026
    mb.add_cylinder((0.0, top_y + shaft_h - nut_h * 0.2, 0.0), shaft_r * 1.85, shaft_r * 1.50, nut_h, mat_nut, segments=6, axis_g="Y", smooth=False)

    mb.finalize(uv_scale=24.0)


def build_motor_2207_1950kv(pal):
    _build_brushless_motor("Part_Motor_2207_1950KV", pal, bell_r=0.0138, bell_h=0.0140, shaft_h=0.0105, mat_bell=pal["alu_dark"], mat_crown=pal["alu_silver"], mat_nut=pal["alu_red"])


def build_motor_2306_1750kv(pal):
    _build_brushless_motor("Part_Motor_2306_1750KV", pal, bell_r=0.0145, bell_h=0.0128, shaft_h=0.0100, mat_bell=pal["alu_cyan"], mat_crown=pal["alu_dark"], mat_nut=pal["alu_silver"])


def build_motor_2207_2450kv(pal):
    _build_brushless_motor("Part_Motor_2207_2450KV", pal, bell_r=0.0138, bell_h=0.0143, shaft_h=0.0108, mat_bell=pal["alu_blue"], mat_crown=pal["alu_blue"], mat_nut=pal["alu_red"])


def build_motor_1404_3800kv(pal):
    _build_brushless_motor("Part_Motor_1404_3800KV", pal, bell_r=0.0092, bell_h=0.0082, shaft_h=0.0070, mat_bell=pal["alu_silver"], mat_crown=pal["alu_dark"], mat_nut=pal["alu_cyan"])


def build_motor_2806_1300kv(pal):
    _build_brushless_motor("Part_Motor_2806_1300KV", pal, bell_r=0.0170, bell_h=0.0148, shaft_h=0.0115, mat_bell=pal["alu_dark"], mat_crown=pal["alu_gold"], mat_nut=pal["alu_gold"])


# ==============================================================================
# 4. PROPELLERS (4) — Centered at Hub (0,0,0), Twisted Airfoil Blades
# ==============================================================================

def _build_propeller(
    name: str,
    radius_m: float,
    num_blades: int,
    pitch_deg: float,
    chord_scale: float,
    mat_blade: bpy.types.Material,
    mat_hub: bpy.types.Material,
):
    """Centered at hub (0, 0, 0); spins cleanly around Godot local +Y."""
    mb = MeshBuilder(name)
    hub_r = max(0.0048, radius_m * 0.115)
    hub_h = max(0.0048, radius_m * 0.095)
    mb.add_hollow_tube(
        (0.0, 0.0, 0.0),
        hub_r * 0.42, hub_r, hub_r * 0.42, hub_r * 0.92,
        hub_h, mat_hub, segments=14, axis_g="Y", smooth=True,
    )

    pitch_rad = math.radians(pitch_deg)
    stations = [
        (hub_r * 0.88, 0.0056 * chord_scale, 0.0020, 0.72),
        (radius_m * 0.40, 0.0132 * chord_scale, 0.0014, 1.05),
        (radius_m * 0.76, 0.0112 * chord_scale, 0.0010, 0.95),
        (radius_m * 1.00, 0.0048 * chord_scale, 0.0007, 0.85),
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
            sweep = (r_pos / radius_m) ** 2 * radius_m * 0.055
            profile = [
                (hw * cp, hw * sp),
                (0.0, ht),
                (-hw * cp, -hw * sp),
                (0.0, -ht),
            ]
            ring = []
            for t_off, y_off in profile:
                t_tot = t_off + sweep
                gx = r_pos * ca - t_tot * sa
                gz = r_pos * sa + t_tot * ca
                ring.append(mb.bm.verts.new(g2b(gx, y_off, gz)))
            rings.append(ring)

        for s in range(len(rings) - 1):
            r0, r1 = rings[s], rings[s + 1]
            for k in range(4):
                kn = (k + 1) % 4
                f = mb.bm.faces.new((r0[k], r0[kn], r1[kn], r1[k]))
                f.material_index = idx
                f.smooth = True
        f_tip = mb.bm.faces.new(rings[-1])
        f_tip.material_index = idx
        f_tip.smooth = False

    mb.finalize(uv_scale=12.0)


def build_prop_5143_3b(pal):
    _build_propeller("Part_Prop_5143_3B", radius_m=0.0648, num_blades=3, pitch_deg=23.0, chord_scale=1.00, mat_blade=pal["prop_smoke"], mat_hub=pal["alu_dark"])


def build_prop_5149_3b(pal):
    _build_propeller("Part_Prop_5149_3B", radius_m=0.0648, num_blades=3, pitch_deg=28.0, chord_scale=0.96, mat_blade=pal["prop_cyan"], mat_hub=pal["alu_dark"])


def build_prop_3525_5b(pal):
    _build_propeller("Part_Prop_3525_5B", radius_m=0.0445, num_blades=5, pitch_deg=21.0, chord_scale=0.80, mat_blade=pal["prop_orange"], mat_hub=pal["alu_dark"])


def build_prop_7040_3b(pal):
    _build_propeller("Part_Prop_7040_3B", radius_m=0.0889, num_blades=3, pitch_deg=21.5, chord_scale=1.18, mat_blade=pal["prop_carbon"], mat_hub=pal["alu_silver"])


# ==============================================================================
# 5. BATTERIES (4) — Bottom Face at Y=0, Velcro Strap + Buckle + Balance Plug
# ==============================================================================

def _build_lipo_pack(
    name: str,
    pal: dict[str, bpy.types.Material],
    width: float,
    height: float,
    length: float,
    mat_wrap: bpy.types.Material,
    mat_label: bpy.types.Material,
    dual_straps: bool = True,
    cylindrical_liion: bool = False,
):
    """Origin (0, 0, 0) at bottom center of battery pack (BatteryMountY), growing along +Y."""
    mb = MeshBuilder(name)
    cy = height * 0.5

    if cylindrical_liion:
        # 6S 18650 Li-Ion pack: 2 rows x 3 columns of cylindrical cells inside teal wrap
        cell_r = height * 0.255
        col_xs = (-width * 0.30, 0.0, +width * 0.30)
        row_ys = (cell_r, height - cell_r)
        for rx in col_xs:
            for ry in row_ys:
                mb.add_cylinder((rx, ry, 0.0), cell_r, cell_r, length * 0.96, mat_wrap, segments=12, axis_g="Z", smooth=True)
        # Outer protective shrink-wrap bridge sleeve
        mb.add_box((0.0, cy, 0.0), (width * 0.94, height * 0.86, length * 0.98), mat_wrap, bevel=0.002)
    else:
        mb.add_box((0.0, cy, 0.0), (width, height, length), mat_wrap, bevel=0.0022)

    # Top & side brand label stripe
    mb.add_box((0.0, cy, 0.0), (width + 0.0014, height * 0.36, length * 0.62), mat_label, bevel=0.0006)
    mb.add_box((0.0, height + 0.0004, 0.0), (width * 0.56, 0.0008, length * 0.54), mat_label)

    # Woven black velcro battery strap(s) + metallic buckle on side
    strap_zs = (-length * 0.22, +length * 0.22) if dual_straps else (0.0,)
    for sz in strap_zs:
        mb.add_box((0.0, cy, sz), (width + 0.0046, height + 0.0036, 0.0115), pal["velcro"], bevel=0.0008)
        mb.add_box((+width * 0.5 + 0.0028, cy + 0.002, sz), (0.0022, 0.009, 0.0135), pal["alu_silver"], bevel=0.0004)

    # Rear silicone power stub & white JST-XH balance lead plug
    mb.add_beam((+0.005, cy * 0.8, length * 0.48), (+0.008, cy * 0.65, length * 0.50 + 0.012), 0.0032, 0.0032, pal["wire_red"])
    mb.add_beam((-0.005, cy * 0.8, length * 0.48), (-0.002, cy * 0.65, length * 0.50 + 0.012), 0.0032, 0.0032, pal["wire_black"])
    # White JST-XH balance plug tucked neatly on side-rear
    mb.add_box((-width * 0.32, cy * 0.55, length * 0.50 + 0.006), (0.0115, 0.0052, 0.0075), pal["nylon_white"], bevel=0.0005)
    mb.add_box((-width * 0.32, cy * 0.55, length * 0.50 + 0.001), (0.0085, 0.0022, 0.0045), pal["wire_red"])

    mb.finalize(uv_scale=12.0)


def build_battery_6s_1300(pal):
    _build_lipo_pack("Part_Battery_6S_1300", pal, width=0.036, height=0.033, length=0.072, mat_wrap=pal["bat_wrap_dark"], mat_label=pal["label_red"], dual_straps=True)


def build_battery_6s_1100(pal):
    _build_lipo_pack("Part_Battery_6S_1100", pal, width=0.034, height=0.026, length=0.066, mat_wrap=pal["bat_wrap_dark"], mat_label=pal["label_blue"], dual_straps=True)


def build_battery_4s_850(pal):
    _build_lipo_pack("Part_Battery_4S_850", pal, width=0.030, height=0.021, length=0.056, mat_wrap=pal["bat_wrap_dark"], mat_label=pal["label_cyan"], dual_straps=False)


def build_battery_6s_2600(pal):
    _build_lipo_pack("Part_Battery_6S_2600", pal, width=0.039, height=0.035, length=0.096, mat_wrap=pal["bat_wrap_liion"], mat_label=pal["label_gold"], dual_straps=True, cylindrical_liion=True)


# ==============================================================================
# 6. CAMERA & VTX MODULES (3) — Named Sub-Assemblies for Exact Frame Snapping!
# ==============================================================================

def _build_fpv_camera_obj(
    name: str,
    location_g: tuple[float, float, float],
    pal: dict[str, bpy.types.Material],
    uptilt_deg: float,
    body_size: tuple[float, float, float],
    lens_r: float,
    mat_bezel: bpy.types.Material,
):
    mb = MeshBuilder(name)
    bw, bh, bd = body_size
    mb.add_box((0.0, 0.0, 0.0), (bw, bh, bd), pal["cam_body"], rot_g_deg=(uptilt_deg, 0.0, 0.0), bevel=0.0014)
    # Compute forward offset along tilted camera optical axis (-Z rotated by +uptilt around X)
    rad = math.radians(uptilt_deg)
    fwd_z = -math.cos(rad)
    fwd_y = +math.sin(rad)

    barrel_d = bd * 0.50 + 0.0055
    mb.add_cylinder(
        (0.0, fwd_y * barrel_d, fwd_z * barrel_d),
        lens_r * 1.12, lens_r * 1.04, 0.0095,
        mat_bezel, segments=14, axis_g="Z", rot_g_deg=(uptilt_deg, 0.0, 0.0),
    )
    ring_d = barrel_d + 0.0038
    mb.add_cylinder(
        (0.0, fwd_y * ring_d, fwd_z * ring_d),
        lens_r * 1.16, lens_r * 1.14, 0.0024,
        pal["alu_dark"], segments=14, axis_g="Z", rot_g_deg=(uptilt_deg, 0.0, 0.0),
    )
    glass_d = barrel_d + 0.0052
    mb.add_cylinder(
        (0.0, fwd_y * glass_d, fwd_z * glass_d),
        lens_r * 0.86, lens_r * 0.86, 0.0018,
        pal["cam_glass"], segments=14, axis_g="Z", rot_g_deg=(uptilt_deg, 0.0, 0.0),
    )
    return mb.finalize(location_g=location_g, uv_scale=20.0)


def build_cam_analog_lollipop(pal: dict[str, bpy.types.Material]):
    _build_fpv_camera_obj(
        "CameraAssembly", (0.0, +0.002, -0.064), pal,
        uptilt_deg=25.0, body_size=(0.020, 0.020, 0.018), lens_r=0.0068, mat_bezel=pal["alu_dark"],
    )

    mb = MeshBuilder("VtxAssembly")
    # 600mW finned aluminum analog VTX board
    mb.add_box((0.0, 0.0, 0.0), (0.026, 0.006, 0.026), pal["alu_dark"], bevel=0.0006)
    for fx in (-0.008, -0.0025, +0.0025, +0.008):
        mb.add_box((fx, +0.0038, 0.0), (0.0016, 0.0022, 0.022), pal["alu_silver"])
    # Brass SMA bulkhead + black coaxial stalk + red/black RHCP lollipop mushroom
    mb.add_cylinder((0.0, +0.005, +0.015), 0.0032, 0.0032, 0.007, pal["brass"], segments=8, axis_g="Z", smooth=False)
    mb.add_beam((0.0, +0.005, +0.018), (0.0, +0.046, +0.056), 0.0034, 0.0034, pal["tpu_dark"])
    mb.add_cylinder((0.0, +0.050, +0.060), 0.0092, 0.0086, 0.0145, pal["alu_red"], segments=14, axis_g="Y", rot_g_deg=(-45.0, 0.0, 0.0))
    mb.add_cylinder((0.0, +0.055, +0.065), 0.0084, 0.0064, 0.0035, pal["tpu_dark"], segments=14, axis_g="Y", rot_g_deg=(-45.0, 0.0, 0.0))
    mb.finalize(location_g=(0.0, +0.004, +0.058), uv_scale=20.0)


def build_cam_race_stubby(pal: dict[str, bpy.types.Material]):
    _build_fpv_camera_obj(
        "CameraAssembly", (0.0, +0.006, -0.054), pal,
        uptilt_deg=40.0, body_size=(0.016, 0.016, 0.015), lens_r=0.0058, mat_bezel=pal["alu_red"],
    )

    mb = MeshBuilder("VtxAssembly")
    # Ultralight micro race VTX + brass SMA + short anodized-blue stubby antenna
    mb.add_box((0.0, 0.0, 0.0), (0.020, 0.0045, 0.020), pal["pcb_black"], bevel=0.0004)
    mb.add_box((0.0, +0.0028, 0.0), (0.015, 0.0018, 0.015), pal["alu_silver"])
    mb.add_cylinder((0.0, +0.004, +0.012), 0.0030, 0.0030, 0.006, pal["brass"], segments=8, axis_g="Z", smooth=False)
    mb.add_beam((0.0, +0.004, +0.014), (0.0, +0.022, +0.032), 0.0032, 0.0032, pal["tpu_dark"])
    mb.add_cylinder((0.0, +0.026, +0.036), 0.0082, 0.0076, 0.012, pal["alu_blue"], segments=14, axis_g="Y", rot_g_deg=(-45.0, 0.0, 0.0))
    mb.finalize(location_g=(0.0, +0.005, +0.048), uv_scale=20.0)


def build_cam_hd_action(pal: dict[str, bpy.types.Material]):
    _build_fpv_camera_obj(
        "CameraAssembly", (0.0, +0.002, -0.064), pal,
        uptilt_deg=22.0, body_size=(0.021, 0.021, 0.019), lens_r=0.0074, mat_bezel=pal["alu_silver"],
    )

    # Digital HD Air Unit VTX + Dual V-angled HD antennas
    mb_vtx = MeshBuilder("VtxAssembly")
    mb_vtx.add_box((0.0, +0.001, 0.0), (0.032, 0.011, 0.032), pal["alu_silver"], bevel=0.0010)
    for fx in (-0.011, -0.004, +0.004, +0.011):
        mb_vtx.add_box((fx, +0.0068, 0.0), (0.0022, 0.0022, 0.028), pal["alu_dark"])
    for side in (-1.0, 1.0):
        mb_vtx.add_cylinder((side * 0.009, +0.005, +0.016), 0.0026, 0.0026, 0.006, pal["brass"], segments=8, axis_g="Z", smooth=False)
        mb_vtx.add_beam((side * 0.009, +0.005, +0.018), (side * 0.024, +0.044, +0.052), 0.0030, 0.0030, pal["tpu_dark"])
        mb_vtx.add_cylinder(
            (side * 0.026, +0.049, +0.056), 0.0062, 0.0058, 0.016,
            pal["alu_cyan"], segments=12, axis_g="Y", rot_g_deg=(-40.0, 0.0, side * -18.0),
        )
    mb_vtx.finalize(location_g=(0.0, +0.004, +0.058), uv_scale=18.0)

    # Top-mounted 4K GoPro-style Action Cam on TPU 22 deg wedge (origin at bottom of wedge!)
    mb_act = MeshBuilder("ActionCamAssembly")
    mb_act.add_box((0.0, +0.006, 0.0), (0.042, 0.012, 0.030), pal["tpu_dark"], rot_g_deg=(22.0, 0.0, 0.0), bevel=0.0014)
    mb_act.add_box((0.0, +0.022, -0.004), (0.052, 0.036, 0.024), pal["cam_body"], rot_g_deg=(22.0, 0.0, 0.0), bevel=0.0028)
    mb_act.add_box((-0.012, +0.028, -0.016), (0.019, 0.019, 0.009), pal["alu_dark"], rot_g_deg=(22.0, 0.0, 0.0), bevel=0.0014)
    mb_act.add_cylinder((-0.012, +0.029, -0.0205), 0.0072, 0.0072, 0.0026, pal["cam_glass"], segments=14, axis_g="Z", rot_g_deg=(22.0, 0.0, 0.0))
    # Front status screen & glowing red REC LED
    mb_act.add_box((+0.012, +0.025, -0.0158), (0.016, 0.014, 0.0016), pal["cam_glass"], rot_g_deg=(22.0, 0.0, 0.0))
    mb_act.add_box((+0.018, +0.034, -0.0182), (0.0032, 0.0032, 0.0016), pal["led_red"], rot_g_deg=(22.0, 0.0, 0.0))
    mb_act.finalize(location_g=(0.0, +0.0195, -0.036), uv_scale=16.0)


# ==============================================================================
# Export & Verification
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
    total_surfaces = 0
    for node in nodes:
        if "mesh" in node:
            mesh = meshes[node["mesh"]]
            for prim in mesh.get("primitives", []):
                total_surfaces += 1
                if "indices" in prim:
                    total_tris += accessors[prim["indices"]]["count"] // 3

    return {
        "file": os.path.basename(filepath),
        "bytes": os.path.getsize(filepath),
        "tris": total_tris,
        "surfaces": total_surfaces,
        "materials": len(materials),
        "nodes": [n.get("name", "") for n in nodes],
    }


COMPONENTS = [
    # 4 Frames
    ("part_frame_freestyle_5in.glb", build_frame_freestyle_5in),
    ("part_frame_race_5in.glb", build_frame_race_5in),
    ("part_frame_cinewhoop_35in.glb", build_frame_cinewhoop_35in),
    ("part_frame_longrange_7in.glb", build_frame_longrange_7in),
    # 3 FC + ESC Stacks
    ("part_stack_f7_55a.glb", build_stack_f7_55a),
    ("part_stack_h7_65a.glb", build_stack_h7_65a),
    ("part_stack_f4_40a.glb", build_stack_f4_40a),
    # 5 Brushless Motors
    ("part_motor_2207_1950kv.glb", build_motor_2207_1950kv),
    ("part_motor_2306_1750kv.glb", build_motor_2306_1750kv),
    ("part_motor_2207_2450kv.glb", build_motor_2207_2450kv),
    ("part_motor_1404_3800kv.glb", build_motor_1404_3800kv),
    ("part_motor_2806_1300kv.glb", build_motor_2806_1300kv),
    # 4 Propellers
    ("part_prop_5143_3b.glb", build_prop_5143_3b),
    ("part_prop_5149_3b.glb", build_prop_5149_3b),
    ("part_prop_3525_5b.glb", build_prop_3525_5b),
    ("part_prop_7040_3b.glb", build_prop_7040_3b),
    # 4 Batteries
    ("part_battery_6s_1300.glb", build_battery_6s_1300),
    ("part_battery_6s_1100.glb", build_battery_6s_1100),
    ("part_battery_4s_850.glb", build_battery_4s_850),
    ("part_battery_6s_2600.glb", build_battery_6s_2600),
    # 3 Camera & VTX Modules
    ("part_cam_analog_lollipop.glb", build_cam_analog_lollipop),
    ("part_cam_race_stubby.glb", build_cam_race_stubby),
    ("part_cam_hd_action.glb", build_cam_hd_action),
]


def main():
    os.makedirs(OUTPUT_DIR, exist_ok=True)
    results = []
    errors = []

    print("=" * 92)
    print(f"HOLY FPV v4.0.0 — Exporting {len(COMPONENTS)} Modular Drone Components -> {OUTPUT_DIR}")
    print("=" * 92)

    for filename, builder_fn in COMPONENTS:
        clear_scene()
        pal = create_palette()
        builder_fn(pal)
        out_path = os.path.join(OUTPUT_DIR, filename)
        export_glb(out_path)
        info = inspect_glb(out_path)
        results.append(info)

        if info["bytes"] <= 5120:
            errors.append(f"{filename}: file too small ({info['bytes']} B <= 5 KB)")
        if info["tris"] < 80:
            errors.append(f"{filename}: suspiciously low tri count ({info['tris']})")
        if filename.startswith("part_cam_"):
            if "CameraAssembly" not in info["nodes"] or "VtxAssembly" not in info["nodes"]:
                errors.append(f"{filename}: missing CameraAssembly/VtxAssembly nodes ({info['nodes']})")

        print(
            f"[OK] {info['file']:<32} | {info['bytes']:>7} B | {info['tris']:>5} tris | "
            f"mats={info['materials']:>2} | nodes={info['nodes']}"
        )

    print("=" * 92)
    total_bytes = sum(r["bytes"] for r in results)
    total_tris = sum(r["tris"] for r in results)
    print(f"Exported {len(results)} GLB components | Total size: {total_bytes:,} B | Total unique tris: {total_tris:,}")
    print("=" * 92)

    if errors:
        print("COMPONENT EXPORT ERRORS:")
        for e in errors:
            print("  -", e)
        sys.exit(1)

    print("ALL 23 MODULAR DRONE COMPONENT GLBs BUILT AND VERIFIED SUCCESSFULLY.")


if __name__ == "__main__":
    main()
