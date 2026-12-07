# -*- coding: utf-8 -*-
"""Open the GPT C9 watercolor scene in Blender 5.3, move the camera to the game's 2:1 view,
scale the building to the 4x4 footprint (0.8 world) and render 640x752 for comparison."""
import math
import os
import sys

import bpy
from mathutils import Vector

ROOT = "D:/others/TapTapGameJam/11days_2"
SRC = os.path.join(ROOT, "ArtSource", "R40Blender", "gpt_source", "watercolor", "watercolor.blend")
OUT = os.path.join(ROOT, "ArtSource", "R40Blender")
W, H = 640, 752

bpy.ops.wm.open_mainfile(filepath=SRC)
s = bpy.context.scene
print("CAMERAS", [(o.name, tuple(round(math.degrees(a), 1) for a in o.rotation_euler), o.data.type) for o in s.objects if o.type == "CAMERA"])
print("OBJECTS", len([o for o in s.objects if o.type == "MESH"]))

# Scale the building to the game footprint (4.2 wide -> 0.8 world)
root = bpy.data.objects.new("iso_root", None)
s.collection.objects.link(root)
for o in list(s.objects):
    if o.type == "MESH" and o.parent is None:
        o.parent = root
root.scale = (0.8 / 4.2,) * 3

cam = next(o for o in s.objects if o.type == "CAMERA")
s.camera = cam
cam.data.type = "ORTHO"
cam.data.ortho_scale = H / 500.0
cam.rotation_euler = (math.radians(60), 0, math.radians(45))
fwd = cam.rotation_euler.to_matrix() @ Vector((0, 0, -1))
right = cam.rotation_euler.to_matrix() @ Vector((1, 0, 0))
up = cam.rotation_euler.to_matrix() @ Vector((0, 1, 0))
cam.location = Vector((0, 0, 0.55)) - fwd * 4.0
s.render.resolution_x = W
s.render.resolution_y = H
s.render.film_transparent = True
s.render.image_settings.color_mode = "RGBA"

for _ in range(6):
    s.render.filepath = os.path.join(OUT, "_gpt_iso_align.png")
    bpy.ops.render.render(write_still=True)
    im = bpy.data.images.load(s.render.filepath)
    w2, h2 = im.size
    px = im.pixels[:]
    bottom = -1
    for r in range(h2):
        if any(px[(r * w2 + x) * 4 + 3] > 0.5 for x in range(w2)):
            bottom = r
            break
    if bottom < 0:
        print("EMPTY RENDER")
        sys.exit(1)
    xs = [x for x in range(w2) if px[(bottom * w2 + x) * 4 + 3] > 0.5]
    cx = (min(xs) + max(xs)) / 2.0
    bpy.data.images.remove(im)
    dx = 320.0 - cx
    dy = 751.0 - (h2 - 1 - bottom)
    if abs(dx) <= 1 and abs(dy) <= 1:
        break
    cam.location = cam.location + right * (-dx / 500.0) + up * (dy / 500.0)

s.render.filepath = os.path.join(OUT, "gpt_c9_iso21.png")
bpy.ops.render.render(write_still=True)
print("GPT ISO DONE", s.render.filepath)
