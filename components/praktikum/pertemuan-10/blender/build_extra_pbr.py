"""Pertemuan 10 — tugas tambahan: Metal Toolbox (Poly Haven, CC0) with a hand-built PBR material.

The model is imported, the material that came with it is removed (render "before"),
and a Principled BSDF material is built by hand from the separate texture maps with
the correct colour space for each (render "after").

    blender -b --factory-startup --python build_extra_pbr.py

Run after build_pbr_crate.py: it adds an "extra" section to public/praktikum-10/stats.json.

Outputs (relative to components/praktikum/pertemuan-10/)
  extra/P10_Kelompok1_Extra_MetalToolbox.blend   images linked as //textures/…
  screenshots/16_extra_before.png, 17_extra_after.png, 18_extra_maps.png
  ../../../public/praktikum-10/extra.glb (+ webp copies of the screenshots)
"""

import json
import os
import sys

import bpy
import numpy as np
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
P10 = os.path.dirname(HERE)
REPO = os.path.abspath(os.path.join(P10, "..", "..", ".."))
EXTRA = os.path.join(P10, "extra")
TEX_DIR = os.path.join(EXTRA, "textures")
SHOT_DIR = os.path.join(P10, "screenshots")
PUBLIC = os.path.join(REPO, "public", "praktikum-10")
BLEND_PATH = os.path.join(EXTRA, "P10_Kelompok1_Extra_MetalToolbox.blend")
SAMPLES = 16 if os.environ.get("P10_FAST") == "1" else 96

# (file, Principled input it feeds, colour space). Colour maps are sRGB; maps that
# store numbers (roughness, metalness, normals, occlusion) must not be gamma-decoded.
MAPS = [
    ("metal_toolbox_diff_1k.jpg", "Base Color", "sRGB"),
    ("metal_toolbox_rough_1k.jpg", "Roughness", "Non-Color"),
    ("metal_toolbox_metal_1k.jpg", "Metallic", "Non-Color"),
    ("metal_toolbox_nor_gl_1k.jpg", "Normal", "Non-Color"),
    ("metal_toolbox_ao_1k.jpg", "Occlusion (glTF)", "Non-Color"),
]


def log(message):
    print(f"[P10-extra] {message}", flush=True)


# ---------------------------------------------------------------------------
# import, and drop the material that came with the file
# ---------------------------------------------------------------------------
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
bpy.context.preferences.filepaths.save_version = 0  # no .blend1 backup next to the asset
bpy.ops.import_scene.gltf(filepath=os.path.join(EXTRA, "metal_toolbox_1k.gltf"))
parts = [obj for obj in scene.objects if obj.type == "MESH"]
for material in list(bpy.data.materials):
    bpy.data.materials.remove(material)
for image in list(bpy.data.images):
    bpy.data.images.remove(image)
log(f"imported {len(parts)} objects, {sum(len(o.data.polygons) for o in parts)} polygons")

# Framing: bounding box of every part in world space.
corners = [obj.matrix_world @ Vector(c) for obj in parts for c in obj.bound_box]
low = Vector([min(c[i] for c in corners) for i in range(3)])
high = Vector([max(c[i] for c in corners) for i in range(3)])
centre, size = (low + high) / 2, (high - low).length

# ---------------------------------------------------------------------------
# studio: camera, lights, ground, world
# ---------------------------------------------------------------------------
cam_data = bpy.data.cameras.new("Camera_Extra")
cam_data.lens = 50
camera = bpy.data.objects.new("Camera_Extra", cam_data)
scene.collection.objects.link(camera)
camera.location = centre + Vector((0.95, -1.25, 0.75)).normalized() * size * 2.1
camera.rotation_euler = (centre - camera.location).to_track_quat("-Z", "Y").to_euler()
scene.camera = camera


def light(name, kind, location, energy, size_m=1.0):
    data = bpy.data.lights.new(name, kind)
    data.energy = energy
    if kind == "AREA":
        data.size = size_m
    obj = bpy.data.objects.new(name, data)
    obj.location = location
    obj.rotation_euler = (centre - Vector(location)).to_track_quat("-Z", "Y").to_euler()
    scene.collection.objects.link(obj)


light("Key_Light", "SUN", centre + Vector((2, -3, 4)), 3.0)
light("Fill_Light", "AREA", centre + Vector((-1.2, -1.0, 0.8)), 60, 1.0)
light("Rim_Light", "AREA", centre + Vector((0.4, 1.3, 1.0)), 50, 0.8)

bpy.ops.mesh.primitive_plane_add(size=20, location=(0, 0, low.z))
ground = bpy.context.active_object
ground.name = "Ground"
ground_mat = bpy.data.materials.new("M_Ground")
ground_mat.use_nodes = True
ground_mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.18, 0.19, 0.21, 1)
ground.data.materials.append(ground_mat)

world = bpy.data.worlds.new("World_Studio")
world.use_nodes = True
background = world.node_tree.nodes["Background"]
background.inputs["Color"].default_value = (0.42, 0.45, 0.52, 1)
background.inputs["Strength"].default_value = 0.7
scene.world = world

scene.render.engine = "CYCLES"
scene.cycles.device = "CPU"
scene.cycles.samples = SAMPLES
scene.cycles.use_denoising = True
scene.render.resolution_x, scene.render.resolution_y = 1280, 800


def shoot(name):
    scene.render.filepath = os.path.join(SHOT_DIR, name)
    bpy.ops.render.render(write_still=True)
    log(f"render {name}")


def assign(material):
    for obj in parts:
        obj.data.materials.clear()
        obj.data.materials.append(material)


# ---------------------------------------------------------------------------
# BEFORE: no texture maps, a plain grey Principled BSDF
# ---------------------------------------------------------------------------
before = bpy.data.materials.new("M_Before_NoMaps")
before.use_nodes = True
assign(before)
shoot("16_extra_before.png")

# ---------------------------------------------------------------------------
# AFTER: every map connected by hand to its Principled BSDF input
# ---------------------------------------------------------------------------
pbr = bpy.data.materials.new("M_MetalToolbox_PBR")
pbr.use_nodes = True
nt = pbr.node_tree
nt.nodes.clear()
principled = nt.nodes.new("ShaderNodeBsdfPrincipled")
principled.location = (0, 250)
output = nt.nodes.new("ShaderNodeOutputMaterial")
output.location = (330, 250)
nt.links.new(principled.outputs["BSDF"], output.inputs["Surface"])

# Layout: the colour map (sRGB) in the top row, data maps (Non-Color) in the rows
# below, the shader on the right — each frame one block, wide like the screen.
NODE_XY = {
    "Base Color": (-1150, 350),
    "Roughness": (-1150, -150), "Metallic": (-880, -150), "Normal": (-610, -150),
    "Occlusion (glTF)": (-1150, -560),
}
textures = {}
for file, target, space in MAPS:
    image = bpy.data.images.load(os.path.join(TEX_DIR, file))
    image.colorspace_settings.name = space
    node = nt.nodes.new("ShaderNodeTexImage")
    node.image = image
    node.label = f"{target} ({space})"
    node.location = NODE_XY[target]
    textures[target] = node

nt.links.new(textures["Base Color"].outputs["Color"], principled.inputs["Base Color"])
nt.links.new(textures["Roughness"].outputs["Color"], principled.inputs["Roughness"])
nt.links.new(textures["Metallic"].outputs["Color"], principled.inputs["Metallic"])
# A normal map is a direction encoded as colour: the Normal Map node decodes it
# (tangent space) before it can drive the shader normal.
normal_map = nt.nodes.new("ShaderNodeNormalMap")
normal_map.location = (-330, -200)
normal_map.space = "TANGENT"
nt.links.new(textures["Normal"].outputs["Color"], normal_map.inputs["Color"])
nt.links.new(normal_map.outputs["Normal"], principled.inputs["Normal"])

# Ambient occlusion: Cycles computes occlusion from the geometry itself, so the AO
# map is not multiplied into Base Color (that would darken twice). It goes to the
# glTF exporter's "glTF Material Output" group so real-time viewers can use it.
gltf_group = bpy.data.node_groups.new("glTF Material Output", "ShaderNodeTree")
gltf_group.interface.new_socket("Occlusion", in_out="INPUT", socket_type="NodeSocketFloat")
gltf_node = nt.nodes.new("ShaderNodeGroup")
gltf_node.node_tree = gltf_group
gltf_node.location = (-600, -620)
split = nt.nodes.new("ShaderNodeSeparateColor")
split.location = (-880, -620)
nt.links.new(textures["Occlusion (glTF)"].outputs["Color"], split.inputs["Color"])
nt.links.new(split.outputs["Red"], gltf_node.inputs["Occlusion"])

for title, keys, colour in [
    ("Color — sRGB", ["Base Color"], (0.25, 0.2, 0.1)),
    ("Data — Non-Color", ["Roughness", "Metallic", "Normal", "Occlusion (glTF)"], (0.1, 0.18, 0.25)),
]:
    frame = nt.nodes.new("NodeFrame")
    frame.label = title
    frame.use_custom_color = True
    frame.color = colour
    for key in keys:
        textures[key].parent = frame
# The AO chain and the Normal Map node belong with the data maps (last frame made).
for node in (split, gltf_node, normal_map):
    node.parent = frame
# Ctrl+H on the shader: hide unused inputs, and leave nothing selected.
for socket in principled.inputs:
    socket.hide = not socket.is_linked
for node in nt.nodes:
    node.select = False

for file, target, space in MAPS:
    assert textures[target].image.colorspace_settings.name == space

assign(pbr)
shoot("17_extra_after.png")

# ---------------------------------------------------------------------------
# the five maps side by side
# ---------------------------------------------------------------------------
tiles = []
for file, _, _ in MAPS:
    image = bpy.data.images.load(os.path.join(TEX_DIR, file), check_existing=True)
    w, h = image.size
    pixels = np.array(image.pixels[:], dtype=np.float32).reshape(h, w, 4)
    step = max(1, w // 512)
    tiles.append(pixels[::step, ::step])
gap = 24
th, tw = tiles[0].shape[:2]
sheet = np.zeros((th + 2 * gap, len(tiles) * (tw + gap) + gap, 4), dtype=np.float32)
sheet[:] = (0.06, 0.07, 0.1, 1)
for i, tile in enumerate(tiles):
    sheet[gap:gap + th, gap + i * (tw + gap):gap + i * (tw + gap) + tw, :3] = tile[..., :3]
sheet_image = bpy.data.images.new("extra_maps", sheet.shape[1], sheet.shape[0])
sheet_image.pixels[:] = sheet.ravel()
sheet_image.filepath_raw = os.path.join(SHOT_DIR, "18_extra_maps.png")
sheet_image.file_format = "PNG"
sheet_image.save()
bpy.data.images.remove(sheet_image)
log("render 18_extra_maps.png")

# ---------------------------------------------------------------------------
# web export, stats, save
# ---------------------------------------------------------------------------
for obj in scene.objects:
    obj.select_set(obj in parts)
bpy.ops.export_scene.gltf(
    filepath=os.path.join(PUBLIC, "extra.glb"),
    export_format="GLB",
    use_selection=True,
    export_materials="EXPORT",
    export_image_format="WEBP",
    export_image_quality=90,  # default 75 blurs the normal map
    export_yup=True,
)
log("exported extra.glb")

for name in ("16_extra_before.png", "17_extra_after.png", "18_extra_maps.png"):
    image = bpy.data.images.load(os.path.join(SHOT_DIR, name))
    scene.render.image_settings.file_format = "WEBP"
    scene.render.image_settings.quality = 88
    image.save_render(os.path.join(PUBLIC, "screenshots", name.replace(".png", ".webp")), scene=scene)
    bpy.data.images.remove(image)

stats_path = os.path.join(PUBLIC, "stats.json")
with open(stats_path, encoding="utf-8") as handle:
    stats = json.load(handle)
stats["extra"] = {
    "name": "Metal Toolbox",
    "author": "Mateusz Sadek",
    "source": "https://polyhaven.com/a/metal_toolbox",
    "license": "CC0 1.0",
    "objects": len(parts),
    "polygons": sum(len(o.data.polygons) for o in parts),
    "maps": [{"file": f"extra/textures/{f}", "input": t, "colorSpace": s} for f, t, s in MAPS],
}
with open(stats_path, "w", encoding="utf-8") as handle:
    json.dump(stats, handle, indent=2)

bpy.data.materials.remove(before)
scene.render.image_settings.file_format = "PNG"
bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH, compress=True, relative_remap=True)
bpy.ops.file.make_paths_relative()
bpy.ops.wm.save_mainfile(compress=True)
log(f"saved {BLEND_PATH}")
sys.exit(0)
