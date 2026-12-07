# -*- coding: utf-8 -*-
"""Build the two additional R40 buildings (bungalow, tower) as box models and render Workbench guides.

Usage: blender.exe -b --python Tools/blender_r40_structures.py -- bungalow|tower
Output: ArtSource/R40Blender/guides/<name>_guide.png + <name>_guide.blend (1200x1200, ortho 8, 30 deg)
"""
import math
import os
import random
import sys

import bpy
from mathutils import Vector

ROOT = "D:/others/TapTapGameJam/11days_2"
OUT = os.path.join(ROOT, "ArtSource", "R40Blender", "guides")
os.makedirs(OUT, exist_ok=True)


def mat(n, c):
    m = bpy.data.materials.new(n)
    m.diffuse_color = (*c, 1)
    m.use_nodes = True
    b = next(t for t in m.node_tree.nodes if t.bl_idname == "ShaderNodeBsdfPrincipled")
    b.inputs["Base Color"].default_value = (*c, 1)
    b.inputs["Roughness"].default_value = 0.88
    return m


def reset():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    for m in list(bpy.data.materials):
        bpy.data.materials.remove(m)
    global plaster, stone, mort, wood, lightwood, teal, glass, dark, rope, cloth, flagcloth, tiles
    plaster = mat("plaster", (.80, .69, .50))
    stone = mat("stone", (.66, .61, .49))
    mort = mat("mortar", (.50, .46, .37))
    wood = mat("wood", (.30, .18, .08))
    lightwood = mat("light wood", (.57, .35, .16))
    teal = mat("teal", (.20, .40, .37))
    glass = mat("glass", (.06, .12, .18))
    dark = mat("dark opening", (.07, .05, .04))
    rope = mat("rope", (.66, .48, .22))
    cloth = mat("cloth", (.20, .42, .55))
    flagcloth = mat("flagcloth", (.78, .34, .24))
    tiles = [mat("clay%02d" % i, c) for i, c in enumerate(
        [(.62, .28, .14), (.68, .32, .17), (.72, .36, .19), (.58, .25, .13), (.65, .31, .20)])]


def box(n, loc, dim, m, bevel=.014, rot=None):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc)
    o = bpy.context.object
    o.name = n
    o.dimensions = dim
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    o.data.materials.append(m)
    if rot:
        o.rotation_euler = rot
    if bevel:
        q = o.modifiers.new("soft profile", "BEVEL")
        q.width = bevel
        q.segments = 2
    return o


def beam(n, a, b, w, m):
    a, b = Vector(a), Vector(b)
    o = box(n, (a + b) / 2, (w, w, (b - a).length), m)
    o.rotation_euler = (b - a).to_track_quat("Z", "Y").to_euler()
    return o


def mesh(n, verts, faces, m):
    me = bpy.data.meshes.new(n)
    me.from_pydata(verts, [], faces)
    me.update()
    o = bpy.data.objects.new(n, me)
    bpy.context.collection.objects.link(o)
    me.materials.append(m)
    return o


def cylinder(n, loc, r, depth, m, rot=None, verts=16):
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=depth, location=loc)
    o = bpy.context.object
    o.name = n
    o.data.materials.append(m)
    if rot:
        o.rotation_euler = rot
    return o


def anchor(n, loc):
    e = bpy.data.objects.new(n, None)
    e.location = loc
    bpy.context.collection.objects.link(e)
    return e


def window(face, u, z, w=.64, h=.62):
    if face == "front":
        box("window frame", (u, -1.585, z), (w + .12, .10, h + .12), wood, .008)
        box("glass", (u, -1.64, z), (w, .035, h), glass, .004)
        box("mullion", (u, -1.665, z), (.045, .03, h), wood, .004)
        box("crossbar", (u, -1.665, z), (w, .03, .045), wood, .004)
        box("sill", (u, -1.63, z - h / 2 - .07), (w + .18, .16, .08), stone, .008)
        for s in (-1, 1):
            box("shutter", (u + s * (w / 2 + .12), -1.60, z), (.17, .05, h + .04), teal, .006)
    else:
        box("window frame", (1.585, u, z), (.10, w + .12, h + .12), wood, .008)
        box("glass", (1.64, u, z), (.035, w, h), glass, .004)
        box("mullion", (1.665, u, z), (.03, .045, h), wood, .004)
        box("crossbar", (1.665, u, z), (.03, w, .045), wood, .004)
        box("sill", (1.63, u, z - h / 2 - .07), (.16, w + .18, .08), stone, .008)
        for s in (-1, 1):
            box("shutter", (1.60, u + s * (w / 2 + .12), z), (.05, .17, h + .04), teal, .006)


def bungalow():
    # stone plinth and paving border
    box("plinth", (0, 0, .07), (4.05, 4.05, .14), mort, .01)
    for i in range(10):
        for j in range(10):
            if i in (0, 9) or j in (0, 9):
                box("paving stone", (-1.98 + i * .44, -1.98 + j * .44, .15), (.42, .42, .07), stone, .012)
    # walls with timber corner posts
    box("walls", (-.1, 0, .95), (3.5, 3.3, 1.62), plaster, .02)
    for x in (-1.83, 1.63):
        for y in (-1.61, 1.61):
            box("corner post", (x, y, .95), (.16, .16, 1.62), wood, .01)
    box("sill band", (-.1, 0, .22), (3.58, 3.38, .14), stone, .01)
    box("belt band", (-.1, 0, 1.76), (3.58, 3.38, .10), wood, .008)
    # gable roof, ridge along Y
    cx, half, y0, y1 = -.1, 2.06, -2.16, 2.16
    eave, ridge = 1.82, 2.92
    vs = [(cx - half, y0, eave), (cx + half, y0, eave), (cx, y0, ridge),
          (cx - half, y1, eave), (cx + half, y1, eave), (cx, y1, ridge)]
    mesh("roof volume", vs, [(0, 2, 1), (3, 4, 5), (0, 3, 5, 2), (1, 2, 5, 4), (0, 1, 4, 3)], plaster)
    sl = math.hypot(half, ridge - eave)
    a = math.atan2(ridge - eave, half)
    for sign in (-1, 1):
        for row in range(6):
            d = (row + .5) * sl / 6
            for j in range(9):
                box("terracotta tile", (cx + sign * d * math.cos(a), y0 + (j + .5) * (y1 - y0) / 9,
                                        ridge - d * math.sin(a) + .045),
                    (sl / 6 + .06, (y1 - y0) / 9 + .02, .10), random.choice(tiles), .02, (0, sign * a, 0))
        for y in (y0 - .02, y1 + .02):
            box("gable verge", (cx + sign * half / 2, y, eave + (ridge - eave) / 2 - .02),
                (sl + .06, .12, .13), wood, .015, (0, sign * a, 0))
        box("eave fascia", (cx + sign * half, 0, eave - .05), (.12, y1 - y0 + .1, .16), wood, .012)
    for j in range(9):
        cylinder("ridge cap", (cx, y0 + (j + .5) * (y1 - y0) / 9, ridge + .06), .10,
                 (y1 - y0) / 9 + .012, tiles[1], (math.pi / 2, 0, 0))
    # chimney with cavity and cap
    cx2, cy = .95, .85
    box("chimney", (cx2, cy, 2.55), (.52, .52, 2.0), stone, .012)
    box("chimney cap", (cx2, cy, 3.58), (.68, .68, .12), stone, .012)
    box("chimney cavity", (cx2, cy, 3.50), (.24, .24, .18), dark, .002)
    anchor("Anchor_Smoke", (cx2, cy, 3.72))
    # door, step, porch hood
    box("door frame", (-.95, -1.62, .78), (.92, .12, 1.22), wood, .008)
    for k in range(4):
        box("door plank", (-1.28 + k * .22, -1.69, .76), (.19, .05, 1.08), lightwood, .004)
    box("door step", (-.95, -1.86, .10), (1.05, .30, .16), stone, .01)
    box("top plate front", (-.1, -1.70, 1.70), (3.55, .09, .16), wood, .006)
    box("top plate right", (1.70, 0, 1.70), (.09, 3.35, .16), wood, .006)
    # windows
    window("front", .72, 1.10)
    window("right", -.35, 1.10)
    window("right", .85, 1.10)
    # crate and barrel on the front paving
    box("crate", (-1.55, -1.86, .36), (.48, .44, .42), lightwood, .008)
    box("crate rim", (-1.55, -1.86, .57), (.52, .48, .06), wood, .006)
    cylinder("barrel", (1.55, -1.86, .44), .24, .58, wood, None, 14)
    cylinder("barrel band", (1.55, -1.86, .30), .253, .05, rope, None, 14)
    cylinder("barrel band", (1.55, -1.86, .58), .253, .05, rope, None, 14)


def tower():
    # broad stone base with two steps
    box("plinth", (0, 0, .10), (3.9, 3.9, .20), mort, .012)
    for i in range(9):
        for j in range(9):
            if i in (0, 8) or j in (0, 8):
                box("paving stone", (-1.84 + i * .46, -1.84 + j * .46, .21), (.44, .44, .07), stone, .012)
    box("step lower", (0, -2.15, .09), (1.5, .42, .18), stone, .01)
    box("step upper", (0, -1.96, .20), (1.3, .34, .16), stone, .01)
    # battered stone body, two stages
    box("tower base", (0, 0, 1.30), (2.95, 2.95, 2.20), stone, .02)
    box("base band", (0, 0, 2.42), (3.08, 3.08, .12), stone, .012)
    box("tower mid", (0, 0, 3.35), (2.55, 2.55, 1.80), stone, .02)
    box("mid band", (0, 0, 4.27), (2.68, 2.68, .12), stone, .012)
    # corner quoins on the visible corners
    for x, y in [(1.42, -1.42), (-1.42, -1.42), (1.42, 1.42)]:
        for k in range(7):
            box("quoin", (x, y, .42 + k * .30), (.30, .30, .24), stone, .014)
    # door and windows
    box("door frame", (0, -1.50, .82), (1.00, .14, 1.36), wood, .01)
    box("door arch", (0, -1.50, 1.55), (.88, .14, .22), stone, .01)
    for k in range(5):
        box("door plank", (-.36 + k * .18, -1.575, .84), (.16, .05, 1.20), lightwood, .004)
    box("door step", (0, -1.72, .12), (1.2, .34, .14), stone, .01)
    for x in (-.62, .62):
        box("door post", (x, -1.50, .82), (.16, .18, 1.42), wood, .008)
    window("front", -.75, 3.55, .46, .52)
    window("front", .75, 3.55, .46, .52)
    window("right", 0, 3.55, .46, .52)
    # wooden balcony at mid level, front and right
    box("balcony deck", (0, -1.62, 2.52), (3.15, .78, .12), lightwood, .008)
    box("balcony deck side", (1.62, 0, 2.52), (.78, 3.15, .12), lightwood, .008)
    for x in (-1.5, 1.5):
        box("balcony post", (x, -1.55, 2.90), (.12, .12, .72), wood, .006)
    beam("balcony rail", (-1.5, -1.95, 3.22), (1.5, -1.95, 3.22), .09, wood)
    for x in (-1.0, -.5, 0, .5, 1.0):
        box("balcony baluster", (x, -1.95, 3.02), (.06, .06, .40), wood, .003)
    for y in (-1.5, 0, 1.5):
        box("balcony post side", (1.95, y, 2.90), (.12, .12, .72), wood, .006)
    beam("balcony rail side", (1.95, -1.5, 3.22), (1.95, 1.5, 3.22), .09, wood)
    for y in (-1.0, -.5, 0, .5, 1.0):
        box("balcony baluster side", (1.95, y, 3.02), (.06, .06, .40), wood, .003)
    # top parapet with merlons
    box("parapet band", (0, 0, 4.32), (2.72, 2.72, .18), stone, .01)
    for x in (-1.24, -.62, 0, .62, 1.24):
        for y in (-1.24, 1.24):
            box("merlon", (x, y, 4.62), (.34, .30, .48), stone, .012)
    for y in (-.62, 0, .62):
        for x in (-1.24, 1.24):
            box("merlon side", (x, y, 4.62), (.30, .34, .48), stone, .012)
    # timber lookout cabin and pyramid roof
    box("lookout", (0, 0, 4.62), (1.55, 1.55, .42), lightwood, .01)
    box("lookout roof", (0, 0, 4.92), (1.75, 1.75, .10), wood, .008)
    # flag pole and cloth (cloth hidden in the guide render)
    cylinder("flag pole", (0, .55, 5.55), .045, 1.9, wood, None, 12)
    cylinder("pole finial", (0, .55, 6.53), .085, .10, rope, None, 12)
    bpy.ops.mesh.primitive_grid_add(x_subdivisions=12, y_subdivisions=7, size=1, location=(.65, .55, 6.05))
    flag = bpy.context.object
    flag.name = "FlagCloth"
    flag.scale = (1.3, .7, 1)
    flag.rotation_euler = (math.pi / 2, 0, 0)
    flag.data.materials.append(flagcloth)
    flag.hide_render = True
    anchor("Anchor_Flag", (.02, .55, 6.12))


def render(name):
    s = bpy.context.scene
    target = Vector((0, -.15, 1.55 if name == "bungalow" else 2.65))
    d = Vector((1, -1, math.sqrt(2 / 3))).normalized()
    bpy.ops.object.camera_add(location=target + d * 15)
    cam = bpy.context.object
    cam.rotation_euler = (target - cam.location).to_track_quat("-Z", "Y").to_euler()
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = 8
    s.camera = cam
    s.render.engine = "BLENDER_WORKBENCH"
    s.display.shading.light = "STUDIO"
    s.display.shading.color_type = "MATERIAL"
    s.display.shading.show_shadows = True
    s.display.shading.show_cavity = True
    s.display.shading.cavity_type = "BOTH"
    s.render.film_transparent = True
    s.render.resolution_x = 1200
    s.render.resolution_y = 1200
    s.render.resolution_percentage = 100
    s.render.image_settings.color_mode = "RGBA"
    s.render.filepath = os.path.join(OUT, name + "_guide.png")
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, name + "_guide.blend"))
    bpy.ops.render.render(write_still=True)
    print("GUIDE DONE", name, s.render.filepath)


if __name__ == "__main__":
    which = sys.argv[-1]
    if which not in ("bungalow", "tower"):
        raise SystemExit("usage: bungalow|tower")
    reset()
    random.seed(11 if which == "bungalow" else 23)
    (bungalow if which == "bungalow" else tower)()
    render(which)
