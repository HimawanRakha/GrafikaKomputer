"""Pertemuan 10 — UV-Mapped PBR Sci-Fi Crate (Kelompok 1).

Continues the Pertemuan 9 asset: the crate is opened from P09_SciFi_Crate.blend,
given hand-picked seams, unwrapped, checked with a checker texture, fixed,
packed into one atlas, and textured with a Principled BSDF material driven by
five baked image maps (Base Color, Roughness, Metallic, Normal, Emission).

Every step uses the same operators / bmesh calls the UI would (the shortcut is
noted next to each step), so the workflow is reproducible:

    blender -b --factory-startup --python build_pbr_crate.py
    P10_FAST=1 blender -b ...      # 512 px maps, few samples: quick iteration

Outputs (paths relative to components/praktikum/pertemuan-10/)
  P10_Kelompok1_SciFiCrate.blend   the asset; images linked as //textures/…
  textures/crate_*.png              the five PBR maps (2048 x 2048)
  screenshots/NN_*.png              process documentation renders
  ../../../public/praktikum-10/     crate.glb, stats.json, web copies of screenshots

Tested with Blender 4.2 LTS.
"""

import json
import math
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.geometry import tessellate_polygon

HERE = os.path.dirname(os.path.abspath(__file__))
P10 = os.path.dirname(HERE)
REPO = os.path.abspath(os.path.join(P10, "..", "..", ".."))
P9_BLEND = os.path.join(REPO, "components", "praktikum", "pertemuan-9", "blender", "P09_SciFi_Crate.blend")
BLEND_PATH = os.path.join(P10, "P10_Kelompok1_SciFiCrate.blend")
TEX_DIR = os.path.join(P10, "textures")
SHOT_DIR = os.path.join(P10, "screenshots")
PUBLIC = os.path.join(REPO, "public", "praktikum-10")
for directory in (TEX_DIR, SHOT_DIR, os.path.join(PUBLIC, "screenshots")):
    os.makedirs(directory, exist_ok=True)

FAST = os.environ.get("P10_FAST") == "1"
TEX = 512 if FAST else 2048  # texture resolution of every map
MARGIN = 0.012  # pack margin as a fraction of the atlas: ~24 px at 2048
# Bake bleeds colour this far outside each island. Every object is baked with its own
# margin, so it must stay below half the pack gap or it paints over a neighbour's island.
BAKE_MARGIN = max(2, round(TEX * 0.004))  # 8 px at 2048
HERO = 1.5  # texel density multiplier for the hero islands (Challenge: Hero texel density)
RENDER_SAMPLES = 16 if FAST else 96
EPS = 1e-3

PART_NAMES = ["Crate_Body", "Side_Panel", "Handle", "Vent_Slats", "Foot_FL", "Foot_FR", "Foot_BL", "Foot_BR"]

# Body geometry from Pertemuan 9 (local coordinates, after Apply Scale).
HY, HZ = 1.5, 1.2
RECESS_Y = HY - 0.12  # front/back recessed panel depth
LID_RECESS = HZ + 0.06  # floor of the recess inside the raised lid

stats = {"texSize": TEX, "marginPx": round(MARGIN * TEX), "bakeMarginPx": BAKE_MARGIN, "hero": HERO, "parts": {}}


def log(message):
    print(f"[P10] {message}", flush=True)


# ---------------------------------------------------------------------------
# helpers
# ---------------------------------------------------------------------------
def near(a, b, tol=EPS):
    return abs(a - b) < tol


def along(edge, axis):
    """True when the edge runs parallel to the given axis (0 = X, 1 = Y, 2 = Z)."""
    d = edge.verts[1].co - edge.verts[0].co
    return d.length > 0 and abs(d.normalized()[axis]) > 0.999


def faces_of(edge):
    return list(edge.link_faces)


def between(edge, first, second):
    """True when the edge separates a face matching `first` from one matching `second`."""
    faces = faces_of(edge)
    return len(faces) == 2 and (
        (first(faces[0]) and second(faces[1])) or (first(faces[1]) and second(faces[0]))
    )


def up(f):
    return f.normal.z > 0.99


def down(f):
    return f.normal.z < -0.99


def facing_x(f):
    return abs(f.normal.x) > 0.99


def facing_y(f):
    return abs(f.normal.y) > 0.99


def with_bmesh(obj, fn):
    """Run fn(bm) on the object's mesh in Object Mode and write the result back."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.normal_update()
    result = fn(bm)
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()
    return result


def read_bmesh(obj, fn):
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.normal_update()
    result = fn(bm)
    bm.free()
    return result


def enter_edit(objects):
    """Tab into Edit Mode with several objects at once (multi-object editing), all faces selected."""
    if bpy.context.object and bpy.context.object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")
    for obj in bpy.context.view_layer.objects:
        obj.select_set(obj in objects)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_mode(type="FACE")
    bpy.ops.mesh.select_all(action="SELECT")  # A


def leave_edit():
    bpy.ops.object.mode_set(mode="OBJECT")


# ---------------------------------------------------------------------------
# 1. OPEN THE PERTEMUAN 9 ASSET AND PREPARE THE GEOMETRY
# ---------------------------------------------------------------------------
bpy.ops.wm.open_mainfile(filepath=P9_BLEND)
scene = bpy.context.scene
bpy.context.preferences.filepaths.save_version = 0  # no .blend1 backup next to the asset

# The experiment objects belong to Pertemuan 9 only.
experiments = bpy.data.collections.get("Eksperimen")
if experiments:
    for obj in list(experiments.objects):
        bpy.data.objects.remove(obj, do_unlink=True)
    bpy.data.collections.remove(experiments)
if "Camera_Eksperimen" in bpy.data.objects:
    bpy.data.objects.remove(bpy.data.objects["Camera_Eksperimen"], do_unlink=True)
bpy.data.orphans_purge(do_recursive=True)

parts = [bpy.data.objects[name] for name in PART_NAMES]
body, side_panel, handle, vent = parts[0], parts[1], parts[2], parts[3]
feet = parts[4:]
crate_col = bpy.data.collections["SciFi_Crate"]
studio_col = bpy.data.collections["Studio"]
camera = bpy.data.objects["Camera_Crate"]

# Checks the module asks for before UV work: Apply Scale and clean normals.
prep = {}
for obj in parts:
    assert all(near(s, 1.0) for s in obj.scale), f"{obj.name} scale is not applied"

    def clean(bm):
        before = len(bm.verts)
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0001)  # M > By Distance
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)  # Shift+N
        return before - len(bm.verts)

    prep[obj.name] = with_bmesh(obj, clean)
    # Start from an empty UV map (Pertemuan 9 meshes only had the cube primitive's default UVs).
    while obj.data.uv_layers:
        obj.data.uv_layers.remove(obj.data.uv_layers[0])
    obj.data.uv_layers.new(name="UVMap")
stats["prep"] = {"scale": "1,1,1 on all parts", "mergedVerts": prep}
log(f"geometry check: scale (1,1,1) on all parts, merged {prep}")

# ---------------------------------------------------------------------------
# 2. SEAMS (Edit Mode > Edge Select > Ctrl+E > Mark Seam)
#
# Seams are chosen per part by the rules below. "v1" are the first seams: they
# only separate the big surfaces. The checker test shows where that is not
# enough, and "v2" adds the cuts that remove the stretching.
# ---------------------------------------------------------------------------


def facing(f):
    """The side of the box a face belongs to: (axis, sign) of its dominant normal component.

    The body's 12 outer edges are rounded (3-segment bevel) with patches at the
    8 corners, so most faces are not axis aligned. Each one joins the side it
    leans towards; the tiny weights break exact 45 deg ties (front/back first,
    then the sides, then top/bottom) so every strip lands on one side only.
    """
    n = f.normal
    scores = (abs(n.x) * 1.0, abs(n.y) * 1.01, abs(n.z) * 0.99)
    axis = scores.index(max(scores))
    return axis, n[axis] > 0


def body_seams_v1(e):
    # First try: only split what faces up/down from what stands upright. The
    # front-side-back belt stays one closed ring — the checker shows the result.
    faces = faces_of(e)
    return len(faces) == 2 and (facing(faces[0])[0] == 2) != (facing(faces[1])[0] == 2)


def body_seams_v2(e):
    # Box-style seams: every edge where neighbouring faces belong to different sides.
    # The rounded strips and corner patches follow the side they lean towards, and
    # the recess walls become their own small islands.
    faces = faces_of(e)
    return len(faces) == 2 and facing(faces[0]) != facing(faces[1])


def side_panel_seams_v1(e):
    # Around the top of the raised rib (extruded 0.05 out of the plate along -X).
    return all(near(v.co.x, -0.05) for v in e.verts) and between(e, facing_x, lambda f: abs(f.normal.x) < 0.01)


def side_panel_seams_v2(e):
    # The rib walls become flaps of the rib top (like a box lid): cut their four
    # corners and their foot, where they meet the plate. Hanging them off the plate
    # instead puts them around a hole, and Unwrap's Fill Holes then shears them.
    foot = all(near(v.co.x, 0.0) for v in e.verts) and between(e, facing_x, lambda f: abs(f.normal.x) < 0.01)
    return foot or along(e, 0)


def handle_seams_v1(e):
    # Cut the back face of the U off; the rest stays one piece.
    return between(e, lambda f: f.normal.y > 0.99, lambda f: f.normal.y <= 0.99)


def handle_seams_v2(e):
    # Front and back of the U are flat; cutting both off leaves the outer and
    # inner strips. Those two are still joined into a closed ring by the post
    # bottoms, so the two bottom caps are cut off as well.
    cap = any(down(f) and near(f.calc_center_median().z, 0.0) for f in e.link_faces)
    return between(e, facing_y, lambda f: not facing_y(f)) or cap


def box_caps(axis):
    """Edges around the two end caps of a box along `axis` (0 = X, 2 = Z)."""
    return lambda e: any(abs(f.normal[axis]) > 0.99 for f in e.link_faces)


def slat_seams_v2(e):
    # + one long edge (back | bottom) so the closed belt can open flat.
    return box_caps(0)(e) or between(e, lambda f: f.normal.y > 0.99, down)


def foot_seams_v2(e):
    # + one vertical edge at the back-right corner of the belt.
    return box_caps(2)(e) or (along(e, 2) and all(v.co.x > 0 and v.co.y > 0 for v in e.verts))


SEAMS = {
    "Crate_Body": (body_seams_v1, body_seams_v2),
    "Side_Panel": (side_panel_seams_v1, side_panel_seams_v2),
    "Handle": (handle_seams_v1, handle_seams_v2),
    "Vent_Slats": (box_caps(0), slat_seams_v2),
    **{foot.name: (box_caps(2), foot_seams_v2) for foot in feet},
}


def mark_seams(obj, rule):
    def apply(bm):
        for edge in bm.edges:
            edge.seam = rule(edge)
        return sum(1 for edge in bm.edges if edge.seam)

    return with_bmesh(obj, apply)


# ---------------------------------------------------------------------------
# UV measurements: islands, texel density, distortion, overlap, margin
# ---------------------------------------------------------------------------
def poly_area_2d(points):
    return 0.5 * abs(sum(a.x * b.y - b.x * a.y for a, b in zip(points, points[1:] + points[:1])))


def face_angles(points):
    angles = []
    for i in range(len(points)):
        a, b, c = points[i - 1], points[i], points[(i + 1) % len(points)]
        u, v = a - b, c - b
        if u.length > 1e-9 and v.length > 1e-9:
            angles.append(u.angle(v))
    return angles


def uv_islands(bm):
    """Group faces into islands: neighbours stay together unless their shared edge is a seam."""
    parent = {f.index: f.index for f in bm.faces}

    def find(i):
        while parent[i] != i:
            parent[i] = parent[parent[i]]
            i = parent[i]
        return i

    for edge in bm.edges:
        if not edge.seam and len(edge.link_faces) == 2:
            a, b = (find(f.index) for f in edge.link_faces)
            parent[a] = b
    groups = {}
    for f in bm.faces:
        groups.setdefault(find(f.index), []).append(f)
    return list(groups.values())


def measure(obj):
    """Texel density (px/m) and distortion of the object's current UVs (base mesh)."""

    def run(bm):
        bm.faces.ensure_lookup_table()
        uv = bm.loops.layers.uv.active
        area3d = area_uv = 0.0
        rows = []
        angle_error = []
        for f in bm.faces:
            a3 = f.calc_area()
            pts = [l[uv].uv.copy() for l in f.loops]
            au = poly_area_2d(pts)
            rows.append((a3, au))
            area3d += a3
            area_uv += au
            uv3 = [Vector((p.x, p.y, 0)) for p in pts]
            for ang3, angu in zip(face_angles([v.co for v in f.verts]), face_angles(uv3)):
                angle_error.append(abs(math.degrees(ang3 - angu)))
        # Area distortion: how much each face's share of UV space differs from its share of 3D area.
        logs, worst = [], 1.0
        for a3, au in rows:
            if a3 < 1e-9:
                continue
            ratio = (au / area_uv) / (a3 / area3d) if au > 0 else 1e-3
            logs.append((a3, abs(math.log2(ratio))))
            worst = max(worst, ratio, 1 / ratio)
        mean_log = sum(a * l for a, l in logs) / sum(a for a, _ in logs)
        return {
            "texelDensity": round(TEX * math.sqrt(area_uv / area3d)),
            "areaStretch": round(mean_log, 3),
            "worstFace": round(worst, 2),
            "angleError": round(sum(angle_error) / len(angle_error), 2),
            "islands": len(uv_islands(bm)),
        }

    return read_bmesh(obj, run)


def raster_islands(objects, size):
    """Rasterise every UV island to a label grid.

    Returns (labels, overlapping pixel count, names of overlapping island pairs).
    """
    labels = np.full((size, size), -1, dtype=np.int32)
    overlap = np.zeros((size, size), dtype=bool)
    names, pairs = [], set()
    ys, xs = np.mgrid[0:size, 0:size]
    centres_x, centres_y = (xs + 0.5) / size, (ys + 0.5) / size
    island_id = 0
    for obj in objects:

        def run(bm):
            nonlocal island_id
            uv = bm.loops.layers.uv.active
            for island_index, island in enumerate(uv_islands(bm)):
                mask_total = np.zeros((size, size), dtype=bool)
                for f in island:
                    pts = [l[uv].uv.copy() for l in f.loops]
                    # Proper triangulation: n-gons at the rounded rim corners are concave,
                    # and a simple fan would cover pixels outside the face.
                    for i, j, k in tessellate_polygon([[Vector((p.x, p.y, 0)) for p in pts]]):
                        a, b, c = pts[i], pts[j], pts[k]
                        x0, x1 = max(int(min(a.x, b.x, c.x) * size) - 1, 0), min(int(max(a.x, b.x, c.x) * size) + 2, size)
                        y0, y1 = max(int(min(a.y, b.y, c.y) * size) - 1, 0), min(int(max(a.y, b.y, c.y) * size) + 2, size)
                        if x0 >= x1 or y0 >= y1:
                            continue
                        px, py = centres_x[y0:y1, x0:x1], centres_y[y0:y1, x0:x1]
                        d = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y)
                        if abs(d) < 1e-12:
                            continue
                        w1 = ((b.y - c.y) * (px - c.x) + (c.x - b.x) * (py - c.y)) / d
                        w2 = ((c.y - a.y) * (px - c.x) + (a.x - c.x) * (py - c.y)) / d
                        inside = (w1 >= 0) & (w2 >= 0) & (w1 + w2 <= 1)
                        mask_total[y0:y1, x0:x1] |= inside
                clash = mask_total & (labels >= 0) & (labels != island_id)
                for other in np.unique(labels[clash]):
                    pairs.add(f"{names[other]} x {obj.name}#{island_index}")
                overlap[clash] = True
                labels[mask_total] = island_id
                names.append(f"{obj.name}#{island_index}")
                island_id += 1

        read_bmesh(obj, run)
    return labels, int(overlap.sum()), sorted(pairs)


def min_gap(labels, limit=40):
    """Smallest distance (px) between two different islands, searched up to `limit`."""
    size = labels.shape[0]
    for d in range(1, limit + 1):
        for dx in range(-d, d + 1):
            for dy in range(-d, d + 1):
                if max(abs(dx), abs(dy)) != d:
                    continue
                a = labels[max(dy, 0):size + min(dy, 0), max(dx, 0):size + min(dx, 0)]
                b = labels[max(-dy, 0):size + min(-dy, 0), max(-dx, 0):size + min(-dx, 0)]
                if np.any((a >= 0) & (b >= 0) & (a != b)):
                    return d
    return limit


# ---------------------------------------------------------------------------
# camera, lights, world, render settings
# ---------------------------------------------------------------------------
render = scene.render
render.resolution_x, render.resolution_y = 1280, 800
scene.camera = camera
workbench_world = scene.world


def make_pbr_world():
    """Soft studio gradient: dark floor, bright sky. Metal needs something to reflect."""
    world = bpy.data.worlds.new("World_Studio")
    world.use_nodes = True
    nt = world.node_tree
    nt.nodes.clear()
    coords = nt.nodes.new("ShaderNodeTexCoord")
    split = nt.nodes.new("ShaderNodeSeparateXYZ")
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position = 0.45
    ramp.color_ramp.elements[0].color = (0.02, 0.022, 0.03, 1)
    ramp.color_ramp.elements[1].position = 0.75
    ramp.color_ramp.elements[1].color = (0.55, 0.6, 0.7, 1)
    remap = nt.nodes.new("ShaderNodeMapRange")
    remap.inputs["From Min"].default_value = -1
    background = nt.nodes.new("ShaderNodeBackground")
    background.inputs["Strength"].default_value = 0.8
    output = nt.nodes.new("ShaderNodeOutputWorld")
    nt.links.new(coords.outputs["Generated"], split.inputs[0])
    nt.links.new(split.outputs["Z"], remap.inputs["Value"])
    nt.links.new(remap.outputs["Result"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], background.inputs["Color"])
    nt.links.new(background.outputs["Background"], output.inputs["Surface"])
    return world, background


pbr_world, world_strength = make_pbr_world()
sun = bpy.data.objects["Key_Light"]


def area_light(name, location, energy, size):
    data = bpy.data.lights.new(name, "AREA")
    data.energy, data.size = energy, size
    light = bpy.data.objects.new(name, data)
    light.location = location
    direction = Vector((0, 0, 1.4)) - Vector(location)
    light.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    studio_col.objects.link(light)
    return light


fill = area_light("Fill_Light", (-7, -6, 5), 900, 6)
rim = area_light("Rim_Light", (3, 8, 7), 700, 5)

ground = bpy.data.objects["Ground"]
ground_mat = bpy.data.materials.new("M_Ground")
ground_mat.use_nodes = True
ground_bsdf = ground_mat.node_tree.nodes["Principled BSDF"]
ground_bsdf.inputs["Base Color"].default_value = (0.18, 0.19, 0.21, 1)
ground_bsdf.inputs["Roughness"].default_value = 0.85
ground.data.materials.clear()
ground.data.materials.append(ground_mat)


def use_workbench():
    render.engine = "BLENDER_WORKBENCH"
    scene.world = workbench_world
    scene.view_settings.view_transform = "Standard"


def use_cycles(view="AgX", samples=RENDER_SAMPLES):
    render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = samples
    scene.cycles.use_denoising = True
    scene.world = pbr_world
    scene.view_settings.view_transform = view


def shoot(name):
    render.filepath = os.path.join(SHOT_DIR, name)
    bpy.ops.render.render(write_still=True)
    log(f"render {name}")


def assign(material):
    for obj in parts:
        obj.data.materials.clear()
        obj.data.materials.append(material)


# ---------------------------------------------------------------------------
# 01 — the asset before UV work (same Workbench look as Pertemuan 9)
# ---------------------------------------------------------------------------
use_workbench()
shoot("01_before_uv.png")

# ---------------------------------------------------------------------------
# 02 — marked seams, drawn as red tubes over the solid model
# ---------------------------------------------------------------------------
seam_counts = {}
for obj in parts:
    seam_counts[obj.name] = {"initial": mark_seams(obj, SEAMS[obj.name][0])}


def seam_overlay(objects):
    """One curve object per part with a tube along every seam edge (render-only helper)."""
    overlays = []
    for obj in objects:
        curve = bpy.data.curves.new(f"SEAMS_{obj.name}", "CURVE")
        curve.dimensions = "3D"
        curve.bevel_depth = 0.018
        for edge in obj.data.edges:
            if edge.use_seam:
                spline = curve.splines.new("POLY")
                spline.points.add(1)
                for point, index in zip(spline.points, edge.vertices):
                    point.co = (*obj.data.vertices[index].co, 1)
        overlay = bpy.data.objects.new(f"SEAMS_{obj.name}", curve)
        overlay.matrix_world = obj.matrix_world.copy()
        overlay.color = (0.95, 0.12, 0.1, 1)
        crate_col.objects.link(overlay)
        overlays.append(overlay)
    return overlays


overlays = seam_overlay(parts)
shoot("02_marked_seams.png")
for overlay in overlays:
    curve = overlay.data
    bpy.data.objects.remove(overlay, do_unlink=True)
    bpy.data.curves.remove(curve)

# ---------------------------------------------------------------------------
# 03 — initial unwrap: every part on its own (U > Unwrap, Angle Based)
#
# Unwrapping each object separately fills 0–1 per object, so a 0.5 m foot gets
# as much texture as the 4 m body — the first problem the checker reveals.
# ---------------------------------------------------------------------------
for obj in parts:
    enter_edit([obj])
    bpy.ops.uv.unwrap(method="ANGLE_BASED", margin=0.02)  # U > Unwrap
    leave_edit()

initial = {obj.name: measure(obj) for obj in parts}


def export_layout(objects, path, size):
    enter_edit(objects)
    bpy.ops.uv.export_layout(filepath=path, mode="PNG", size=(size, size), opacity=0.35, check_existing=False)
    leave_edit()


def load_rgba(path):
    image = bpy.data.images.load(path)
    w, h = image.size
    pixels = np.array(image.pixels[:], dtype=np.float32).reshape(h, w, 4)
    bpy.data.images.remove(image)
    return pixels


def save_rgba(pixels, path):
    h, w = pixels.shape[:2]
    image = bpy.data.images.new(os.path.basename(path), w, h, alpha=True)
    image.pixels[:] = pixels.ravel()
    image.filepath_raw = path
    image.file_format = "PNG"
    image.save()
    bpy.data.images.remove(image)


def montage(tiles, path, background=(0.06, 0.07, 0.1, 1)):
    """Place equally sized RGBA tiles side by side on a dark background."""
    h, w = tiles[0].shape[:2]
    gap = 24
    sheet = np.zeros((h + 2 * gap, len(tiles) * (w + gap) + gap, 4), dtype=np.float32)
    sheet[:] = background
    for i, tile in enumerate(tiles):
        x = gap + i * (w + gap)
        alpha = tile[..., 3:4]
        region = sheet[gap:gap + h, x:x + w]
        region[..., :3] = tile[..., :3] * alpha + region[..., :3] * (1 - alpha)
    save_rgba(sheet, path)


# Body, side panel, handle, slat, one foot: each fills its own 0–1 square.
tmp = os.path.join(SHOT_DIR, "_tmp_layout.png")
tiles = []
for obj in parts[:5]:
    export_layout([obj], tmp, 512)
    tile = load_rgba(tmp)
    frame =np.zeros_like(tile)
    frame[...] = (0.16, 0.18, 0.24, 1)
    a = tile[..., 3:4]
    frame[..., :3] = tile[..., :3] * a + frame[..., :3] * (1 - a)
    frame[:2], frame[-2:], frame[:, :2], frame[:, -2:] = 1, 1, 1, 1  # the 0–1 square
    tiles.append(frame)
os.remove(tmp)
montage(tiles, os.path.join(SHOT_DIR, "03_initial_unwrap.png"))
log("render 03_initial_unwrap.png")

# ---------------------------------------------------------------------------
# 04 — checker test on the initial unwrap
# ---------------------------------------------------------------------------
checker_image = bpy.data.images.new("UV_Checker", 1024, 1024)
checker_image.generated_type = "COLOR_GRID"  # numbered grid: shows scale AND orientation
checker = bpy.data.materials.new("M_UV_Checker")
checker.use_nodes = True
nt = checker.node_tree
nt.nodes.clear()
checker_tex = nt.nodes.new("ShaderNodeTexImage")
checker_tex.image = checker_image
checker_tex.interpolation = "Closest"
checker_bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
checker_bsdf.inputs["Roughness"].default_value = 0.7
checker_out = nt.nodes.new("ShaderNodeOutputMaterial")
nt.links.new(checker_tex.outputs["Color"], checker_bsdf.inputs["Base Color"])
nt.links.new(checker_bsdf.outputs["BSDF"], checker_out.inputs["Surface"])

assign(checker)
use_cycles(view="Standard")
shoot("04_checker_initial.png")

# ---------------------------------------------------------------------------
# 05 — fix: extra seams, one shared atlas, equal texel density, hero islands, pack
# ---------------------------------------------------------------------------
for obj in parts:
    seam_counts[obj.name]["final"] = mark_seams(obj, SEAMS[obj.name][1])

enter_edit(parts)
bpy.ops.uv.unwrap(method="ANGLE_BASED", margin=0.01)  # U > Unwrap, all parts together
bpy.ops.uv.average_islands_scale()  # UV > Average Islands Scale: same texel density everywhere
leave_edit()


def hero_face(f):
    """Front/back recessed panels and the glowing lid panel: seen first, so they get more pixels."""
    panel = facing_y(f) and near(abs(f.calc_center_median().y), RECESS_Y)
    lid = up(f) and near(f.calc_center_median().z, LID_RECESS)
    return panel or lid


def scale_hero(bm):
    uv = bm.loops.layers.uv.active
    count = 0
    for f in bm.faces:
        if hero_face(f):
            centre = sum((l[uv].uv for l in f.loops), Vector((0, 0))) / len(f.loops)
            for l in f.loops:
                l[uv].uv = centre + (l[uv].uv - centre) * HERO  # S 1.5 in the UV Editor
            count += 1
    return count


def select_all_uvs(bm):
    """A in the UV Editor. Unwrap leaves UVs unselected, and Pack Islands only moves selected ones."""
    uv = bm.loops.layers.uv.active
    for f in bm.faces:
        for l in f.loops:
            l[uv].select = l[uv].select_edge = True


def density(bm, faces):
    """Texel density (px/m at TEX) of the given faces: sqrt(UV area / 3D area)."""
    uv = bm.loops.layers.uv.active
    area_uv = sum(poly_area_2d([l[uv].uv for l in f.loops]) for f in faces)
    return TEX * math.sqrt(area_uv / sum(f.calc_area() for f in faces))


# Average Islands Scale evens out islands inside each object, but every object
# keeps its own scale. Measure each object and scale its UVs to the body's
# density (without the hero islands), so 1 m gets the same pixels on every part.
target_density = read_bmesh(body, lambda bm: density(bm, [f for f in bm.faces if not hero_face(f)]))


def match_density(bm):
    uv = bm.loops.layers.uv.active
    factor = target_density / density(bm, list(bm.faces))
    for f in bm.faces:
        for l in f.loops:
            l[uv].uv *= factor  # S in the UV Editor, by the measured ratio
    return round(factor, 3)


density_factors = {obj.name: with_bmesh(obj, match_density) for obj in parts[1:]}
log(f"texel density matched to the body: {density_factors}")

hero_islands = with_bmesh(body, scale_hero)
log(f"hero islands scaled x{HERO}: {hero_islands}")

for obj in parts:
    with_bmesh(obj, select_all_uvs)
enter_edit(parts)
bpy.ops.uv.pack_islands(  # UV > Pack Islands
    rotate=True,
    rotate_method="AXIS_ALIGNED",  # only 90 deg turns: island edges stay parallel to U/V (not upright — bake is from 3D)
    margin_method="FRACTION",
    margin=MARGIN,
    shape_method="AABB" if FAST else "CONCAVE",
)
leave_edit()

final = {obj.name: measure(obj) for obj in parts}
# The body's own average mixes normal and hero islands; report them separately.
stats["texelBase"] = round(read_bmesh(body, lambda bm: density(bm, [f for f in bm.faces if not hero_face(f)])))
stats["texelHeroIslands"] = round(read_bmesh(body, lambda bm: density(bm, [f for f in bm.faces if hero_face(f)])))
log(f"texel density after pack: base {stats['texelBase']} px/m, hero {stats['texelHeroIslands']} px/m")
for obj in parts:
    stats["parts"][obj.name] = {
        "faces": len(obj.data.polygons),
        "modifiers": [m.type.title() for m in obj.modifiers],
        "seams": seam_counts[obj.name],
        "initial": initial[obj.name],
        "final": final[obj.name],
    }

labels, overlap_px, overlap_pairs = raster_islands(parts, 1024)
gap = min_gap(labels) * TEX // 1024
stats["overlapPixels"] = overlap_px
stats["minGapPx"] = gap
stats["intentionalOverlap"] = [
    "Side_Panel: Solidify memberi sisi belakang UV yang sama, Mirror menaruh salinan di sisi +X",
    "Vent_Slats: Array 6x dan Mirror depan-belakang memakai satu island yang sama (12 slat)",
]
log(f"overlap on base meshes: {overlap_px} px, smallest gap between islands: {gap} px @ {TEX}")
assert overlap_px == 0, f"accidental UV overlap: {overlap_pairs[:10]}"

use_cycles(view="Standard")
shoot("05_checker_fixed.png")

# ---------------------------------------------------------------------------
# 06+ — procedural source material, baked into five image maps
#
# Zones (face attribute "zone"): 0 painted body, 1 painted side panel, 2 bare
# metal, 3 emissive lid panel, 4 recessed front/back panel.
# ---------------------------------------------------------------------------


def set_zones(obj, zone_of):
    # INT, not FLOAT: Bevel modifier faces copy an integer from one neighbour,
    # but would average a float (paint 0 + glow 3 -> 1.5, read as the orange zone).
    attribute = obj.data.attributes.get("zone") or obj.data.attributes.new("zone", "INT", "FACE")

    def run(bm):
        layer = bm.faces.layers.int.get("zone")
        for f in bm.faces:
            f[layer] = zone_of(f)

    with_bmesh(obj, run)
    return attribute


def body_zone(f):
    if up(f) and near(f.calc_center_median().z, LID_RECESS):
        return 3
    if facing_y(f) and near(abs(f.calc_center_median().y), RECESS_Y):
        return 4
    return 0


set_zones(body, body_zone)
set_zones(side_panel, lambda f: 1)
for obj in [handle, vent, *feet]:
    set_zones(obj, lambda f: 2)


class Graph:
    """Small helper to build shader node graphs with fewer lines."""

    def __init__(self, material):
        self.nt = material.node_tree
        self.nt.nodes.clear()

    def node(self, kind, x, y, label=None, **inputs):
        n = self.nt.nodes.new(kind)
        n.location = (x, y)
        if label:
            n.label = label
        for key, value in inputs.items():
            self.feed(n.inputs[key.replace("_", " ")], value)
        return n

    def feed(self, socket, value):
        if hasattr(value, "is_output"):
            self.nt.links.new(value, socket)
        else:
            socket.default_value = value

    def vec(self, op, a, b=None, x=0, y=0):
        """Vector Math node; returns the node (output 0 = Vector, 1 = Value)."""
        n = self.nt.nodes.new("ShaderNodeVectorMath")
        n.operation = op
        n.location = (x, y)
        self.feed(n.inputs[0], a)
        if b is not None:
            self.feed(n.inputs[3] if op == "SCALE" else n.inputs[1], b)
        return n

    def math(self, op, a, b=0.0, c=0.0, x=0, y=0, clamp=False):
        n = self.nt.nodes.new("ShaderNodeMath")
        n.operation = op
        n.use_clamp = clamp
        n.location = (x, y)
        for socket, value in zip(n.inputs, (a, b, c)):
            self.feed(socket, value)
        return n.outputs[0]

    def mix(self, a, b, fac, x=0, y=0, blend="MIX"):
        n = self.nt.nodes.new("ShaderNodeMixRGB")
        n.blend_type = blend
        n.location = (x, y)
        self.feed(n.inputs["Fac"], fac)
        self.feed(n.inputs["Color1"], a)
        self.feed(n.inputs["Color2"], b)
        return n.outputs[0]

    def lerp(self, a, b, t, x=0, y=0):
        """a + (b - a) * t for single values."""
        return self.math("MULTIPLY_ADD", self.math("SUBTRACT", b, a, x=x - 160, y=y), t, a, x=x, y=y)


source = bpy.data.materials.new("M_SciFiCrate_Procedural_Source")
source.use_nodes = True
source.use_fake_user = True  # kept in the .blend to show where the maps came from
g = Graph(source)

coords = g.node("ShaderNodeTexCoord", -1800, 0).outputs["Object"]
geometry = g.node("ShaderNodeNewGeometry", -1800, -300)
zone = g.node("ShaderNodeAttribute", -1800, 300, "zone")
zone.attribute_type = "GEOMETRY"
zone.attribute_name = "zone"
zone_fac = zone.outputs["Fac"]
mask = {k: g.math("COMPARE", zone_fac, float(k), 0.5, x=-1550, y=400 - k * 60) for k in range(5)}
painted = g.math("ADD", g.math("ADD", mask[0], mask[1], x=-1350, y=420), mask[4], x=-1200, y=420)

xyz = g.node("ShaderNodeSeparateXYZ", -1550, -100, Vector=coords)
noise_big = g.node("ShaderNodeTexNoise", -1550, -400, "grime noise", Vector=coords, Scale=2.5, Detail=6.0)
noise_fine = g.node("ShaderNodeTexNoise", -1550, -650, "fine noise", Vector=coords, Scale=40.0, Detail=4.0)
scratch_coords = g.node("ShaderNodeMapping", -1750, -900, Vector=coords, Scale=(1.0, 1.0, 22.0))
scratches = g.node("ShaderNodeTexNoise", -1550, -900, "scratches", Vector=scratch_coords.outputs[0], Scale=30.0, Detail=2.0)

# Edge wear: where the bevelled shading normal leans away from the true normal, the edge is sharp.
bevel = g.node("ShaderNodeBevel", -1550, -1150, Radius=0.03)
bevel.samples = 8
edge_dot = g.vec("DOT_PRODUCT", bevel.outputs["Normal"], geometry.outputs["Normal"], x=-1350, y=-1150)
edge = g.math("SUBTRACT", 1.0, edge_dot.outputs["Value"], x=-1150, y=-1150)
wear_raw = g.math("MULTIPLY", g.math("SUBTRACT", edge, 0.015, x=-1000, y=-1150), 14.0, x=-850, y=-1150)
wear_noise = g.math("SUBTRACT", noise_big.outputs["Fac"], 0.35, x=-850, y=-1300)
wear = g.math("MULTIPLY", g.math("MULTIPLY", wear_raw, g.math("MULTIPLY", wear_noise, 4.0, x=-700, y=-1300), clamp=True, x=-550, y=-1200), painted, clamp=True, x=-400, y=-1200)

ao = g.node("ShaderNodeAmbientOcclusion", -1550, -1450, Distance=0.35)
ao.samples = 16
grime = g.math("MULTIPLY", g.math("SUBTRACT", 1.0, ao.outputs["AO"], x=-1350, y=-1450), g.math("ADD", noise_big.outputs["Fac"], 0.3, x=-1350, y=-1550), clamp=True, x=-1150, y=-1450)

# Base colour per zone (linear RGB), worn edges reveal steel, grime darkens crevices.
base = g.mix((0.08, 0.17, 0.28, 1), (0.75, 0.27, 0.03, 1), mask[1], x=-900, y=600)
base = g.mix(base, (0.5, 0.51, 0.52, 1), mask[2], x=-750, y=600)
base = g.mix(base, (0.012, 0.016, 0.022, 1), mask[3], x=-600, y=600)
base = g.mix(base, (0.035, 0.04, 0.05, 1), mask[4], x=-450, y=600)
base = g.mix(base, (0.62, 0.62, 0.6, 1), wear, x=-300, y=600)
base = g.mix(base, (0.3, 0.27, 0.22, 1), g.math("MULTIPLY", grime, 0.7, x=-300, y=450), x=-150, y=600, blend="MULTIPLY")

# Roughness: semi-gloss paint with variation, brushed metal with scratches, glossy glass, dusty crevices.
variation = g.math("MULTIPLY", noise_big.outputs["Fac"], 0.3, x=-900, y=200)
rough_paint = g.math("ADD", 0.32, variation, x=-750, y=200)
rough_metal = g.math("ADD", g.math("MULTIPLY", scratches.outputs["Fac"], 0.35, x=-900, y=100), 0.12, x=-750, y=100)
rough = g.lerp(rough_paint, rough_metal, g.math("MAXIMUM", mask[2], wear, x=-600, y=50), x=-450, y=200)
rough = g.lerp(rough, 0.06, mask[3], x=-300, y=200)
rough = g.math("ADD", rough, g.math("MULTIPLY", grime, 0.25, x=-300, y=50), clamp=True, x=-150, y=200)

metal = g.math("MAXIMUM", mask[2], wear, clamp=True, x=-150, y=0)

# Emission mask: thin stripes and a frame line on the lid panel only.
stripe = g.math("LESS_THAN", g.math("FRACT", g.math("MULTIPLY", xyz.outputs["X"], 2.4, x=-1350, y=-200), x=-1200, y=-200), 0.07, x=-1050, y=-200)
frame_x = g.math("DIVIDE", g.math("ABSOLUTE", xyz.outputs["X"], x=-1350, y=-300), 1.65, x=-1200, y=-300)
frame_y = g.math("DIVIDE", g.math("ABSOLUTE", xyz.outputs["Y"], x=-1350, y=-380), 1.15, x=-1200, y=-380)
frame = g.math("GREATER_THAN", g.math("MAXIMUM", frame_x, frame_y, x=-1050, y=-320), 0.94, x=-900, y=-320)
glow = g.math("MULTIPLY", g.math("MAXIMUM", stripe, frame, x=-750, y=-260), mask[3], x=-600, y=-260)
emission = g.mix((0, 0, 0, 1), (0.05, 0.85, 1.0, 1), glow, x=-150, y=-200)

# Normal detail: perforated grille on the recessed panels, rivets on the side panel, fine grain on metal.
grid_xz = g.node("ShaderNodeCombineXYZ", -1350, -1750, X=xyz.outputs["X"], Y=xyz.outputs["Z"])
# Grid of round holes: distance from each cell centre of a 9-per-metre grid on the X/Z plane.
scale_xz = g.vec("SCALE", grid_xz.outputs[0], 9.0, x=-1250, y=-1850)
holes_cell = g.vec("FRACTION", scale_xz.outputs[0], x=-1200, y=-1750)
holes_dist = g.vec("DISTANCE", holes_cell.outputs[0], (0.5, 0.5, 0.0), x=-1050, y=-1750)
holes =g.math("MULTIPLY", g.math("LESS_THAN", holes_dist.outputs["Value"], 0.2, x=-900, y=-1750), mask[4], x=-750, y=-1750)

rivet_row = g.math("GREATER_THAN", g.math("ABSOLUTE", xyz.outputs["Z"], x=-1350, y=-2000), 0.66, x=-1200, y=-2000)
rivet_cell = g.math("FRACT", g.math("MULTIPLY", xyz.outputs["Y"], 3.0, x=-1200, y=-2100), x=-1050, y=-2100)
rivet_y = g.math("ABSOLUTE", g.math("SUBTRACT", rivet_cell, 0.5, x=-900, y=-2100), x=-750, y=-2100)
rivet_z = g.math("ABSOLUTE", g.math("SUBTRACT", g.math("ABSOLUTE", xyz.outputs["Z"], x=-1050, y=-2200), 0.72, x=-900, y=-2200), x=-750, y=-2200)
rivet_dist = g.math("SQRT", g.math("ADD", g.math("POWER", g.math("DIVIDE", rivet_y, 3.0, x=-600, y=-2100), 2.0, x=-450, y=-2100), g.math("POWER", rivet_z, 2.0, x=-600, y=-2200), x=-300, y=-2150), x=-150, y=-2150)
rivets = g.math("MULTIPLY", g.math("MULTIPLY", g.math("LESS_THAN", rivet_dist, 0.035, x=0, y=-2150), rivet_row, x=150, y=-2150), mask[1], x=300, y=-2150)

grain = g.math("MULTIPLY", noise_fine.outputs["Fac"], 0.12, x=-900, y=-650)
height = g.math("ADD", g.math("SUBTRACT", rivets, holes, x=450, y=-1900), grain, x=600, y=-1900)
bump = g.node("ShaderNodeBump", 750, -1700, Strength=1.0, Distance=0.012, Height=height)

bsdf = g.node(
    "ShaderNodeBsdfPrincipled", 300, 300,
    Base_Color=base, Roughness=rough, Metallic=metal,
)
g.nt.links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])
probe = g.node("ShaderNodeEmission", 300, -100, "bake probe")
out = g.node("ShaderNodeOutputMaterial", 600, 200)
bake_target = g.node("ShaderNodeTexImage", 600, -100, "bake target")

# The five maps: (file suffix, colour space, socket fed into the probe, Principled input).
MAPS = [
    ("basecolor", "sRGB", base, "Base Color"),
    ("roughness", "Non-Color", rough, "Roughness"),
    ("metallic", "Non-Color", metal, "Metallic"),
    ("normal", "Non-Color", None, "Normal"),
    ("emission", "sRGB", emission, "Emission Color"),
]

assign(source)
use_cycles()
scene.cycles.samples = 4 if FAST else 24
for obj in bpy.context.view_layer.objects:
    obj.select_set(obj in parts)
bpy.context.view_layer.objects.active = body
scene.render.bake.margin = BAKE_MARGIN
scene.render.bake.margin_type = "EXTEND"

# Intentional overlap: the Solidify back face, the Mirror copy and the Array
# copies all share the original's UVs. If they were baked too, each would write
# its own AO/noise into the same pixels and leave dark patches. Only the
# original shape is baked; the copies reuse its texture.
shared_uv_modifiers = [m for obj in (side_panel, vent) for m in obj.modifiers if m.type in {"SOLIDIFY", "MIRROR", "ARRAY"}]
for modifier in shared_uv_modifiers:
    modifier.show_render = modifier.show_viewport = False

for suffix, space, socket, _ in MAPS:
    image = bpy.data.images.new(f"crate_{suffix}", TEX, TEX, alpha=False)
    image.colorspace_settings.name = space
    bake_target.image = image
    source.node_tree.nodes.active = bake_target
    for link in list(out.inputs["Surface"].links):
        source.node_tree.links.remove(link)
    if socket is None:  # Normal: bake the bumped Principled shading normal into tangent space
        source.node_tree.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
        bpy.ops.object.bake(type="NORMAL", normal_space="TANGENT", use_clear=True)
    else:  # everything else: route the value through an Emission shader and bake EMIT
        g.feed(probe.inputs["Color"], socket)
        source.node_tree.links.new(probe.outputs["Emission"], out.inputs["Surface"])
        bpy.ops.object.bake(type="EMIT", use_clear=True)
    image.filepath_raw = os.path.join(TEX_DIR, f"crate_{suffix}.png")
    image.file_format = "PNG"
    image.save()
    bpy.data.images.remove(image)
    log(f"baked crate_{suffix}.png ({space})")
source.node_tree.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
bake_target.image = None
for modifier in shared_uv_modifiers:
    modifier.show_render = modifier.show_viewport = True

# ---------------------------------------------------------------------------
# final material: Image Texture -> Principled BSDF only
# ---------------------------------------------------------------------------
pbr = bpy.data.materials.new("M_SciFiCrate_PBR")
pbr.use_nodes = True
p = Graph(pbr)
textures = {}
# Layout: colour maps (sRGB) in the top row, data maps (Non-Color) in the row
# below, the shader on the right — each frame one block, wide like the screen.
NODE_XY = {
    "basecolor": (-1150, 350), "emission": (-880, 350),
    "roughness": (-1150, -150), "metallic": (-880, -150), "normal": (-610, -150),
}
for suffix, space, _, _ in MAPS:
    image = bpy.data.images.load(os.path.join(TEX_DIR, f"crate_{suffix}.png"))
    image.colorspace_settings.name = space  # sRGB for colour, Non-Color for data
    node = p.node("ShaderNodeTexImage", *NODE_XY[suffix], f"{suffix} ({space})")
    node.image = image
    textures[suffix] = node

principled = p.node("ShaderNodeBsdfPrincipled", 0, 250, **{"Emission_Strength": 6.0})
normal_map = p.node("ShaderNodeNormalMap", -330, -200, "Normal Map (tangent)", Strength=1.0)
normal_map.space = "TANGENT"
normal_map.uv_map = "UVMap"
output = p.node("ShaderNodeOutputMaterial", 330, 250)
p.nt.links.new(textures["basecolor"].outputs["Color"], principled.inputs["Base Color"])
p.nt.links.new(textures["roughness"].outputs["Color"], principled.inputs["Roughness"])
p.nt.links.new(textures["metallic"].outputs["Color"], principled.inputs["Metallic"])
p.nt.links.new(textures["normal"].outputs["Color"], normal_map.inputs["Color"])
p.nt.links.new(normal_map.outputs["Normal"], principled.inputs["Normal"])
p.nt.links.new(textures["emission"].outputs["Color"], principled.inputs["Emission Color"])
p.nt.links.new(principled.outputs["BSDF"], output.inputs["Surface"])

# Frames group the graph by role, so it reads left (maps) to right (shader).
frames = {}
for title, members, colour in [
    ("Color — sRGB", ["basecolor", "emission"], (0.25, 0.2, 0.1)),
    ("Data — Non-Color", ["roughness", "metallic", "normal"], (0.1, 0.18, 0.25)),
]:
    frame_node = p.nt.nodes.new("NodeFrame")
    frame_node.label = title
    frame_node.use_custom_color = True
    frame_node.color = colour
    for key in members:
        textures[key].parent = frame_node
    frames[title] = frame_node
normal_map.parent = frames["Data — Non-Color"]
# Ctrl+H on the shader: hide the inputs nothing is plugged into, so the graph reads at a glance.
for socket in principled.inputs:
    socket.hide = not socket.is_linked and socket.name != "Emission Strength"
for node in p.nt.nodes:
    node.select = False

for suffix, space, _, _ in MAPS:
    assert textures[suffix].image.colorspace_settings.name == space
stats["maps"] = [
    {"file": f"textures/crate_{s}.png", "input": inp, "colorSpace": sp} for s, sp, _, inp in MAPS
]
stats["emissionStrength"] = 6.0

# ---------------------------------------------------------------------------
# renders: final UV layout, each map on the model, emission, final material
# ---------------------------------------------------------------------------
layout_path = os.path.join(SHOT_DIR, "_tmp_final_layout.png")
export_layout(parts, layout_path, 1024)
layout = load_rgba(layout_path)
os.remove(layout_path)
basecolor = load_rgba(os.path.join(TEX_DIR, "crate_basecolor.png"))
if basecolor.shape[0] != 1024:
    step = basecolor.shape[0] / 1024
    index = (np.arange(1024) * step).astype(int)
    basecolor = basecolor[index][:, index]
alpha = layout[..., 3:4]
basecolor[..., :3] = basecolor[..., :3] * 0.75 + 0.05
basecolor[..., :3] = layout[..., :3] * alpha + basecolor[..., :3] * (1 - alpha)
basecolor[..., 3] = 1
save_rgba(basecolor, os.path.join(SHOT_DIR, "06_final_uv_layout.png"))
log("render 06_final_uv_layout.png")


def show_map(suffix):
    """Flat material that displays one map as-is (Standard view, no lighting)."""
    material = bpy.data.materials.new(f"M_View_{suffix}")
    material.use_nodes = True
    v = Graph(material)
    tex = v.node("ShaderNodeTexImage", -300, 0)
    tex.image = textures[suffix].image
    emit = v.node("ShaderNodeEmission", 0, 0, Color=tex.outputs["Color"])
    v.nt.links.new(emit.outputs["Emission"], v.node("ShaderNodeOutputMaterial", 250, 0).inputs["Surface"])
    return material


use_cycles(view="Standard", samples=8 if FAST else 32)
for number, suffix in zip((8, 9, 10, 11, 12), ("basecolor", "roughness", "metallic", "normal", "emission")):
    view_material = show_map(suffix)
    assign(view_material)
    shoot(f"{number:02d}_{suffix}.png")
    bpy.data.materials.remove(view_material)

assign(pbr)
use_cycles()
shoot("14_final_material.png")

# Emission check: lights down so only the glowing strips stand out.
saved = (sun.data.energy, fill.data.energy, rim.data.energy, world_strength.inputs["Strength"].default_value)
sun.data.energy, fill.data.energy, rim.data.energy = 0.15, 40, 30
world_strength.inputs["Strength"].default_value = 0.05
shoot("13_emission_glow.png")
sun.data.energy, fill.data.energy, rim.data.energy, world_strength.inputs["Strength"].default_value = saved

# The five maps side by side.
sheet = []
for suffix, _, _, _ in MAPS:
    tile = load_rgba(os.path.join(TEX_DIR, f"crate_{suffix}.png"))
    if tile.shape[0] > 512:
        step = tile.shape[0] // 512
        tile = tile[::step, ::step]
    tile[..., 3] = 1
    sheet.append(tile)
montage(sheet, os.path.join(SHOT_DIR, "15_texture_maps.png"))
log("render 15_texture_maps.png")

# ---------------------------------------------------------------------------
# web export for the portal + stats
# ---------------------------------------------------------------------------
for obj in bpy.context.view_layer.objects:
    obj.select_set(obj in parts)
bpy.ops.export_scene.gltf(
    filepath=os.path.join(PUBLIC, "crate.glb"),
    export_format="GLB",
    use_selection=True,
    export_apply=True,  # modifier results, exactly what the viewport shows
    export_materials="EXPORT",
    export_image_format="WEBP",
    export_image_quality=90,  # default 75 blurs the normal map
    export_yup=True,
)
log("exported crate.glb")

for name in sorted(os.listdir(SHOT_DIR)):
    if not name.endswith(".png"):
        continue
    image = bpy.data.images.load(os.path.join(SHOT_DIR, name))
    scene.render.image_settings.file_format = "WEBP"
    scene.render.image_settings.quality = 88
    image.save_render(os.path.join(PUBLIC, "screenshots", name.replace(".png", ".webp")), scene=scene)
    bpy.data.images.remove(image)
scene.render.image_settings.file_format = "PNG"

stats["challenges"] = [
    "Metal + painted surface",
    "Custom emission mask",
    "Custom roughness variation",
    "Normal detail",
    "Hero texel density",
    "Intentional UV overlap",
]
with open(os.path.join(PUBLIC, "stats.json"), "w", encoding="utf-8") as handle_file:
    json.dump(stats, handle_file, indent=2)

# ---------------------------------------------------------------------------
# save: final material on every part, image paths relative to the .blend
# ---------------------------------------------------------------------------
assign(pbr)
bpy.data.materials.remove(checker)
bpy.data.images.remove(checker_image)
scene.world = pbr_world
render.engine = "CYCLES"
scene.view_settings.view_transform = "AgX"
bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH, compress=True, relative_remap=True)
bpy.ops.file.make_paths_relative()
bpy.ops.wm.save_mainfile(compress=True)
log(f"saved {BLEND_PATH}")
log("done")
sys.exit(0)
