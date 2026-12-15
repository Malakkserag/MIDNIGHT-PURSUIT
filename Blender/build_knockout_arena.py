"""
MIDNIGHT PURSUIT - Knockout arena generator for Blender (tested with Blender 5.x).

Builds a floating sci-fi arena and exports it for Unity.
  * Deck: 44 x 44 m square, TOP SURFACE AT Z = 0, centred on the origin.
    (Unity's KnockoutMode uses an invisible 44 x 44 m box for physics, so keep the deck top flat,
    square and 44 m wide if you edit it. Everything else is decoration and can change freely.)
  * Materials are only named here (Deck, Hull, Metal, NeonCyan, NeonPink, Thruster,
    StripeYellow, StripeBlack, Emblem). Unity gives each name its real look in code, so you can
    recolour things in Blender for preview without breaking anything.

Run from Blender's Scripting tab (Run Script), or headless:
  blender --background --python build_knockout_arena.py -- <out.fbx> <out.blend>
"""
import math
import sys

import bpy
import bmesh

SIZE = 44.0          # deck width (m)
THICK = 2.0          # deck thickness (m)
STRIPE_W = 1.4       # hazard stripe band width (m)
STRIPE_SEG = 2.0     # length of one yellow/black stripe segment (m)

COLORS = {  # preview colours in Blender only
    "Deck": (0.06, 0.06, 0.07, 1), "Hull": (0.03, 0.03, 0.04, 1), "Metal": (0.35, 0.36, 0.4, 1),
    "NeonCyan": (0.1, 0.9, 1.0, 1), "NeonPink": (1.0, 0.2, 0.8, 1), "Thruster": (1.0, 0.45, 0.1, 1),
    "StripeYellow": (1.0, 0.8, 0.05, 1), "StripeBlack": (0.02, 0.02, 0.02, 1), "Emblem": (1.0, 0.2, 0.8, 1),
    "PanelLine": (0.015, 0.015, 0.02, 1), "EmblemCyan": (0.1, 0.9, 1.0, 1),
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


def beam(name, p1, p2, thickness, material):
    """A square beam from point p1 to point p2."""
    from mathutils import Vector
    a, b = Vector(p1), Vector(p2)
    d = b - a
    bpy.ops.mesh.primitive_cube_add(size=1, location=(a + b) / 2)
    o = bpy.context.active_object
    o.name = name
    o.scale = (thickness, thickness, d.length)
    o.rotation_mode = "QUATERNION"
    o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(d.normalized())
    bpy.ops.object.transform_apply(rotation=True, scale=True)
    o.data.materials.append(mat(material))
    return o


def cylinder(name, r, depth, loc, material, verts=32, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=depth, location=loc, rotation=rot)
    o = bpy.context.active_object
    o.name = name
    o.data.materials.append(mat(material))
    return o


def ring(name, r_out, r_in, z, material, verts=64):
    """Flat ring (annulus) lying on the deck."""
    bm = bmesh.new()
    outer = [bm.verts.new((r_out * math.cos(a), r_out * math.sin(a), z)) for a in
             (i * 2 * math.pi / verts for i in range(verts))]
    inner = [bm.verts.new((r_in * math.cos(a), r_in * math.sin(a), z)) for a in
             (i * 2 * math.pi / verts for i in range(verts))]
    for i in range(verts):
        j = (i + 1) % verts
        bm.faces.new((outer[i], outer[j], inner[j], inner[i]))
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    o.data.materials.append(mat(material))
    return o


def build():
    clear_scene()
    h = SIZE / 2
    parts = []

    # Deck slab: top at z = 0.
    parts.append(box("Deck", (SIZE, SIZE, THICK), (0, 0, -THICK / 2), "Deck", bevel=0.15))

    # Hazard stripes around the edge (thin tiles just above the deck so they don't z-fight).
    z = 0.01
    n = int(SIZE / STRIPE_SEG)
    for side in range(4):
        for i in range(n):
            along = -h + STRIPE_SEG * (i + 0.5)
            material = "StripeYellow" if i % 2 == 0 else "StripeBlack"
            across = h - STRIPE_W / 2
            if side == 0:
                loc, size = (along, across, z), (STRIPE_SEG, STRIPE_W, 0.02)
            elif side == 1:
                loc, size = (along, -across, z), (STRIPE_SEG, STRIPE_W, 0.02)
            elif side == 2:
                loc, size = (across, along, z), (STRIPE_W, STRIPE_SEG, 0.02)
            else:
                loc, size = (-across, along, z), (STRIPE_W, STRIPE_SEG, 0.02)
            parts.append(box(f"Stripe_{side}_{i}", size, loc, material))

    # Neon trim along the outer top edge and a second, pink line along the bottom edge.
    for name, zz, material in (("NeonTop", 0.04, "NeonCyan"), ("NeonBottom", -THICK + 0.1, "NeonPink")):
        t = 0.25
        parts.append(box(name + "_N", (SIZE, t, 0.08), (0, h - t / 2, zz), material))
        parts.append(box(name + "_S", (SIZE, t, 0.08), (0, -h + t / 2, zz), material))
        parts.append(box(name + "_E", (t, SIZE, 0.08), (h - t / 2, 0, zz), material))
        parts.append(box(name + "_W", (t, SIZE, 0.08), (-h + t / 2, 0, zz), material))

    # Panel lines: a grid of thin dark grooves on the deck, so it reads as metal plates, not one flat
    # surface. They stop at the hazard stripes and are flush with the deck (decoration only).
    inner = h - STRIPE_W
    step = 5.5
    k = 1
    while k * step < inner:
        for s in (-1, 1):
            c = s * k * step
            parts.append(box(f"PanelX_{k}_{s}", (inner * 2, 0.08, 0.01), (0, c, 0.006), "PanelLine"))
            parts.append(box(f"PanelY_{k}_{s}", (0.08, inner * 2, 0.01), (c, 0, 0.006), "PanelLine"))
        k += 1

    # Small guide lights just inside the stripes, every 4 m, like runway lights.
    spacing = 4.0
    d = inner - 0.6
    n_lights = int((2 * d) / spacing)
    for i in range(n_lights + 1):
        t = -d + i * (2 * d / n_lights)
        for name, loc in (("N", (t, d, 0.02)), ("S", (t, -d, 0.02)), ("E", (d, t, 0.02)), ("W", (-d, t, 0.02))):
            parts.append(box(f"GuideLight_{name}_{i}", (0.35, 0.35, 0.04), loc, "NeonCyan"))

    # Centre emblem: two neon rings and a cross, flush with the deck.
    parts.append(ring("EmblemOuter", 7.0, 6.4, 0.012, "Emblem"))
    parts.append(ring("EmblemInner", 3.2, 2.8, 0.012, "EmblemCyan"))
    parts.append(box("EmblemBarX", (12.0, 0.3, 0.02), (0, 0, 0.012), "Emblem"))
    parts.append(box("EmblemBarY", (0.3, 12.0, 0.02), (0, 0, 0.012), "Emblem"))

    # Hull under the deck: an upside-down pyramid frustum, so the arena looks like a floating ship.
    bpy.ops.mesh.primitive_cone_add(vertices=4, radius1=h * 1.38, radius2=h * 0.45, depth=12,
                                    location=(0, 0, -THICK - 6), rotation=(math.pi, 0, math.pi / 4))
    hull = bpy.context.active_object
    hull.name = "Hull"
    hull.data.materials.append(mat("Hull"))
    parts.append(hull)

    # Hull ribs: metal beams running down the four sloped faces of the hull, from the deck's
    # underside to the main engine. Each beam is placed between its two end points and turned to
    # point from one to the other, so it always stays UNDER the deck (it never pokes through).
    for sx, sy in ((1, 1), (1, -1), (-1, 1), (-1, -1)):
        top = (sx * h * 0.92, sy * h * 0.92, -THICK - 0.4)
        bottom = (sx * h * 0.28, sy * h * 0.28, -THICK - 12.0)
        parts.append(beam(f"Rib_{sx}_{sy}", top, bottom, 0.9, "Metal"))
    # A metal frame under the deck edge, so the deck looks like it sits on a structure.
    for name, size, loc in (("FrameN", (SIZE * 0.96, 0.8, 0.8), (0, h * 0.96 - 0.4, -THICK - 0.4)),
                            ("FrameS", (SIZE * 0.96, 0.8, 0.8), (0, -h * 0.96 + 0.4, -THICK - 0.4)),
                            ("FrameE", (0.8, SIZE * 0.96, 0.8), (h * 0.96 - 0.4, 0, -THICK - 0.4)),
                            ("FrameW", (0.8, SIZE * 0.96, 0.8), (-h * 0.96 + 0.4, 0, -THICK - 0.4))):
        parts.append(box(name, size, loc, "Metal"))

    # Thrusters: one big engine in the middle and four small ones, glowing orange underneath.
    parts.append(cylinder("ThrusterMain", 4.0, 3.0, (0, 0, -THICK - 13.5), "Metal", 48))
    parts.append(cylinder("ThrusterMainGlow", 3.4, 0.3, (0, 0, -THICK - 15.1), "Thruster", 48))
    # Corner towers, just OUTSIDE the deck so they never block the cars. Each one is a light pylon
    # on top and an engine pod underneath (the corner engines used to sit inside the hull, hidden).
    for sx in (-1, 1):
        for sy in (-1, 1):
            x, y = sx * (h + 1.6), sy * (h + 1.6)
            parts.append(box(f"Pylon_{sx}_{sy}", (1.0, 1.0, 9.0), (x, y, 2.5), "Metal", bevel=0.1))
            parts.append(box(f"PylonLight_{sx}_{sy}", (1.2, 1.2, 0.6), (x, y, 7.3),
                             "NeonPink" if sx == sy else "NeonCyan"))
            # Two arms, one to each side of the deck corner, so every tower is symmetric.
            parts.append(box(f"PylonArmX_{sx}_{sy}", (2.4, 0.6, 0.6), (x - sx * 1.2, y, -1.0), "Metal"))
            parts.append(box(f"PylonArmY_{sx}_{sy}", (0.6, 2.4, 0.6), (x, y - sy * 1.2, -1.0), "Metal"))
            # Engine pod under the tower: a metal housing with a glowing nozzle at the bottom.
            parts.append(cylinder(f"Pod_{sx}_{sy}", 1.4, 3.2, (x, y, -3.6), "Metal", 24))
            parts.append(cylinder(f"PodRing_{sx}_{sy}", 1.6, 0.3, (x, y, -2.3), "NeonPink" if sx == sy else "NeonCyan", 24))
            parts.append(cylinder(f"PodGlow_{sx}_{sy}", 1.15, 0.2, (x, y, -5.25), "Thruster", 24))

    # Join everything into one object per material group would lose names; join all into one mesh
    # (one draw-friendly object) but keep the material slots.
    bpy.ops.object.select_all(action="DESELECT")
    for p in parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    arena = bpy.context.active_object
    arena.name = "KnockoutArena"
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    return arena


def export(fbx_path, blend_path):
    if blend_path:
        bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    if fbx_path:
        bpy.ops.export_scene.fbx(
            filepath=fbx_path,
            use_selection=False,
            apply_unit_scale=True,
            apply_scale_options="FBX_SCALE_ALL",   # 1 Blender unit = 1 Unity metre, scale 1
            axis_forward="-Z", axis_up="Y",        # Unity's axes
            bake_space_transform=True,
            object_types={"MESH"},
            use_mesh_modifiers=True,
            mesh_smooth_type="FACE",
            add_leaf_bones=False,
        )


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    build()
    export(argv[0] if len(argv) > 0 else None, argv[1] if len(argv) > 1 else None)
