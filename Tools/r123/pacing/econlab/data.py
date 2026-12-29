"""建筑、作物与全局规则数据（基线 Design_v1；R2 修正二周目真建筑规则）。"""
from copy import deepcopy

CROPS = {
    "wheat": {"name": "小麦", "cycle": 30.0, "yield": 6.0},
    "carrot": {"name": "胡萝卜", "cycle": 15.0, "yield": 2.0},
    "tomato": {"name": "番茄", "cycle": 45.0, "yield": 10.0},
    "pumpkin": {"name": "南瓜", "cycle": 90.0, "yield": 24.0},
}

TRUE_CATS = ("residence", "commerce")

DEFAULT_RULES = {
    "initial_funds": 600.0,
    "initial_goods": 50.0,
    "base_cap": 300.0,
    "fountain_cap": 100.0,
    "market_cap": 200.0,
    "life_per_min": 0.2,
    "shop_per_min": 0.5,
    "shortage_seconds": 20.0,
    "shortage_income_mult": 0.5,
    "refund": 0.7,
    "road_refund": 1.0,
    "order_interval": 5.0,
    "build_time": 5.0,
    "stall_build_time": 1.0,
    "move_downtime": 5.0,
    "restock_wait": 2.0,
    "day_seconds": 120.0,
    "days": 9,
    "night_seconds": 40.0,
    "coast_range": 6,
    "near_range": 8,
    "ng_mult": 1.25,
    "dt": 1.0,
    "fountain_water_dmg": 25.0,
    "fountain_water_rate": 2.0,
    "require_fountain_root": True,
    "adjacent_shared_edge": True,
    "ranch_require_road": True,
    # R2 可实验的景观/增益参数（默认与设计稿一致）
    "scenery_curve": [1.0, 0.6, 0.3, 0.0],
    "scenery_radius_mult": 1.0,
    "scenery_diversity_bonus": 0.0,
    "scenery_diversity_cap": 0.0,
    "scenery_diversity_range": 8.0,
    "pottery_requires_accessible": True,
}


def _b(**kw):
    kw.setdefault("ng_only", False)
    kw.setdefault("defense_range", 0)
    return kw


def _tower(dur=0, dmg=0, interval=0.0, rng=0, text=""):
    return {"dur": dur, "dmg": dmg, "interval": interval, "range": rng, "text": text}


BUILDINGS = [
    # ---------------- 住宅 8 ----------------
    _b(id="harbor_hut", name="海滨渔屋", cat="residence", day=1, w=4, h=4, cost=120,
       pop=6, income=24.0, coast_income=0.4, coast_goods=1.0,
       tower=_tower(180, 14, 1.2, 10, "减速20%持续1.5秒"), defense_range=10),
    _b(id="garden_cabin", name="花园木屋", cat="residence", day=1, w=6, h=6, cost=280,
       pop=10, income=42.0, no_life=True,
       tower=_tower(260, 0, 3.0, 8, "范围恢复8"), defense_range=8),
    _b(id="stone_house", name="石砌民居", cat="residence", day=2, w=4, h=6, cost=420,
       pop=16, income=68.0, shortage_penalty=0.25,
       tower=_tower(650, 12, 1.5, 6, "吸引6格内敌人"), defense_range=6),
    _b(id="stilt_house", name="高脚屋", cat="residence", day=3, w=4, h=4, cost=520,
       pop=12, income=84.0, shallow_ok=True, coast_pop=4,
       tower=_tower(220, 38, 1.8, 20, "优先远处"), defense_range=20),
    _b(id="courtyard_house", name="庭院住宅", cat="residence", day=4, w=8, h=8, cost=850,
       pop=24, income=132.0, scenery_type_bonus=0.08, scenery_type_cap=0.4,
       scenery_type_range=6,
       tower=_tower(400, 0, 8.0, 10, "护盾40"), defense_range=10),
    _b(id="row_house", name="联排住宅", cat="residence", day=5, w=8, h=4, cost=1100,
       pop=36, income=150.0, row_adj_bonus=0.1, row_adj_cap=0.3,
       tower=_tower(360, 12, 1.2, 12, "连射×3"), defense_range=12),
    _b(id="villa", name="海滨别墅", cat="residence", day=6, w=8, h=8, cost=1800,
       pop=12, income=260.0, villa_scenery_bonus=0.05, villa_scenery_cap=0.6,
       coast_income=0.2,
       tower=_tower(300, 110, 3.0, 18, "对精英伤害+50%"), defense_range=18),
    _b(id="apartment", name="岛屿公寓", cat="residence", day=7, w=6, h=6, cost=2600,
       pop=60, income=280.0, apt_bonus_pop=20, apt_range=8,
       tower=_tower(500, 18, 1.5, 12, "四目标"), defense_range=12),
    # ---------------- 商业 8 ----------------
    _b(id="stall", name="路边摊", cat="commerce", day=1, w=2, h=2, cost=100,
       price=10.0, sales=6.0, dist=10.0, fast_build=True, move_no_downtime=True,
       tower=_tower(100, 6, 0.6, 8, "速射"), defense_range=8),
    _b(id="bakery", name="面包坊", cat="commerce", day=1, w=6, h=6, cost=320,
       price=14.0, sales=12.0, dist=14.0, bakery_range=8, bakery_refund_per=5,
       tower=_tower(220, 24, 2.0, 12, "半径3灼烧4持续3秒"), defense_range=12),
    _b(id="grocery", name="杂货铺", cat="commerce", day=2, w=4, h=4, cost=480,
       price=13.0, sales=18.0, dist=24.0, restock_no_wait=True,
       tower=_tower(250, 0, 0, 10, "攻速+15%"), defense_range=10),
    _b(id="fish_shop", name="鱼铺", cat="commerce", day=3, w=4, h=6, cost=650,
       price=18.0, sales=12.0, dist=16.0, fish_range=10, fish_price_bonus=0.3,
       tower=_tower(240, 18, 2.0, 14, "半径4减速35%持续2秒"), defense_range=14),
    _b(id="flower_shop", name="花店", cat="commerce", day=4, w=4, h=4, cost=850,
       price=20.0, sales=8.0, dist=14.0, flower_range=6, flower_income_bonus=0.12,
       tower=_tower(200, 0, 0, 10, "敌攻击-15%"), defense_range=10),
    _b(id="cafe", name="咖啡馆", cat="commerce", day=5, w=6, h=6, cost=1200,
       price=24.0, sales=12.0, dist=18.0, cafe_scenery_bonus=0.04, cafe_scenery_cap=0.4,
       tower=_tower(260, 0, 0, 10, "减速20%"), defense_range=10),
    _b(id="pottery_shop", name="陶艺店", cat="commerce", day=6, w=6, h=4, cost=1650,
       price=40.0, sales=8.0, dist=22.0, pottery_bonus=0.05, pottery_cap=0.25, pottery_range=8,
       tower=_tower(300, 65, 2.8, 16, "半径4爆裂"), defense_range=16),
    _b(id="coastal_restaurant", name="海滨餐厅", cat="commerce", day=7, w=8, h=6, cost=2600,
       price=32.0, sales=22.0, dist=20.0, rest_coast_price=0.25, rest_scenery_min=10,
       rest_sales_bonus=0.3,
       tower=_tower(420, 0, 6.0, 12, "恢复20，攻击+15%持续4秒"), defense_range=12),
    # ---------------- 生产 4 ----------------
    _b(id="farm", name="农田", cat="production", day=1, w=4, h=4, cost=100,
       crop="wheat",
       tower=_tower(100, 0, 0, 3, "3格内减速15%"), defense_range=3),
    _b(id="orchard", name="果园", cat="production", day=2, w=6, h=6, cost=360,
       cycle=60.0, out=30.0, first_cycle=90.0, scenery_value=2.0, scenery_radius=8.0,
       tower=_tower(180, 0, 10.0, 8, "每10秒恢复附近受损建筑30"), defense_range=8),
    _b(id="fishery", name="渔场", cat="production", day=3, w=6, h=4, cost=580,
       cycle=20.0, out=12.0,
       tower=_tower(200, 30, 12.0, 8, "每12秒潮浪伤害30，击退2格"), defense_range=8),
    _b(id="ranch", name="牧场", cat="production", day=5, w=8, h=6, cost=1000,
       cycle=40.0, out=48.0, ranch_bonus=0.08, ranch_cap=0.24, ranch_range=8,
       tower=_tower(320, 0, 0, 8, "8格内建筑减伤10%"), defense_range=8),
    # ---------------- 公共设施 5 ----------------
    _b(id="well", name="水井", cat="public", day=2, w=2, h=2, cost=180,
       radius=8.0, well_bonus=0.25,
       tower=_tower(180, 0, 6.0, 8, "每6秒恢复8格内建筑12"), defense_range=8),
    _b(id="clinic", name="诊所", cat="public", day=3, w=6, h=6, cost=700,
       radius=12.0, clinic_life_discount=0.25,
       tower=_tower(350, 0, 4.0, 12, "每4秒恢复18，每10秒净化"), defense_range=12),
    _b(id="market", name="集市", cat="public", day=4, w=8, h=8, cost=1100,
       radius=16.0, market_demand_bonus=0.25,
       tower=_tower(420, 0, 0, 14, "14格内攻速+20%"), defense_range=14),
    _b(id="clock_tower", name="钟楼", cat="public", day=6, w=4, h=4, cost=1800,
       radius=14.0, clock_bonus=0.15,
       tower=_tower(450, 0, 15.0, 14, "每15秒令14格内敌人停滞2秒"), defense_range=14),
    _b(id="lookout", name="瞭望塔", cat="public", day=7, w=4, h=4, cost=2200,
       radius=18.0, lookout_dist_bonus=6.0,
       tower=_tower(400, 75, 2.0, 24, "每2秒伤害75，射程24，附近塔射程+15%"), defense_range=24),
    # ---------------- 景观 6 ----------------
    _b(id="big_tree", name="大树", cat="scenery", day=1, w=2, h=2, cost=50,
       scenery_value=2.0, radius=5.0, adj_res_income=0.03,
       tower=_tower(80, 0, 10.0, 5, "每10秒缠绕一名敌人1.5秒"), defense_range=5),
    _b(id="flowerbed", name="花坛", cat="scenery", day=2, w=2, h=2, cost=80,
       scenery_value=3.0, radius=4.0, adj_shop_price=0.05,
       adj_shop_types=("cafe", "flower_shop"),
       tower=_tower(50, 0, 0, 4, "4格内敌人受伤+5%"), defense_range=4),
    _b(id="bench", name="长椅", cat="scenery", day=2, w=2, h=1, cost=100,
       scenery_value=2.0, radius=5.0, bench_demand_bonus=0.05,
       tower=_tower(60, 0, 0, 5, "5格内撤离居民减伤15%"), defense_range=5),
    _b(id="lamp", name="路灯", cat="scenery", day=3, w=1, h=1, cost=120,
       scenery_value=1.0, radius=6.0, lamp_night_sales=0.1,
       tower=_tower(60, 0, 0, 8, "揭露8格内隐藏敌人"), defense_range=8),
    _b(id="fountain", name="喷泉", cat="scenery", day=1, w=8, h=8, cost=0,
       scenery_value=8.0, radius=12.0, limit=1, gift=True, cap_bonus=100.0,
       tower=_tower(2500, 0, 0, 12, "守护目标，开战给12格内建筑100护盾"), defense_range=12),
    _b(id="heart_of_sea", name="海洋之心", cat="scenery", day=8, w=8, h=8, cost=6000,
       scenery_value=15.0, radius=18.0, limit=1, ng_only=True,
       island_income_bonus=0.10,
       tower=_tower(1800, 5, 10.0, 18, "每10秒全岛净化，每秒对灰腐敌人伤害5"), defense_range=18),
    # ---------------- 道路 1 ----------------
    _b(id="road", name="道路", cat="road", day=1, w=2, h=2, cost=5,
       tower=_tower(), defense_range=0),
]

TYPES = [b["id"] for b in BUILDINGS]
NONROAD_IDS = [b["id"] for b in BUILDINGS if b["cat"] != "road"]


def is_true_eligible(b):
    return b["cat"] in TRUE_CATS


def true_cost(original_cost, mult):
    if original_cost <= 0:
        return 0
    return int(original_cost * mult + 0.5)


MANUAL_DEFAULTS = {
    "enabled": False,
    "stage_anim_sec": 0.45,
    "stage_area_rules": [[16.0, 2.0], [24.0, 3.0], [36.0, 4.0], [1000000.0, 5.0]],
    "stages_by_bid": {},
    "residence_cycle_sec": 14.0,
    "residence_accumulate": False,
    "shop_default_restock": 12.0,
    "restock_by_bid": {
        "grocery": 16, "bakery": 10, "fish_shop": 10, "flower_shop": 8,
        "cafe": 12, "pottery_shop": 10, "coastal_restaurant": 18, "stall": 8,
    },
    "shop_open_max_sec": 30.0,
}


def normalize_manual(raw):
    m = deepcopy(MANUAL_DEFAULTS)
    if raw:
        for k, v in raw.items():
            m[k] = deepcopy(v)
    m["stage_area_rules"] = sorted(
        [[float(r[0]), float(r[1])] for r in (m.get("stage_area_rules") or [])],
        key=lambda r: r[0])
    m["stages_by_bid"] = {k: int(round(v)) for k, v in (m.get("stages_by_bid") or {}).items()}
    m["restock_by_bid"] = {k: float(v) for k, v in (m.get("restock_by_bid") or {}).items()}
    return m


def parse_r12(raw):
    m1 = raw.get("m1") or {}
    m2 = raw.get("m2") or {}
    m4 = raw.get("m4") or {}
    combos = []
    for c in raw.get("combos") or []:
        combos.append({
            "id": c.get("id", ""), "name": c.get("name", ""),
            "members": list(c.get("members") or []),
            "rewards": {k: float(v) for k, v in (c.get("rewards") or {}).items()},
        })
    return {
        "version": raw.get("version", "R12.1"),
        "m1_cdist": int(m1.get("c_dist", 12)),
        "m2_range": float(m2.get("range", 20.0)),
        "m2_halflife": float(m2.get("halflife", 10.0)),
        "m4_free_per_day": int(m4.get("free_per_day", 1)),
        "m4_fee": float(m4.get("fee_after_quota", 0.05)),
        "rebate_once_per_combo": bool(raw.get("rebate_once_per_combo", True)),
        "overrides": deepcopy(raw.get("overrides") or {}),
        "combos": combos,
    }


def apply_r12_overrides(buildings, r12, ng_mult):
    by_id = {b["id"]: b for b in buildings}
    for bid, fields in (r12.get("overrides") or {}).items():
        d = by_id.get(bid)
        if d is None:
            raise KeyError("r12 override unknown building: " + bid)
        for f, v in fields.items():
            if f == "cost":
                d["cost"] = float(v)
                if d.get("true_eligible"):
                    d["cost_ng"] = int((d["cost"] * ng_mult + 0.5) // 1)
            elif f in ("coast_pop", "income", "price", "sales"):
                d[f] = float(v)
            else:
                raise KeyError("r12 override unknown field: " + f)


def load_game_config(config_path, r12_path=None, manual_override=None):
    """Load r2_rec_config.json (+ r12_rules.json) into econlab data dict."""
    import io
    import json
    cfg = json.load(io.open(config_path, encoding="utf-8"))
    data = {
        "buildings": deepcopy(cfg["buildings"]),
        "crops": {c["id"]: deepcopy(c) for c in cfg["crops"]},
        "rules": deepcopy(cfg["rules"]),
        "manual": normalize_manual(cfg.get("manual")),
        "r12": None,
    }
    if manual_override is not None:
        data["manual"]["enabled"] = bool(manual_override)
        data["manual"]["__override__"] = True
    if r12_path:
        r12 = parse_r12(json.load(io.open(r12_path, encoding="utf-8")))
        apply_r12_overrides(data["buildings"], r12, data["rules"]["ng_mult"])
        data["r12"] = r12
    data["by_id"] = {b["id"]: b for b in data["buildings"]}
    return data


def make_data(overrides=None):
    data = {
        "buildings": deepcopy(BUILDINGS),
        "by_id": None,
        "crops": deepcopy(CROPS),
        "rules": deepcopy(DEFAULT_RULES),
    }
    if overrides:
        for bid, ov in overrides.get("buildings", {}).items():
            b = next(x for x in data["buildings"] if x["id"] == bid)
            b.update(ov)
        data["rules"].update(overrides.get("rules", {}))
        for cid, ov in overrides.get("crops", {}).items():
            data["crops"][cid].update(ov)
    mult = data["rules"]["ng_mult"]
    for b in data["buildings"]:
        b["true_eligible"] = is_true_eligible(b)
        # 仅真住宅/真商铺使用真建筑造价；其余建筑在二周目仍按原价。
        b["cost_ng"] = true_cost(b["cost"], mult) if b["true_eligible"] else b["cost"]
    data["by_id"] = {b["id"]: b for b in data["buildings"]}
    return data
