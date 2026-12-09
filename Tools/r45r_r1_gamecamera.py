# -*- coding: utf-8 -*-
"""R45-R R1：从 SampleScene.unity 提取游戏相机参数与投影基。"""
import json
import math
import os
import re

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SCENE = os.path.join(ROOT, "Assets", "Scenes", "SampleScene.unity")
OUT = os.path.join(ROOT, "ArtSource", "R45R", "02_camera", "game_camera.json")


def qmat(x, y, z, w):
    return [
        [1 - 2 * (y * y + z * z), 2 * (x * y - w * z), 2 * (x * z + w * y)],
        [2 * (x * y + w * z), 1 - 2 * (x * x + z * z), 2 * (y * z - w * x)],
        [2 * (x * z - w * y), 2 * (y * z + w * x), 1 - 2 * (x * x + y * y)],
    ]


def col(m, i):
    return [m[0][i], m[1][i], m[2][i]]


def main():
    with open(SCENE, encoding="utf-8", errors="ignore") as f:
        text = f.read()
    docs = {}
    for chunk in re.split(r"^--- !u!(\d+) &(-?\d+)", text, flags=re.M)[1:]:
        pass
    parts = re.split(r"^--- !u!(\d+) &(-?\d+)", text, flags=re.M)
    for i in range(1, len(parts) - 2, 3):
        docs[parts[i + 1].strip()] = (parts[i], parts[i + 2])

    gos = {}
    for fid, (cls, body) in docs.items():
        if cls == "1":
            name = re.search(r"m_Name:\s*(.+)", body)
            comps = re.findall(r"component: \{fileID: (-?\d+)\}", body)
            gos[fid] = {"name": name.group(1).strip() if name else "", "comps": comps}

    result = []
    for fid, go in gos.items():
        for cid in go["comps"]:
            doc = docs.get(cid)
            if not doc or doc[0] != "20":
                continue
            cam = doc[1]
            def fld(key):
                m = re.search(re.escape(key) + r":\s*([-\d.eE]+)", cam)
                return float(m.group(1)) if m else None
            tag = re.search(r"m_TagString:\s*(\S*)", cam)
            ortho = fld("orthographic")
            size = fld("orthographic size")
            fov = fld("field of view")
            tfid = None
            for c2 in go["comps"]:
                d2 = docs.get(c2)
                if d2 and d2[0] == "4":
                    tfid = c2
            pos = rot = scale = None
            if tfid:
                tf = docs[tfid][1]
                pos = [float(v) for v in re.search(r"m_LocalPosition: \{x: ([\d.eE-]+), y: ([\d.eE-]+), z: ([\d.eE-]+)\}", tf).groups()]
                q = [float(v) for v in re.search(r"m_LocalRotation: \{x: ([\d.eE-]+), y: ([\d.eE-]+), z: ([\d.eE-]+), w: ([\d.eE-]+)\}", tf).groups()]
                rot = q
                scale = [float(v) for v in re.search(r"m_LocalScale: \{x: ([\d.eE-]+), y: ([\d.eE-]+), z: ([\d.eE-]+)\}", tf).groups()]
            m = qmat(*rot) if rot else None
            info = {"gameObject": go["name"], "tag": tag.group(1) if tag else "",
                    "orthographic": bool(ortho) if ortho is not None else None,
                    "ortho_size": size, "fov": fov,
                    "local_position": pos, "local_rotation_quat": rot, "local_scale": scale}
            if m:
                r, u, f = col(m, 0), col(m, 1), col(m, 2)
                elev = math.degrees(math.asin(max(-1.0, min(1.0, -f[1]))))
                yaw = math.degrees(math.atan2(f[0], f[2]))
                info["world_right"] = [round(v, 5) for v in r]
                info["world_up"] = [round(v, 5) for v in u]
                info["world_forward"] = [round(v, 5) for v in f]
                info["elevation_deg"] = round(elev, 3)
                info["yaw_deg"] = round(yaw, 3)
                # 地面世界轴在屏幕上的斜率（屏幕 y 向下）
                for axis, d in (("world_x", (1, 0, 0)), ("world_z", (0, 0, 1))):
                    sx = sum(a * b for a, b in zip(r, d))
                    sy = -sum(a * b for a, b in zip(u, d))
                    info[axis + "_screen_slope"] = round(sy / sx, 4) if abs(sx) > 1e-6 else None
            result.append(info)

    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    with open(OUT, "w", encoding="utf-8") as f:
        json.dump(result, f, ensure_ascii=False, indent=1)
    for r in result:
        print(r["gameObject"], "| tag", r["tag"], "| ortho", r["orthographic"], r["ortho_size"],
              "| fov", r["fov"], "| pos", r["local_position"], "| quat", r["local_rotation_quat"],
              "| elev", r.get("elevation_deg"), "| yaw", r.get("yaw_deg"),
              "| x-slope", r.get("world_x_screen_slope"), "| z-slope", r.get("world_z_screen_slope"))


if __name__ == "__main__":
    main()
