"""EAS Pekan 13 — model Blender buatan Kelompok 1 untuk scene "Outpost-13 Workshop".

Script ini membangun seluruh prop pendukung scene secara prosedural (bmesh), lalu
mengekspor tiap prop sebagai FBX siap pakai di Unity URP:

    blender -b --factory-startup --python EAS/blender/build_eas_props.py

Konvensi yang dipakai supaya hasil import di Unity rapi (dicek ulang di Unity):

- Satuan meter, skala 1. Ekspor FBX memakai "Apply Scalings: FBX All", Forward -Z,
  Up Y, dan "Apply Transform" sehingga di Unity Scale = 1 dan Rotation = 0.
- Pivot di tengah-bawah (menempel lantai). Pintu: pivot di engsel. Lampu gantung:
  pivot di titik gantung (plafon).
- Satu object = satu material. Nama object berakhiran ``__<kunci>`` (mis. ``Workbench__wood``)
  dan builder Unity memasang material URP berdasarkan kunci tersebut.
- UV memakai box projection dalam satuan meter (1 UV = 1 m) sehingga ukuran pola
  texture konsisten antar objek. Panel layar/papan nama memakai UV 0..1 penuh.
- Empty ``Front`` menandai arah depan prop, ``LightAnchor`` menandai posisi light.
- Lightmap UV (UV2) dibuat oleh Unity (Generate Lightmap UVs) lewat AssetPostprocessor.

Selain prop baru, Sci-Fi Crate (Pertemuan 9/10, buatan kelompok) dan Metal Toolbox
(Poly Haven, CC0) dikonversi dari glTF ke FBX dengan skala dan pivot yang dibenarkan.

Output:
    EAS/Assets/EAS/Models/*.fbx
    EAS/blender/EAS_Kelompok1_Props.blend
    EAS/docs/img/props_lineup.png
"""

import math
import os

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
EAS = os.path.dirname(HERE)
REPO = os.path.dirname(EAS)
MODELS = os.path.join(EAS, "Assets", "EAS", "Models")
DOCS_IMG = os.path.join(EAS, "docs", "img")
P10 = os.path.join(REPO, "components", "praktikum", "pertemuan-10")
CRATE_GLB = os.path.join(REPO, "public", "praktikum-10", "crate.glb")
TOOLBOX_GLTF = os.path.join(P10, "extra", "metal_toolbox_1k.gltf")

# Kunci material -> warna preview di Blender (material final dibuat di Unity).
PREVIEW = {
    "wood": (0.45, 0.28, 0.14, 1), "metal": (0.7, 0.7, 0.72, 1), "metal_dark": (0.12, 0.13, 0.15, 1),
    "paint": (0.85, 0.42, 0.08, 1), "door": (0.20, 0.32, 0.40, 1), "bark": (0.25, 0.16, 0.10, 1),
    "leaves": (0.16, 0.38, 0.12, 1), "glow": (1.0, 0.8, 0.5, 1), "glow_cyan": (0.2, 0.9, 1.0, 1),
    "screen": (0.1, 0.4, 0.6, 1), "sign": (1.0, 0.5, 0.1, 1), "switch": (0.7, 0.1, 0.08, 1),
    "led": (0.2, 1.0, 0.3, 1), "barrel": (0.55, 0.12, 0.08, 1), "pod": (0.85, 0.85, 0.85, 1),
    "crate": (0.2, 0.35, 0.6, 1), "toolbox": (0.6, 0.1, 0.1, 1),
}
FULL_UV_KEYS = {"screen", "sign"}


def log(msg):
    print(f"[EAS-blender] {msg}", flush=True)


bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0
SCENE = bpy.context.scene
SCENE.unit_settings.system = "METRIC"
SCENE.unit_settings.scale_length = 1.0
MATS = {}


def material(key):
    if key not in MATS:
        m = bpy.data.materials.new(f"M_{key}")
        m.diffuse_color = PREVIEW.get(key, (0.8, 0.8, 0.8, 1))
        m.use_nodes = True
        bsdf = m.node_tree.nodes.get("Principled BSDF")
        if bsdf:
            bsdf.inputs["Base Color"].default_value = m.diffuse_color
            if key.startswith("glow") or key in ("screen", "sign", "led"):
                bsdf.inputs["Emission Color"].default_value = m.diffuse_color
                bsdf.inputs["Emission Strength"].default_value = 4.0
            if key in ("metal", "metal_dark"):
                bsdf.inputs["Metallic"].default_value = 1.0
                bsdf.inputs["Roughness"].default_value = 0.35
        MATS[key] = m
    return MATS[key]


# ---------------------------------------------------------------------------
# primitive helpers (bmesh, ukuran dalam meter, langsung di posisi akhir)
# ---------------------------------------------------------------------------
class Part:
    def __init__(self, key, bm, smooth=False):
        self.key, self.bm, self.smooth = key, bm, smooth


def _transform(bm, loc, rot):
    if rot != (0, 0, 0):
        bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Euler(rot, "XYZ").to_matrix())
    bmesh.ops.translate(bm, verts=bm.verts, vec=Vector(loc))


def box(key, size, loc, rot=(0, 0, 0), bevel=0.0):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=Vector(size), verts=bm.verts)
    if bevel > 0:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, offset_type="OFFSET",
                        segments=1, profile=0.5, affect="EDGES", clamp_overlap=True)
    _transform(bm, loc, rot)
    return Part(key, bm)


def cylinder(key, radius, depth, loc, rot=(0, 0, 0), segments=24, radius_top=None):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segments,
                          radius1=radius, radius2=radius if radius_top is None else radius_top, depth=depth)
    _transform(bm, loc, rot)
    return Part(key, bm, smooth=True)


def ico(key, radius, loc, scale=(1, 1, 1), subdiv=1):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=radius)
    bmesh.ops.scale(bm, vec=Vector(scale), verts=bm.verts)
    _transform(bm, loc, (0, 0, 0))
    return Part(key, bm)


def sphere(key, radius, loc, scale=(1, 1, 1)):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=32, v_segments=16, radius=radius)
    bmesh.ops.scale(bm, vec=Vector(scale), verts=bm.verts)
    _transform(bm, loc, (0, 0, 0))
    return Part(key, bm, smooth=True)


def panel(key, width, height, loc, facing="-Y"):
    """Bidang tegak dengan UV 0..1 penuh, menghadap -Y (depan prop)."""
    bm = bmesh.new()
    w, h = width / 2, height / 2
    vs = [bm.verts.new(v) for v in ((-w, 0, -h), (w, 0, -h), (w, 0, h), (-w, 0, h))]
    face = bm.faces.new(vs)
    uv = bm.loops.layers.uv.new("UVMap")
    for loop, coord in zip(face.loops, ((0, 0), (1, 0), (1, 1), (0, 1))):
        loop[uv].uv = coord
    bm.normal_update()
    if face.normal.y > 0:  # pastikan normal menghadap -Y
        bmesh.ops.reverse_faces(bm, faces=[face])
    _transform(bm, loc, (0, 0, 0))
    return Part(key, bm)


def box_project_uv(bm):
    """UV box projection dalam meter: 1 unit UV = 1 m di dunia."""
    uv = bm.loops.layers.uv.verify()
    for face in bm.faces:
        n = face.normal
        ax = max(range(3), key=lambda i: abs(n[i]))
        for loop in face.loops:
            p = loop.vert.co
            if ax == 0:
                loop[uv].uv = (p.y * (1 if n.x > 0 else -1), p.z)
            elif ax == 1:
                loop[uv].uv = (p.x * (-1 if n.y > 0 else 1), p.z)
            else:
                loop[uv].uv = (p.x, p.y)


def build_prop(name, parts, anchors=None, front=(0, -1, 0)):
    """Gabungkan part per kunci material -> object '<name>__<key>' di bawah empty '<name>'."""
    coll = bpy.data.collections.new(name)
    SCENE.collection.children.link(coll)
    root = bpy.data.objects.new(name, None)
    root.empty_display_type = "PLAIN_AXES"
    coll.objects.link(root)

    by_key = {}
    for p in parts:
        by_key.setdefault(p.key, []).append(p)
    for key, plist in by_key.items():
        bm = bmesh.new()
        smooth_flags = []
        for p in plist:
            me_tmp = bpy.data.meshes.new("tmp")
            p.bm.to_mesh(me_tmp)
            p.bm.free()
            before = len(bm.faces)
            bm.from_mesh(me_tmp)
            bpy.data.meshes.remove(me_tmp)
            smooth_flags += [p.smooth] * (len(bm.faces) - before)
        bm.normal_update()
        if key not in FULL_UV_KEYS:
            box_project_uv(bm)
        bm.faces.ensure_lookup_table()
        for f, s in zip(bm.faces, smooth_flags):
            f.smooth = s
        me = bpy.data.meshes.new(f"{name}__{key}")
        bm.to_mesh(me)
        bm.free()
        me.materials.append(material(key))
        obj = bpy.data.objects.new(f"{name}__{key}", me)
        coll.objects.link(obj)
        obj.parent = root

    for anchor_name, loc in (anchors or {}).items():
        e = bpy.data.objects.new(f"{name}_{anchor_name}" if anchor_name != "Front" else f"{name}_Front", None)
        e.empty_display_size = 0.1
        e.location = loc
        coll.objects.link(e)
        e.parent = root
    fr = bpy.data.objects.new(f"{name}_Front", None)
    fr.location = front
    fr.empty_display_size = 0.1
    coll.objects.link(fr)
    fr.parent = root
    return root, coll


# ---------------------------------------------------------------------------
# definisi prop
# ---------------------------------------------------------------------------
def workbench():
    p = [box("wood", (2.0, 0.8, 0.06), (0, 0, 0.89), bevel=0.008),
         box("wood", (1.9, 0.7, 0.03), (0, 0, 0.22)),
         box("metal_dark", (2.0, 0.03, 0.9), (0, 0.385, 1.37)),
         box("metal_dark", (0.06, 0.05, 0.06), (-0.6, 0.35, 1.45)),
         box("metal_dark", (0.06, 0.05, 0.06), (0.4, 0.35, 1.6)),
         box("wood", (0.5, 0.6, 0.25), (0.62, -0.05, 0.71), bevel=0.005),
         box("metal", (0.18, 0.03, 0.03), (0.62, -0.36, 0.71))]
    for x in (-0.95, 0.95):
        for y in (-0.35, 0.35):
            p.append(box("metal", (0.06, 0.06, 0.86), (x, y, 0.43)))
    return build_prop("Workbench", p)


def lamp_post():
    p = [cylinder("metal_dark", 0.2, 0.3, (0, 0, 0.15)),
         cylinder("metal", 0.06, 3.2, (0, 0, 1.75), segments=16),
         box("metal", (0.75, 0.06, 0.06), (0.36, 0, 3.3)),
         box("metal_dark", (0.42, 0.28, 0.12), (0.62, 0, 3.24), bevel=0.01),
         box("glow", (0.34, 0.2, 0.03), (0.62, 0, 3.17))]
    return build_prop("LampPost", p, anchors={"LightAnchor": (0.62, 0, 3.05)})


def ceiling_lamp():
    p = [box("metal_dark", (1.3, 0.32, 0.08), (0, 0, -0.62), bevel=0.01),
         box("glow", (1.2, 0.24, 0.02), (0, 0, -0.67)),
         cylinder("metal", 0.01, 0.58, (-0.5, 0, -0.29), segments=8),
         cylinder("metal", 0.01, 0.58, (0.5, 0, -0.29), segments=8)]
    return build_prop("CeilingLamp", p, anchors={"LightAnchor": (0, 0, -0.75)})


def terminal():
    p = [box("paint", (0.7, 0.5, 0.95), (0, 0.05, 0.475), bevel=0.02),
         box("metal_dark", (0.9, 0.55, 0.08), (0, -0.12, 0.98), rot=(math.radians(18), 0, 0), bevel=0.01),
         box("metal_dark", (1.0, 0.1, 0.68), (0, 0.22, 1.5), bevel=0.015),
         cylinder("metal", 0.05, 0.35, (0, 0.27, 1.08), segments=12),
         panel("screen", 0.9, 0.5625, (0, 0.165, 1.5)),
         box("led", (0.05, 0.02, 0.05), (0.25, -0.2, 0.75))]
    return build_prop("Terminal", p)


def shelf():
    p = []
    for x in (-0.78, 0.78):
        for y in (-0.23, 0.23):
            p.append(box("metal_dark", (0.05, 0.05, 2.0), (x, y, 1.0)))
    for z in (0.12, 0.7, 1.28, 1.86):
        p.append(box("wood", (1.6, 0.5, 0.03), (0, 0, z)))
        p.append(box("metal", (1.6, 0.03, 0.05), (0, -0.25, z - 0.02)))
    return build_prop("Shelf", p)


def barrel():
    p = [cylinder("barrel", 0.3, 0.9, (0, 0, 0.45))]
    for z in (0.18, 0.72):
        p.append(cylinder("metal", 0.31, 0.04, (0, 0, z)))
    p.append(cylinder("metal_dark", 0.27, 0.01, (0, 0, 0.905)))
    return build_prop("Barrel", p)


def wood_crate():
    s, t = 0.8, 0.07
    p = [box("wood", (s - 0.02, s - 0.02, s - 0.02), (0, 0, s / 2))]
    h = s / 2
    for a in (-1, 1):
        for b in (-1, 1):
            p.append(box("wood", (s, t, t), (0, a * (h - t / 2 + 0.005), h + b * (h - t / 2))))
            p.append(box("wood", (t, s, t), (a * (h - t / 2 + 0.005), 0, h + b * (h - t / 2))))
            p.append(box("wood", (t, t, s), (a * (h - t / 2 + 0.005), b * (h - t / 2 + 0.005), h)))
    p.append(box("wood", (t, 0.02, s * 1.25), (0, -h - 0.005, h), rot=(0, math.radians(45), 0)))
    return build_prop("WoodCrate", p)


def tree():
    p = [cylinder("bark", 0.16, 2.4, (0, 0, 1.2), segments=10, radius_top=0.09),
         ico("leaves", 1.1, (0, 0, 2.6), scale=(1, 1, 0.85)),
         ico("leaves", 0.85, (0.45, 0.2, 3.2), scale=(1, 1, 0.9)),
         ico("leaves", 0.7, (-0.35, -0.25, 3.5))]
    return build_prop("Tree", p)


def fence():
    p = [box("wood", (0.1, 0.1, 1.1), (-0.95, 0, 0.55)), box("wood", (0.1, 0.1, 1.1), (0.95, 0, 0.55)),
         box("wood", (2.0, 0.04, 0.12), (0, 0, 0.45)), box("wood", (2.0, 0.04, 0.12), (0, 0, 0.85))]
    return build_prop("FencePanel", p)


def signboard():
    p = [box("metal", (0.08, 0.08, 2.6), (-1.1, 0, 1.3)), box("metal", (0.08, 0.08, 2.6), (1.1, 0, 1.3)),
         box("metal_dark", (2.5, 0.12, 0.72), (0, 0, 2.25), bevel=0.01),
         panel("sign", 2.36, 0.59, (0, -0.061, 2.25))]
    return build_prop("Signboard", p, anchors={"LightAnchor": (0, -0.9, 2.25)})


def hover_pod():
    p = [cylinder("metal", 0.95, 0.18, (0, 0, 0.09), segments=40),
         cylinder("glow_cyan", 0.97, 0.03, (0, 0, 0.17), segments=40),
         sphere("pod", 0.55, (0, 0, 0.95), scale=(2.6, 1.3, 0.75)),
         sphere("metal_dark", 0.3, (0, -0.25, 1.2), scale=(1.4, 1.1, 0.8))]
    for x in (-1.25, 1.25):
        p.append(cylinder("metal", 0.14, 0.5, (x, 0, 0.9), rot=(math.radians(90), 0, 0), segments=16))
        p.append(cylinder("glow_cyan", 0.1, 0.02, (x, 0.26, 0.9), rot=(math.radians(90), 0, 0), segments=16))
    return build_prop("HoverPod", p)


def door():
    p = [box("door", (1.2, 0.08, 2.3), (0.6, 0, 1.15), bevel=0.01),
         box("glow_cyan", (0.08, 0.09, 1.6), (1.0, 0, 1.15)),
         box("metal", (0.04, 0.12, 0.3), (1.05, 0, 1.05))]
    return build_prop("Door", p)


def wall_switch():
    p = [box("metal_dark", (0.2, 0.04, 0.3), (0, 0, 0)),
         box("led", (0.03, 0.02, 0.03), (0.06, -0.025, 0.11))]
    root, coll = build_prop("WallSwitch", p)
    # tuas dibuat object terpisah supaya bisa diputar script saat on/off
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=Vector((0.05, 0.06, 0.12)), verts=bm.verts)
    bmesh.ops.translate(bm, vec=Vector((0, -0.03, 0.04)), verts=bm.verts)
    box_project_uv(bm)
    me = bpy.data.meshes.new("WallSwitch_Lever__switch")
    bm.to_mesh(me)
    bm.free()
    me.materials.append(material("switch"))
    lever = bpy.data.objects.new("WallSwitch_Lever__switch", me)
    coll.objects.link(lever)
    lever.parent = root
    return root, coll


# ---------------------------------------------------------------------------
# aset dari pertemuan sebelumnya: konversi glTF -> FBX dengan skala/pivot yang dibenarkan
# ---------------------------------------------------------------------------
def import_joined(path, name, key, scale):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    new_names = [o.name for o in new]
    meshes = [o for o in new if o.type == "MESH"]
    # terapkan parent transform, lalu gabung jadi satu mesh
    for o in meshes:
        mw = o.matrix_world.copy()
        o.parent = None
        o.matrix_world = mw
    bpy.ops.object.select_all(action="DESELECT")
    for o in meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    for n in new_names:
        o = bpy.data.objects.get(n)
        if o is not None and o != obj:
            bpy.data.objects.remove(o)
    obj.scale = (scale, scale, scale)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    # pivot: tengah bawah
    xs = [v.co.x for v in obj.data.vertices]
    ys = [v.co.y for v in obj.data.vertices]
    zs = [v.co.z for v in obj.data.vertices]
    offset = Vector(((min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2, min(zs)))
    obj.data.transform(Matrix.Translation(-offset))
    obj.location = (0, 0, 0)
    obj.data.materials.clear()
    obj.data.materials.append(material(key))
    obj.name = obj.data.name = f"{name}__{key}"
    dims = (max(xs) - min(xs), max(ys) - min(ys), max(zs) - min(zs))
    log(f"{name}: {len(obj.data.polygons)} faces, size {tuple(round(d, 2) for d in dims)} m")

    coll = bpy.data.collections.new(name)
    SCENE.collection.children.link(coll)
    for c in obj.users_collection:
        c.objects.unlink(obj)
    coll.objects.link(obj)
    root = bpy.data.objects.new(name, None)
    coll.objects.link(root)
    obj.parent = root
    fr = bpy.data.objects.new(f"{name}_Front", None)
    fr.location = (0, -1, 0)
    coll.objects.link(fr)
    fr.parent = root
    return root, coll


# ---------------------------------------------------------------------------
# ekspor
# ---------------------------------------------------------------------------
def export_fbx(root, coll):
    bpy.ops.object.select_all(action="DESELECT")
    for o in coll.objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = root
    path = os.path.join(MODELS, f"{root.name}.fbx")
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={"EMPTY", "MESH"},
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", global_scale=1.0,
        axis_forward="-Z", axis_up="Y", bake_space_transform=True,
        mesh_smooth_type="FACE", use_mesh_modifiers=True, add_leaf_bones=False,
        bake_anim=False, path_mode="STRIP")
    log(f"exported {os.path.relpath(path, EAS)}")


def main():
    os.makedirs(MODELS, exist_ok=True)
    os.makedirs(DOCS_IMG, exist_ok=True)
    props = [workbench(), lamp_post(), ceiling_lamp(), terminal(), shelf(), barrel(), wood_crate(),
             tree(), fence(), signboard(), hover_pod(), door(), wall_switch(),
             import_joined(CRATE_GLB, "SciFiCrate", "crate", 0.3),
             import_joined(TOOLBOX_GLTF, "MetalToolbox", "toolbox", 1.0)]
    for root, coll in props:
        export_fbx(root, coll)

    # tata semua prop berjajar untuk file .blend dan render dokumentasi
    x = 0.0
    for root, coll in props:
        width = max((max(abs(v.co.x) for v in o.data.vertices) for o in coll.objects if o.type == "MESH"), default=1)
        x += width + 0.4
        root.location = (x, 0, 0)
        x += width + 0.4
    blend = os.path.join(HERE, "EAS_Kelompok1_Props.blend")
    render_lineup(x)
    bpy.ops.wm.save_as_mainfile(filepath=blend)
    log(f"saved {os.path.relpath(blend, EAS)}")


def render_lineup(total_width):
    cam_data = bpy.data.cameras.new("LineupCam")
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = total_width * 1.02
    cam = bpy.data.objects.new("LineupCam", cam_data)
    SCENE.collection.objects.link(cam)
    cam.location = (total_width / 2, -30, 9)
    cam.rotation_euler = (math.radians(78), 0, 0)
    SCENE.camera = cam
    sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN"))
    sun.data.energy = 3.5
    sun.rotation_euler = (math.radians(50), math.radians(10), math.radians(30))
    SCENE.collection.objects.link(sun)
    world = bpy.data.worlds.new("World")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.32, 0.36, 0.42, 1)
    SCENE.world = world
    SCENE.render.resolution_x, SCENE.render.resolution_y = 2400, 700
    SCENE.render.filepath = os.path.join(DOCS_IMG, "props_lineup.png")
    try:
        SCENE.render.engine = "BLENDER_EEVEE"
        bpy.ops.render.render(write_still=True)
    except Exception as exc:  # GPU tidak tersedia -> workbench
        log(f"eevee gagal ({exc}), pakai workbench")
        SCENE.render.engine = "BLENDER_WORKBENCH"
        SCENE.display.shading.color_type = "MATERIAL"
        bpy.ops.render.render(write_still=True)
    log("rendered docs/img/props_lineup.png")


main()
