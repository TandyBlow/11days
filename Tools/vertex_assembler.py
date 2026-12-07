# -*- coding: utf-8 -*-
"""顶点共享的整栋校正：按统一三维模型的顶点投影目标角，相邻平面共用顶点，避免缝隙。

plan.json（由设计阶段产出）:
{"vertices":[{"name","world":[x,y,z]}],
 "planes":[{"name","vertex_names":[..],"src_corners":[[x,y],..]}],
 "canvas":[[w,h],[0,0]]  # 可选，自动计算
}
用法：python Tools/vertex_assembler.py <sprite> <plan.json> <out.png>
"""
from __future__ import annotations

import json
import sys

import numpy as np
from PIL import Image, ImageDraw

sys.path.insert(0, ".")
from Tools.plane_warp import inv, solve  # noqa: E402

RIGHT = np.array([0.7071, -0.7071, 0.0])
UP = np.array([-0.3536, -0.3536, 0.8656])
SCALE = 500.0


def project(p, base_world):
    x = SCALE * float(np.dot(p, RIGHT))
    y = -SCALE * (float(np.dot(p, UP)) - float(np.dot(base_world, UP)))
    return np.array([x, y])


def main():
    sprite, plan_path, out_path = sys.argv[1:4]
    im = Image.open(sprite).convert("RGBA")
    plan = json.load(open(plan_path, encoding="utf-8"))
    verts = {v["name"]: np.array(v["world"], float) for v in plan["vertices"]}
    base_name = next((v_name for v_name in verts if "ground_front" in v_name), None)
    base_world = verts[base_name] if base_name else np.array([0.4, 0.4, 0.0])

    pts = {}
    for name, p in verts.items():
        pts[name] = project(p, base_world)
    xs = [q[0] for q in pts.values()]
    ys = [q[1] for q in pts.values()]
    if "canvas" in plan and isinstance(plan["canvas"], list) and len(plan["canvas"]) == 2:
        # 固定画布：地面前角固定在画布底边中心（精灵 pivot 0.5,0）
        W, H = int(plan["canvas"][0]), int(plan["canvas"][1])
        ox = W / 2.0
        oy = H - 1.0 - float(plan.get("ground_offset_y", 0))
    else:
        margin = 24
        miny = min(ys)
        W = int(max(xs) - min(xs) + margin * 2)
        H = int(max(ys) - miny + margin * 2)
        ox = margin - min(xs)
        oy = margin - miny

    def to_canvas(q):
        return (float(q[0] + ox), float(q[1] + oy))

    canvas = Image.new("RGBA", (W, H), (0, 0, 0, 0))

    # 残余部件：源图去掉各平面源区域（外扩 10px），按参考平面比例缩放后平移
    src_mask = Image.new("L", im.size, 255)
    sd = ImageDraw.Draw(src_mask)
    for pl in plan["planes"]:
        sd.polygon([tuple(q) for q in pl["src_corners"]], fill=0)
    for poly in plan.get("residual_exclude_polys", []):
        sd.polygon([tuple(q) for q in poly], fill=0)
    src_mask = src_mask.filter(__import__("PIL.ImageFilter", fromlist=["MaxFilter"]).MinFilter(11))
    residual = im.copy()
    residual.putalpha(Image.composite(im.getchannel("A"), Image.new("L", im.size, 0), src_mask))

    ref_name = plan.get("residual_ref", "")
    ref = next((pl for pl in plan["planes"] if pl["name"] == ref_name), None)
    if ref is None:
        ref = next((pl for pl in plan["planes"] if "deck" in pl["name"]), plan["planes"][0])
    ref_dst = [np.array(to_canvas(pts[n])) for n in ref["vertex_names"]]
    ref_src = [np.array(q, float) for q in ref["src_corners"]]
    d_edge = np.linalg.norm(ref_dst[0] - ref_dst[1])
    s_edge = max(1e-6, np.linalg.norm(ref_src[0] - ref_src[1]))
    s = float(plan.get("residual_scale", d_edge / s_edge))
    res_img = residual.resize((max(1, int(im.width * s)), max(1, int(im.height * s))), Image.LANCZOS)
    res_dst0 = to_canvas(pts[ref["vertex_names"][0]])
    res_src0 = ref_src[0] * s
    res_pos = (int(round(res_dst0[0] - res_src0[0])), int(round(res_dst0[1] - res_src0[1])))
    if plan.get("residual_top"):
        if plan.get("clear_under_planes", True):
            # 延迟残差也要在平面覆盖区清空，否则会从平面透空孔透出
            cm = Image.new("L", res_img.size, 0)
            cd = ImageDraw.Draw(cm)
            for pl in plan["planes"]:
                cd.polygon([(to_canvas(pts[n])[0] - res_pos[0], to_canvas(pts[n])[1] - res_pos[1])
                            for n in pl["vertex_names"]], fill=255)
            ra = np.array(res_img)
            ra[:, :, 3][np.array(cm) > 0] = 0
            res_img = Image.fromarray(ra, "RGBA")
        deferred_res = (res_img, res_pos)
    else:
        canvas.alpha_composite(res_img, res_pos)

    # 平面覆盖区先清空残差，避免残差从平面自身的透空孔里透出来
    if plan.get("clear_under_planes", True):
        clear = Image.new("L", (W, H), 0)
        cd = ImageDraw.Draw(clear)
        for pl in plan["planes"]:
            cd.polygon([tuple(to_canvas(pts[n])) for n in pl["vertex_names"]], fill=255)
        arr = np.array(canvas)
        arr[:, :, 3][np.array(clear) > 0] = 0
        canvas = Image.fromarray(arr, "RGBA")

    for pl in plan["planes"]:
        dst = [to_canvas(pts[n]) for n in pl["vertex_names"]]
        src = [np.array(q, float) for q in pl["src_corners"]]
        if len(dst) != len(src) or len(dst) < 3:
            print("skip", pl["name"]); continue
        if len(dst) == 4:
            coef = inv(solve(src, dst))
        else:
            # 三点平面用仿射近似
            A = np.array([[src[i][0], src[i][1], 1] for i in range(3)], float)
            B = np.array([[dst[i][0], dst[i][1]] for i in range(3)], float)
            m = np.linalg.solve(A, B)  # src -> dst（仿射）
            M = np.array([[m[0, 0], m[1, 0], m[2, 0]],
                          [m[0, 1], m[1, 1], m[2, 1]],
                          [0.0, 0.0, 1.0]])
            Mi = np.linalg.inv(M)  # dst -> src（PIL 需要）
            coef = [Mi[0, 0], Mi[0, 1], Mi[0, 2], Mi[1, 0], Mi[1, 1], Mi[1, 2], 0.0, 0.0]
        warped = im.transform((W, H), Image.PERSPECTIVE, coef, Image.BICUBIC)
        mask = Image.new("L", (W, H), 0)
        ImageDraw.Draw(mask).polygon([tuple(q) for q in dst], fill=255)
        warped.putalpha(Image.composite(warped.getchannel("A"), Image.new("L", (W, H), 0), mask))
        canvas.alpha_composite(warped)
        print("plane", pl["name"], "ok")
    if plan.get("residual_top"):
        canvas.alpha_composite(*deferred_res)
    canvas.save(out_path)
    print("saved", out_path, canvas.size, "scale=%.3f" % s)


if __name__ == "__main__":
    main()
