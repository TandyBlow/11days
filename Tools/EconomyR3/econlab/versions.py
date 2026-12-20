"""实验版本：原版与两套参数调整方案。"""

VERSIONS = {
    "baseline": {
        "label": "原版设计",
        "hypothesis": "Design_v1 原始数值作为基线，不做任何修改。",
        "overrides": None,
    },
    "plan_a": {
        "label": "方案A：高阶建筑回本 + 二周目",
        "hypothesis": ("原版高阶住宅解锁晚、回本时间超过剩余天数，且二周目造价×1.25 "
                       "使增长复利塌缩（中位收入仅约一周目 0.55）。下调中高阶住宅造价并小幅提高收入，"
                       "二周目造价倍率 1.25→1.15，检验高阶建筑使用率/收益与两周目差距是否收敛。"),
        "overrides": {
            "rules": {"ng_mult": 1.15},
            "buildings": {
                "stone_house": {"cost": 360, "income": 72.0},
                "courtyard_house": {"cost": 700, "income": 140.0},
                "row_house": {"cost": 900, "income": 160.0},
                "villa": {"cost": 1400, "income": 280.0},
                "apartment": {"cost": 1900, "income": 330.0},
            },
        },
        "reasons": {
            "rules.ng_mult": "二周目造价倍率 1.25→1.15：原版二周目中位收入仅一周目约 0.54–0.56，复利下差距过大；降低倍率收敛差距，代价是二周目紧张感下降。",
            "buildings.stone_house.cost": "石砌民居 420→360：缺粮减收在主流策略中几乎不触发，其价值仅剩性价比，原版被渔屋压制。",
            "buildings.stone_house.income": "石砌民居收入 68→72：回本由 6.2 分降至 5.0 分，给第 2 日中期住宅留出定位。",
            "buildings.courtyard_house.cost": "庭院住宅 850→700：第 4 日解锁，原版回本 6.4 分偏慢，景观加成难以回本。",
            "buildings.courtyard_house.income": "庭院住宅收入 132→140：调整后回本约 5.0 分。",
            "buildings.row_house.cost": "联排住宅 1100→900：第 5 日解锁，原版回本 7.3 分超过剩余 8 分钟的大部分。",
            "buildings.row_house.income": "联排住宅收入 150→160：调整后回本约 5.6 分。",
            "buildings.villa.cost": "海滨别墅 1800→1400：第 6 日解锁，原版回本 6.9 分（需靠海/景观才可用）。",
            "buildings.villa.income": "海滨别墅收入 260→280：调整后回本约 5.0 分，靠海 4.2 分。",
            "buildings.apartment.cost": "岛屿公寓 2600→1900：第 7 日解锁还需诊所+集市 1800 金支援，原版回本 13.6 分超过剩余 6 分钟。",
            "buildings.apartment.income": "岛屿公寓收入 280→330：调整后本体回本约 5.8 分，支援成本仍使其成为高投入选项。",
        },
    },
    "plan_b": {
        "label": "方案B：沿海降温 + 景观/作物多样性",
        "hypothesis": ("沿海加成叠加使沿海策略收入中位 12,824、人口 243，均居首（均衡 12,048/201）；"
                       "景观投入回报不足（景观策略收入 −9%）；胡萝卜每分钟 8 件被小麦 12 件压制，"
                       "南瓜 16 件过高导致后期作物单一。下调沿海收益、提高景观边际收益、"
                       "重排作物每分钟产量梯度，检验策略差距与建筑使用是否更均衡。"),
        "overrides": {
            "crops": {"carrot": {"yield": 3.0}, "pumpkin": {"yield": 22.0}},
            "buildings": {
                "harbor_hut": {"coast_income": 0.25},
                "stilt_house": {"coast_pop": 3},
                "villa": {"coast_income": 0.15},
                "coastal_restaurant": {"rest_coast_price": 0.18},
                "big_tree": {"adj_res_income": 0.06, "cost": 40},
                "bench": {"bench_demand_bonus": 0.08},
                "lamp": {"lamp_night_sales": 0.15},
                "flowerbed": {"adj_shop_price": 0.08},
                "cafe": {"cafe_scenery_bonus": 0.05, "cafe_scenery_cap": 0.5},
            },
        },
        "reasons": {
            "crops.carrot.yield": "胡萝卜每 15 秒 2→3 件（每分钟 8→12 件）：原版被小麦 12 件/分全面压制。",
            "crops.pumpkin.yield": "南瓜每 90 秒 24→22 件（每分钟 16→14.67 件）：后期无脑单一作物，回收一部分产量梯度。",
            "buildings.harbor_hut.coast_income": "海滨渔屋靠海 +40%→+25%：沿海策略收入/人口双第一的最主要来源，下调后靠海仍 +25%。",
            "buildings.stilt_house.coast_pop": "高脚屋靠海人口 +4→+3：削弱沿海人口叠加。",
            "buildings.villa.coast_income": "海滨别墅靠海 +20%→+15%：降低沿海叠加。",
            "buildings.coastal_restaurant.rest_coast_price": "海滨餐厅靠海售价 +25%→+18%：基准 704/分，靠海+景观可达 1144/分，过高。",
            "buildings.big_tree.adj_res_income": "大树相邻住宅 +3%→+6%：景观策略收入中位 −9%，需提高边际回报。",
            "buildings.big_tree.cost": "大树造价 50→40：降低景观铺开的门槛。",
            "buildings.bench.bench_demand_bonus": "长椅购物需求 +5%→+8%：给需求类景观更明确回报。",
            "buildings.lamp.lamp_night_sales": "路灯夜间销量 +10%→+15%：夜间 40 秒的景观回报偏弱。",
            "buildings.flowerbed.adj_shop_price": "花坛相邻咖啡/花店售价 +5%→+8%：同属景观回报补强。",
            "buildings.cafe.cafe_scenery_bonus": "咖啡馆每点景观 +4%→+5%：配合景观策略形成组合。",
            "buildings.cafe.cafe_scenery_cap": "咖啡馆景观上限 40%→50%：允许景观专门化路线达到更高上限。",
        },
    },
    "r2_a": {
        "label": "R2-A：景观休闲回补 + 中阶住宅 + 海洋之心第7日",
        "hypothesis": ("策略差距主要来自休闲/景观玩家收入偏低与高阶住宅少人使用："
                       "提高花园小屋与景观回报、小幅下调中高阶住宅造价，并把海洋之心解锁提前到第7日，"
                       "保留沿海强度不变；检验景观/休闲路线是否接近均衡、刻意攒钱完成率是否进入 70–90%。"),
        "overrides": {
            "rules": {
                "ng_mult": 1.15,
                "scenery_diversity_bonus": 0.05,
                "scenery_diversity_cap": 0.30,
                "scenery_diversity_range": 10.0,
            },
            "buildings": {
                "garden_cabin": {"cost": 250, "income": 56.0},
                "stone_house": {"cost": 380, "income": 74.0},
                "courtyard_house": {"cost": 760, "income": 140.0},
                "row_house": {"cost": 950, "income": 160.0},
                "villa": {"cost": 1550, "income": 280.0},
                "apartment": {"cost": 2100, "income": 320.0},
                "big_tree": {"cost": 40, "adj_res_income": 0.05},
                "flowerbed": {"cost": 70, "adj_shop_price": 0.08},
                "bench": {"cost": 80, "bench_demand_bonus": 0.10},
                "lamp": {"cost": 100, "lamp_night_sales": 0.20},
                "cafe": {"cafe_scenery_bonus": 0.05, "cafe_scenery_cap": 0.5},
                "heart_of_sea": {"day": 7},
            },
        },
        "reasons": {
            "rules.ng_mult": "二周目造价倍率 1.25→1.15：降低复利门槛，真建筑仍为可选。",
            "rules.scenery_diversity_bonus": "景观多样性奖励 0→0.05，上限 0.30，范围 10 格：D 实验该档使景观策略 +8.9%、拟人景观 +12.4%。",
            "buildings.garden_cabin.cost": "花园小屋 280→250，收入 42→56：回本 6.7→4.5 分；筛选使 h_casual +28%。",
            "buildings.stone_house.cost": "石砌民居 420→380，收入 68→74：回本 5.1 分。",
            "buildings.courtyard_house.cost": "庭院住宅 850→760，收入 132→140：配合景观加成缩短回本。",
            "buildings.row_house.cost": "联排住宅 1100→950，收入 150→160：第 5 日解锁后回本约 5.9 分。",
            "buildings.villa.cost": "海滨别墅 1800→1550，收入 260→280：靠海/景观下才具竞争力。",
            "buildings.apartment.cost": "岛屿公寓 2600→2100，收入 280→320：降低本体门槛，支援成本仍在。",
            "buildings.big_tree.cost": "大树 50→40，相邻住宅收入 +3%→+5%：降低景观铺开门槛并提高回报。",
            "buildings.flowerbed.cost": "花坛 80→70，相邻商铺售价 +5%→+8%：基线触发极少（4/5 对局）。",
            "buildings.bench.cost": "长椅 100→80，购物需求 +5%→+10%：需求类景观回报更明确。",
            "buildings.lamp.cost": "路灯 120→100，夜间销售 +10%→+20%：夜间 40 秒回报偏弱。",
            "buildings.cafe.cafe_scenery_bonus": "咖啡馆每点景观 +4%→+5%，上限 40%→50%：配合景观专门化。",
            "buildings.heart_of_sea.day": "海洋之心解锁日 8→7，价格 6000 不变：F 实验第 7 日完成率约 73%，落入刻意攒钱 70–90%。",
        },
    },
    "r2_b": {
        "label": "R2-B：沿海降温 + 作物/景观多样性 + 海洋之心降价",
        "hypothesis": ("沿海路线收入中位约 20,209（均衡 15,679），来源主要是海滨渔屋靠海 +40%；"
                       "同时胡萝卜/南瓜产量梯度压制其他作物。下调沿海叠加与重排两种作物，"
                       "给花园小屋小幅补强与景观多样性，并把海洋之心降到 4400 检验普通 NG 玩家完成率。"),
        "overrides": {
            "rules": {
                "ng_mult": 1.20,
                "scenery_diversity_bonus": 0.04,
                "scenery_diversity_cap": 0.24,
                "scenery_diversity_range": 8.0,
                "scenery_curve": [1.0, 0.75, 0.45, 0.2],
            },
            "crops": {
                "carrot": {"yield": 3.0},
                "pumpkin": {"yield": 22.0},
            },
            "buildings": {
                "harbor_hut": {"coast_income": 0.30, "coast_goods": 0.80},
                "stilt_house": {"coast_pop": 3},
                "villa": {"coast_income": 0.15},
                "coastal_restaurant": {"rest_coast_price": 0.18},
                "garden_cabin": {"cost": 260, "income": 56.0},
                "heart_of_sea": {"cost": 4400},
            },
        },
        "reasons": {
            "rules.ng_mult": "二周目造价倍率 1.25→1.20：较温和的复利收敛。",
            "rules.scenery_diversity_bonus": "景观多样性奖励 0→0.04，上限 0.24，范围 8：D 实验该档使景观策略 +8.9%。",
            "rules.scenery_curve": "同类型景观衰减 [1,.6,.3,0]→[1,.75,.45,.2]：降低重复堆叠，鼓励混搭。",
            "crops.carrot.yield": "胡萝卜 2→3 件/15 秒（8→12 件/分）：原版被小麦 12 件/分全面压制。",
            "crops.pumpkin.yield": "南瓜 24→22 件/90 秒（16→14.67 件/分）：回收后期单一作物强度。",
            "buildings.harbor_hut.coast_income": "海滨渔屋靠海收入 +40%→+30%：C 消融显示海岸收益主要来自渔屋。",
            "buildings.harbor_hut.coast_goods": "海滨渔屋靠海货物 +100%→+80%：同步降低沿海产能叠加。",
            "buildings.stilt_house.coast_pop": "高脚屋靠海人口 +4→+3：削弱沿海人口叠加。",
            "buildings.villa.coast_income": "海滨别墅靠海收入 +20%→+15%：降低沿海叠加。",
            "buildings.coastal_restaurant.rest_coast_price": "海滨餐厅靠海售价 +25%→+18%：略降靠海溢价。",
            "buildings.garden_cabin.cost": "花园小屋 280→260，收入 42→56：回本 4.6 分，补强休闲/景观拟人路线。",
            "buildings.heart_of_sea.cost": "海洋之心 6000→4400：普通经营拟人模型完成率约 27%，刻意攒钱几乎必成，作为 G6/G7 权衡另一极。",
        },
    },
    "r2_rec": {
        "label": "R2 推荐 + R8 密度：造价×0.69、商铺售价×1.1、初始资金 800/货物 120",
        "hypothesis": ("R2-A 使景观/休闲路线与二周目表现更接近目标，但真结局模型在 6000/第7日下完成率 94.4% 仍高于 70–90%；"
                       "将海洋之心定为 7000、第 7 日解锁，其余沿用 R2-A，检验 G6 是否落入区间且不影响其他指标。"
                       "R8 前九日经营密度实验：在 r2_rec 基础上全部非道路建筑造价 ×0.69（取整）、商铺售价 ×1.1、"
                       "初始资金 600→800、初始货物 50→120，解锁日与每日 120 秒不变，检验三种经营策略 9 天能否铺满 80–90% 有效可建面积。"),
        "overrides": {
            "rules": {
                "ng_mult": 1.15,
                "scenery_diversity_bonus": 0.05,
                "scenery_diversity_cap": 0.30,
                "scenery_diversity_range": 10.0,
                "initial_funds": 800.0,
                "initial_goods": 120.0,
            },
            "buildings": {
                "harbor_hut": {"cost": 83},
                "garden_cabin": {"cost": 172, "income": 56.0},
                "stone_house": {"cost": 262, "income": 74.0},
                "stilt_house": {"cost": 359},
                "courtyard_house": {"cost": 524, "income": 140.0},
                "row_house": {"cost": 656, "income": 160.0},
                "villa": {"cost": 1070, "income": 280.0},
                "apartment": {"cost": 1449, "income": 320.0},
                "stall": {"cost": 69, "price": 11.0},
                "bakery": {"cost": 221, "price": 15.4},
                "grocery": {"cost": 331, "price": 14.3},
                "fish_shop": {"cost": 448, "price": 19.8},
                "flower_shop": {"cost": 586, "price": 22.0},
                "cafe": {"cost": 828, "price": 26.4, "cafe_scenery_bonus": 0.05, "cafe_scenery_cap": 0.5},
                "pottery_shop": {"cost": 1138, "price": 44.0},
                "coastal_restaurant": {"cost": 1794, "price": 35.2},
                "farm": {"cost": 69},
                "orchard": {"cost": 248},
                "fishery": {"cost": 400},
                "ranch": {"cost": 690},
                "well": {"cost": 124},
                "clinic": {"cost": 483},
                "market": {"cost": 759},
                "clock_tower": {"cost": 1242},
                "lookout": {"cost": 1518},
                "big_tree": {"cost": 28, "adj_res_income": 0.05},
                "flowerbed": {"cost": 48, "adj_shop_price": 0.08},
                "bench": {"cost": 55, "bench_demand_bonus": 0.10},
                "lamp": {"cost": 69, "lamp_night_sales": 0.20},
                "heart_of_sea": {"day": 7, "cost": 4830},
            },
        },
        "reasons": {
            "rules.ng_mult": "二周目造价倍率 1.25→1.15：R2-A 已采用。",
            "rules.scenery_diversity_bonus": "景观多样性奖励 0→0.05，上限 0.30，范围 10 格：R2-A 已采用。",
            "rules.initial_funds": "R8：初始资金 600→800，让第 1 日可同时铺路并起手住宅/商铺。",
            "rules.initial_goods": "R8：初始货物 50→120，避免紧凑商业型第 4 日农田未铺开时断货。",
            "buildings.*.cost": "R8：全部非道路建筑造价 ×0.69 取整（道路 5/格不变），压缩前期等待、提高 9 日内建成总量。",
            "buildings.*.price": "R8：8 种商铺售价 ×1.1，与造价下调配合控制后期资金闲置。",
            "buildings.garden_cabin.income": "花园小屋收入 42→56：R2-A 沿用。",
            "buildings.stone_house.income": "石砌民居收入 68→74：R2-A 沿用。",
            "buildings.courtyard_house.income": "庭院住宅收入 132→140：R2-A 沿用。",
            "buildings.row_house.income": "联排住宅收入 150→160：R2-A 沿用。",
            "buildings.villa.income": "海滨别墅收入 260→280：R2-A 沿用。",
            "buildings.apartment.income": "岛屿公寓收入 280→320：R2-A 沿用。",
            "buildings.big_tree.adj_res_income": "大树相邻住宅收入 +3%→+5%：R2-A 沿用。",
            "buildings.flowerbed.adj_shop_price": "花坛相邻商铺售价 +5%→+8%：R2-A 沿用。",
            "buildings.bench.bench_demand_bonus": "长椅购物需求 +5%→+10%：R2-A 沿用。",
            "buildings.lamp.lamp_night_sales": "路灯夜间销售 +10%→+20%：R2-A 沿用。",
            "buildings.cafe.cafe_scenery_bonus": "咖啡馆每点景观 +4%→+5%，上限 40%→50%：R2-A 沿用。",
            "buildings.heart_of_sea.day": "海洋之心解锁日 8→7，R2-A 沿用；R8 下造价 7000×0.69=4830。",
        },
    },
}


def get_version(name):
    if name not in VERSIONS:
        raise KeyError(f"unknown version: {name}")
    return VERSIONS[name]


def get_overrides(name):
    return get_version(name)["overrides"]


def version_order():
    return list(VERSIONS.keys())
