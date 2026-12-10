import os

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
PROBE = os.path.join(HERE, "_axis_probe.obj")
with open(PROBE, "w") as f:
    f.write("v 1 0 0\nv 0 1 0\nv 0 0 1\nv 1 1 1\nf 1 2 3\nf 2 1 4\n")

engines = [
    e.identifier
    for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items
]
print("engines:", engines)

CASES = [
    ("default", {}),
    ("negY_Z", {"forward_axis": "NEGATIVE_Y", "up_axis": "Z"}),
    ("Y_Z", {"forward_axis": "Y", "up_axis": "Z"}),
]
for label, kwargs in CASES:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    try:
        bpy.ops.wm.obj_import(filepath=PROBE, **kwargs)
        ob = bpy.context.selected_objects[0]
        mw = ob.matrix_world.copy()
        verts = [tuple(round(c, 3) for c in (mw @ v.co)) for v in ob.data.vertices[:4]]
        print("%s world: %s" % (label, verts))
        print(
            "%s matrix: %s"
            % (label, [[round(x, 3) for x in row] for row in mw])
        )
    except Exception as exc:
        print("%s: ERR %r" % (label, exc))
