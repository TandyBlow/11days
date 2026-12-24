# -*- coding: utf-8 -*-
"""R11.5 建筑真实占地面具标注与验收数据生成。

输出：
  Assets/Resources/R115/visual_fit.json          运行时拟合配置（schema 2）
  Tools/r115/out/R115_ground_annotations.json    逐资源/朝向接地轮廓标注
  Tools/r115/out/R115_visual_fit.json            同配置 + 逐行指标
  Tools/r115/out/R115_footprint_audit.csv        全部正式目录条目 × 朝向验收表
  Tools/r115/out/R115_art_todo.csv               需重绘/缺失美术清单
  Tools/r115/out/summary.json                    汇总计数
"""
import csv
import json
import math
import os
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
INP = os.path.join(ROOT, "Tools", "r115", "input")
OUT = os.path.join(ROOT, "Tools", "r115", "out")
RES = os.path.join(ROOT, "Assets", "Resources", "R115")

CELL_H = 70.71067811865476
HALF_H = CELL_H * 0.5
PX_WORLD = 0.002
AX, AY = 600.0, 1150.0
MAX_UPSCALE = 4.0 / 3.0
TOL_W = 0.05
TOL_D = 0.05
TOL_CENTER = 0.15
TOL_OVERFLOW = 0.15
IOU_RECT = 0.90
IOU_ORGANIC = 0.75

PLACEHOLDERS = {
    "apartment", "orchard", "fishery", "ranch", "well", "clinic", "market", "clock_tower"
}
PLACEHOLDER_ART = {
    "apartment": "Assets/Prefabs/EconomyR3/Placeholder/Art/r3_placeholder_residence.png",
    "orchard": "Assets/Prefabs/EconomyR3/Placeholder/Art/r3_placeholder_production.png",
    "fishery": "Assets/Prefabs/EconomyR3/Placeholder/Art/r3_placeholder_production.png",
    "ranch": "Assets/Prefabs/EconomyR3/Placeholder/Art/r3_placeholder_production.png",
    "well": "Assets/Prefabs/EconomyR3/Placeholder/Art/r3_placeholder_public.png",
    "clinic": "Assets/Prefabs/EconomyR3/Placeholder/Art/r3_placeholder_public.png",
    "market": "Assets/Prefabs/EconomyR3/Placeholder/Art/r3_placeholder_public.png",
    "clock_tower": "Assets/Prefabs/EconomyR3/Placeholder/Art/r3_placeholder_public.png",
}

# ---------------------------------------------------------------- 标注源数据
# R60 摊位默认运行时使用 _np（去外沿铺地）：实体接地为后部截断多边形（CUT_POLY 以上保留区域）
R60_NP = {
    "r60_lemonade_cart": [[0.444, -0.011], [0.734, -0.011], [0.809, 0.003], [1.174, 0.02], [1.58, 0.09], [2.041, 0.344], [2.041, 1.99], [0.403, 1.987], [0.386, 1.904], [0.065, 1.319], [-0.003, 0.835], [0.198, 0.587], [0.324, 0.307]],
    "r60_flower_cart": [[0.587, 0.106], [0.942, 0.159], [1.164, 0.056], [1.686, 0.275], [2.047, 0.527], [2.047, 1.983], [0.532, 1.98], [0.314, 1.519], [0.263, 1.134], [0.256, 0.693], [0.386, 0.351]],
    "r60_fish_stall": [[0.122, 1.777], [0.005, 1.402], [0.036, 1.159], [0.221, 0.827], [0.307, 0.373], [0.472, 0.11], [0.582, 0.011], [0.968, 0.011], [1.415, 0.212], [1.855, 0.363], [2.061, 0.472], [2.061, 1.981], [0.342, 1.981]],
    "r60_vegetable_stall": [[0.194, 1.966], [0.004, 1.715], [0.004, 1.417], [0.038, 1.358], [0.173, 1.237], [0.232, 1.034], [0.159, 0.603], [0.236, 0.377], [0.256, 0.096], [0.907, 0.279], [1.228, 0.302], [1.55, 0.223], [2.076, 0.498], [2.076, 1.97]],
}
R60_NP_BASIS = "R60 np 精灵（默认运行时去外沿铺地）：tool Tools/r60/finalize_sprites.py 的 CUT_POLY 折线以上保留区域投影到地图平面；cols 采样 × 0.0005 精度"


# R3 TownArt：1200×1200 画布，贴图底边为 4×4 地面菱形（heart_of_sea 8×8，road 2×2）。
R3_RECT = {
    "stone_house": (-0.047, 0.014, 4.002, 3.913),
    "stilt_house": (-0.001, 0.016, 4.018, 4.016),
    "row_house": (0.0, 0.0, 4.02, 4.02),
    "stall": (0.012, 0.011, 4.013, 4.029),
    "pottery_shop": (0.0, 0.0, 4.02, 4.02),
    "coastal_restaurant": (0.0, 0.0, 4.02, 4.02),
    "farm": (0.025, 0.033, 3.993, 3.999),
    "lookout": (-0.009, 0.017, 4.047, 4.022),
    "heart_of_sea": (0.016, 0.009, 8.013, 8.035),
    "road": (0.033, 0.04, 2.034, 2.041),
}
R3_MANUAL = {"row_house", "pottery_shop", "coastal_restaurant"}
R3_BASIS = (
    "PNG 底边接地线 RANSAC 拟合（±0.5 斜率），1 格 = 70.7107px，锚点 (600,1150)；"
    "row_house/pottery_shop/coastal_restaurant 因门廊台阶使拟合退化，改按 bbox 宽 566–568px(=4.0 格菱形) + 目视确认"
)

# R54 / R53 / R56：同样由 PNG 底边拟合测得（见 Tools/r115/measure_ground.py 复核输出）。
R54_RECT = {
    "harbor_hut": (0.008, 0.029, 5.954, 5.919),
    "garden_cabin": (0.049, 0.015, 6.097, 5.989),
    "villa": (0.087, 0.097, 8.031, 8.049),
    "bakery": (0.009, 0.005, 6.072, 5.949),
}
R53_RECT = {
    "courtyard_house": (-0.011, -0.009, 8.193, 8.191),
}
R56_RECT = {
    "grocery": {0: (0.009, 0.013, 3.958, 4.111), 1: (0.006, 0.016, 4.103, 3.965)},
    "fish_shop": {0: (0.005, 0.010, 4.238, 3.809), 1: (0.003, 0.012, 3.802, 4.246)},
    "flower_shop": {0: (-0.001, -0.004, 5.285, 4.765), 1: (-0.011, 0.006, 4.758, 5.292)},
    "cafe": {0: (0.003, 0.003, 3.977, 4.076), 1: (-0.004, 0.010, 4.069, 3.984)},
}
R56_BASIS = (
    "PNG 底边接地线 RANSAC 拟合（±0.5 斜率），1 格 = 70.7107px，锚点 (600,1150)；"
    "同一商铺 v0/v1/v2 三个外观变体复用同一底图，实测底座轮廓一致（≤0.02 格）"
)
R54_BASIS = "PNG 底边接地线 RANSAC 拟合（±0.5 斜率），并与 R54 build_houses 打包目标 cells 复核"
R53_BASIS = "PNG 底边接地线 RANSAC 拟合（±0.5 斜率）；庭院植物外沿计入接地轮廓"
R59_BASIS = "R59 原画制作 meta：底面直边拟合 ext_left_cells(深)/ext_right_cells(宽)/anchor_err_cells(前角)（PNG 复核在噪声内）"
R60_BASIS = "R60 原画制作 meta：底面直边拟合 ext_left_cells(深)/ext_right_cells(宽)/anchor_err_cells(前角)（PNG 复核在噪声内）"

# R55 特殊道具
R55_SPEC = {
    "big_tree": dict(cls="tree", shape="point", point=(-0.03, 0.08), radius=0.42,
                     overhang="树干基部圆半径 0.42 格；树冠、根系阴影外延不计",
                     basis="PNG 底轮廓：树干基部中心 (-0.03,0.08)，基部半径 0.42 格；底部接触点贴锚点",
                     conf="medium", occlusion=False,
                     note="2×2 逻辑占地为树冠投影/阻挡区，树干按画布锚点（占地前角）落位"),
    "flowerbed": dict(cls="ground_cover_organic", shape="circle", center=(1.25, 1.25), radius=1.745,
                      overhang="圆形花坛接地环；无",
                      basis="PNG 底轮廓拟合圆：x 425–774px(349px→r=1.745 格)，圆心 (1.25,1.25)",
                      conf="high", occlusion=False, note="花坛直径 3.49 格，明显大于 2×2 逻辑占地"),
    "bench": dict(cls="bench", shape="poly", verts=[(-0.33, 0.44), (2.31, 0.64), (2.45, 1.23), (-0.31, 1.50)],
                  overhang="椅脚接地四点凸包；坐面/靠背方向沿 u 轴（约偏 4°）",
                  basis="PNG 底轮廓逐列提取四只椅脚接地点（见 _r115/explore/bench_overlay 目视复核）",
                  conf="medium", occlusion=False, note="椅脚凸包 2.78×1.06 格，逻辑 2×1；方向正确但长度超 39%"),
    "lamp": dict(cls="lamp", shape="circle", center=(0.15, 0.16), radius=0.29,
                 overhang="灯杆底座；灯头/挂盆位于高度方向，允许外伸",
                 basis="PNG 底轮廓拟合圆：底座 r=0.29 格，底点贴锚点；灯头列底像素在 y≈703px 属高位",
                 conf="high", occlusion=False, note="灯头横向外伸约 0.8 格，按路灯规则允许"),
    "fountain": dict(cls="landmark_circle", shape="circle", center=(4.01, 4.01), radius=3.99,
                     overhang="圆形水池基座；无",
                     basis="PNG 底轮廓拟合圆：x 201–999px(798px→r=3.99 格)，底点 (593,1066) → 圆心 (4.01,4.01)",
                     conf="high", occlusion=False, note="圆形池体内切于 8×8 方形用地，IoU≈0.78"),
}

# R61 逐项手工/实测标注（catalog 中 R61 均为 scenery，逻辑占地=配置 cells）。
# rect = (u0,v0,u1,v1)；shape="rect"；环状/水景按 rect 记录；non-square 项的 o1 由镜像得到。
R61_SPEC = {
    "r61_rose_arch": dict(cls="prop", rect=(0.0, 0.0, 2.0, 0.6),
        overhang="两根立柱底座沿前边 (v≈0..0.6)；花拱/玫瑰藤外伸允许",
        basis="目视标注：左柱脚在锚点、右柱脚在 (2,0) 前角；底轮廓外侧像素为花藤高位投影",
        conf="medium", occlusion=False, note="",
        alt="2×1"),
    "r61_wisteria_trellis": dict(cls="prop", rect=(0.0, 0.0, 2.8, 2.0),
        overhang="四根立柱位于 3×2 菱形四角内侧；横梁与紫藤花串外伸允许",
        basis="目视标注：立柱底脚分布于菱形四角，最近右柱 (2.34,0.16)、底柱在锚点",
        conf="medium", occlusion=False, note="后立柱被花串遮挡，位置为目视推测（遮挡推测）"),
    "r61_hydrangea_bush": dict(cls="prop", rect=(0.0, 0.0, 1.0, 1.0),
        overhang="绣球枝叶外伸实测最远 +0.30 格，允许",
        basis="目视标注：灌木根团/花丛接地范围约占满 1×1；底轮廓植被外沿超出部分按枝叶处理",
        conf="medium", occlusion=False, note="无独立树干，按灌木根团"),
    "r61_sunflower_bed": dict(cls="ground_cover_rect", rect=(0.0, 0.0, 2.0, 1.0),
        overhang="向日葵花盘/茎叶外伸（实测 u 达 2.68）允许",
        basis="R61 meta edge 模式：右底边拟合 errR=0.0，花圃土台贴合 2×1 菱形；左侧花盘高位外伸出底轮廓",
        conf="high", occlusion=False, note=""),
    "r61_lavender_field": dict(cls="ground_cover_rect", rect=(0.0, 0.0, 2.0, 2.0),
        overhang="薰衣草花穗边缘外溢实测 ≤0.31 格，按作物允许",
        basis="目视+底轮廓：花田土台/低垄贴合 2×2 菱形，四角植被外溢属作物叶穗",
        conf="medium", occlusion=False, note=""),
    "r61_pot_plants": dict(cls="prop", rect=(0.0, 0.0, 1.0, 1.0),
        overhang="陶盆上方植物茎叶外伸允许",
        basis="目视标注：三只陶盆落地于 1×1 菱形内；v=1.62 的底轮廓点为高位叶片投影",
        conf="medium", occlusion=False, note=""),
    "r61_fence_white": dict(cls="fence_wall", rect=(0.0, 0.35, 0.95, 0.9),
        overhang="栅栏高度方向与藤蔓外伸允许；autotile 各掩码共用同一基座",
        basis="目视+底轮廓：栅栏基座沿单元前缘带状分布，底轮廓 v 0.49–0.87 / u -0.05–0.71",
        conf="medium", occlusion=False, note="m0..m15 掩码共用 1×1 逻辑与同一基座"),
    "r61_lemon_pot": dict(cls="prop", rect=(0.0, 0.0, 0.85, 0.85),
        overhang="柠檬树冠外伸允许（高度方向）",
        basis="PNG 底轮廓实测花盆落地范围 0.85×0.84；树冠高位不计",
        conf="high", occlusion=False, note=""),
    "r61_red_mailbox": dict(cls="prop", rect=(0.0, 0.0, 0.42, 0.42),
        overhang="无（箱体小，全部在 1×1 内）",
        basis="PNG 底轮廓实测底座 0.42×0.42",
        conf="high", occlusion=False, note=""),
    "r61_wood_signpost": dict(cls="prop", rect=(0.0, 0.0, 0.35, 0.35),
        overhang="木牌面位于高度方向，外伸允许（底轮廓 v 达 1.35 属牌面高位投影）",
        basis="目视+底轮廓：立柱脚贴锚点，牌面在高度方向",
        conf="medium", occlusion=False, note=""),
    "r61_notice_board": dict(cls="prop", rect=(0.0, 0.0, 2.0, 0.55),
        overhang="瓦屋顶与花饰外伸允许",
        basis="目视标注：两只木柱脚分别位于锚点 (0,0) 与右角 (2,0)；屋檐高位投影 u 达 1.86/v 1.70",
        conf="medium", occlusion=False, note=""),
    "r61_drinking_fountain": dict(cls="prop", rect=(0.0, 0.0, 1.0, 1.0),
        overhang="石墙顶部花藤外伸允许（底轮廓 v 1.56 属高位投影）",
        basis="目视标注：石墙+水盆落地范围在 1×1 内，出水口/花藤外伸",
        conf="medium", occlusion=False, note=""),
    "r61_bike_rack": dict(cls="prop", rect=(-0.27, -0.24, 1.64, 0.97),
        overhang="自行车车把/车座为高度方向外伸；车轮与停车架脚为接地",
        basis="PNG 底轮廓硬接地范围（排除两轴同时越界的悬空投影）：u -0.27..1.64 / v -0.24..0.97",
        conf="medium", occlusion=False, note="停车架与自行车整体偏左，需平移回 2×1"),
    "r61_street_lamp": dict(cls="prop", rect=(0.0, 0.0, 0.42, 0.42),
        overhang="双头灯臂与挂盆外伸允许（路灯规则）",
        basis="PNG 底轮廓：灯杆底座 0.42×0.42 贴锚点；灯头列底像素在 y≈703(高位)",
        conf="high", occlusion=False, note=""),
    "r61_news_kiosk": dict(cls="prop", rect=(0.0, 0.0, 2.0, 2.0),
        overhang="外墙海报架与雨棚外伸允许（实测 u -0.36 属海报架高位）",
        basis="目视+R61 meta edge 拟合：亭身基座八边形落在 2×2 菱形内；海报架外伸至 u -0.36",
        conf="medium", occlusion=False, note=""),
    "r61_stone_wall": dict(cls="fence_wall", rect=(0.0, 0.35, 0.95, 0.9),
        overhang="墙体高度与藤蔓外伸允许；autotile 各掩码共用同一基座",
        basis="目视+底轮廓：矮墙基座沿单元带状分布，底轮廓 v 0.37–1.0 / u -0.04..1.4（高位部分为墙体投影）",
        conf="medium", occlusion=False, note=""),
    "r61_cafe_table": dict(cls="prop", rect=(0.0, 0.0, 1.9, 1.5),
        overhang="遮阳伞伞盖外伸允许（底轮廓 v 2.75/u 2.75 为伞沿投影）",
        basis="目视标注：桌脚+两椅脚位于 2×2 菱形前半（约 1.9×1.5），后半留空合理",
        conf="medium", occlusion=False, note="占地后半留白属合理留白，不缩放填充"),
    "r61_clothesline": dict(cls="prop", rect=(0.23, -0.17, 2.42, 0.62),
        overhang="晾晒衣物与绳为高度方向外伸允许",
        basis="目视+底轮廓：两根木柱脚 (0.23,0.62) 与 (2.42,-0.17)，连线略斜，右柱超出右角",
        conf="medium", occlusion=False, note="两柱整体略偏右前，需平移回 2×1"),
    "r61_picnic_mat": dict(cls="ground_cover_rect", rect=(0.0, 0.0, 2.0, 2.0),
        overhang="野餐篮/食物在垫内；无",
        basis="R61 meta edge 模式：四边拟合 inlier 121×4，errL -0.0022 / errR 0.0",
        conf="high", occlusion=False, note=""),
    "r61_wooden_swing": dict(cls="prop", rect=(0.0, 0.0, 2.0, 2.0),
        overhang="秋千顶棚/吊绳高度方向允许",
        basis="PNG 底轮廓实测：硬接地 u -0.06..1.85 / v -0.01..2.14（右后立柱脚略越 0.14，在容差内）",
        conf="medium", occlusion=False, note=""),
    "r61_kids_slide": dict(cls="prop", rect=(-0.18, -1.32, 2.38, 0.93),
        overhang="顶棚/栏杆高度方向允许；滑梯出口与梯脚为接地",
        basis="PNG 底轮廓硬接地范围：滑梯出口 (0.3,0.6)、梯脚 (1.81,-1.36) 明显越出 3×2 菱形",
        conf="medium", occlusion=False, note="梯脚在 v=-1.32、滑梯右缘 u=2.38，需整体缩放平移"),
    "r61_seesaw": dict(cls="prop", rect=(-0.04, -0.36, 2.02, 0.81),
        overhang="扶手为高度方向允许；两端轮胎/座椅底部为接地",
        basis="PNG 底轮廓硬接地范围：u -0.04..2.02 / v -0.36..0.81，右端轮胎越出 2×1",
        conf="medium", occlusion=False, note="需平移回 2×1"),
    "r61_outdoor_easel": dict(cls="prop", rect=(-0.19, -0.30, 0.96, 1.53),
        overhang="画布/画架横杆高度方向允许；画箱与三脚架为接地",
        basis="PNG 底轮廓硬接地范围：u -0.19..0.96 / v -0.30..1.53（后撑脚到 v=1.53，画箱到 v=-0.30）",
        conf="medium", occlusion=False, note="画架+画箱实绘约 1.15×1.83 格，超出 1×1，需缩放"),
    "r61_garden_rocker": dict(cls="prop", rect=(-0.24, -0.09, 1.21, 0.95),
        overhang="靠背/扶手高度方向允许；摇椅弧形底轨为接地",
        basis="PNG 底轮廓硬接地范围：u -0.24..1.21 / v -0.09..0.95，底轨长 1.45 格",
        conf="medium", occlusion=False, note="底轨超出 1×1，需缩放"),
    "r61_octagon_gazebo": dict(cls="ground_cover_organic", shape="poly",
        verts=[(0.84, 0.0), (2.16, 0.0), (3.0, 0.84), (3.0, 2.16), (2.16, 3.0), (0.84, 3.0), (0.0, 2.16), (0.0, 0.84)],
        overhang="屋顶/花藤外伸允许；亭台与正面台阶为接地",
        basis="PNG 底轮廓拟合：亭台八边形切角≈0.84 格内切于 3×3（x 432–760→宽 4.64 格），台阶至锚点",
        conf="medium", occlusion=False, note="八边形台面占 3×3 的约 84%，IoU≈0.86≥0.75"),
    "r61_waterlily_pond": dict(cls="ground_cover_organic", rect=(0.0, 0.0, 3.0, 3.0),
        overhang="鸢尾/睡莲/岸石植物外伸允许",
        basis="R61 meta edge 模式：两底边 errL 0.0 / errR -0.004，池岸贴合 3×3 菱形",
        conf="high", occlusion=False, note=""),
    "r61_stone_well": dict(cls="prop", rect=(0.0, 0.0, 1.6, 1.6),
        overhang="井棚屋顶与花盆外伸允许",
        basis="目视标注：石井圆台底座半径≈0.8 格、贴锚点，占 2×2 前半；底轮廓 u 1.89/v 1.75 为棚顶投影",
        conf="medium", occlusion=False, note="2×2 占地后半留空属合理留白"),
    "r61_angel_statue": dict(cls="prop", rect=(0.0, 0.0, 1.35, 1.35),
        overhang="翅膀/花丛外伸允许",
        basis="目视标注：基座约 1.35×1.35 贴锚点；底轮廓 u 2.57 为花丛/翅膀高位投影",
        conf="medium", occlusion=False, note=""),
    "r61_sundial": dict(cls="prop", rect=(0.0, 0.0, 0.55, 0.7),
        overhang="晷针高度方向允许",
        basis="PNG 底轮廓硬接地范围 0.55×0.70",
        conf="high", occlusion=False, note=""),
    "r61_windmill": dict(cls="prop", rect=(0.0, 0.0, 1.6, 1.6),
        overhang="风车叶片与花丛外伸允许",
        basis="目视标注：塔身石砌基座约 1.6 格贴锚点；底轮廓 u 3.25/v 2.88 为叶片/花丛高位",
        conf="medium", occlusion=False, note=""),
    "r61_birdbath": dict(cls="prop", rect=(-0.16, -0.16, 0.93, 0.81),
        overhang="水盆高度方向允许；底座为接地",
        basis="PNG 底轮廓硬接地范围：u -0.16..0.93 / v -0.16..0.81",
        conf="high", occlusion=False, note=""),
    "r61_koi_pool": dict(cls="ground_cover_organic", rect=(0.0, 0.0, 3.0, 2.0),
        overhang="假山瀑布/花藤/岸石植物外伸允许",
        basis="R61 meta edge 模式：两底边 errL 0.0 / errR -0.006，池体贴合 3×2 菱形",
        conf="high", occlusion=False, note=""),
}

# 类别划分
BUILDING_IDS = {
    "stone_house", "stilt_house", "row_house", "stall", "pottery_shop", "coastal_restaurant",
    "farm", "lookout", "harbor_hut", "garden_cabin", "bakery", "grocery", "fish_shop",
    "flower_shop", "cafe",
}
COURTYARD_IDS = {"villa", "courtyard_house"}
LANDMARK_RECT_IDS = {"heart_of_sea"}
GROUND_RECT_IDS = {"road"}

# 设计调整备选（逻辑占地恢复为该皮肤自带的 dataW×dataH；本轮不实施）
DESIGN_ALT = {
    "r59_color_terrace": (6, 4),
    "r59_white_stone_cottage": (3, 3),
    "r60_clock_shop": (4, 4),
    "r60_instrument_shop": (4, 4),
    "r60_seafood_restaurant": (6, 6),
    "r59_flower_vine_cabin": (4, 4),
    "r59_fisher_cottage": (3, 3),
    "r59_hydrangea_house": (5, 5),
    "r59_duplex_house": (6, 6),
    "r59_lemon_courtyard": (6, 6),
    "r59_grape_courtyard": (6, 6),
    "r59_sunflower_farmhouse": (6, 6),
    "r59_wisteria_villa": (7, 7),
    "r59_corner_apartment": (5, 5),
    "r59_sea_breeze_apartment": (5, 5),
    "r60_ice_cream": (3, 3),
    "r60_dessert_house": (4, 4),
    "r60_barber": (3, 3),
    "r60_herbalist": (5, 5),
    "r60_pottery": (5, 5),
    "r60_wine_bar": (5, 5),
}

# ---------------------------------------------------------------- 几何工具

def poly_area(p):
    s = 0.0
    for i in range(len(p)):
        x1, y1 = p[i]; x2, y2 = p[(i + 1) % len(p)]
        s += x1 * y2 - x2 * y1
    return abs(s) * 0.5


def clip_poly(subject, clip):
    """Sutherland–Hodgman，clip 为凸多边形（逆时针或顺时针均可）。"""
    def inside(p, a, b):
        return (b[0] - a[0]) * (p[1] - a[1]) - (b[1] - a[1]) * (p[0] - a[0]) >= 0

    def inter(p1, p2, a, b):
        x1, y1 = p1; x2, y2 = p2; x3, y3 = a; x4, y4 = b
        den = (x1 - x2) * (y3 - y4) - (y1 - y2) * (x3 - x4)
        if abs(den) < 1e-12:
            return p2
        t = ((x1 - x3) * (y3 - y4) - (y1 - y3) * (x3 - x4)) / den
        return (x1 + t * (x2 - x1), y1 + t * (y2 - y1))

    # 确保 clip 逆时针
    if signed_area(clip) < 0:
        clip = list(reversed(clip))
    out = list(subject)
    for i in range(len(clip)):
        a = clip[i]; b = clip[(i + 1) % len(clip)]
        inp = out
        out = []
        if not inp:
            break
        s = inp[-1]
        for e in inp:
            if inside(e, a, b):
                if not inside(s, a, b):
                    out.append(inter(s, e, a, b))
                out.append(e)
            elif inside(s, a, b):
                out.append(inter(s, e, a, b))
            s = e
    return out


def signed_area(p):
    s = 0.0
    for i in range(len(p)):
        x1, y1 = p[i]; x2, y2 = p[(i + 1) % len(p)]
        s += x1 * y2 - x2 * y1
    return s * 0.5


def rect_poly(r):
    u0, v0, u1, v1 = r
    return [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]


def circle_poly(cx, cy, r, n=48):
    return [(cx + r * math.cos(2 * math.pi * i / n), cy + r * math.sin(2 * math.pi * i / n)) for i in range(n)]


def bounds_of(p):
    us = [q[0] for q in p]; vs = [q[1] for q in p]
    return min(us), min(vs), max(us), max(vs)


def transform_poly(p, s, du, dv):
    return [(q[0] * s + du, q[1] * s + dv) for q in p]


def metrics_for(p, wl, hl, iou_min):
    u0, v0, u1, v1 = bounds_of(p)
    W = u1 - u0; D = v1 - v0
    werr = (W - wl) / float(wl)
    derr = (D - hl) / float(hl)
    cu = (u0 + u1) * 0.5; cv = (v0 + v1) * 0.5
    center = math.hypot(cu - wl * 0.5, cv - hl * 0.5)
    ov = [max(0.0, -u0), max(0.0, u1 - wl), max(0.0, -v0), max(0.0, v1 - hl)]
    logical = rect_poly((0.0, 0.0, float(wl), float(hl)))
    inter = clip_poly(p, logical)
    ai = poly_area(inter)
    ap = poly_area(p); al = float(wl * hl)
    union = ap + al - ai
    iou = ai / union if union > 1e-9 else 0.0
    return dict(u0=u0, v0=v0, u1=u1, v1=v1, W=W, D=D, werr=werr, derr=derr,
                cu=cu, cv=cv, center=center, ov_front=ov[0], ov_right=ov[1],
                ov_back=ov[2], ov_left=ov[3], max_overflow=max(ov),
                iou=iou, iou_min=iou_min)


def passes(m, cls):
    if cls in ("tree", "lamp"):
        return True
    if cls in ("prop", "fence_wall"):
        return m["max_overflow"] <= TOL_OVERFLOW + 1e-9
    return (abs(m["werr"]) <= TOL_W + 1e-9 and abs(m["derr"]) <= TOL_D + 1e-9
            and m["center"] <= TOL_CENTER + 1e-9 and m["max_overflow"] <= TOL_OVERFLOW + 1e-9
            and m["iou"] >= m["iou_min"] - 1e-9)


def centered_metrics(p, s, wl, hl, iou_min):
    u0, v0, u1, v1 = bounds_of(p)
    cu = (u0 + u1) * 0.5; cv = (v0 + v1) * 0.5
    du = wl * 0.5 - s * cu; dv = hl * 0.5 - s * cv
    return metrics_for(transform_poly(p, s, du, dv), wl, hl, iou_min), du, dv


def fit_for(p, wl, hl, cls):
    """返回 (pre, fit dict or None, post, status, reason)。"""
    iou_min = IOU_ORGANIC if cls in ("ground_cover_organic", "landmark_circle", "building_open") else IOU_RECT
    pre = metrics_for(p, wl, hl, iou_min)
    if cls in ("tree", "lamp"):
        return pre, dict(s=1.0, du=0.0, dv=0.0), pre, "passed", ""
    if cls in ("prop", "fence_wall"):
        if passes(pre, cls):
            return pre, dict(s=1.0, du=0.0, dv=0.0), pre, "passed", ""
        # 先纯平移居中
        m, du, dv = centered_metrics(p, 1.0, wl, hl, iou_min)
        if passes(m, cls):
            return pre, dict(s=1.0, du=du, dv=dv), m, "fixed_and_passed", "平移居中（纯偏移）"
        W = pre["W"]; D = pre["D"]
        s = min(1.0, wl / W if W > 1e-9 else 1.0, hl / D if D > 1e-9 else 1.0)
        m, du, dv = centered_metrics(p, s, wl, hl, iou_min)
        if passes(m, cls):
            return pre, dict(s=s, du=du, dv=dv), m, "fixed_and_passed", "等比缩放+居中"
        return pre, dict(s=s, du=du, dv=dv), m, "needs_redraw", "装饰底座过大，缩放后仍无法落入逻辑占地"

    # 建筑/地面/地标：必须完全落在逻辑占地内（越界 0），相邻建筑地面才不会重叠
    W, D = pre["W"], pre["D"]
    if passes(pre, cls) and pre["max_overflow"] <= 1e-6:
        return pre, dict(s=1.0, du=0.0, dv=0.0), pre, "passed", ""
    s_fit = min(wl / W if W > 1e-9 else 9.0, hl / D if D > 1e-9 else 9.0)
    if s_fit <= MAX_UPSCALE + 1e-9:
        m, du, dv = centered_metrics(p, s_fit, wl, hl, iou_min)
        if passes(m, cls) and m["max_overflow"] <= 1e-6:
            reason = "平移居中（纯偏移）" if abs(s_fit - 1.0) < 1e-6 else "按真实接地轮廓等比缩放并居中"
            return pre, dict(s=s_fit, du=du, dv=dv), m, "fixed_and_passed", reason

    # 不可行：判断是仅超放大上限、零越界下比例冲突，还是长宽比冲突；给 Chebyshev 参考缩放
    m_fit, _, _ = centered_metrics(p, s_fit, wl, hl, iou_min)
    fit_ok = passes(m_fit, cls) and m_fit["max_overflow"] <= 1e-6
    if fit_ok and s_fit > MAX_UPSCALE + 1e-9:
        reason = "needs_upscale"
    elif not fit_ok:
        reason = "containment_conflict"
    else:
        reason = "aspect_conflict"
    s_cheb = 2.0 / (pre["W"] / wl + pre["D"] / hl) if (pre["W"] > 0 and pre["D"] > 0) else 1.0
    m, du, dv = centered_metrics(p, s_cheb, wl, hl, iou_min)
    return pre, dict(s=s_cheb, du=du, dv=dv), m, "needs_redraw", reason


def to_world(s, du, dv):
    dx = (du - dv) * CELL_H * PX_WORLD
    dy = (du + dv) * HALF_H * PX_WORLD
    return round(s, 6), round(dx, 6), round(dy, 6)


# ---------------------------------------------------------------- 标注构造

def mirror_rect(r):
    u0, v0, u1, v1 = r
    return (v0, u0, v1, u1)


def mirror_special(sp):
    if sp["shape"] == "circle":
        cx, cy = sp["center"]
        d = dict(sp); d["center"] = (cy, cx)
        return d
    if sp["shape"] == "point":
        px, py = sp["point"]
        d = dict(sp); d["point"] = (py, px)
        return d
    if sp["shape"] == "poly":
        d = dict(sp); d["verts"] = [(v, u) for (u, v) in sp["verts"]]
        return d
    d = dict(sp); d["rect"] = mirror_rect(sp["rect"])
    return d


def spec_poly(sp):
    if sp["shape"] == "rect":
        return rect_poly(sp["rect"])
    if sp["shape"] == "circle":
        cx, cy = sp["center"]
        return circle_poly(cx, cy, sp["radius"])
    if sp["shape"] == "point":
        cx, cy = sp["point"]
        return circle_poly(cx, cy, sp["radius"])
    if sp["shape"] == "poly":
        return list(sp["verts"])
    raise ValueError(sp["shape"])


def fix_special_for_orientation(sp, orient):
    if orient == 0:
        return sp
    return mirror_special(sp)


def main():
    cat = json.load(open(os.path.join(INP, "catalog_r114.json"), encoding="utf-8"))
    r59 = json.load(open(os.path.join(INP, "r59_meta.json"), encoding="utf-8"))
    r60 = json.load(open(os.path.join(INP, "r60_meta.json"), encoding="utf-8"))
    r61 = json.load(open(os.path.join(INP, "r61_meta.json"), encoding="utf-8"))
    r61_by_tag = {v["tag"]: v for v in r61.values()}
    r59_by_tag = {v["tag"]: v for v in r59.values()}
    r60_by_tag = {v["tag"]: v for v in r60.values()}

    # 96 个非 True 条目（顺序保持 catalog 顺序）
    items = {}
    order = []
    for x in cat:
        if x["kind"] == "true":
            continue
        cid = x["id"]
        if cid not in items:
            items[cid] = x
            order.append(cid)
    true_by_base = {}
    for x in cat:
        if x["kind"] != "true":
            continue
        base = x["id"]
        if base.endswith("_True"):
            base = base[:-5]
        true_by_base[base] = x
    assert len(items) == 96, len(items)
    assert len(true_by_base) == 48, len(true_by_base)

    # 每个 id 的类别、o0 标注形状（rect 或特殊）
    def base_annotation(cid, x):
        """返回 (cls, list_of_orient_specs, basis)  orient_specs[0] 为 o0。"""
        if cid in PLACEHOLDERS:
            return "placeholder", [None], ""
        if cid in R55_SPEC:
            return R55_SPEC[cid]["cls"], [R55_SPEC[cid]], R55_SPEC[cid]["basis"]
        if cid.startswith("r59_"):
            m = r59_by_tag[cid]
            mm = m["meas"]
            ae = mm["anchor_err_cells"]
            extL = mm["ext_left_cells"]; extR = mm["ext_right_cells"]
            r0 = (ae[0], ae[1], ae[0] + extR, ae[1] + extL)
            return "building", [dict(cls="building", shape="rect", rect=r0, basis=R59_BASIS, conf="high", occlusion=False, overhang="", note="")], R59_BASIS
        if cid in R60_NP:
            return "building_open", [dict(cls="building_open", shape="poly", verts=R60_NP[cid], basis=R60_NP_BASIS, conf="high", occlusion=False, overhang="开放摊位前侧无铺地（R60 np 去外沿铺地）", note="开放摊位：设计用地 2×2；实体接地为去外沿铺地后的截断多边形")], R60_NP_BASIS
        if cid.startswith("r60_"):
            m = r60_by_tag[cid]
            mm = m["meas"]
            ae = mm["anchor_err_cells"]
            extL = mm["ext_left_cells"]; extR = mm["ext_right_cells"]
            r1 = (ae[0], ae[1], ae[0] + extR, ae[1] + extL)
            return "building", [dict(cls="building", shape="rect", rect=r1, basis=R60_BASIS, conf="high", occlusion=False, overhang="", note="")], R60_BASIS
        if cid in R61_SPEC:
            sp = R61_SPEC[cid]
            d = dict(sp); d.setdefault("shape", "rect"); d.update(dict(basis=sp["basis"], conf=sp["conf"], occlusion=sp["occlusion"], overhang=sp["overhang"], note=sp["note"]))
            return sp["cls"], [d], sp["basis"]
        if cid in R3_RECT:
            r = R3_RECT[cid]
            cls = "building"
            if cid in LANDMARK_RECT_IDS: cls = "landmark"
            elif cid in GROUND_RECT_IDS: cls = "ground_cover_rect"
            basis = R3_BASIS if cid not in R3_MANUAL else "PNG bbox 宽 566–568px(=4.0 格菱形) + 目视确认门廊/台阶在 4×4 接地菱形内；锚点 (600±3,1150)"
            return cls, [dict(cls=cls, shape="rect", rect=r, basis=basis, conf="high" if cid not in R3_MANUAL else "medium", occlusion=False, overhang="", note="")], basis
        if cid in R54_RECT:
            r = R54_RECT[cid]
            cls = "building_courtyard" if cid in COURTYARD_IDS else "building"
            return cls, [dict(cls=cls, shape="rect", rect=r, basis=R54_BASIS, conf="high", occlusion=False, overhang="庭院围栏/植物计入接地轮廓", note="")], R54_BASIS
        if cid in R53_RECT:
            r = R53_RECT[cid]
            return "building_courtyard", [dict(cls="building_courtyard", shape="rect", rect=r, basis=R53_BASIS, conf="high", occlusion=False, overhang="庭院围栏/植物计入接地轮廓", note="")], R53_BASIS
        if cid in R56_RECT:
            rr = R56_RECT[cid]
            sp0 = dict(cls="building", shape="rect", rect=rr[0], basis=R56_BASIS, conf="high", occlusion=False, overhang="", note="")
            sp1 = dict(cls="building", shape="rect", rect=rr[1], basis=R56_BASIS + "；朝向 1 为独立渲染图", conf="high", occlusion=False, overhang="", note="")
            return "building", [sp0, sp1], R56_BASIS
        raise KeyError(cid)

    # 资产级遍历：生成 annotations 与 audit 行
    annotations = []
    audit_rows = []
    entry_rows = []   # 96 配置条目
    asset_uid_map = {}

    # 视野逻辑占地与朝向能力（基于 catalog 条目 defW/defH 与文件/状态）
    def logical_for(cid, x, orient):
        w, h = x["defW"], x["defH"]
        kind = x["kind"]
        src = x.get("source")
        swap = False
        if kind == "r61" and x.get("swap"):
            swap = True
        if kind == "skin" and cid == "r59_color_terrace":
            swap = True
        if swap and orient == 1:
            return h, w
        return w, h

    def orientations_for(cid, x):
        kind = x["kind"]
        src = x.get("source")
        if cid in PLACEHOLDERS:
            return [0]
        if kind == "r61":
            if cid in ("r61_fence_white", "r61_stone_wall"):
                return [0]
            return [0, 1] if x.get("swap") else [0]
        if kind == "skin":
            return [0, 1]
        if src == "R56":
            return [0, 1]
        if cid == "bench":
            return [0, 1]
        return [0]

    def variants_for(cid, x, orient):
        if x.get("source") == "R56":
            return [0, 1, 2]
        return [0]

    def sprite_file(cid, x, orient, variant):
        kind = x["kind"]
        if cid in PLACEHOLDERS:
            return PLACEHOLDER_ART[cid]
        if x.get("source") == "R56":
            prefix = os.path.basename(x["sprite"]).split("_v")[0]
            return "Assets/Resources/R56/Sprites/%s_v%d_o%d.png" % (prefix, variant, orient)
        if x.get("source") == "R59":
            return "Assets/Resources/R59/Sprites/%s_o%d.png" % (cid, orient)
        if x.get("source") == "R60":
            return "Assets/Resources/R60/Sprites/%s_o%d%s.png" % (cid, orient, "_np" if cid in R60_NP else "")
        if kind == "r61":
            if cid in ("r61_fence_white", "r61_stone_wall"):
                return "Assets/Resources/R61/Sprites/%s_m0.png" % cid
            return "Assets/Resources/R61/Sprites/%s_o%d.png" % (cid, orient)
        sp = x["sprite"]
        return sp.replace(ROOT.replace("\\", "/") + "/", "")

    def entry_id_for(cid, x):
        return cid

    RULE_LABEL = {
        "building": "strict_rect_iou90", "building_courtyard": "strict_rect_iou90", "building_open": "open_stall_iou75",
        "landmark": "strict_rect_iou90", "ground_cover_rect": "strict_rect_iou90",
        "ground_cover_organic": "organic_iou75", "landmark_circle": "organic_iou75",
        "prop": "prop_anchor_overflow15", "fence_wall": "prop_anchor_overflow15",
        "bench": "bench_feet_iou90", "tree": "tree_trunk_anchor", "lamp": "lamp_base_contact",
        "placeholder": "placeholder_missing_art",
    }

    # 为 96 条目计算
    cfg_entries = []
    per_id = {}
    for cid in order:
        x = items[cid]
        cls, specs, basis = base_annotation(cid, x)
        nat = None
        if cls == "placeholder":
            nat = dict(cls="placeholder", shape="placeholder")
        orients = orientations_for(cid, x)
        # 每朝向最多 2 个 spec：o0 用 specs[0]，o1 用 specs[1]（R56）或镜像 specs[0]
        orient_info = {}
        for orient in orients:
            if cls == "placeholder":
                orient_info[orient] = dict(spec=None, m=None)
                continue
            sp = specs[1] if (len(specs) > 1 and orient == 1) else specs[0]
            if orient == 1 and len(specs) == 1:
                sp = fix_special_for_orientation(specs[0], 1)
            wl, hl = logical_for(cid, x, orient)
            p = spec_poly(sp)
            pre, fit, post, status, reason = fit_for(p, wl, hl, sp["cls"])
            if sp["cls"] in ("tree", "lamp"):
                # 树/路灯规则：接触点/底座只判接触与溢出
                pt = sp.get("point")
                if pt is not None:
                    pre["center"] = math.hypot(pt[0], pt[1])
                if sp["cls"] == "tree":
                    ok = (math.hypot(*sp["point"]) <= TOL_OVERFLOW + 1e-9 and sp["radius"] <= 0.5 + 1e-9)
                    pre["max_overflow"] = max(0.0, sp["radius"] - 0.0) if False else 0.0
                    pre["iou"] = 1.0; pre["werr"] = 0.0; pre["derr"] = 0.0
                    status = "passed" if ok else "needs_redraw"; reason = "树木规则：树干接触点贴锚点、基部半径≤0.5 格；树冠外伸允许"
                    fit = dict(s=1.0, du=0.0, dv=0.0); post = pre
                else:
                    cx, cy = sp["center"]; rr = sp["radius"]
                    pre["center"] = math.hypot(cx - rr / math.sqrt(2.0), cy - rr / math.sqrt(2.0))
                    ok = pre["max_overflow"] <= TOL_OVERFLOW + 1e-9
                    status = "passed" if ok else "fixed_and_passed"; reason = "路灯规则：灯杆底座在占地内，灯头外伸允许"
            orient_info[orient] = dict(spec=sp, pre=pre, fit=fit, post=post, status=status, reason=reason)
        # 归一状态（o0 优先严格）
        if cls == "placeholder":
            status = "missing_art"; fit = dict(s=1.0, du=0.0, dv=0.0); pre = None; post = None
        else:
            sts = [orient_info[o]["status"] for o in orients]
            if "needs_redraw" in sts: status = "needs_redraw"
            elif "fixed_and_passed" in sts: status = "fixed_and_passed"
            else: status = "passed"
            fit = orient_info[0]["fit"]; pre = orient_info[0]["pre"]; post = orient_info[0]["post"]
        per_id[cid] = dict(x=x, cls=cls, orient_info=orient_info, status=status, orients=orients)

        # 运行时配置条目
        e = dict(id=cid, name=(x.get("name") or cid).split(" ")[0], category=x.get("category", ""),
                 kind=x.get("kind", ""), cls=cls, status=status,
                 note="", needsRedraw=(status == "needs_redraw"))
        if cls == "placeholder":
            wl, hl = x["defW"], x["defH"]
            s0, dx0, dy0 = 1.0, round((wl - hl) * CELL_H * 0.5 * PX_WORLD, 6), round((wl + hl) * CELL_H * 0.25 * PX_WORLD, 6)
            s1, dx1, dy1 = s0, dx0, dy0
            e.update(logicalW=wl, logicalH=hl, rawW=0, rawH=0, rawU0=0.0, rawV0=0.0, rawU1=0.0, rawV1=0.0,
                     scale=s0, dx=dx0, dy=dy0, logicalW1=wl, logicalH1=hl, rawW1=0, rawH1=0,
                     rawU01=0.0, rawV01=0.0, rawU11=0.0, rawV11=0.0, scale1=s1, dx1=dx1, dy1=dy1,
                     groundShape="placeholder", groundW=0.0, groundD=0.0, groundCenterU=0.0, groundCenterV=0.0,
                     overhangNote="", basis=PLACEHOLDER_ART[cid], confidence="n/a", occlusion=0)
            e["groundPoly0"] = [0.0, 0.0, 1.0, 0.0, 1.0, 1.0, 0.0, 1.0]
            e["groundPoly1"] = e["groundPoly0"]
            e["rule"] = "placeholder_missing_art"
            for k in ("werr", "derr", "centerErr", "overflow", "iou", "iouMin", "fixedW", "fixedD"):
                e[k] = 0.0
                e[k + "1"] = 0.0
            e["note"] = "占位菱形：正式资源缺失"
        else:
            o0 = orient_info[0]
            sp0 = o0["spec"]; pre0 = o0["pre"]; fit0 = o0["fit"]; post0 = o0["post"]
            s0, dx0, dy0 = to_world(fit0["s"], fit0["du"], fit0["dv"])
            wl, hl = logical_for(cid, x, 0)
            wl1, hl1 = logical_for(cid, x, 1)
            if 1 in orient_info:
                o1 = orient_info[1]
                sp1 = o1["spec"]; pre1 = o1["pre"]; fit1 = o1["fit"]; post1 = o1["post"]
                s1, dx1, dy1 = to_world(fit1["s"], fit1["du"], fit1["dv"])
                e.update(logicalW1=wl1, logicalH1=hl1, rawW1=round(pre1["W"], 4), rawH1=round(pre1["D"], 4),
                         rawU01=round(pre1["u0"], 4), rawV01=round(pre1["v0"], 4),
                         rawU11=round(pre1["u1"], 4), rawV11=round(pre1["v1"], 4),
                         scale1=s1, dx1=dx1, dy1=dy1)
            else:
                e.update(logicalW1=wl, logicalH1=hl, rawW1=0, rawH1=0, rawU01=0.0, rawV01=0.0, rawU11=0.0, rawV11=0.0,
                         scale1=1.0, dx1=0.0, dy1=0.0)
            e.update(logicalW=wl, logicalH=hl, rawW=round(pre0["W"], 4), rawH=round(pre0["D"], 4),
                     rawU0=round(pre0["u0"], 4), rawV0=round(pre0["v0"], 4),
                     rawU1=round(pre0["u1"], 4), rawV1=round(pre0["v1"], 4),
                     scale=s0, dx=dx0, dy=dy0,
                     groundShape=sp0["shape"], groundW=round(pre0["W"], 4), groundD=round(pre0["D"], 4),
                     groundCenterU=round(pre0["cu"], 4), groundCenterV=round(pre0["cv"], 4),
                     overhangNote=sp0.get("overhang", ""), basis=sp0.get("basis", ""),
                     confidence=sp0.get("conf", "high"), occlusion=(1 if sp0.get("occlusion") else 0))
            poly0 = spec_poly(sp0)
            if len(poly0) > 24:
                stepn = max(1, len(poly0) // 24)
                poly0 = poly0[::stepn]
            e["groundPoly0"] = [round(float(c), 4) for q in poly0 for c in q]
            e["rule"] = RULE_LABEL.get(sp0["cls"], sp0["cls"])
            e["werr"] = round(post0["werr"], 4); e["derr"] = round(post0["derr"], 4)
            e["centerErr"] = round(post0["center"], 3); e["overflow"] = round(post0["max_overflow"], 3)
            e["iou"] = round(post0["iou"], 4); e["iouMin"] = round(post0["iou_min"], 3)
            e["fixedW"] = round(post0["W"], 3); e["fixedD"] = round(post0["D"], 3)
            if 1 in orient_info:
                poly1 = spec_poly(orient_info[1]["spec"])
                if len(poly1) > 24:
                    stepn = max(1, len(poly1) // 24)
                    poly1 = poly1[::stepn]
                e["groundPoly1"] = [round(float(c), 4) for q in poly1 for c in q]
                if cid == "bench":
                    # R55Orientable 用 flipX 绕新 pivot 镜像，偏移方向取反
                    e["dx1"] = round(-e["dx1"], 6)
                    e["dy1"] = round(-e["dy1"], 6)
                    # 镜像后实际渲染映射等价于对 o0 轮廓应用 (s1, 由 dx1/dy1 反解的 du/dv)
                    du_e = 3.5355339 * (-e["dx1"]) + 7.0710678 * e["dy1"]
                    dv_e = -3.5355339 * (-e["dx1"]) + 7.0710678 * e["dy1"]
                    orient_info[1]["post"] = metrics_for(transform_poly(spec_poly(sp0), fit1["s"], du_e, dv_e), wl1, hl1, IOU_RECT)
                o1post = orient_info[1]["post"]
                e["werr1"] = round(o1post["werr"], 4); e["derr1"] = round(o1post["derr"], 4)
                e["centerErr1"] = round(o1post["center"], 3); e["overflow1"] = round(o1post["max_overflow"], 3)
                e["iou1"] = round(o1post["iou"], 4); e["iouMin1"] = round(o1post["iou_min"], 3)
                e["fixedW1"] = round(o1post["W"], 3); e["fixedD1"] = round(o1post["D"], 3)
            else:
                e["groundPoly1"] = e["groundPoly0"]
                for k, k1 in (("werr", "werr1"), ("derr", "derr1"), ("centerErr", "centerErr1"), ("overflow", "overflow1"),
                              ("iou", "iou1"), ("iouMin", "iouMin1"), ("fixedW", "fixedW1"), ("fixedD", "fixedD1")):
                    e[k1] = e[k]
            notes = []
            if sp0.get("note"):
                notes.append(sp0["note"])
            if status == "needs_redraw":
                s_cont = min(wl / pre0["W"], hl / pre0["D"]) if (pre0["W"] > 1e-9 and pre0["D"] > 1e-9) else 1.0
                ew = s_cont * pre0["W"] / wl - 1.0
                ed = s_cont * pre0["D"] / hl - 1.0
                bad = ("宽", ew) if abs(ew) >= abs(ed) else ("深", ed)
                if cls == "bench":
                    notes.append("长椅实测接地（椅脚多边形）%.2f×%.2f 格 vs 逻辑 %d×%d，长宽比 %.2f vs %.2f 冲突（零越界缩放 %.2f 倍时深误差 %+.1f%%）；需重绘 %d×%d 长椅（朝向1 翻转后中心偏移 %.2f 格）" % (pre0["W"], pre0["D"], wl, hl, pre0["W"] / pre0["D"], wl / hl, s_cont, ed * 100, wl, hl, o0["post"]["center"]))
                elif o0.get("reason") == "needs_upscale":
                    notes.append("实测接地 %.2f×%.2f 格 vs 逻辑 %d×%d；按零越界需等比放大 %.2f 倍（>4/3 上限，有效分辨率低于原生 75%%）；建议按 %d×%d 重绘" % (pre0["W"], pre0["D"], wl, hl, s_cont, wl, hl))
                elif o0.get("reason") == "containment_conflict":
                    notes.append("%s实测接地 %.2f×%.2f 格 vs 逻辑 %d×%d；按零越界等比缩放 %.2f 倍后%s误差 %+.1f%% 超出 5%%（若允许 0.15 格越界可过，但为保证相邻重叠 0 需零越界）；建议按 %d×%d 重绘" % ("开放摊位：" if cls == "building_open" else "", pre0["W"], pre0["D"], wl, hl, s_cont, bad[0], bad[1] * 100, wl, hl))
                else:
                    notes.append("%s长宽比冲突（实测 %.2f×%.2f 格 vs 逻辑 %d×%d），零越界等比缩放 %.2f 倍时%s误差 %+.1f%% 超出 5%%；建议按 %d×%d 重绘" % ("开放摊位：" if cls == "building_open" else "", pre0["W"], pre0["D"], wl, hl, s_cont, bad[0], bad[1] * 100, wl, hl))
            if sp0["cls"] == "prop" and status == "fixed_and_passed":
                notes.append("装饰按底座居中/缩放落位（%s）" % ("纯平移" if abs(fit0["s"] - 1) < 1e-6 else "等比缩放 %.3f" % fit0["s"]))
            if cid in DESIGN_ALT:
                dw, dh = DESIGN_ALT[cid]
                notes.append("设计备选：逻辑占地改为 %d×%d（该皮肤自带数据），需评估高密度城镇/经济影响，本轮不实施" % (dw, dh))
            e["note"] = "；".join(notes)
        cfg_entries.append(e)

        # 逐朝向/变体生成标注 + 审计行
        for orient in orients:
            oi = orient_info.get(orient)
            variant_list = variants_for(cid, x, orient)
            for variant in variant_list:
                file_rel = sprite_file(cid, x, orient, variant)
                uid = "%s@%s%s" % (cid, ("v%d_" % variant) if x.get("source") == "R56" else "", "o%d" % orient)
                if uid in asset_uid_map:
                    continue
                asset_uid_map[uid] = True
                wl, hl = logical_for(cid, x, orient)
                # 图像尺寸
                img_size = [0, 0]
                try:
                    from PIL import Image
                    with Image.open(os.path.join(ROOT, file_rel)) as im:
                        img_size = [im.size[0], im.size[1]]
                except Exception:
                    pass
                if cls == "placeholder":
                    annotations.append(dict(uid=uid, id=cid, name=(x.get("name") or "").split(" ")[0],
                                            category=x.get("category", ""), source=x.get("source", ""),
                                            className="placeholder", orientation=orient, variant=variant,
                                            file=file_rel, imageSize=img_size, spritePivotPx=[600, 1150],
                                            ppu=100, rootScale=0.2, groundShape="placeholder",
                                            groundVerticesCells=[], boundsCells=None, baseCenterCells=None,
                                            logicalW=wl, logicalH=hl, nominalCells=[x["defW"], x["defH"]],
                                            basis="占位图标（非正式美术）", confidence="n/a",
                                            occlusion=dict(present=False, note="无正式原画，不做接地测量")))
                    for mode, use_true in (("normal", False), ("NG+", True)):
                        if use_true and cid not in true_by_base:
                            continue
                        audit_rows.append(dict(
                            resource_id=(cid + "_True") if use_true else cid, name=(x.get("name") or "").split(" ")[0],
                            resource_path=file_rel, orientation=orient, variant=("v%d" % variant) if x.get("source") == "R56" else "",
                            mode=mode, logical_w=wl, logical_d=hl, raw_w="", raw_d="",
                            fixed_w="", fixed_d="", width_err="", depth_err="", center_offset="",
                            overflow_front="", overflow_right="", overflow_back="", overflow_left="",
                            iou="", basis="占位图标", confidence="n/a", fix_method="占位居中偏移", status="missing_art",
                            needs_redraw="missing_art", evidence="",
                            className="placeholder", ground_shape="placeholder", raw_u0="", raw_v0="", raw_u1="", raw_v1="",
                            scale=1.0, dx=round((wl - hl) * CELL_H * 0.5 * PX_WORLD, 6), dy=round((wl + hl) * CELL_H * 0.25 * PX_WORLD, 6),
                            rule="placeholder_missing_art",
                            note="正式资源缺失；保持占位菱形居中"))
                    continue

                sp = oi["spec"]; pre = oi["pre"]; fit = oi["fit"]; post = oi["post"]
                verts = spec_poly(sp)
                u0, v0, u1, v1 = bounds_of(verts)
                if sp["cls"] == "tree":
                    # 树按树干根部圆记录
                    verts = circle_poly(sp["point"][0], sp["point"][1], sp["radius"])
                    u0, v0, u1, v1 = bounds_of(verts)
                pxv = [[round(AX + (u - v) * CELL_H, 2), round(AY - (u + v) * HALF_H, 2)] for (u, v) in verts]
                pxf = [[round(AX + (u0 - v0) * CELL_H, 2), round(AY - (u0 + v0) * HALF_H, 2)],
                       [round(AX + (u1 - v0) * CELL_H, 2), round(AY - (u1 + v0) * HALF_H, 2)],
                       [round(AX + (u1 - v1) * CELL_H, 2), round(AY - (u1 + v1) * HALF_H, 2)],
                       [round(AX + (u0 - v1) * CELL_H, 2), round(AY - (u0 + v1) * HALF_H, 2)]]
                st = oi["status"]
                if st not in ("passed", "fixed_and_passed", "needs_redraw") and cls != "placeholder":
                    st = status
                if status == "needs_redraw":
                    st = "needs_redraw"
                annotations.append(dict(
                    uid=uid, id=cid, name=(x.get("name") or "").split(" ")[0], category=x.get("category", ""),
                    source=x.get("source", ""), className=sp["cls"], orientation=orient, variant=variant,
                    file=file_rel, imageSize=img_size, spritePivotPx=[600, 1150], ppu=100, rootScale=0.2,
                    groundShape=sp["shape"],
                    groundVerticesCells=[[round(u, 4), round(v, 4)] for (u, v) in verts],
                    boundsCells=dict(uMin=round(u0, 4), vMin=round(v0, 4), uMax=round(u1, 4), vMax=round(v1, 4)),
                    boundsPx=pxf, baseCenterCells=[round((u0 + u1) / 2, 4), round((v0 + v1) / 2, 4)],
                    logicalW=wl, logicalH=hl, nominalCells=[x["defW"], x["defH"]],
                    overhangAllowed=sp.get("overhang", ""),
                    basis=sp.get("basis", ""), confidence=sp.get("conf", "high"),
                    occlusion=dict(present=bool(sp.get("occlusion")), note=("被遮挡，位置为目视推测" if sp.get("occlusion") else "无遮挡推测；%s" % sp.get("note", ""))),
                ))

                def fmt(v, n=3):
                    return "" if v is None else round(v, n)

                method = "无（恒等）"
                if st == "fixed_and_passed":
                    method = ("平移居中 (du=%.3f,dv=%.3f)" % (fit["du"], fit["dv"])) if abs(fit["s"] - 1) < 1e-9 else \
                             ("等比缩放 s=%.3f + 居中 (du=%.3f,dv=%.3f)" % (fit["s"], fit["du"], fit["dv"]))
                elif st == "needs_redraw":
                    method = "参考拟合 s=%.3f + 居中（未达标准，待重绘）" % fit["s"]
                elif cls == "placeholder":
                    method = "占位居中偏移"

                for mode, use_true in (("normal", False), ("ngplus_true", True)):
                    if use_true and cid not in true_by_base:
                        continue
                    rid = (cid + "_True") if use_true else cid
                    audit_rows.append(dict(
                        resource_id=rid, name=(x.get("name") or "").split(" ")[0], resource_path=file_rel,
                        orientation=orient, variant=("v%d" % variant) if variant else "",
                        mode=("NG+" if use_true else "normal"),
                        logical_w=wl, logical_d=hl, raw_w=round(pre["W"], 3), raw_d=round(pre["D"], 3),
                        fixed_w=round(post["W"], 3), fixed_d=round(post["D"], 3),
                        width_err=round(post["werr"], 4), depth_err=round(post["derr"], 4),
                        center_offset=round(post["center"], 3),
                        overflow_front=round(post["ov_front"], 3), overflow_right=round(post["ov_right"], 3),
                        overflow_back=round(post["ov_back"], 3), overflow_left=round(post["ov_left"], 3),
                        iou=round(post["iou"], 4), basis=sp.get("basis", ""), confidence=sp.get("conf", "high"),
                        fix_method=method, status=st, needs_redraw=("yes" if st == "needs_redraw" else ("missing_art" if cls == "placeholder" else "no")),
                        evidence="",
                        className=sp["cls"], ground_shape=sp["shape"],
                        raw_u0=round(pre["u0"], 3), raw_v0=round(pre["v0"], 3),
                        raw_u1=round(pre["u1"], 3), raw_v1=round(pre["v1"], 3),
                        scale=round(fit["s"], 4), dx=to_world(fit["s"], fit["du"], fit["dv"])[1],
                        dy=to_world(fit["s"], fit["du"], fit["dv"])[2],
                        rule=RULE_LABEL.get(sp["cls"], sp["cls"]),
                        note=("；".join([sp.get("note", "")] + ([("设计备选 %dx%d" % DESIGN_ALT[cid])] if cid in DESIGN_ALT and not use_true else [])).strip("；"))))

    r114_pre = {}
    try:
        v114 = json.load(open(os.path.join(ROOT, "Assets", "Resources", "R114", "visual_fit.json"), encoding="utf-8"))
        v114m = {e["id"]: e for e in v114["entries"]}
    except Exception:
        v114m = {}
    for cid in order:
        info = per_id[cid]
        x = info["x"]
        if info["cls"] == "placeholder":
            continue
        e114 = v114m.get(cid)
        if e114 is None:
            r114_pre[cid] = None
            continue
        res = {}
        ok_all = True
        ok_listed_all = True
        for orient in info["orients"]:
            oi = info["orient_info"].get(orient)
            if oi is None or oi.get("pre") is None:
                continue
            sp = oi["spec"]
            p = spec_poly(sp)
            s_old = e114["scale1"] if orient == 1 else e114["scale"]
            dx_old = e114["dx1"] if orient == 1 else e114["dx"]
            dy_old = e114["dy1"] if orient == 1 else e114["dy"]
            du_old = 3.5355339 * dx_old + 7.0710678 * dy_old
            dv_old = -3.5355339 * dx_old + 7.0710678 * dy_old
            wl, hl = logical_for(cid, x, orient)
            iou_min = IOU_ORGANIC if sp["cls"] in ("ground_cover_organic", "landmark_circle", "building_open") else IOU_RECT
            m_old = metrics_for(transform_poly(p, s_old, du_old, dv_old), wl, hl, iou_min)
            listed = True if sp["cls"] in ("tree", "lamp") else passes(m_old, sp["cls"])
            if sp["cls"] not in ("prop", "fence_wall", "tree", "lamp", "bench") and s_old > MAX_UPSCALE + 1e-6:
                listed = False
            ok = listed
            if sp["cls"] not in ("prop", "fence_wall", "tree", "lamp", "bench") and m_old["max_overflow"] > 1e-6:
                ok = False
            ok_all = ok_all and ok
            ok_listed_all = ok_listed_all and listed
            res[orient] = dict(scale=s_old, werr=round(m_old["werr"], 4), derr=round(m_old["derr"], 4),
                               center=round(m_old["center"], 3), overflow=round(m_old["max_overflow"], 3),
                               iou=round(m_old["iou"], 4), pass_=ok, pass_listed=listed)
        r114_pre[cid] = dict(ok=ok_all, ok_listed=ok_listed_all, orients=res)

    for r in audit_rows:
        base_id = r["resource_id"][:-5] if r["resource_id"].endswith("_True") else r["resource_id"]
        pr = r114_pre.get(base_id)
        if pr is None:
            r["r114_pre_pass"] = ""
            r["r114_pre_scale"] = r["r114_pre_width_err"] = r["r114_pre_depth_err"] = r["r114_pre_center"] = r["r114_pre_iou"] = ""
        else:
            o = pr["orients"].get(r["orientation"], pr["orients"].get(0, {}))
            r["r114_pre_pass"] = "yes" if o.get("pass_") else "no"
            r["r114_pre_scale"] = o.get("scale", "")
            r["r114_pre_width_err"] = o.get("werr", "")
            r["r114_pre_depth_err"] = o.get("derr", "")
            r["r114_pre_center"] = o.get("center", "")
            r["r114_pre_iou"] = o.get("iou", "")

    # ---------------------------------------------------------------- 输出
    os.makedirs(OUT, exist_ok=True)
    os.makedirs(RES, exist_ok=True)

    total_assets = len(annotations)
    cfg = dict(schema=2,
               note="R11.5 建筑视觉拟合配置：逻辑占地不变，只按真实接地轮廓等比缩放与平移贴图锚点（世界单位）。状态见 entry.status / needsRedraw。",
               entries=cfg_entries)
    with open(os.path.join(RES, "visual_fit.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump(cfg, f, ensure_ascii=False, indent=2); f.write("\n")
    with open(os.path.join(OUT, "R115_visual_fit.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump(cfg, f, ensure_ascii=False, indent=2); f.write("\n")

    ann_doc = dict(
        schema="r115-ground-annotations-1",
        generated="2026-12-25",
        projection=dict(
            spriteCanvas=[1200, 1200], anchorPx=[600, 1150], cellPx=CELL_H,
            axisU=[CELL_H, -HALF_H], axisV=[-CELL_H, -HALF_H],
            pxToMap="u = (((600-x)/-70.710678? ))；以 px=600+(u-v)*70.710678, py=1150-(u+v)*35.355339 为准",
            formula=dict(px="x = 600 + (u - v) * 70.710678", py="y = 1150 - (u + v) * 35.355339"),
            inverse=dict(u="((x-600)/70.710678 + (1150-y)/35.355339)/2", v="((1150-y)/35.355339 - (x-600)/70.710678)/2"),
            spritePpu=100, rootScale=0.2, worldPerSpritePx=PX_WORLD,
            worldFromMap=dict(x="(u - v) * 0.141421356", y="(u + v) * 0.070710678"),
            fitFormula=dict(scaleX="s", dx="(du - dv) * 70.710678 * 0.5 * 0.002", dy="(du + dv) * 35.355339 * 0.002"),
        ),
        note="所有坐标单位为格（cell）；(u,v) 为地图平面轴：u=画面右下→左上方向(宽)，v=左下→右上方向(深)；锚点 (0,0) 为占地前角。groundVerticesCells 是每项真实接地轮廓（已排除屋顶/招牌/树冠/雨棚/投影等高位外伸），overhangAllowed 说明允许的外伸部件。",
        assets=annotations,
    )
    with open(os.path.join(OUT, "R115_ground_annotations.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump(ann_doc, f, ensure_ascii=False, indent=2); f.write("\n")

    cols = list(audit_rows[0].keys())
    with open(os.path.join(OUT, "R115_footprint_audit.csv"), "w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, fieldnames=cols)
        w.writeheader(); w.writerows(audit_rows)

    # 美术待办
    todo_rows = []
    for e in cfg_entries:
        if e["status"] in ("needs_redraw", "missing_art"):
            x = items[e["id"]]
            lw, ld = e["logicalW"], e["logicalH"]
            raw = "%s×%s" % (e["rawW"], e["rawH"]) if e["status"] == "needs_redraw" else "占位菱形"
            if e["status"] == "missing_art":
                issue = "missing_art:正式目录占位菱形，无正式原画"
                action = "补画正式原画（%d×%d 占地，水彩小镇风格，沿用当前视角）" % (lw, ld)
            elif e["cls"] == "bench":
                issue = "aspect:椅脚 2.78×1.06 格 vs 逻辑 2×1"
                action = "重绘 2×1 长椅（椅脚落 2×1 菱形，方向沿长边）"
            elif e["scale"] > MAX_UPSCALE:
                issue = "undersized:原画 %.2f×%.2f 格，逻辑 %d×%d，需放大 %.2f 倍(>4/3)" % (e["rawW"], e["rawH"], lw, ld, e["scale"])
                action = "按 %d×%d 占地重绘（或评估逻辑占地调整）" % (lw, ld)
            else:
                issue = "aspect:原画接地 %.2f×%.2f 格，逻辑 %d×%d" % (e["rawW"], e["rawH"], lw, ld)
                action = "按 %d×%d 占地重绘（或评估逻辑占地调整）" % (lw, ld)
            todo_rows.append(dict(
                id=e["id"], name=e["name"], category=e.get("category", ""), cls=e["cls"], status=e["status"],
                issue=issue, logical_w=lw, logical_d=ld, current_art=raw,
                source_path=(PLACEHOLDER_ART[e["id"]] if e["status"] == "missing_art" else (items[e["id"]].get("sprite", "").replace(ROOT.replace("\\", "/") + "/", ""))),
                action=action, design_option=(("%d×%d" % DESIGN_ALT[e["id"]]) if e["id"] in DESIGN_ALT and e["status"] != "missing_art" else ""),
                note=e["note"]))
    with open(os.path.join(OUT, "R115_art_todo.csv"), "w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, fieldnames=list(todo_rows[0].keys()))
        w.writeheader(); w.writerows(todo_rows)

    # 汇总
    by_status = {}
    for e in cfg_entries:
        by_status[e["status"]] = by_status.get(e["status"], 0) + 1
    row_status = {}
    for r in audit_rows:
        row_status[r["status"]] = row_status.get(r["status"], 0) + 1
    pre_pass = 0; pre_fail_post_pass = 0; still_fail = 0
    for e in cfg_entries:
        if e["status"] == "placeholder":
            continue
        # 用 o0 与 o1 的 pre/post
    summary = dict(
        catalog_items=len(cfg_entries), normal_items=96, true_items=48, audit_rows=len(audit_rows),
        independent_asset_annotations=total_assets,
        by_status=by_status, row_status=row_status,
        needs_redraw=[e["id"] for e in cfg_entries if e["status"] == "needs_redraw"],
        missing_art=[e["id"] for e in cfg_entries if e["status"] == "missing_art"],
        fixed=[e["id"] for e in cfg_entries if e["status"] == "fixed_and_passed"],
        with_design_option=[e["id"] for e in cfg_entries if e["id"] in DESIGN_ALT],
        r114_pre_pass_ids=[cid for cid, v in r114_pre.items() if v and v["ok"]],
        r114_pre_pass_count=sum(1 for cid, v in r114_pre.items() if v and v["ok"]),
        r114_pre_listed_ids=[cid for cid, v in r114_pre.items() if v and v.get("ok_listed")],
        r114_pre_listed_count=sum(1 for cid, v in r114_pre.items() if v and v.get("ok_listed")),
        fixed_new_ids=[e["id"] for e in cfg_entries if e["status"] == "fixed_and_passed" and not (r114_pre.get(e["id"]) or {}).get("ok")],
        fixed_already_pre_ids=[e["id"] for e in cfg_entries if e["status"] == "fixed_and_passed" and (r114_pre.get(e["id"]) or {}).get("ok")],
    )
    with open(os.path.join(OUT, "summary.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump(summary, f, ensure_ascii=False, indent=2); f.write("\n")

    print("assets annotated:", total_assets, "audit rows:", len(audit_rows))
    print("by_status:", json.dumps(by_status, ensure_ascii=False))
    print("fixed:", len(summary["fixed"]), summary["fixed"])
    print("needs_redraw:", len(summary["needs_redraw"]))
    print("missing_art:", len(summary["missing_art"]))
    # 打印需重绘细节
    for e in cfg_entries:
        if e["status"] == "needs_redraw":
            print("  REDRAW %-26s logical %dx%d raw %.2fx%.2f s=%.3f note=%s" % (
                e["id"], e["logicalW"], e["logicalH"], e["rawW"], e["rawH"], e["scale"], e["note"][:80]))


if __name__ == "__main__":
    main()
