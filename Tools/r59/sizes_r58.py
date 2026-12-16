# -*- coding: utf-8 -*-
"""R58 图鉴尺寸（含旧布局用到的全部 R54–R57 条目与 8 种新树）。"""

R58_TREES = {
    "r58_tree_round_2x2": (2, 2),      # 01 圆冠阔叶树
    "r58_tree_lemon_2x2": (2, 2),      # 02 柠檬树
    "r58_tree_jacaranda_2x2": (2, 2),  # 03 蓝花楹
    "r58_tree_cypress_1x1": (1, 1),    # 04 意大利柏树
    "r58_tree_palm_2x2": (2, 2),       # 05 海滨棕榈
    "r58_tree_pink_2x2": (2, 2),       # 06 粉花乔木
    "r58_tree_oak_3x3": (3, 3),        # 07 遮阴橡树
    "r58_tree_maple_1x1": (1, 1),      # 08 庭院红枫
}
OLD_PINE = "r55_tree_pine_2x2"

SIZES = {
    "Road_01": (2, 2),
    "r54_blue_house_6x6": (6, 6), "r54_green_house_6x6": (6, 6),
    "r54_garden_house_8x8": (8, 8), "r54_bakery_6x6": (6, 6),
    "r53_warp04_6x6": (6, 6), "r53_warp04_8x8": (8, 8),
    "r54_tree_small_1x1": (1, 1), "r54_tree_medium_2x2": (2, 2), "r54_tree_large_3x3": (3, 3),
    "r56_flower_shop": (5, 5), "r56_cafe": (4, 4), "r56_fish_shop": (4, 4),
    "r56_fruit_shop": (4, 4), "r56_grocery": (4, 4), "r56_bookstore": (4, 4),
    "Decoration_02": (8, 8), "r55_boardwalk_2x2": (2, 2),
    "r55_flowerbed_hydrangea_2x2": (2, 2), "r55_flowerbed_tulip_2x2": (2, 2), "r55_flowerbed_daisy_2x2": (2, 2),
    "r55_bush_a_1x1": (1, 1), "r55_bush_b_1x1": (1, 1), "r55_bush_c_1x1": (1, 1),
    "r55_bench_2x1": (2, 1), "r55_lamp_1x1": (1, 1),
    OLD_PINE: (2, 2), "r55_tree_orange_2x2": (2, 2),
    "r55_tree_broadleaf_2x2": (2, 2), "r55_tree_broadleaf_large_3x3": (3, 3),
    "r57_hedge_x_4x1": (4, 1), "r57_hedge_y_1x4": (1, 4),
    "r57_hedge_corner_2x2": (2, 2), "r57_planter_1x1": (1, 1),
    "r57r2_flower_shop": (5, 5), "r57r2_fish_shop": (4, 4),
    "r57r2_cafe": (4, 4), "r57r2_blue_house_6x6": (6, 6),
}
SIZES.update(R58_TREES)

# 旧 ID 兼容：读取时 r55_tree_pine_2x2 按圆冠阔叶树显示（2x2，原位置）
COMPAT_ID = {OLD_PINE: "r58_tree_round_2x2"}


def effective_name(name):
    return COMPAT_ID.get(name, name)


def size_of(name):
    if name in SIZES:
        return SIZES[name]
    alt = COMPAT_ID.get(name)
    if alt and alt in SIZES:
        return SIZES[alt]
    raise KeyError(name)
