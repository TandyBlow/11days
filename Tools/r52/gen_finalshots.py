# -*- coding: utf-8 -*-
"""Build final shot lists for R52 review captures (town scales, random wall, plans)."""
import json
from pathlib import Path

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
L = (ROOT / "_simshots/r52/layouts").as_posix()
S = (ROOT / "_simshots/r52/shots").as_posix()
SL = ROOT / "_simshots/r52/shotlists"
SL.mkdir(parents=True, exist_ok=True)

# (layout, out, ortho, camx, camy, label)
lines = []
def add(layout, out, ortho, cx, cy, label):
    lp = "-" if layout == "-" else f"{L}/{layout}.json"
    lines.append((lp, f"{S}/{out}", ortho, cx, cy, label))

# reference town
add("ref_town", "final_ref_close", 3.1, 4.2, 0.45, "参考镇 近景")
add("ref_town", "final_ref_close2", 3.1, 5.6, -0.4, "参考镇 近景2")
add("ref_town", "final_ref_normal", 4.4, 3.5, 0.65, "参考镇 常规视距")
add("ref_town", "final_ref_wide", 6.9, 3.7, 0.7, "参考镇 广角")
add("ref_town", "final_ref_far", 11.5, 2.92, 0.69, "参考镇 全岛远景")
# tiers
add("initial_10", "final_initial_normal", 4.4, 3.6, 0.55, "初始 10 栋 常规")
add("initial_10", "final_initial_far", 9.0, 3.9, 0.45, "初始 10 栋 远景")
add("mid_25", "final_mid_normal", 4.4, 3.6, 0.55, "中期 25 栋 常规")
add("mid_25", "final_mid_far", 9.6, 3.8, 0.55, "中期 25 栋 远景")
add("dense_80", "final_dense_normal", 4.4, 3.5, 0.65, "高密度 80 栋 常规")
add("dense_80", "final_dense_wide", 6.9, 3.7, 0.7, "高密度 80 栋 广角")
add("dense_80", "final_dense_far", 11.5, 2.92, 0.69, "高密度 80 栋 远景")
# empty island
add("-", "final_empty_far", 11.5, 2.92, 0.69, "空岛 全岛远景")
add("-", "final_empty_normal", 4.4, 0.55, 0.35, "空岛 常规视距")
# random wall
for i in range(1, 21):
    add(f"random_{i:02d}", f"final_random_{i:02d}", 10.6, 2.92, 0.69, f"随机布局 {i:02d}")
(SL / "final_town.txt").write_text("\n".join("|".join(str(x) for x in l[:5]) for l in lines) + "\n", encoding="ascii")
meta = [{"layout": l[0].replace(L + "/", "").replace(".json", ""), "out": l[1], "ortho": l[2], "camx": l[3], "camy": l[4], "label": l[5]} for l in lines]
(SL / "final_town_meta.json").write_text(json.dumps(meta, ensure_ascii=False, indent=1), encoding="utf-8")
print("town lines", len(lines))

# plan overlays (run separately with -r52inspect key); same layout ref_town at far view
for k in ["old", "A", "B25", "B50", "C"]:
    (SL / f"plan_{k}.txt").write_text(f"{L}/ref_town.json|{S}/final_plan_{k}|11.5|2.92|0.69\n", encoding="ascii")
print("plan lists 5")
