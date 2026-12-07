# -*- coding: utf-8 -*-
"""A/B comparison on the same hut model: per-face AI material atlas vs atlas + C9 watercolor.

Usage: blender.exe -b --python Tools/blender_r40_hut_ab.py
Output: ArtSource/R40Blender/ab/hut_A.png, hut_B.png (1200x1200, guide camera)
"""
import math
import os
import random

import bpy

ROOT = "D:/others/TapTapGameJam/11days_2"
GUIDE = os.path.join(ROOT, "ArtSource", "R40Blender", "gpt_source", "open_structure_pilot",
                     "11days_open_projection", "hut_guide.blend")
ATLAS = os.path.join(ROOT, "ArtSource", "R40Blender", "gpt_source", "npr_pilot", "11days_npr",
                     "painted_units_atlas.png")
OUT = os.path.join(ROOT, "ArtSource", "R40Blender", "ab")
os.makedirs(OUT, exist_ok=True)

bpy.ops.wm.open_mainfile(filepath=GUIDE)
s = bpy.context.scene
s.render.engine = "CYCLES"
s.cycles.samples = 48
s.cycles.use_denoising = False
s.cycles.seed = 0
s.render.film_transparent = True
s.render.image_settings.color_mode = "RGBA"
s.view_settings.view_transform = "Standard"
s.view_settings.look = "None"
s.view_settings.exposure = 0

img = bpy.data.images.load(ATLAS)
img.pack()

PAPER = (.94, .88, .76, 1)
random.seed(5)


def category(mat_name):
    n = mat_name.lower()
    if "thatch" in n or "moss" in n:
        return "thatch"
    if "sea green" in n or "teal" in n:
        return "teal"
    if "stone" in n:
        return "stone"
    if "glass" in n:
        return "glass"
    if "dark" in n:
        return "dark"
    return "wood"


def atlas_uv(o, cat):
    me = o.data
    uv = me.uv_layers.new(name="AtlasUV")
    me.uv_layers.active = uv
    col = random.choices([0, 1, 2], [.56, .21, .23])[0]
    tile = cat == "thatch"
    ox = col / 3.0
    oy = .5 if tile else 0.0
    mn = [min(v.co[k] for v in me.vertices) for k in range(3)]
    mx = [max(v.co[k] for v in me.vertices) for k in range(3)]

    def q(v, k):
        return (v[k] - mn[k]) / max(.00001, mx[k] - mn[k])

    for poly in me.polygons:
        ax = max(range(3), key=lambda i: abs(poly.normal[i]))
        for li in poly.loop_indices:
            p = me.vertices[me.loops[li].vertex_index].co
            if tile:
                u = q(p, 1)
                v = 1 - q(p, 0) if o.location.x > 0 else q(p, 0)
            elif ax == 2:
                u, v = q(p, 0), q(p, 1)
            elif ax == 0:
                u, v = q(p, 1), q(p, 2)
            else:
                u, v = q(p, 0), q(p, 2)
            if tile and col == 2:
                u = 1 - u
            uv.data[li].uv = (ox + .003 + (.333 - .006) * max(0, min(1, u)),
                              oy + .004 + .492 * max(0, min(1, v)))


# ---- A: per-face atlas material under three-point light ----
mats_a = {}
COLORS = {}


def mat_a(cat, color):
    COLORS[cat] = color
    if cat in mats_a:
        return mats_a[cat]
    m = bpy.data.materials.new("A_" + cat)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Roughness"].default_value = .95
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = img
    tex.interpolation = "Linear"
    uvn = nt.nodes.new("ShaderNodeUVMap")
    uvn.uv_map = "AtlasUV"
    nt.links.new(uvn.outputs[0], tex.inputs["Vector"])
    mix = nt.nodes.new("ShaderNodeMixRGB")
    mix.blend_type = "MULTIPLY"
    mix.inputs[0].default_value = .2 if cat == "thatch" else .35
    mix.inputs[2].default_value = (*color, 1)
    nt.links.new(tex.outputs["Color"], mix.inputs[1])
    nt.links.new(mix.outputs[0], bsdf.inputs["Base Color"])
    nt.links.new(bsdf.outputs[0], out.inputs["Surface"])
    mats_a[cat] = m
    return m


for o in [o for o in s.objects if o.type == "MESH"]:
    m0 = o.data.materials[0] if o.data.materials else None
    name = m0.name if m0 else "wood"
    cat = category(name)
    color = tuple(m0.diffuse_color)[:3] if m0 else (.5, .5, .5)
    if cat in ("glass", "dark"):
        COLORS[cat] = color
        m = bpy.data.materials.get("A_" + cat)
        if m is None:
            m = bpy.data.materials.new("A_" + cat)
            m.use_nodes = True
            bs = next(t for t in m.node_tree.nodes if t.bl_idname == "ShaderNodeBsdfPrincipled")
            bs.inputs["Base Color"].default_value = (*color, 1)
            bs.inputs["Roughness"].default_value = .9
        o.data.materials.clear()
        o.data.materials.append(m)
        continue
    atlas_uv(o, cat)
    o.data.materials.clear()
    o.data.materials.append(mat_a(cat, color))


from mathutils import Vector  # noqa: E402

for nm, loc, en, col, sz in [("warm key", (-4, -6, 9), 1800, (1, .88, .71), 7),
                             ("cool fill", (6, -1, 7), 1100, (.77, .88, 1), 7),
                             ("top fill", (-4, 5, 8), 1100, (1, .96, .87), 8)]:
    bpy.ops.object.light_add(type="AREA", location=loc)
    o = bpy.context.object
    o.name = nm
    o.data.energy = en
    o.data.color = col
    o.data.shape = "DISK"
    o.data.size = sz
    o.rotation_euler = (Vector((0, 0, 1.2)) - o.location).to_track_quat("-Z", "Y").to_euler()

s.world.use_nodes = True
s.world.node_tree.nodes["Background"].inputs[0].default_value = (.45, .52, .61, 1)
s.world.node_tree.nodes["Background"].inputs[1].default_value = .5
s.view_settings.exposure = -.35
s.render.filepath = os.path.join(OUT, "hut_A.png")
bpy.ops.render.render(write_still=True)
print("A DONE")

# ---- B: emission + C9-style washes and compositor ----
for o in list(s.objects):
    if o.type == "LIGHT":
        bpy.data.objects.remove(o, do_unlink=True)
s.world.node_tree.nodes["Background"].inputs[0].default_value = (.45, .52, .61, 1)
s.world.node_tree.nodes["Background"].inputs[1].default_value = 0.0
s.view_settings.exposure = 0

SETTINGS = {"thatch": (.39, .27, .62), "stone": (.35, .23, .72), "wood": (.21, .22, .42),
            "teal": (.37, .22, .63), "glass": (.08, .05, .10), "dark": (.02, .05, .10)}
mats_b = {}


def scalar_ramp(n, l, x, stops):
    t = n.new("ShaderNodeValToRGB")
    t.color_ramp.interpolation = "EASE"
    r = t.color_ramp
    r.elements.remove(r.elements[1])
    r.elements[0].position = stops[0][0]
    r.elements[0].color = (stops[0][1],) * 3 + (1,)
    for p, v in stops[1:]:
        e = r.elements.new(p)
        e.color = (v, v, v, 1)
    l.new(x, t.inputs[0])
    return t.outputs[0]


def mat_b(cat, color):
    if cat in mats_b:
        return mats_b[cat]
    m = bpy.data.materials.new("B_" + cat)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = img
    uvn = nt.nodes.new("ShaderNodeUVMap")
    uvn.uv_map = "AtlasUV"
    nt.links.new(uvn.outputs[0], tex.inputs["Vector"])
    base = nt.nodes.new("ShaderNodeMixRGB")
    base.blend_type = "MULTIPLY"
    base.inputs[0].default_value = .25 if cat == "thatch" else .4
    base.inputs[2].default_value = (*color, 1)
    nt.links.new(tex.outputs["Color"], base.inputs[1])
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    dot = nt.nodes.new("ShaderNodeVectorMath")
    dot.operation = "DOT_PRODUCT"
    dot.inputs[1].default_value = (.25, -.45, .85)
    nt.links.new(geo.outputs["Normal"], dot.inputs[0])
    lr = nt.nodes.new("ShaderNodeMapRange")
    lr.inputs["From Min"].default_value = -1
    lr.inputs["From Max"].default_value = 1
    lr.inputs["To Min"].default_value = .45
    lr.inputs["To Max"].default_value = 1.25
    nt.links.new(dot.outputs["Value"], lr.inputs["Value"])
    lit = nt.nodes.new("ShaderNodeMixRGB")
    lit.blend_type = "MULTIPLY"
    lit.inputs[0].default_value = 1
    nt.links.new(base.outputs[0], lit.inputs[1])
    nt.links.new(lr.outputs[0], lit.inputs[2])
    strength, grain, bleed = SETTINGS.get(cat, (.25, .17, .4))

    def noise(coord, scale, detail=2, rough=.64):
        t = nt.nodes.new("ShaderNodeTexNoise")
        t.inputs["Scale"].default_value = scale
        t.inputs["Detail"].default_value = detail
        t.inputs["Roughness"].default_value = rough
        nt.links.new(coord, t.inputs["Vector"])
        return t.outputs["Fac"]

    def calc(op, a, b):
        t = nt.nodes.new("ShaderNodeMath")
        t.operation = op
        for i, v in enumerate((a, b)):
            if isinstance(v, (int, float)):
                t.inputs[i].default_value = v
            else:
                nt.links.new(v, t.inputs[i])
        return t.outputs[0]

    def mix(op, f, a, b):
        t = nt.nodes.new("ShaderNodeMixRGB")
        t.blend_type = op
        for i, v in enumerate((f, a, b)):
            if isinstance(v, (int, float)):
                t.inputs[i].default_value = v
            elif isinstance(v, tuple):
                t.inputs[i].default_value = v
            else:
                nt.links.new(v, t.inputs[i])
        return t.outputs[0]

    pos = geo.outputs["Position"]
    tc = nt.nodes.new("ShaderNodeTexCoord")
    broad = noise(pos, 2.5, 3.0, .76)
    mid = noise(pos, 9.0, 2.0, .70)
    wet = calc("ADD", calc("MULTIPLY", broad, .73), calc("MULTIPLY", mid, .27))
    wash = scalar_ramp(nt.nodes, nt.links, wet, [(.20, .05), (.38, .12), (.51, .43), (.65, .85), (.80, 1)])
    paper = mix("MULTIPLY", 1, PAPER, lit.outputs[0])
    density = calc("MULTIPLY", wash, strength)
    c = mix("MIX", density, lit.outputs[0], paper)
    pool = scalar_ramp(nt.nodes, nt.links, wet, [(.18, .72), (.32, .81), (.48, .99), (.67, 1)])
    c = mix("MULTIPLY", .8 * strength, c, pool)
    q = noise(tc.outputs["Window"], 420, 2.1, .72)
    fine = noise(tc.outputs["Window"], 930, 1.5, .68)
    combined = calc("ADD", calc("MULTIPLY", q, .72), calc("MULTIPLY", fine, .28))
    pits = scalar_ramp(nt.nodes, nt.links, combined, [(.16, .55), (.32, .72), (.49, .92), (.63, 1)])
    c = mix("MULTIPLY", grain, c, pits)
    dry = scalar_ramp(nt.nodes, nt.links, combined, [(.12, 0), (.58, 0), (.74, 1)])
    c = mix("MIX", calc("MULTIPLY", dry, .46 * strength), c, paper)
    nt.links.new(c, em.inputs["Color"])
    nt.links.new(em.outputs[0], out.inputs["Surface"])
    aov = nt.nodes.new("ShaderNodeOutputAOV")
    aov.aov_name = "WaterControl"
    aov.inputs["Value"].default_value = bleed
    mats_b[cat] = m
    return m


for o in [o for o in s.objects if o.type == "MESH"]:
    m0 = o.data.materials[0] if o.data.materials else None
    name = m0.name if m0 else "wood"
    cat = category(name.replace("A_", ""))
    color = COLORS.get(cat, (.5, .5, .5))
    if cat in ("glass", "dark"):
        m = bpy.data.materials.get("B_" + cat)
        if m is None:
            m = bpy.data.materials.new("B_" + cat)
            m.use_nodes = True
            nt = m.node_tree
            nt.nodes.clear()
            em = nt.nodes.new("ShaderNodeEmission")
            em.inputs["Color"].default_value = (*color, 1)
            out = nt.nodes.new("ShaderNodeOutputMaterial")
            nt.links.new(em.outputs[0], out.inputs["Surface"])
        o.data.materials.clear()
        o.data.materials.append(m)
        continue
    o.data.materials.clear()
    o.data.materials.append(mat_b(cat, color))

# aov
vl = bpy.context.view_layer
a = vl.aovs.add()
a.name = "WaterControl"
a.type = "VALUE"
s.render.engine = "CYCLES"
s.cycles.samples = 16

# Blender 5.3 removed CompositorNodePremulKey.mapping; render the material washes directly.
s.render.filepath = os.path.join(OUT, "hut_B.png")
bpy.ops.render.render(write_still=True)
print("B DONE")
