# -*- coding: utf-8 -*-
"""R1：概念图相机测量（栅栏线斜率反解方位/仰角）+ 与游戏相机对照。"""
import json
import math
import os

import cv2
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
R45 = os.path.join(ROOT, "ArtSource", "R45R")
SRC = os.path.join(R45, "00_source", "concept.png")
CAM = os.path.join(R45, "02_camera")
os.makedirs(CAM, exist_ok=True)

# 原图像素坐标，从 4x 网格局部图读取
FIELD_LL = [[825, 628.8], [838.8, 635], [852.5, 641.3], [866.3, 647.5], [880, 654.5], [893.8, 661.3]]
FIELD_LR = [[906.3, 668.8], [920, 660], [933.8, 651.3], [947.5, 642.5], [960, 633.8], [972.5, 626.3]]
GARDEN_LL = [[495, 691.3], [510, 701.3], [525, 711.3], [540, 721.3], [555, 733.8], [567.5, 746.3]]
GARDEN_LR = [[587.5, 735], [605, 723.8], [622.5, 711.3], [640, 698.8], [657.5, 686.3]]


def slope(pts):
    x = np.array([p[0] for p in pts])
    y = np.array([p[1] for p in pts])
    return float(np.polyfit(x, y, 1)[0])


def solve(s1, s2):
    a = math.atan(math.sqrt(abs(s1) / abs(s2)))
    e = math.asin(min(1.0, abs(s1) / math.tan(a)))
    return math.degrees(a), math.degrees(e)


def main():
    f1, f2 = slope(FIELD_LL), abs(slope(FIELD_LR))
    g1, g2 = abs(slope(GARDEN_LL)), abs(slope(GARDEN_LR))
    A, E = solve(f1, f2)
    Ag, Eg = solve(g1, g2)

    game = []
    gp = os.path.join(CAM, "game_camera.json")
    if os.path.exists(gp):
        with open(gp, encoding="utf-8") as f:
            game = json.load(f)

    out = {
        "projection": "orthographic（假定；栅栏横杆、房屋竖边保持平行，未见明显透视收敛）",
        "nominal": {"azimuth_deg": round(A, 2), "elevation_deg": round(E, 2),
                    "vertical_screen_factor": round(math.cos(math.radians(E)), 4),
                    "ground_depth_screen_factor": round(math.sin(math.radians(E)), 4),
                    "px_per_unit_at_z0": 100.0,
                    "ground_axis_slopes": {"screen_axis_a": round(f1, 3), "screen_axis_b": round(-f2, 3)}},
        "primary_feature": "麦田围栏两条底边（4x 局部图逐柱读取）",
        "measurements": [
            {"feature": "wheat_field_fence_lower_left", "slope": round(f1, 3)},
            {"feature": "wheat_field_fence_lower_right", "slope": round(-f2, 3)},
            {"feature": "garden_fence_lower_left", "slope": round(g1, 3)},
            {"feature": "garden_fence_lower_right", "slope": round(-g2, 3)},
        ],
        "garden_estimate": {"azimuth_deg": round(Ag, 2), "elevation_deg": round(Eg, 2),
                            "note": "菜园围栏两条斜率近似对称，疑似地块在平面上相对全局轴旋转，或手绘局部角度偏差；作离群值，不作为名义相机"},
        "game_reference": {
            "source": "Assets/Scenes/SampleScene.unity（相机组件与 Transform 解析）",
            "cameras": game,
            "runtime_check": {
                "camera_controller": "Assets/Scripts/CameraController.cs：仅平移与缩放（orthographicSize），无旋转；场景相机 identity 朝向、正交 size 5",
                "content_transform": "BuildManager.InitializeGrid 注释与 GridSystem 源码：网格平面为局部 XY，内容变换 = 45° Z 旋转 + Y·0.5 压缩，形成 2:1 等距",
            },
            "effective": {
                "note": "2:1 地面对应的等效正交相机：仰角 30°；世界高度投影系数 cos30=0.866，地面纵深投影系数 sin30=0.5。R1 曾把内容 Y·0.5 压缩误当世界高度投影系数（评审指正），H2 已撤销",
                "equivalent_azimuth_deg": 45.0, "equivalent_elevation_deg": 30.0,
                "vertical_screen_factor": 0.866,
                "ground_depth_screen_factor": 0.5,
            },
        },
    }
    with open(os.path.join(CAM, "concept_camera.json"), "w", encoding="utf-8") as f:
        json.dump(out, f, ensure_ascii=False, indent=1)

    img = cv2.imdecode(np.fromfile(SRC, np.uint8), cv2.IMREAD_COLOR)
    for pts, color, lab, pos in (
            (FIELD_LL, (0, 0, 255), "SlopeLeft %.3f" % f1, (700, 700)),
            (FIELD_LR, (0, 0, 255), "SlopeRight -%.3f" % f2, (880, 640)),
            (GARDEN_LL, (0, 200, 255), "Garden %.3f" % g1, (430, 770)),
            (GARDEN_LR, (0, 200, 255), "Garden -%.3f" % g2, (600, 765))):
        p = np.asarray(pts, np.int32).reshape(-1, 1, 2)
        cv2.polylines(img, [p], False, color, 2)
        cv2.putText(img, lab, pos, cv2.FONT_HERSHEY_SIMPLEX, 0.55, color, 2, cv2.LINE_AA)
    txt = "A=%.1f deg  E=%.1f deg  k=cosE=%.3f" % (A, E, math.cos(math.radians(E)))
    cv2.putText(img, txt, (40, 60), cv2.FONT_HERSHEY_SIMPLEX, 0.75, (0, 0, 0), 3, cv2.LINE_AA)
    cv2.putText(img, txt, (40, 60), cv2.FONT_HERSHEY_SIMPLEX, 0.75, (255, 255, 255), 1, cv2.LINE_AA)
    cv2.imwrite(os.path.join(CAM, "concept_camera_measure.png"), img)
    print("field slopes", round(f1, 3), round(-f2, 3), "-> A", round(A, 2), "E", round(E, 2))
    print("garden slopes", round(g1, 3), round(-g2, 3), "-> A", round(Ag, 2), "E", round(Eg, 2))
    print("wrote concept_camera.json, concept_camera_measure.png")


if __name__ == "__main__":
    main()
