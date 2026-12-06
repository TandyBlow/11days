# -*- coding: utf-8 -*-
"""Round 38 交付物清点：逐项核对交付条件对应的文件是否存在且非空。"""
from __future__ import annotations

import os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))

GROUPS = {
    "1 外部调研（报告+来源）": ["ArtSource/R38Research/research.md", "ArtSource/R38Research/sources.json"],
    "2 实验记录": [
        "ArtSource/R38Plane/matrix/report.md", "ArtSource/R38Plane/matrix/clean_analysis.json",
        "ArtSource/R38Ablation/ablation_sheet.png", "ArtSource/R38Ablation/ablation_log.json",
        "ArtSource/R38Blender/flux2_hut_edit_380601.png", "ArtSource/R38Blender/flux2_hut_structref_380603.png",
        "ArtSource/R38Blender/flux2_multiref_380607.png", "ArtSource/R38Blender/uvproj_render.png",
        "ArtSource/R38Blender/r01_struct_style.png",
    ],
    "3 可导入工作流": [
        "ArtSource/R38Workflows/normal.json", "ArtSource/R38Workflows/struct.json", "ArtSource/R38Workflows/repair.json",
        "ArtSource/R38Blender/flux2_multiref_api.json", "Tools/r38_batch.py", "Tools/export_r38_workflows.py",
    ],
    "4 结构模型与渲染模板": [
        "ArtSource/R38Plane/r01_plan_v2.json", "ArtSource/R38Plane/r02_plan_v6.json", "ArtSource/R38Plane/r03_plan.json",
        "ArtSource/R38Plane/r04_plan_v3.json", "ArtSource/R38Plane/r05_plan_v2.json", "ArtSource/R38Plane/r06_plan_v2.json",
        "ArtSource/R38Plane/rshop1_plan.json", "ArtSource/R38Plane/rshop2_plan.json", "ArtSource/R38Plane/rshop3_plan.json",
        "ArtSource/R38Plane/rshop5_plan.json", "ArtSource/R38Plane/rshop6_v3_plan.json", "ArtSource/R38Plane/rshop6_plan.json",
        "ArtSource/R38Plane/farm_plan.json", "ArtSource/R38Plane/rtower_plan.json", "ArtSource/R38Plane/tower_plan.json",
        "Assets/Editor/IsoRefRig.cs", "Assets/Editor/BuildingStructRig.cs",
        "Tools/blender_r38_block.py", "Tools/blender_r38_uvproj.py",
    ],
    "5 验收工具与反例": [
        "Tools/accept_building.py", "Tools/test_accept_building.py", "Tools/measure_edges.py",
        "Tools/check_diamond.py", "Tools/verify_plan_footprint.py",
    ],
    "6 试点与扩展": [
        "ArtSource/R38PilotOut/Resident_01_final.png", "ArtSource/R38PilotOut/Resident_02_final.png",
        "ArtSource/R38PilotOut/Resident_04_final.png", "ArtSource/R38PilotOut/Shop_4.png",
        "ArtSource/R38ExtOut/Resident_03_final.png", "ArtSource/R38ExtOut/Resident_05_final.png",
        "ArtSource/R38ExtOut/Resident_07_final.png", "ArtSource/R38ExtOut/Shop_1.png",
        "ArtSource/R38ExtOut/Shop_2.png", "ArtSource/R38ExtOut/Shop_3.png",
        "ArtSource/R38ExtOut/Shop_5.png", "ArtSource/R38ExtOut/Shop_6.png",
        "ArtSource/R38ExtOut/Farmland_00_final.png", "ArtSource/R38ExtOut/Tower.png",
        "ArtSource/R38Research/asset_status.md", "ArtSource/R38Plane/signoff_gamesize.png",
    ],
    "7 实机对照（本地 _simshots）": [
        "_simshots/r38_ingame_four_1080.png", "_simshots/r38_ingame_town_grid_ui.png",
        "_simshots/r38_ingame_dense_night_ui_1080.png", "_simshots/r38_ingame_battle_c.png",
        "_simshots/r38_hover_after.png", "_simshots/r38_lineup_all14_final_1080.png",
        "_simshots/r38_installed_dense_day_rt2.png", "_simshots/r38_installed_dense_night_ui.png",
        "ArtSource/R38Plane/r37_vs_r38_day.png", "ArtSource/R38Plane/r37_vs_r38_night.png",
    ],
    "8 生产方案与未决问题": [
        "ArtSource/R38Research/delivery.md", "Tools/install_r38_assets.py",
    ],
}


def main():
    lines = ["# Round 38 交付清点", ""]
    missing = 0
    for title, files in GROUPS.items():
        lines.append("## " + title)
        for f in files:
            p = os.path.join(ROOT, f)
            ok = os.path.exists(p) and os.path.getsize(p) > 0
            if not ok:
                missing += 1
            lines.append("- [%s] %s" % ("x" if ok else " ", f))
        lines.append("")
    lines.append("缺失/空文件：%d" % missing)
    out = os.path.join(ROOT, "ArtSource", "R38Research", "delivery_audit.md")
    open(out, "w", encoding="utf-8").write("\n".join(lines))
    print("\n".join(lines))
    print("wrote", out)


if __name__ == "__main__":
    main()
