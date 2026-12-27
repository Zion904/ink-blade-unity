"""Procedural stylized wuxia asset generator for InkBlade Unity 3D (Blender 5.3.1+)."""

from pathlib import Path
import math
import shutil

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector

REPO_ROOT = Path(__file__).resolve().parents[2]
BLEND_OUT = REPO_ROOT / "blender" / "source" / "ink_blade_assets.blend"
EXPORTS_DIR = REPO_ROOT / "blender" / "exports"
UNITY_ART = REPO_ROOT / "unity" / "Assets" / "_Project" / "Art"

# Exact ink-wash xuan-paper palette (linear-friendly base RGB, roughness, metallic).
MAT_SPECS = {
    "Mat_Ink_RicePaper":   ((0.929, 0.910, 0.863, 1.0), 0.88, 0.00),
    "Mat_Ink_Black":       ((0.133, 0.145, 0.165, 1.0), 0.72, 0.05),
    "Mat_Ink_DarkTeal":    ((0.169, 0.208, 0.220, 1.0), 0.76, 0.02),
    "Mat_Ink_BambooGreen": ((0.290, 0.420, 0.325, 1.0), 0.68, 0.00),
    "Mat_Ink_BambooWood":  ((0.420, 0.353, 0.282, 1.0), 0.80, 0.00),
    "Mat_Ink_Vermilion":   ((0.722, 0.231, 0.180, 1.0), 0.66, 0.00),
    "Mat_Ink_BladeSteel":  ((0.831, 0.847, 0.863, 1.0), 0.26, 0.85),
    "Mat_Ink_GoldTrim":    ((0.788, 0.659, 0.361, 1.0), 0.34, 0.78),
    "Mat_Ink_Stone":       ((0.365, 0.365, 0.349, 1.0), 0.90, 0.00),
    "Mat_Ink_LanternGlow": ((0.960, 0.905, 0.760, 1.0), 0.40, 0.00),
}

EXPORT_DEST = {
    "Samurai_Player": "Characters",
    "Ronin_Enemy": "Characters",
    "Weapon_Katana": "Weapons",
    "Weapon_Sheath": "Weapons",
    "Weapon_Odachi": "Weapons",
    "Env_ToriiGate": "Environment",
    "Env_StoneLantern": "Environment",
    "Env_BambooStalk": "Environment",
    "Env_BambooCanopy": "Environment",
}


def srgb_to_linear(c: float) -> float:
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def clear_scene() -> None:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0


def build_materials() -> dict:
    mats = {}
    for name, (rgba, rough, metal) in MAT_SPECS.items():
        mat = bpy.data.materials.new(name=name)
        mat.use_nodes = True
        bsdf = mat.node_tree.nodes.get("Principled BSDF")
        if bsdf:
            lin = (srgb_to_linear(rgba[0]), srgb_to_linear(rgba[1]), srgb_to_linear(rgba[2]), 1.0)
            bsdf.inputs["Base Color"].default_value = lin
            bsdf.inputs["Roughness"].default_value = rough
            bsdf.inputs["Metallic"].default_value = metal
            if name == "Mat_Ink_LanternGlow" and "Emission Color" in bsdf.inputs:
                bsdf.inputs["Emission Color"].default_value = lin
                bsdf.inputs["Emission Strength"].default_value = 1.4
        mats[name] = mat
    return mats


def create_mesh_builder(name: str, mats: dict):
    bm = bmesh.new()
    mat_list = list(mats.keys())
    mat_idx = {k: i for i, k in enumerate(mat_list)}
    return bm, mat_list, mat_idx, name


def add_faces_with_mat(bm, faces, mat_index: int, smooth: bool = False) -> None:
    for f in faces:
        f.material_index = mat_index
        f.smooth = smooth


def add_box(bm, mat_index: int, size, loc=(0, 0, 0), rot=(0, 0, 0), bevel: float = 0.0) -> None:
    sx, sy, sz = size
    mat = Matrix.Translation(loc) @ Euler(rot, "XYZ").to_matrix().to_4x4() @ Matrix.Diagonal((sx, sy, sz, 1.0))
    res = bmesh.ops.create_cube(bm, size=1.0, matrix=mat)
    verts = res["verts"]
    vert_set = set(verts)
    faces = [f for f in bm.faces if all(v in vert_set for v in f.verts)]
    add_faces_with_mat(bm, faces, mat_index, False)
    if bevel > 0.0:
        edges = [e for e in bm.edges if e.verts[0] in vert_set and e.verts[1] in vert_set]
        b_res = bmesh.ops.bevel(bm, geom=edges, offset=bevel, segments=1, affect="EDGES", clamp_overlap=True)
        add_faces_with_mat(bm, b_res["faces"], mat_index, False)


def add_cone(bm, mat_index: int, r1: float, r2: float, depth: float, segs: int = 12,
             loc=(0, 0, 0), rot=(0, 0, 0), scale=(1, 1, 1), smooth: bool = True) -> None:
    xform = (
        Matrix.Translation(loc)
        @ Euler(rot, "XYZ").to_matrix().to_4x4()
        @ Matrix.Diagonal((scale[0], scale[1], scale[2], 1.0))
    )
    res = bmesh.ops.create_cone(
        bm, cap_ends=True, cap_tris=False, segments=segs, radius1=r1, radius2=r2, depth=depth, matrix=xform
    )
    vert_set = set(res["verts"])
    faces = [f for f in bm.faces if all(v in vert_set for v in f.verts)]
    add_faces_with_mat(bm, faces, mat_index, smooth)


def add_loft(bm, mat_index: int, rings: list, closed_caps: bool = True, smooth: bool = False) -> None:
    """Loft a list of vertex coordinate rings of identical length."""
    bm_rings = [[bm.verts.new(p) for p in ring] for ring in rings]
    n = len(bm_rings[0])
    new_faces = []
    for r_idx in range(len(bm_rings) - 1):
        r0, r1 = bm_rings[r_idx], bm_rings[r_idx + 1]
        for i in range(n):
            j = (i + 1) % n
            f = bm.faces.new((r0[i], r0[j], r1[j], r1[i]))
            new_faces.append(f)
    if closed_caps:
        new_faces.append(bm.faces.new(list(reversed(bm_rings[0]))))
        new_faces.append(bm.faces.new(bm_rings[-1]))
    add_faces_with_mat(bm, new_faces, mat_index, smooth)


def add_kasa_hat(bm, mat_hat: int, mat_knot: int, z_rim: float, radius: float, height: float,
                 segs: int = 16, notch_back: bool = False) -> None:
    rings = []
    profile = [(radius, 0.0), (radius * 0.68, height * 0.42), (radius * 0.34, height * 0.80), (0.04, height)]
    for p_idx, (rad, dz) in enumerate(profile):
        ring = []
        for i in range(segs):
            a = 2.0 * math.pi * i / segs
            r = rad
            if notch_back and p_idx == 0 and math.sin(a) > 0.72:
                r *= 0.84
            # Slight wavy arch down at front/back edges.
            dip = -0.018 * math.cos(2.0 * a) if p_idx == 0 else 0.0
            ring.append((math.cos(a) * r, math.sin(a) * r, z_rim + dz + dip))
        rings.append(ring)
    add_loft(bm, mat_hat, rings, closed_caps=True, smooth=False)
    # Inner dark rim ring for silhouette depth.
    add_cone(bm, mat_knot, radius * 0.44, radius * 0.42, 0.04, segs=12, loc=(0, 0, z_rim - 0.01), smooth=False)
    add_cone(bm, mat_knot, 0.06, 0.03, 0.045, segs=8, loc=(0, 0, z_rim + height + 0.01), smooth=False)


def finalize_object(bm, mat_list: list, mats: dict, name: str):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name + "_Mesh")
    bm.to_mesh(mesh)
    bm.free()
    for m_name in mat_list:
        mesh.materials.append(mats[m_name])
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.location = (0.0, 0.0, 0.0)
    obj.rotation_euler = (0.0, 0.0, 0.0)
    obj.scale = (1.0, 1.0, 1.0)
    return obj


def build_samurai_player(mats: dict):
    bm, mat_list, mi, name = create_mesh_builder("Samurai_Player", mats)
    # Feet (Tabi / Waraji) strictly resting on Z = 0.
    for sx in (-0.115, 0.115):
        add_box(bm, mi["Mat_Ink_RicePaper"], (0.095, 0.22, 0.065), (sx, -0.04, 0.0325), bevel=0.008)
        add_cone(bm, mi["Mat_Ink_Black"], 0.055, 0.062, 0.22, 8, (sx, 0.0, 0.17), smooth=False)

    # Pleated wide Hakama trousers (Z: 0.18 -> 0.90).
    for sx in (-0.125, 0.125):
        add_cone(bm, mi["Mat_Ink_Black"], 0.155, 0.115, 0.72, 8, (sx, 0.0, 0.54), scale=(1.05, 1.25, 1.0), smooth=False)
    add_cone(bm, mi["Mat_Ink_Black"], 0.24, 0.18, 0.26, 10, (0, 0, 0.84), scale=(1.15, 0.86, 1.0), smooth=False)

    # Obi sash & subtle gold buckle.
    add_cone(bm, mi["Mat_Ink_Black"], 0.20, 0.195, 0.14, 10, (0, 0, 0.96), scale=(1.15, 0.84, 1.0), smooth=False)
    add_box(bm, mi["Mat_Ink_GoldTrim"], (0.09, 0.04, 0.065), (0, -0.168, 0.96), bevel=0.006)

    # Dark-teal Haori coat torso & crisp rice-paper inner collar (Z: 0.96 -> 1.38).
    add_cone(bm, mi["Mat_Ink_DarkTeal"], 0.21, 0.245, 0.42, 10, (0, 0, 1.18), scale=(1.18, 0.82, 1.0), smooth=False)
    add_box(bm, mi["Mat_Ink_RicePaper"], (0.14, 0.08, 0.22), (0, -0.145, 1.27), rot=(0.12, 0, 0), bevel=0.008)
    # Shoulder flares & wide Haori sleeves.
    for sx in (-1.0, 1.0):
        add_box(bm, mi["Mat_Ink_DarkTeal"], (0.18, 0.24, 0.34), (sx * 0.275, 0.0, 1.16), rot=(0.08, sx * -0.20, 0), bevel=0.015)
        add_box(bm, mi["Mat_Ink_Black"], (0.09, 0.10, 0.16), (sx * 0.31, -0.06, 0.95), rot=(0.25, 0, 0), bevel=0.01)

    # Neck, masked head & hair knot.
    add_cone(bm, mi["Mat_Ink_Black"], 0.065, 0.058, 0.11, 8, (0, 0, 1.42), smooth=False)
    add_cone(bm, mi["Mat_Ink_RicePaper"], 0.088, 0.095, 0.18, 10, (0, -0.01, 1.54), scale=(0.95, 1.08, 1.0), smooth=True)
    # Dark cloth mask covering lower face + headband.
    add_cone(bm, mi["Mat_Ink_Black"], 0.096, 0.094, 0.10, 10, (0, -0.016, 1.50), scale=(0.98, 1.12, 1.0), smooth=False)

    # Curved woven bamboo Kasa hat topping cleanly at Z = 1.75m.
    add_kasa_hat(bm, mi["Mat_Ink_BambooWood"], mi["Mat_Ink_Black"], z_rim=1.56, radius=0.35, height=0.17, segs=16)
    obj = finalize_object(bm, mat_list, mats, name)
    return normalize_height_to(obj, 1.75)


def build_ronin_enemy(mats: dict):
    bm, mat_list, mi, name = create_mesh_builder("Ronin_Enemy", mats)
    # Heavier wider stance resting on Z = 0.
    for sx in (-0.145, 0.145):
        add_box(bm, mi["Mat_Ink_Black"], (0.11, 0.24, 0.07), (sx, -0.04, 0.035), bevel=0.008)
        add_cone(bm, mi["Mat_Ink_Black"], 0.065, 0.072, 0.24, 8, (sx, 0.0, 0.18), smooth=False)

    for sx in (-0.15, 0.15):
        add_cone(bm, mi["Mat_Ink_Black"], 0.18, 0.13, 0.74, 8, (sx, 0.0, 0.55), scale=(1.08, 1.25, 1.0), smooth=False)
    add_cone(bm, mi["Mat_Ink_Black"], 0.27, 0.21, 0.28, 10, (0, 0, 0.86), scale=(1.18, 0.88, 1.0), smooth=False)

    # Bold vermilion Obi & dramatic rear sash tails.
    add_cone(bm, mi["Mat_Ink_Vermilion"], 0.22, 0.215, 0.15, 10, (0, 0, 0.99), scale=(1.18, 0.88, 1.0), smooth=False)
    for sx, ang in ((-0.07, 0.20), (0.08, -0.14)):
        add_box(bm, mi["Mat_Ink_Vermilion"], (0.075, 0.025, 0.44), (sx, 0.22, 0.78), rot=(0.24, ang, 0), bevel=0.004)

    # Broad tattered Ronin cloak/haori shoulders.
    add_cone(bm, mi["Mat_Ink_Black"], 0.24, 0.29, 0.44, 10, (0, 0, 1.21), scale=(1.22, 0.88, 1.0), smooth=False)
    add_cone(bm, mi["Mat_Ink_Black"], 0.34, 0.25, 0.22, 10, (0, 0.02, 1.33), scale=(1.22, 0.92, 1.0), smooth=False)
    for sx in (-1.0, 1.0):
        add_box(bm, mi["Mat_Ink_Black"], (0.20, 0.26, 0.38), (sx * 0.31, 0.0, 1.15), rot=(0.08, sx * -0.24, 0), bevel=0.015)

    # Head & face shadow.
    add_cone(bm, mi["Mat_Ink_Black"], 0.092, 0.096, 0.20, 10, (0, -0.01, 1.54), smooth=False)

    # Extra-wide notched bamboo-green Ronin hat (diameter 0.82m), topping cleanly at Z = 1.80m.
    add_kasa_hat(bm, mi["Mat_Ink_BambooGreen"], mi["Mat_Ink_Black"], z_rim=1.59, radius=0.41, height=0.19, segs=16, notch_back=True)
    obj = finalize_object(bm, mat_list, mats, name)
    return normalize_height_to(obj, 1.80)


def build_curved_blade(bm, mat_blade: int, y_start: float, y_end: float, width: float, thickness: float, curve: float, segs: int = 8) -> None:
    """Build katana/odachi blade extending along Blender -Y (Unity +Z) with gentle upward sori curve."""
    rings = []
    for i in range(segs + 1):
        t = i / segs
        y = y_start + (y_end - y_start) * t
        z_curve = curve * (t * t)
        w = width * (1.0 - 0.18 * t) if i < segs else 0.002
        th = thickness * (1.0 - 0.25 * t) if i < segs else 0.001
        if i < segs:
            # Diamond/shinogi-zukuri blade cross-section.
            rings.append([
                (0.0, y, z_curve + w * 0.52),
                (th * 0.5, y, z_curve + w * 0.12),
                (0.0, y, z_curve - w * 0.48),
                (-th * 0.5, y, z_curve + w * 0.12),
            ])
        else:
            # Sharp kissaki tip.
            rings.append([
                (0.0, y, z_curve + w * 0.5),
                (th * 0.5, y, z_curve),
                (0.0, y, z_curve - w * 0.2),
                (-th * 0.5, y, z_curve),
            ])
    add_loft(bm, mat_blade, rings, closed_caps=True, smooth=False)


def build_weapon_katana(mats: dict):
    bm, mat_list, mi, name = create_mesh_builder("Weapon_Katana", mats)
    # Grip (Tsuka) centered around origin; blade extends along Blender -Y -> Unity +Z to +0.94m.
    add_box(bm, mi["Mat_Ink_Black"], (0.024, 0.24, 0.036), (0, 0.10, 0), bevel=0.005)
    add_box(bm, mi["Mat_Ink_GoldTrim"], (0.028, 0.018, 0.040), (0, 0.22, 0), bevel=0.003)  # Kashira pommel
    add_cone(bm, mi["Mat_Ink_GoldTrim"], 0.044, 0.044, 0.012, 12, (0, -0.04, 0), rot=(math.pi * 0.5, 0, 0), scale=(0.9, 1.05, 1.0), smooth=False)  # Tsuba
    add_box(bm, mi["Mat_Ink_GoldTrim"], (0.018, 0.028, 0.032), (0, -0.056, 0), bevel=0.002)  # Habaki collar
    build_curved_blade(bm, mi["Mat_Ink_BladeSteel"], -0.05, -0.94, width=0.032, thickness=0.009, curve=0.022, segs=8)
    return finalize_object(bm, mat_list, mats, name)


def build_weapon_odachi(mats: dict):
    bm, mat_list, mi, name = create_mesh_builder("Weapon_Odachi", mats)
    # Extended two-handed grip; long blade extends along Blender -Y -> Unity +Z to +1.08m.
    add_box(bm, mi["Mat_Ink_Black"], (0.028, 0.30, 0.040), (0, 0.13, 0), bevel=0.005)
    add_box(bm, mi["Mat_Ink_GoldTrim"], (0.032, 0.020, 0.044), (0, 0.28, 0), bevel=0.003)
    add_cone(bm, mi["Mat_Ink_GoldTrim"], 0.052, 0.052, 0.014, 12, (0, -0.04, 0), rot=(math.pi * 0.5, 0, 0), scale=(0.92, 1.06, 1.0), smooth=False)
    add_box(bm, mi["Mat_Ink_GoldTrim"], (0.022, 0.032, 0.038), (0, -0.058, 0), bevel=0.002)
    build_curved_blade(bm, mi["Mat_Ink_BladeSteel"], -0.05, -1.08, width=0.038, thickness=0.011, curve=0.030, segs=10)
    return finalize_object(bm, mat_list, mats, name)


def build_weapon_sheath(mats: dict):
    bm, mat_list, mi, name = create_mesh_builder("Weapon_Sheath", mats)
    # Origin at sheath mouth (Koiguchi); extends along Blender +Y -> Unity -Z to -0.95m.
    rings = []
    segs = 8
    for i in range(segs + 1):
        t = i / segs
        y = -0.02 + 0.97 * t
        z_curve = 0.022 * (t * t)
        rings.append([
            (-0.017, y, z_curve + 0.026),
            (0.017, y, z_curve + 0.026),
            (0.017, y, z_curve - 0.026),
            (-0.017, y, z_curve - 0.026),
        ])
    add_loft(bm, mi["Mat_Ink_Black"], rings, closed_caps=True, smooth=False)
    # Gold mouth ring (Koiguchi) & end cap (Kojiri) + vermilion Sageo cord knot.
    add_box(bm, mi["Mat_Ink_GoldTrim"], (0.040, 0.036, 0.058), (0, -0.002, 0), bevel=0.004)
    add_box(bm, mi["Mat_Ink_GoldTrim"], (0.038, 0.040, 0.056), (0, 0.935, 0.021), bevel=0.004)
    add_box(bm, mi["Mat_Ink_Vermilion"], (0.046, 0.09, 0.064), (0, 0.16, 0.001), bevel=0.006)
    return finalize_object(bm, mat_list, mats, name)


def build_torii_gate(mats: dict):
    bm, mat_list, mi, name = create_mesh_builder("Env_ToriiGate", mats)
    # Stone plinths + slightly inward-battered vermilion pillars.
    for sx in (-1.0, 1.0):
        add_cone(bm, mi["Mat_Ink_Stone"], 0.34, 0.28, 0.56, 8, (sx * 2.25, 0, 0.28), smooth=False)
        add_cone(bm, mi["Mat_Ink_Vermilion"], 0.205, 0.175, 4.55, 14, (sx * 2.15, 0, 2.75), rot=(0, sx * -0.045, 0), smooth=True)
        # Pillar collar below top beam.
        add_cone(bm, mi["Mat_Ink_Black"], 0.215, 0.215, 0.12, 14, (sx * 2.06, 0, 4.86), smooth=False)

    # Nuki tie beam + wedges.
    add_box(bm, mi["Mat_Ink_Vermilion"], (5.65, 0.22, 0.26), (0, 0, 3.92), bevel=0.015)
    for sx in (-1.0, 1.0):
        add_box(bm, mi["Mat_Ink_Black"], (0.14, 0.30, 0.34), (sx * 2.10, 0, 3.92), bevel=0.01)

    # Curved upturned Shimaki (vermilion) & Kasagi (ink black roof cap).
    segs = 10
    for mat_key, half_w, half_d, z_base, h in (
        ("Mat_Ink_Vermilion", 3.05, 0.22, 4.84, 0.24),
        ("Mat_Ink_Black", 3.30, 0.34, 5.06, 0.22),
    ):
        rings = []
        for i in range(segs + 1):
            t = -1.0 + 2.0 * (i / segs)
            x = half_w * t
            lift = 0.26 * (abs(t) ** 2.6)
            taper = 1.0 + 0.14 * (abs(t) ** 2)
            rings.append([
                (x, -half_d * taper, z_base + lift),
                (x, half_d * taper, z_base + lift),
                (x, half_d * taper, z_base + h + lift),
                (x, -half_d * taper, z_base + h + lift),
            ])
        add_loft(bm, mi[mat_key], rings, closed_caps=True, smooth=False)

    # Central ink plaque (Gakuzuka).
    add_box(bm, mi["Mat_Ink_Black"], (0.62, 0.18, 0.90), (0, 0, 4.44), bevel=0.015)
    add_box(bm, mi["Mat_Ink_GoldTrim"], (0.48, 0.20, 0.72), (0, 0, 4.44), bevel=0.01)
    return finalize_object(bm, mat_list, mats, name)


def build_stone_lantern(mats: dict):
    bm, mat_list, mi, name = create_mesh_builder("Env_StoneLantern", mats)
    # Hexagonal tiered Toro lantern resting on Z = 0, height ~1.75m.
    add_cone(bm, mi["Mat_Ink_Stone"], 0.38, 0.34, 0.14, 6, (0, 0, 0.07), smooth=False)
    add_cone(bm, mi["Mat_Ink_Stone"], 0.28, 0.16, 0.18, 6, (0, 0, 0.23), smooth=False)
    add_cone(bm, mi["Mat_Ink_Stone"], 0.125, 0.11, 0.56, 8, (0, 0, 0.60), smooth=False)
    add_cone(bm, mi["Mat_Ink_Stone"], 0.18, 0.32, 0.16, 6, (0, 0, 0.96), smooth=False)  # Chudai platform

    # Open firebox (Hibukuro) with 4 stone corner posts + warm glowing inner paper core.
    add_cone(bm, mi["Mat_Ink_LanternGlow"], 0.12, 0.12, 0.26, 6, (0, 0, 1.18), smooth=False)
    for sx in (-0.155, 0.155):
        for sy in (-0.155, 0.155):
            add_box(bm, mi["Mat_Ink_Stone"], (0.065, 0.065, 0.30), (sx, sy, 1.19), bevel=0.006)

    # Flared curved hexagonal roof (Kasa) & finial jewel (Hoju).
    add_cone(bm, mi["Mat_Ink_Stone"], 0.44, 0.24, 0.16, 6, (0, 0, 1.41), smooth=False)
    add_cone(bm, mi["Mat_Ink_Stone"], 0.24, 0.08, 0.14, 6, (0, 0, 1.56), smooth=False)
    add_cone(bm, mi["Mat_Ink_Stone"], 0.085, 0.02, 0.12, 8, (0, 0, 1.69), smooth=False)
    return finalize_object(bm, mat_list, mats, name)


def build_bamboo_stalk(mats: dict):
    bm, mat_list, mi, name = create_mesh_builder("Env_BambooStalk", mats)
    # Standard 1.0m modular bamboo segment, diameter 0.11m, bottom Z = 0, top Z = 1.0.
    z_stops = [0.0, 0.20, 0.22, 0.24, 0.52, 0.54, 0.56, 0.82, 0.84, 0.86, 1.0]
    radii =   [0.055, 0.053, 0.062, 0.053, 0.052, 0.061, 0.052, 0.051, 0.060, 0.051, 0.053]
    segs = 12
    rings = []
    for z, r in zip(z_stops, radii):
        rings.append([(math.cos(2.0 * math.pi * i / segs) * r, math.sin(2.0 * math.pi * i / segs) * r, z) for i in range(segs)])
    add_loft(bm, mi["Mat_Ink_BambooGreen"], rings, closed_caps=True, smooth=True)
    return finalize_object(bm, mat_list, mats, name)


def build_bamboo_canopy(mats: dict):
    bm, mat_list, mi, name = create_mesh_builder("Env_BambooCanopy", mats)
    # 3 angled twigs carrying crisp elongated curved bamboo leaf blades (~1.6m diameter).
    twig_angles = [0.2, 2.3, 4.4]
    for t_idx, yaw in enumerate(twig_angles):
        twig_len = 0.72 + (t_idx % 2) * 0.14
        cx = math.cos(yaw) * twig_len * 0.45
        cy = math.sin(yaw) * twig_len * 0.45
        add_cone(bm, mi["Mat_Ink_BambooWood"], 0.014, 0.006, twig_len, 6, (cx, cy, 0.16), rot=(0.0, 1.15, yaw), smooth=False)
        for l_idx in range(6):
            frac = 0.35 + 0.13 * l_idx
            spread = ((l_idx % 2) * 2 - 1) * (0.48 + 0.12 * (l_idx // 2))
            lyaw = yaw + spread
            lx = math.cos(yaw) * twig_len * frac + math.cos(lyaw) * 0.18
            ly = math.sin(yaw) * twig_len * frac + math.sin(lyaw) * 0.18
            lz = 0.18 + 0.06 * (l_idx % 3) - 0.03 * l_idx
            # Diamond leaf blade.
            length = 0.44 + 0.06 * (l_idx % 2)
            width = 0.085
            rot_m = Euler((0.18 * ((l_idx % 3) - 1), 0.35, lyaw), "XYZ").to_matrix()
            base_v = Vector((lx, ly, lz))
            pts = [
                base_v + rot_m @ Vector((-0.08, 0.0, 0.0)),
                base_v + rot_m @ Vector((length * 0.35, width, 0.015)),
                base_v + rot_m @ Vector((length, 0.0, -0.05)),
                base_v + rot_m @ Vector((length * 0.35, -width, 0.015)),
            ]
            f = bm.faces.new([bm.verts.new(p) for p in pts])
            f.material_index = mi["Mat_Ink_BambooGreen"]
            f.smooth = False
    return finalize_object(bm, mat_list, mats, name)


def normalize_height_to(obj, target_height: float):
    zs = [v.co.z for v in obj.data.vertices]
    min_z, max_z = min(zs), max(zs)
    cur_h = max_z - min_z
    if cur_h > 1e-5:
        scale = target_height / cur_h
        for v in obj.data.vertices:
            v.co.x *= scale
            v.co.y *= scale
            v.co.z = (v.co.z - min_z) * scale
        obj.data.update()
    return obj


def export_fbx_and_copy(obj) -> None:
    EXPORTS_DIR.mkdir(parents=True, exist_ok=True)
    fbx_path = EXPORTS_DIR / f"{obj.name}.fbx"
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    bpy.ops.export_scene.fbx(
        filepath=str(fbx_path),
        use_selection=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        bake_space_transform=True,
        object_types={"MESH"},
        use_mesh_modifiers=True,
        add_leaf_bones=False,
        bake_anim=False,
    )
    sub = EXPORT_DEST[obj.name]
    unity_dir = UNITY_ART / sub
    unity_dir.mkdir(parents=True, exist_ok=True)
    dst = unity_dir / f"{obj.name}.fbx"
    shutil.copy2(fbx_path, dst)
    print(f"[GEN] Exported {obj.name}.fbx -> {dst} ({fbx_path.stat().st_size} bytes)")


def main() -> None:
    clear_scene()
    mats = build_materials()

    assets = [
        build_samurai_player(mats),
        build_ronin_enemy(mats),
        build_weapon_katana(mats),
        build_weapon_odachi(mats),
        build_weapon_sheath(mats),
        build_torii_gate(mats),
        build_stone_lantern(mats),
        build_bamboo_stalk(mats),
        build_bamboo_canopy(mats),
    ]

    for obj in assets:
        export_fbx_and_copy(obj)

    # Arrange gallery along X-axis in the saved .blend file for visual inspection.
    offsets = [-8.0, -6.2, -4.6, -3.9, -3.2, 1.5, 6.2, 8.2, 10.2]
    for obj, x in zip(assets, offsets):
        obj.location = (x, 0.0, 0.0)

    BLEND_OUT.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(BLEND_OUT))
    print(f"[GEN] Saved {BLEND_OUT} with {len(assets)} assets.")


if __name__ == "__main__":
    main()
