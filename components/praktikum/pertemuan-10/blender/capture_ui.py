"""Screenshots of the real Blender UI (needs a display, not -b):

    blender --factory-startup --window-geometry 0 0 1600 1000 \
        P10_Kelompok1_SciFiCrate.blend --python capture_ui.py -- crate
    blender --factory-startup --window-geometry 0 0 1600 1000 \
        extra/P10_Kelompok1_Extra_MetalToolbox.blend --python capture_ui.py -- extra

"crate" captures the seams in Edit Mode, the final UV layout in the UV Editor and
the material's node graph; "extra" captures the toolbox node graph. Each step
runs from a timer so Blender can redraw in between; Blender quits at the end.
"""

import os
import sys

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
SHOT_DIR = os.path.join(os.path.dirname(HERE), "screenshots")
PUBLIC_SHOTS = os.path.join(os.path.dirname(HERE), "..", "..", "..", "public", "praktikum-10", "screenshots")
MODE = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else "crate"
CRATE_PARTS = ["Crate_Body", "Side_Panel", "Handle", "Vent_Slats", "Foot_FL", "Foot_FR", "Foot_BL", "Foot_BR"]


def main_area():
    """The biggest area of the window: the one we turn into each editor in turn."""
    window = bpy.context.window_manager.windows[0]
    area = max(window.screen.areas, key=lambda a: a.width * a.height)
    region = next(r for r in area.regions if r.type == "WINDOW")
    return window, area, region


def shot(name):
    """Screenshot the main area to screenshots/, plus a WebP copy for the portal."""
    window, area, _ = main_area()
    path = os.path.join(SHOT_DIR, name)
    with bpy.context.temp_override(window=window, area=area):
        bpy.ops.screen.screenshot_area(filepath=path)
    image = bpy.data.images.load(path)
    settings = bpy.context.scene.render.image_settings
    previous = settings.file_format
    settings.file_format = "WEBP"
    settings.quality = 88
    image.save_render(os.path.join(PUBLIC_SHOTS, name.replace(".png", ".webp")))
    settings.file_format = previous
    bpy.data.images.remove(image)
    print(f"[P10-ui] {name}", flush=True)


def select_only(names, active):
    for obj in bpy.context.view_layer.objects:
        obj.select_set(obj.name in names)
    bpy.context.view_layer.objects.active = bpy.data.objects[active]


def object_mode():
    window, area, _ = main_area()
    if bpy.context.object and bpy.context.object.mode != "OBJECT":
        with bpy.context.temp_override(window=window, area=area):
            bpy.ops.object.mode_set(mode="OBJECT")


def seams_view():
    """3D Viewport from the crate camera's angle, Edit Mode, Edge Select: seams draw red."""
    window, area, region = main_area()
    area.type = "VIEW_3D"
    space = area.spaces.active
    space.show_region_toolbar = space.show_region_ui = False
    space.shading.type = "SOLID"
    space.overlay.show_edge_seams = True
    space.region_3d.view_perspective = "PERSP"
    space.region_3d.view_rotation = bpy.data.objects["Camera_Crate"].matrix_world.to_quaternion()
    bpy.data.objects["Ground"].hide_set(True)
    select_only(CRATE_PARTS, "Crate_Body")
    with bpy.context.temp_override(window=window, area=area, region=region):
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_mode(type="EDGE")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.view3d.view_selected()  # Numpad . on the whole crate
        bpy.ops.mesh.select_all(action="DESELECT")  # unselected, so only seams are coloured


def uv_view():
    """UV Editor with the base colour map behind the packed atlas."""
    window, area, region = main_area()
    with bpy.context.temp_override(window=window, area=area, region=region):
        bpy.ops.mesh.select_mode(type="FACE")
        bpy.ops.mesh.select_all(action="SELECT")
    area.type = "IMAGE_EDITOR"
    area.ui_type = "UV"
    space = area.spaces.active
    space.image = bpy.data.images["crate_basecolor.png"]
    space.show_region_toolbar = space.show_region_ui = False
    region = next(r for r in area.regions if r.type == "WINDOW")
    with bpy.context.temp_override(window=window, area=area, region=region):
        # Mesh faces stay selected (so their UVs are shown) but the UVs are not,
        # so the islands draw as outlines instead of an orange fill over the texture.
        bpy.ops.uv.select_all(action="DESELECT")
        bpy.ops.image.view_all(fit_view=True)


def node_editor(active):
    """Turn the area into the Shader Editor showing the active object's material."""
    object_mode()
    _, area, _ = main_area()
    select_only([active], active)
    area.type = "NODE_EDITOR"
    area.ui_type = "ShaderNodeTree"
    space = area.spaces.active
    space.shader_type = "OBJECT"
    space.show_region_toolbar = space.show_region_ui = False


def frame_nodes():
    """Home in the Shader Editor; needs one redraw after node_editor() to see the node tree."""
    window, area, _ = main_area()
    region = next(r for r in area.regions if r.type == "WINDOW")
    with bpy.context.temp_override(window=window, area=area, region=region):
        bpy.ops.node.view_all()


if MODE == "crate":
    STEPS = [
        seams_view,
        lambda: shot("19_ui_seams_edit_mode.png"),
        uv_view,
        lambda: shot("20_ui_uv_editor.png"),
        lambda: node_editor("Crate_Body"),
        frame_nodes,
        lambda: shot("07_node_graph.png"),
    ]
else:
    toolbox = next(o.name for o in bpy.data.objects if o.type == "MESH" and o.name != "Ground")
    STEPS = [lambda: node_editor(toolbox), frame_nodes, lambda: shot("21_extra_node_graph.png")]


def run_next():
    """Run one step, then come back after a redraw; quit when done or when a step fails."""
    try:
        if STEPS:
            STEPS.pop(0)()
            return 1.0
    except Exception as error:  # a failed step must not leave the window open
        print(f"[P10-ui] step failed: {error!r}", flush=True)
    bpy.ops.wm.quit_blender()
    return None


bpy.app.timers.register(run_next, first_interval=2.0)
