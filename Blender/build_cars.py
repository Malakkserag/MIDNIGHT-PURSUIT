"""
MIDNIGHT PURSUIT - car generator for Blender (tested with Blender 5.x).

Builds 8 ORIGINAL cars whose proportions are inspired by classic sports-car styles
(no real brand names, logos or exact designs) and exports one FBX per car for Unity.

Why the cars don't look flat: the body is LOFTED. Along the car's length we place cross-sections
("stations"), each a rounded rectangle (a superellipse) with its own width, bottom and top height.
Blender joins neighbouring sections into a continuous curved skin, and a Subdivision Surface
modifier smooths it. Raising the bottom of the sections above the wheels makes real wheel arches.

Conventions (same as the other generators):
  * Front of the car points to -Y, ground (bottom of the tyres) at Z = 0, metres.
  * Objects: "Body" (everything fixed) and "Wheel_FL/FR/RL/RR" with origins at the wheel centres.
  * Materials are only named: Paint, Glass, Trim, Tyre, Rim, HeadLight, TailLight, Seat.
    Unity gives each name its look; Paint is recoloured per car in the game.

Run headless:
  blender --background --python build_cars.py -- <output folder for FBX files> <folder for .blend files>
"""
import math
import os
import sys

import bpy
import bmesh

COLORS = {
    "Paint": (0.8, 0.1, 0.1, 1), "Glass": (0.02, 0.03, 0.05, 1), "Trim": (0.04, 0.04, 0.045, 1),
    "Tyre": (0.015, 0.015, 0.015, 1), "Rim": (0.7, 0.72, 0.75, 1), "Seat": (0.12, 0.05, 0.04, 1),
    "HeadLight": (1.0, 0.97, 0.85, 1), "TailLight": (1.0, 0.05, 0.05, 1),
    "LED": (0.85, 0.95, 1.0, 1), "Underglow": (0.2, 0.9, 1.0, 1), "Chrome": (0.9, 0.9, 0.92, 1),
    "Caliper": (0.85, 0.05, 0.05, 1),
}
RING = 20  # points per cross-section


# ------------------------------------------------------------------ helpers

def clear_scene():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete()
    for block in (bpy.data.meshes, bpy.data.materials, bpy.data.objects):
        for item in list(block):
            if item.users == 0:
                block.remove(item)


def mat(name):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.diffuse_color = COLORS[name]
    return m


def link(name, bm, material):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    o.data.materials.append(mat(material))
    return o


def section(y, hw, zb, zt, n=4.0, flat_bottom=True, taper=0.0):
    """Rounded-rectangle cross-section at length position y.
    taper > 0 narrows the upper half ("tumblehome", like a real car's shoulders curving in), and a
    small bulge at mid-height gives the body a shoulder line that catches the light."""
    zc, hh = (zb + zt) / 2, (zt - zb) / 2
    pts = []
    for i in range(RING):
        t = 2 * math.pi * i / RING
        c, s = math.cos(t), math.sin(t)
        x = hw * math.copysign(abs(c) ** (2 / n), c)
        if taper:
            x *= 1.0 - taper * max(0.0, s) ** 1.5 + 0.03 * math.cos(s * math.pi / 2) ** 8
        z = zc + hh * math.copysign(abs(s) ** (2 / n), s)
        if flat_bottom and s < 0:
            z = max(z, zb + 0.02)
        pts.append((x, y, z))
    return pts


def loft(name, stations, material, n=4.0, subdiv=1, taper=0.0):
    """Skin through a list of (y, half_width, z_bottom, z_top) stations, with closed ends."""
    bm = bmesh.new()
    rings = [[bm.verts.new(p) for p in section(y, hw, zb, zt, n, taper=taper)] for (y, hw, zb, zt) in stations]
    for a, b in zip(rings, rings[1:]):
        for i in range(RING):
            j = (i + 1) % RING
            bm.faces.new((a[i], a[j], b[j], b[i]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    o = link(name, bm, material)
    if subdiv:
        bpy.context.view_layer.objects.active = o
        mod = o.modifiers.new("Smooth", "SUBSURF")
        mod.levels = subdiv
        mod.render_levels = subdiv
    return o


def box(name, size, loc, material, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc, rotation=rot)
    o = bpy.context.active_object
    o.name = name
    o.scale = size
    o.data.materials.append(mat(material))
    return o


def cyl(name, r, depth, loc, material, rot=(0, 0, 0), verts=24):
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=depth, location=loc, rotation=rot)
    o = bpy.context.active_object
    o.name = name
    o.data.materials.append(mat(material))
    return o


def join(objs, name):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.convert(target="MESH")  # applies the Subdivision modifiers
    bpy.ops.object.join()
    o = bpy.context.active_object
    o.name = name
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    return o


def wheel(name, x, y, r, w):
    rot = (0, math.pi / 2, 0)
    side = 1 if x > 0 else -1
    face = x + side * w / 2
    parts = [
        cyl(name + "_tyre", r, w, (x, y, r), "Tyre", rot, 32),
        cyl(name + "_tyreIn", r * 0.92, w + 0.02, (x, y, r), "Tyre", rot, 32),
        cyl(name + "_barrel", r * 0.7, 0.02, (face - side * 0.01, y, r), "Trim", rot, 32),  # dark rim inside
        cyl(name + "_hub", 0.08, 0.06, (face + side * 0.04, y, r), "Rim", rot, 16),
        # Brake caliper: a red block in front of the dark barrel, seen through the spokes.
        box(name + "_caliper", (0.015, 0.18, 0.12), (face + side * 0.008, y + 0.05, r + r * 0.4), "Caliper"),
    ]
    # Ten thin spokes (a "multi-spoke" sports rim); each is created already rotated.
    for k in range(10):
        a = k * math.pi / 10
        parts.append(box(f"{name}_sp{k}", (0.025, r * 1.36, 0.035), (face + side * 0.02, y, r), "Rim", (a, 0, 0)))
    bpy.context.view_layer.update()
    wobj = join(parts, name)
    bpy.context.scene.cursor.location = (x, y, r)
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
    return wobj


def width_at(stations, y):
    """Body half-width at length position y (interpolated between stations), at the shoulder."""
    for (y0, w0, _, _), (y1, w1, _, _) in zip(stations, stations[1:]):
        if y0 <= y <= y1:
            t = (y - y0) / (y1 - y0) if y1 != y0 else 0
            return (w0 + (w1 - w0) * t) * 1.02
    return stations[0][1]


def arch_flare(name, x, y, r):
    """A raised lip around the top half of a wheel opening (a half torus standing on its side)."""
    bpy.ops.mesh.primitive_torus_add(major_radius=r + 0.07, minor_radius=0.05, major_segments=28, minor_segments=8,
                                     location=(x, y, r), rotation=(0, math.pi / 2, 0))
    o = bpy.context.active_object
    o.name = name
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z < r + 0.02], context="VERTS")
    bm.to_mesh(o.data)
    bm.free()
    o.data.materials.append(mat("Paint"))
    return o


# ------------------------------------------------------------------ car builder

def build_car(spec):
    clear_scene()
    parts = []
    L = spec["length"]
    hwmax = max(s[1] for s in spec["body"])

    parts.append(loft("Body_shell", spec["body"], "Paint", n=spec.get("round", 4.0), subdiv=2, taper=0.16))

    # Details that catch light and shadow, so the body reads as a 3D object:
    r_w, w_w = spec["wheel"]
    for ay in spec["axles"]:
        for sx in (-1, 1):
            parts.append(arch_flare(f"Flare_{ay}_{sx}", sx * (width_at(spec["body"], ay) - 0.02), ay, r_w))
    front_axle, rear_axle = spec["axles"]
    for sx in (-1, 1):
        # Door shut lines (thin dark grooves) and a side intake behind the front wheel.
        for dy in spec.get("doors", [front_axle + 0.75, (front_axle + rear_axle) / 2 + 0.45]):
            x = sx * (width_at(spec["body"], dy) + 0.004)
            parts.append(box(f"Door_{dy}_{sx}", (0.012, 0.025, 0.42), (x, dy, 0.55), "Trim"))
        vy = front_axle + 0.62
        parts.append(box(f"Vent_{sx}", (0.03, 0.42, 0.12), (sx * (width_at(spec["body"], vy) - 0.005), vy, 0.6), "Trim",
                         (0, 0, 0)))
    if spec.get("cabin"):
        parts.append(loft("Cabin_glass", spec["cabin"], "Glass", n=3.5))
        # Roof panel: a thin painted skin over the top of the cabin.
        roof = [(y, hw * 0.96, zt - 0.04, zt + 0.015) for (y, hw, zb, zt) in spec["cabin"][1:-1]]
        if len(roof) >= 2:
            parts.append(loft("Roof", roof, "Paint", n=6.0))
    if spec.get("open_top"):
        # Open roadster: windscreen, two seats and roll hoops.
        ws = spec["windscreen"]  # (y, z, half_width)
        parts.append(box("Windscreen", (ws[2] * 2, 0.04, 0.32), (0, ws[0], ws[1] + 0.06), "Glass", (math.radians(-32), 0, 0)))
        for sx in (-1, 1):
            parts.append(box(f"Seat_{sx}", (0.5, 0.55, 0.12), (sx * 0.38, ws[0] + 0.75, ws[1] - 0.12), "Seat"))
            parts.append(box(f"SeatBack_{sx}", (0.5, 0.1, 0.55), (sx * 0.38, ws[0] + 1.05, ws[1] + 0.1), "Seat",
                             (math.radians(-12), 0, 0)))
            parts.append(loft(f"Hoop_{sx}", [(ws[0] + 1.25, 0.22, ws[1] - 0.05, ws[1] + 0.32),
                                              (ws[0] + 1.6, 0.25, ws[1] - 0.15, ws[1] + 0.2)], "Paint", n=3.0))
            parts[-1].location.x = sx * 0.38

    # Lights, placed on the nose and the tail.
    fy, ry = -L / 2, L / 2
    hz, tz = spec["light_z"]
    for sx in (-1, 1):
        parts.append(box(f"Head_{sx}", (0.42, 0.14, 0.1), (sx * hwmax * 0.62, fy + 0.12, hz), "HeadLight",
                         (math.radians(-18), 0, math.radians(sx * 8))))
        parts.append(box(f"Tail_{sx}", (0.48, 0.1, 0.09), (sx * hwmax * 0.6, ry - 0.06, tz), "TailLight"))
        # LED daytime-running strip above each headlight (thin, very bright).
        parts.append(box(f"LED_{sx}", (0.44, 0.05, 0.022), (sx * hwmax * 0.62, fy + 0.15, hz + 0.075), "LED",
                         (math.radians(-18), 0, math.radians(sx * 8))))
    # Full-width tail-light bar on every car (the modern "light blade" look).
    parts.append(box("TailBar", (hwmax * 1.75, 0.08, 0.04), (0, ry - 0.05, tz + 0.06), "TailLight"))
    # Neon underglow: a glowing sheet under the floor (Unity adds a real light for some cars).
    parts.append(box("Underglow", (hwmax * 1.5, L * 0.62, 0.01), (0, 0, 0.2), "Underglow"))
    parts.append(box("Grille", (hwmax * 1.05, 0.12, 0.16), (0, fy + 0.06, spec["grille_z"]), "Trim"))
    parts.append(box("Diffuser", (hwmax * 1.5, 0.3, 0.08), (0, ry - 0.15, 0.27), "Trim"))
    for sx in (-1, 1):
        parts.append(cyl(f"Exhaust_{sx}", 0.055, 0.2, (sx * 0.4, ry - 0.02, 0.3), "Rim", (math.pi / 2, 0, 0), 16))
        parts.append(box(f"Skirt_{sx}", (0.06, spec["wheelbase"] * 0.62, 0.08),
                         (sx * hwmax * 0.99, (spec["axles"][0] + spec["axles"][1]) / 2, 0.28), "Trim"))
        if spec.get("cabin"):
            mz = spec["mirror_z"]
            parts.append(box(f"Mirror_{sx}", (0.16, 0.1, 0.08), (sx * (hwmax * 0.8), spec["mirror_y"], mz), "Paint"))
    if spec.get("spoiler"):
        sy, sz, sw = spec["spoiler"]
        parts.append(box("Wing", (sw, 0.3, 0.04), (0, sy, sz), "Paint", (math.radians(-6), 0, 0)))
        for sx in (-1, 1):
            parts.append(box(f"WingLeg_{sx}", (0.05, 0.1, sz - spec["spoiler_base"]),
                             (sx * sw * 0.32, sy, (sz + spec["spoiler_base"]) / 2), "Trim"))
    if spec.get("hood_scoop"):
        y0, z0 = spec["hood_scoop"]
        parts.append(loft("Scoop", [(y0 - 0.35, 0.16, z0 - 0.05, z0), (y0, 0.2, z0 - 0.05, z0 + 0.07),
                                    (y0 + 0.25, 0.2, z0 - 0.05, z0 + 0.08)], "Trim", n=3.0))
    if spec.get("stripes"):
        for sx in (-1, 1):
            parts.append(loft(f"Stripe_{sx}", [(y, 0.08, zt - 0.006, zt + 0.006) for (y, hw, zb, zt) in spec["stripes"]],
                              "Trim", n=8.0, subdiv=0))
            parts[-1].location.x = sx * 0.17

    bpy.context.view_layer.update()
    join(parts, "Body")
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(40))

    r, w = spec["wheel"]
    tx = hwmax - w / 2 + 0.01
    for name, x, y in (("Wheel_FL", -tx, spec["axles"][0]), ("Wheel_FR", tx, spec["axles"][0]),
                       ("Wheel_RL", -tx, spec["axles"][1]), ("Wheel_RR", tx, spec["axles"][1])):
        wheel(name, x, y, r, w)


def bake_ao(path, size=1024, samples=48):
    """Bakes AMBIENT OCCLUSION for the "Body" object into a texture.
    AO = how much of the sky each point can see. Points deep in gaps (under the wheel arches, between
    panels, the lower sides near the road) see less of it and get darker. Baking it into a texture
    gives the car soft contact shadows that a real-time game can't compute well on its own.
    A temporary ground plane is added so the lower body darkens near the road, like a real car."""
    body = bpy.data.objects["Body"]
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = samples

    # UV layout for the texture (automatic "smart" projection with a small margin between islands).
    bpy.ops.object.select_all(action="DESELECT")
    body.select_set(True)
    bpy.context.view_layer.objects.active = body
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.01)
    bpy.ops.object.mode_set(mode="OBJECT")

    bpy.ops.mesh.primitive_plane_add(size=30, location=(0, 0, 0))
    ground = bpy.context.active_object

    img = bpy.data.images.new("AO", size, size, alpha=False)
    for m in body.data.materials:
        m.use_nodes = True
        node = m.node_tree.nodes.new("ShaderNodeTexImage")
        node.image = img
        m.node_tree.nodes.active = node  # bake target

    bpy.ops.object.select_all(action="DESELECT")
    body.select_set(True)
    bpy.context.view_layer.objects.active = body
    scene.render.bake.margin = 8
    bpy.ops.object.bake(type="AO")
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()

    bpy.data.objects.remove(ground, do_unlink=True)
    for m in body.data.materials:  # leave the materials clean for the FBX export
        for n in [n for n in m.node_tree.nodes if n.type == "TEX_IMAGE"]:
            m.node_tree.nodes.remove(n)


# ------------------------------------------------------------------ the 8 cars
# body stations: (y, half width, bottom z, top z), from the nose (-y) to the tail (+y).
# Bottoms around 0.42-0.48 over the axles make the wheel arches.

def arches(front, rear, r):
    return front, rear, r


CARS = {
    # Low open-top supercar (Italian "spider" style). The player's car.
    "Spider": dict(length=4.5, wheel=(0.36, 0.3), axles=(-1.42, 1.32), wheelbase=2.74, round=4.5,
                   body=[(-2.25, 0.62, 0.30, 0.50), (-2.12, 0.86, 0.24, 0.62), (-1.75, 0.98, 0.46, 0.70),
                         (-1.1, 0.98, 0.46, 0.74), (-0.75, 0.95, 0.22, 0.78), (0.0, 0.92, 0.22, 0.80),
                         (0.7, 0.98, 0.22, 0.84), (1.0, 1.0, 0.46, 0.88), (1.65, 1.0, 0.46, 0.88),
                         (2.05, 0.94, 0.28, 0.85), (2.25, 0.8, 0.32, 0.76)],
                   open_top=True, windscreen=(-0.62, 0.95, 0.72), light_z=(0.6, 0.72), grille_z=0.36,
                   spoiler=(2.0, 1.02, 1.6), spoiler_base=0.86, tail_bar=True),
    # Wide, muscular Japanese GT coupe (GT-R style).
    "GT": dict(length=4.7, wheel=(0.37, 0.3), axles=(-1.45, 1.38), wheelbase=2.83, round=5.5,
               body=[(-2.35, 0.7, 0.3, 0.55), (-2.2, 0.92, 0.24, 0.72), (-1.8, 0.98, 0.48, 0.8),
                     (-1.1, 0.98, 0.48, 0.84), (-0.7, 0.96, 0.22, 0.9), (0.6, 0.96, 0.22, 0.94),
                     (1.05, 1.0, 0.48, 0.96), (1.75, 1.0, 0.48, 0.97), (2.2, 0.95, 0.3, 0.95), (2.35, 0.85, 0.34, 0.86)],
               cabin=[(-0.95, 0.72, 0.86, 0.9), (-0.25, 0.74, 0.86, 1.33), (0.75, 0.72, 0.86, 1.32),
                      (1.55, 0.66, 0.86, 1.0), (1.85, 0.6, 0.86, 0.9)],
               mirror_y=-0.7, mirror_z=1.02, light_z=(0.7, 0.82), grille_z=0.42,
               spoiler=(2.1, 1.22, 1.75), spoiler_base=0.95, tail_bar=False, hood_scoop=(-1.0, 0.86)),
    # Sleek German performance coupe (RS style).
    "RS": dict(length=4.6, wheel=(0.36, 0.28), axles=(-1.42, 1.32), wheelbase=2.74, round=4.5,
               body=[(-2.3, 0.68, 0.3, 0.55), (-2.15, 0.9, 0.24, 0.7), (-1.75, 0.96, 0.46, 0.76),
                     (-1.05, 0.96, 0.46, 0.8), (-0.7, 0.93, 0.22, 0.86), (0.6, 0.93, 0.22, 0.9),
                     (1.0, 0.97, 0.46, 0.92), (1.7, 0.96, 0.46, 0.9), (2.15, 0.9, 0.3, 0.86), (2.3, 0.78, 0.34, 0.76)],
               cabin=[(-0.9, 0.7, 0.82, 0.86), (-0.2, 0.72, 0.82, 1.28), (0.6, 0.7, 0.82, 1.27),
                      (1.5, 0.6, 0.82, 0.94), (1.75, 0.55, 0.82, 0.86)],
               mirror_y=-0.66, mirror_z=0.98, light_z=(0.66, 0.78), grille_z=0.4, tail_bar=True),
    # Small two-seat roadster with a hard top (German roadster style).
    "Roadster": dict(length=4.15, wheel=(0.34, 0.26), axles=(-1.3, 1.15), wheelbase=2.45, round=4.0,
                     body=[(-2.07, 0.62, 0.3, 0.55), (-1.95, 0.85, 0.24, 0.68), (-1.6, 0.9, 0.44, 0.74),
                           (-1.0, 0.9, 0.44, 0.78), (-0.65, 0.88, 0.22, 0.82), (0.6, 0.88, 0.22, 0.86),
                           (0.85, 0.9, 0.44, 0.88), (1.45, 0.9, 0.44, 0.88), (1.9, 0.85, 0.3, 0.84), (2.07, 0.72, 0.34, 0.76)],
                     cabin=[(-0.7, 0.66, 0.8, 0.84), (-0.15, 0.68, 0.8, 1.22), (0.45, 0.66, 0.8, 1.2),
                            (0.85, 0.6, 0.8, 0.88)],
                     mirror_y=-0.5, mirror_z=0.95, light_z=(0.64, 0.76), grille_z=0.4, tail_bar=False),
    # Long-bonnet fastback muscle car (American pony car style).
    "Muscle": dict(length=4.75, wheel=(0.37, 0.3), axles=(-1.5, 1.3), wheelbase=2.8, round=6.0,
                   body=[(-2.38, 0.8, 0.3, 0.68), (-2.25, 0.92, 0.24, 0.8), (-1.85, 0.95, 0.48, 0.84),
                         (-1.15, 0.95, 0.48, 0.86), (-0.75, 0.93, 0.22, 0.9), (0.7, 0.93, 0.22, 0.92),
                         (1.0, 0.96, 0.48, 0.94), (1.65, 0.96, 0.48, 0.95), (2.25, 0.93, 0.3, 0.95), (2.38, 0.88, 0.34, 0.92)],
                   cabin=[(-0.65, 0.72, 0.86, 0.9), (0.0, 0.74, 0.86, 1.3), (0.6, 0.72, 0.86, 1.29),
                          (1.7, 0.62, 0.86, 0.98), (2.0, 0.55, 0.86, 0.94)],
                   mirror_y=-0.45, mirror_z=1.02, light_z=(0.72, 0.8), grille_z=0.6, tail_bar=False,
                   hood_scoop=(-1.0, 0.88), stripes=[(-2.2, 0, 0, 0.82), (-1.2, 0, 0, 0.87), (-0.7, 0, 0, 0.9)],
                   spoiler=(2.25, 1.0, 1.6), spoiler_base=0.95),
    # Huge-bonnet, cabin-far-back American supercar (Viper style).
    "Viper": dict(length=4.6, wheel=(0.37, 0.32), axles=(-1.38, 1.22), wheelbase=2.6, round=4.0,
                  body=[(-2.3, 0.7, 0.3, 0.5), (-2.15, 0.95, 0.24, 0.62), (-1.75, 1.0, 0.48, 0.74),
                        (-1.0, 1.0, 0.48, 0.82), (-0.6, 0.98, 0.22, 0.86), (0.6, 0.96, 0.22, 0.88),
                        (0.95, 1.0, 0.48, 0.9), (1.6, 1.0, 0.48, 0.9), (2.1, 0.92, 0.3, 0.86), (2.3, 0.8, 0.34, 0.78)],
                  cabin=[(-0.2, 0.66, 0.84, 0.88), (0.3, 0.68, 0.84, 1.24), (0.9, 0.64, 0.84, 1.2),
                         (1.6, 0.55, 0.84, 0.92)],
                  mirror_y=0.0, mirror_z=0.98, light_z=(0.6, 0.76), grille_z=0.36, tail_bar=True,
                  stripes=[(-2.15, 0, 0, 0.64), (-1.0, 0, 0, 0.84), (-0.6, 0, 0, 0.88)],
                  hood_scoop=(-0.9, 0.84)),
    # Big four-door muscle sedan (Charger style). Used for the police.
    "Sedan": dict(length=5.0, wheel=(0.38, 0.3), axles=(-1.55, 1.5), wheelbase=3.05, round=7.0,
                  body=[(-2.5, 0.84, 0.3, 0.72), (-2.38, 0.95, 0.24, 0.84), (-1.95, 0.97, 0.5, 0.88),
                        (-1.2, 0.97, 0.5, 0.9), (-0.8, 0.96, 0.22, 0.94), (1.1, 0.96, 0.22, 0.96),
                        (1.3, 0.97, 0.5, 0.98), (1.9, 0.97, 0.5, 1.0), (2.38, 0.95, 0.3, 1.0), (2.5, 0.9, 0.34, 0.96)],
                  cabin=[(-0.85, 0.76, 0.9, 0.95), (-0.2, 0.78, 0.9, 1.42), (1.1, 0.76, 0.9, 1.4),
                         (1.75, 0.68, 0.9, 1.04), (1.95, 0.62, 0.9, 0.98)],
                  mirror_y=-0.6, mirror_z=1.08, light_z=(0.76, 0.86), grille_z=0.6, tail_bar=True),
    # Tiny, very low British lightweight (Lotus style).
    "Light": dict(length=4.0, wheel=(0.33, 0.27), axles=(-1.25, 1.15), wheelbase=2.4, round=3.6,
                  body=[(-2.0, 0.6, 0.28, 0.45), (-1.88, 0.84, 0.22, 0.56), (-1.5, 0.92, 0.42, 0.62),
                        (-0.95, 0.92, 0.42, 0.66), (-0.6, 0.86, 0.2, 0.7), (0.55, 0.86, 0.2, 0.74),
                        (0.85, 0.93, 0.42, 0.78), (1.45, 0.93, 0.42, 0.8), (1.85, 0.86, 0.28, 0.78), (2.0, 0.72, 0.32, 0.7)],
                  cabin=[(-0.75, 0.64, 0.66, 0.7), (-0.2, 0.66, 0.66, 1.1), (0.4, 0.64, 0.66, 1.08),
                         (1.3, 0.5, 0.66, 0.8)],
                  mirror_y=-0.55, mirror_z=0.84, light_z=(0.52, 0.66), grille_z=0.32, tail_bar=False,
                  spoiler=(1.85, 0.95, 1.5), spoiler_base=0.78),
}


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    fbx_dir = argv[0] if len(argv) > 0 else None
    blend_dir = argv[1] if len(argv) > 1 else None
    only = argv[2].split(",") if len(argv) > 2 else None
    for name, spec in CARS.items():
        if only and name not in only:
            continue
        build_car(spec)
        if fbx_dir:
            bake_ao(os.path.join(fbx_dir, f"{name}_AO.png"))
        if blend_dir:
            bpy.ops.wm.save_as_mainfile(filepath=os.path.join(blend_dir, f"Car_{name}.blend"))
        if fbx_dir:
            bpy.ops.export_scene.fbx(
                filepath=os.path.join(fbx_dir, f"{name}.fbx"), use_selection=False,
                apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
                axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                object_types={"MESH"}, use_mesh_modifiers=True, mesh_smooth_type="FACE",
                add_leaf_bones=False)
        print("BUILT", name)
