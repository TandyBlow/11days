# -*- coding: utf-8 -*-
"""Scale a projected building to the 4x4 footprint, swap in export materials, export FBX for Unity.

Usage: blender.exe -b --python Tools/blender_r40_export.py -- <name> <blend> <paint.png> <side> <center_y> <out_dir>
"""
import json
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

ROOT = "D:/others/TapTapGameJam/11days_2"
# bake the 2:1 camera view into vertex coordinates so a front-on Unity camera sees it unchanged
RB = Vector((0.70710678, 0.70710678, 0.0))
UB = Vector((-0.35355339, 0.35355339, 0.86602540))
FB = Vector((-0.61237244, 0.61237244, -0.5))
M = Matrix((RB, -FB, UB))


def simple_mat(name, image=None, color=(1, 1, 1, 1)):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Roughness"].default_value = 0.9
    nt.links.new(bsdf.outputs[0], out.inputs["Surface"])
    if image is not None:
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = image
        tex.interpolation = "Linear"
        uv = nt.nodes.new("ShaderNodeUVMap")
        uv.uv_map = "PaintUV"
        nt.links.new(uv.outputs[0], tex.inputs["Vector"])
        nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
        bsdf.inputs["Base Color"].default_value = (1, 1, 1, 1)
    else:
        bsdf.inputs["Base Color"].default_value = color
    return m


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
    name, blend, paint, side, center_y, out_dir = args
    side = float(side)
    center_y = float(center_y)
    os.makedirs(out_dir, exist_ok=True)
    bpy.ops.wm.open_mainfile(filepath=blend)
    s = bpy.context.scene
    s.render.engine = "CYCLES"

    # recenter the ground square, then scale it to 0.8 world
    scale = 0.8 / side
    for o in s.objects:
        if o.type in ("MESH", "EMPTY"):
            o.location = o.location - type(o.location)((0, center_y, 0))
            o.location = o.location * scale
            o.scale = o.scale * scale

    # bake the fixed camera view into vertices; reflection requires reversed winding
    bpy.context.view_layer.update()
    for o in s.objects:
        if o.type == "MESH":
            mw = Matrix.Translation(o.location) @ o.rotation_euler.to_matrix().to_4x4() @ Matrix.Diagonal((*o.scale, 1.0))
            for v in o.data.vertices:
                v.co = M @ (mw @ v.co)
            o.matrix_world = Matrix.Identity(4)
            bm = bmesh.new()
            bm.from_mesh(o.data)
            bmesh.ops.reverse_faces(bm, faces=bm.faces)
            bm.to_mesh(o.data)
            bm.free()
            o.data.update()
        elif o.type == "EMPTY":
            o.location = M @ o.location
            o.rotation_euler = (0, 0, 0)
            o.scale = (1, 1, 1)

    img = bpy.data.images.load(paint)
    img.pack()
    paint_mat = simple_mat("paint", img)
    glass_mat = simple_mat("glass", color=(.09, .16, .20, 1))
    flag_mat = simple_mat("flagcloth", color=(.74, .30, .22, 1))
    for o in s.objects:
        if o.type != "MESH":
            continue
        if o.name.startswith("FlagCloth"):
            o.hide_render = False
            o.data.materials.clear()
            o.data.materials.append(flag_mat)
            continue
        names = [m.name if m else "" for m in o.data.materials]
        is_glass = any(n == "glass" for n in names)
        o.data.materials.clear()
        o.data.materials.append(glass_mat if is_glass else paint_mat)
        uv = o.data.uv_layers.get("PaintUV")
        if uv is None:
            print("WARN no PaintUV on", o.name)
        else:
            # primitives carry a default box UVMap; drop it so PaintUV becomes UV0 in Unity
            for lyr in list(o.data.uv_layers):
                if lyr.name != "PaintUV":
                    o.data.uv_layers.remove(lyr)
            o.data.uv_layers.active = o.data.uv_layers.get("PaintUV")

    for o in list(s.objects):
        o.select_set(o.type in ("MESH", "EMPTY"))
    bpy.context.view_layer.objects.active = next(o for o in s.objects if o.type == "MESH")
    fbx = os.path.join(out_dir, name + ".fbx")
    bpy.ops.export_scene.fbx(
        filepath=fbx,
        use_selection=True,
        object_types={"MESH", "EMPTY"},
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        path_mode="COPY",
        embed_textures=True,
    )
    manifest = {
        "name": name,
        "source_blend": os.path.relpath(blend, ROOT),
        "paint": os.path.relpath(paint, ROOT),
        "ground_side_source": side,
        "scale_to_0_8": scale,
        "ground_front_corner_blender": [0.4, -0.4, 0.0],
        "ground_front_corner_unity": [0.0, -0.2828427, -0.4898979],
        "view": "baked RotX60/RotZ45",
        "anchors": [o.name for o in s.objects if o.type == "EMPTY"],
    }
    with open(os.path.join(out_dir, name + "_manifest.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out_dir, name + "_export.blend"))
    print("EXPORT DONE", name, fbx)


if __name__ == "__main__":
    main()
