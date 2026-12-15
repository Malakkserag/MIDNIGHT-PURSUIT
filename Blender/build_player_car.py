"""
MIDNIGHT PURSUIT - player sports car generator for Blender (tested with Blender 5.x).

Builds a low-poly sports car and exports it for Unity.
  * Real size: about 4.5 m long, 1.9 m wide, 1.3 m high. Ground (bottom of the tyres) at Z = 0.
  * The car's FRONT points to -Y (Blender's usual "front"). Unity checks where the headlights are
    and turns the model around if needed, so this never has to be fixed by hand.
  * Objects: "Body" (everything that doesn't move) and four wheels "Wheel_FL", "Wheel_FR",
    "Wheel_RL", "Wheel_RR", each with its origin at the wheel centre so Unity can spin them.
  * Materials are only named here (Paint, Glass, Trim, Tyre, Rim, HeadLight, TailLight).
    Unity gives each name its real look (glossy paint, glowing lights...).

Run from Blender's Scripting tab (Run Script), or headless:
  blender --background --python build_player_car.py -- <out.fbx> <out.blend>
"""
import math
import sys

import bpy
import bmesh

WIDTH = 1.86
WHEEL_R = 0.36
WHEEL_W = 0.28
AXLE_Y = 1.38          # front axle at -AXLE_Y, rear at +AXLE_Y
TRACK_X = 0.80         # wheel centre distance from the middle

COLORS = {  # preview colours in Blender only
    "Paint": (0.05, 0.2, 0.9, 1), "Glass": (0.02, 0.03, 0.05, 1), "Trim": (0.04, 0.04, 0.045, 1),
    "Tyre": (0.015, 0.015, 0.015, 1), "Rim": (0.7, 0.72, 0.75, 1),
    "HeadLight": (1.0, 0.97, 0.85, 1), "TailLight": (1.0, 0.05, 0.05, 1),
}


def clear_scene():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete()
    for block in (bpy.data.meshes, bpy.data.materials):
        for item in list(block):
            if item.users == 0:
                block.remove(item)


def mat(name):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.diffuse_color = COLORS[name]
    return m


def profile_solid(name, profile, width, material, bevel=0.0):
    """Side profile (list of (y, z) points, going round the outline) extruded across the X axis."""
    bm = bmesh.new()
    left = [bm.verts.new((-width / 2, y, z)) for y, z in profile]
    right = [bm.verts.new((width / 2, y, z)) for y, z in profile]
    bm.faces.new(left)
    bm.faces.new(list(reversed(right)))
    n = len(profile)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((left[i], left[j], right[j], right[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    o.data.materials.append(mat(material))
    if bevel > 0:
        bpy.context.view_layer.objects.active = o
        mod = o.modifiers.new("Bevel", "BEVEL")
        mod.width = bevel
        mod.segments = 3
        mod.limit_method = "ANGLE"
        bpy.ops.object.select_all(action="DESELECT")
        o.select_set(True)
        bpy.ops.object.modifier_apply(modifier=mod.name)
    return o


def box(name, size, loc, material, bevel=0.0):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc)
    o = bpy.context.active_object
    o.name = name
    o.scale = size
    bpy.ops.object.transform_apply(scale=True)
    if bevel > 0:
        mod = o.modifiers.new("Bevel", "BEVEL")
        mod.width = bevel
        mod.segments = 2
        bpy.ops.object.modifier_apply(modifier=mod.name)
    o.data.materials.append(mat(material))
    return o


def join(objs, name):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    o = bpy.context.active_object
    o.name = name
    return o


def wheel(name, x, y):
    """Tyre + rim + hub, axle along X, origin at the wheel centre."""
    rot = (0, math.pi / 2, 0)
    bpy.ops.mesh.primitive_cylinder_add(vertices=28, radius=WHEEL_R, depth=WHEEL_W, location=(x, y, WHEEL_R), rotation=rot)
    tyre = bpy.context.active_object
    tyre.data.materials.append(mat("Tyre"))
    side = 1 if x > 0 else -1
    bpy.ops.mesh.primitive_cylinder_add(vertices=28, radius=WHEEL_R * 0.68, depth=0.04,
                                        location=(x + side * (WHEEL_W / 2), y, WHEEL_R), rotation=rot)
    rim = bpy.context.active_object
    rim.data.materials.append(mat("Rim"))
    parts = [tyre, rim]
    # A cross of spokes (two bars, no rotation needed) so the spinning is visible.
    sx_ = x + side * (WHEEL_W / 2 + 0.03)
    parts.append(box(f"{name}_spokeA", (0.03, WHEEL_R * 1.25, 0.07), (sx_, y, WHEEL_R), "Trim"))
    parts.append(box(f"{name}_spokeB", (0.03, 0.07, WHEEL_R * 1.25), (sx_, y, WHEEL_R), "Trim"))
    bpy.ops.mesh.primitive_cylinder_add(vertices=16, radius=0.07, depth=0.05,
                                        location=(x + side * (WHEEL_W / 2 + 0.05), y, WHEEL_R), rotation=rot)
    hub = bpy.context.active_object
    hub.data.materials.append(mat("Rim"))
    parts.append(hub)
    w = join(parts, name)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    # Origin at the wheel centre (needed for spinning in Unity).
    bpy.context.scene.cursor.location = (x, y, WHEEL_R)
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
    return w


def build():
    clear_scene()
    body = []

    # Lower body: the side silhouette from the front bumper (y = -2.27) to the rear bumper (y = +2.26).
    lower = [(-2.18, 0.24), (-2.27, 0.52), (-2.12, 0.72), (-0.78, 0.92), (1.6, 0.98),
             (2.16, 0.96), (2.26, 0.62), (2.16, 0.24)]
    body.append(profile_solid("LowerBody", lower, WIDTH, "Paint", bevel=0.05))

    # Cabin (greenhouse): narrower than the body, all glass; the roof panel sits on top.
    cabin = [(-0.86, 0.9), (-0.12, 1.25), (0.78, 1.24), (1.72, 0.96)]
    body.append(profile_solid("Cabin", cabin, WIDTH * 0.8, "Glass", bevel=0.03))
    body.append(box("Roof", (WIDTH * 0.78, 0.92, 0.05), (0, 0.33, 1.265), "Paint", bevel=0.02))
    # Pillars between the windows.
    for sx in (-1, 1):
        body.append(box(f"PillarB_{sx}", (0.05, 0.12, 0.3), (sx * WIDTH * 0.4, 0.42, 1.08), "Paint"))

    # Front: headlights, grille and a splitter.
    for sx in (-1, 1):
        body.append(box(f"HeadLight_{sx}", (0.46, 0.1, 0.11), (sx * 0.6, -2.19, 0.64), "HeadLight", bevel=0.02))
    body.append(box("Grille", (1.1, 0.06, 0.16), (0, -2.26, 0.38), "Trim"))
    body.append(box("Splitter", (1.7, 0.25, 0.04), (0, -2.2, 0.22), "Trim"))

    # Rear: tail lights, a light bar, diffuser, exhausts and a spoiler.
    for sx in (-1, 1):
        body.append(box(f"TailLight_{sx}", (0.5, 0.06, 0.1), (sx * 0.58, 2.25, 0.78), "TailLight", bevel=0.01))
        bpy.ops.mesh.primitive_cylinder_add(vertices=16, radius=0.06, depth=0.15, location=(sx * 0.45, 2.24, 0.3),
                                            rotation=(math.pi / 2, 0, 0))
        ex = bpy.context.active_object
        ex.data.materials.append(mat("Rim"))
        body.append(ex)
    body.append(box("TailBar", (0.62, 0.05, 0.04), (0, 2.26, 0.79), "TailLight"))
    body.append(box("Diffuser", (1.5, 0.2, 0.1), (0, 2.18, 0.27), "Trim"))
    body.append(box("SpoilerWing", (1.7, 0.28, 0.04), (0, 2.02, 1.16), "Paint", bevel=0.01))
    for sx in (-1, 1):
        body.append(box(f"SpoilerStrut_{sx}", (0.05, 0.1, 0.2), (sx * 0.55, 2.02, 1.05), "Trim"))

    # Side skirts and mirrors.
    for sx in (-1, 1):
        body.append(box(f"Skirt_{sx}", (0.05, 1.7, 0.1), (sx * (WIDTH / 2 + 0.01), 0, 0.3), "Trim"))
        body.append(box(f"Mirror_{sx}", (0.18, 0.1, 0.08), (sx * (WIDTH / 2 + 0.05), -0.72, 1.0), "Paint", bevel=0.01))

    car = join(body, "Body")
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(35))

    for name, x, y in (("Wheel_FL", -TRACK_X, -AXLE_Y), ("Wheel_FR", TRACK_X, -AXLE_Y),
                       ("Wheel_RL", -TRACK_X, AXLE_Y), ("Wheel_RR", TRACK_X, AXLE_Y)):
        wheel(name, x, y)
    return car


def export(fbx_path, blend_path):
    if blend_path:
        bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    if fbx_path:
        bpy.ops.export_scene.fbx(
            filepath=fbx_path, use_selection=False,
            apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
            axis_forward="-Z", axis_up="Y", bake_space_transform=True,
            object_types={"MESH"}, use_mesh_modifiers=True, mesh_smooth_type="FACE",
            add_leaf_bones=False,
        )


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    build()
    export(argv[0] if len(argv) > 0 else None, argv[1] if len(argv) > 1 else None)
