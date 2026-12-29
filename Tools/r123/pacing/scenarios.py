# -*- coding: utf-8 -*-
"""Parity scenarios: same action script fed to real ER3Engine (C#) and Python simulator."""
import os

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
CFG = os.path.join(ROOT, "Assets", "Resources", "EconomyR3", "r2_rec_config.json")
R12 = os.path.join(ROOT, "Assets", "Resources", "EconomyR3", "r12_rules.json")
REAL_MAP = os.path.join(ROOT, "Assets", "Resources", "EconomyR3", "real_map_r55.json")


def syn_grid(w=70, h=90, water_cols=None):
    cells = []
    for _y in range(h):
        for x in range(w):
            if water_cols is not None and x >= water_cols[0]:
                cells.append(2 if x >= water_cols[0] + 2 else 1)
            else:
                cells.append(0)
    rle = []
    for c in cells:
        if rle and rle[-1][0] == c:
            rle[-1][1] += 1
        else:
            rle.append([c, 1])
    return {"kind": "parity_grid", "seed": 0, "w": w, "h": h, "rle": rle,
            "fountain": [27, 52]}


def base_spec(ticks, map_obj=None, manual=True, free_mode=False, setup=None,
              r12=True, config=None, capture_after=None):
    sp = {
        "config": config or CFG,
        "r12": R12 if r12 else None,
        "manual": manual,
        "free_mode": free_mode,
        "ticks": ticks,
        "actions": [],
    }
    if map_obj is not None:
        sp["map"] = map_obj
    else:
        sp["map_file"] = REAL_MAP
    if setup:
        sp["setup"] = setup
    if capture_after is not None:
        sp["capture_after_ticks"] = capture_after
    return sp


def act(t, op, **kw):
    d = {"t": t, "op": op}
    d.update(kw)
    return d


A = {}

# S01: construction stages count / timing / busy lock / manual_state
sp = base_spec(24, map_obj=syn_grid(), capture_after=[0, 1, 2, 3, 4, 5])
sp["actions"] = [
    act(0, "place", bid="road", x=25, y=44, capture=True),
    act(0, "place", bid="harbor_hut", x=21, y=44, capture=True),   # uid 3, area16 -> 2 stages
    act(0, "place", bid="garden_cabin", x=31, y=38, capture=True),  # uid 4, area36 -> 4 stages
    act(0, "place", bid="stall", x=25, y=42, capture=True),         # uid 5, stages_by_bid -> 3
    act(0, "advance", uid=3, capture=True),
    act(0, "advance", uid=3, capture=True),  # same-tick busy reject (0.45s lock)
    act(0, "advance", uid=4),
    act(0, "advance", uid=5),
    act(1, "advance", uid=3, capture=True),  # finish 2/2
    act(1, "advance", uid=4),
    act(1, "advance", uid=5),
    act(2, "advance", uid=4),
    act(2, "advance", uid=5, capture=True),  # finish 3/3
    act(3, "advance", uid=4, capture=True),  # finish 4/4
    act(4, "advance", uid=3, capture=True),  # phase reject (already completed)
    act(4, "manual_state", uid=3, capture=True),
    act(4, "manual_state", uid=4, capture=True),
    act(4, "manual_state", uid=5, capture=True),
]
A["s01_construction_stages"] = sp

# S02: residence 14s cycle, one-pending blocking (accumulate=false), collect
sp = base_spec(72, map_obj=syn_grid(), capture_after=[0, 1, 14, 15, 16, 20, 21, 34, 35])
sp["actions"] = [
    act(0, "place", bid="road", x=25, y=44),
    act(0, "place", bid="harbor_hut", x=21, y=44),
    act(0, "advance", uid=3),
    act(1, "advance", uid=3, capture=True),   # finish, next_income_at=15
    act(15, "manual_state", uid=3, capture=True),  # before tick15 -> not ready yet
    act(16, "manual_state", uid=3, capture=True),  # ready true, pending from cycle 1
    act(20, "collect", uid=3, capture=True),       # collect 1st; next_income_at=34
    act(21, "collect", uid=3, capture=True),       # reject phase
    act(34, "manual_state", uid=3, capture=True),
    act(35, "collect", uid=3, capture=True),       # ready at tick 34 -> state t=35
    act(35, "collect", uid=3),
]
A["s02_residence_cycle_blocking"] = sp

# S03: road disconnect pauses residence timer; ready collect still allowed
sp = base_spec(70, map_obj=syn_grid(), capture_after=[1, 15, 16, 20, 21, 29, 30, 31, 32, 45, 46])
sp["actions"] = [
    act(0, "place", bid="road", x=25, y=44),   # uid2
    act(0, "place", bid="harbor_hut", x=21, y=44),  # uid3
    act(0, "advance", uid=3),
    act(1, "advance", uid=3),
    act(16, "manual_state", uid=3, capture=True),
    act(20, "collect", uid=3, capture=True),   # ready (fired tick15), collect -> next at 34
    act(21, "demolish", uid=2, quiet=True, capture=True),  # disconnect; timer pauses
    act(31, "manual_state", uid=3, capture=True),
    act(32, "place", bid="road", x=25, y=44, quiet=True, capture=True),  # reconnect; timer resumes from shifted value
    act(45, "manual_state", uid=3, capture=True),
    act(46, "collect", uid=3, capture=True),
]
A["s03_road_disconnect"] = sp

# S04: shop restock/open/sell/30s timeout waste/collect + farm crop (accessible stall)
sp = base_spec(60, map_obj=syn_grid(), capture_after=[3, 4, 5, 6, 10, 20, 32, 33, 34, 36, 37, 38, 40])
sp["actions"] = [
    act(0, "place", bid="road", x=25, y=44),
    act(0, "place", bid="harbor_hut", x=21, y=44),  # uid3
    act(0, "place", bid="stall", x=25, y=42),       # uid4 adjacent road (25,44)
    act(0, "place", bid="farm", x=17, y=40),        # uid5
    act(0, "advance", uid=3),
    act(0, "advance", uid=4),
    act(1, "advance", uid=3),   # residence opens, next_income_at 15
    act(1, "advance", uid=4),
    act(2, "advance", uid=4),   # stall opens
    act(3, "restock", uid=4, capture=True),  # -8 stock, open_at=3, phase 1
    act(3, "restock", uid=4, capture=True),  # reject phase
    act(6, "plant", uid=5, crop="wheat", capture=True),  # farm auto-built at t=5
    act(6, "plant", uid=5, crop="wheat", capture=True),  # reject busy
    act(34, "collect", uid=4, capture=True),  # timeout at tick 33 -> phase2; collect small income
    act(36, "manual_state", uid=5, capture=True),
    act(37, "harvest", uid=5, capture=True),  # ripe at tick 36 -> state t=37
    act(37, "plant", uid=5, crop="carrot"),
    act(38, "restock", uid=4, capture=True),
    act(38, "manual_state", uid=4, capture=True),
    act(40, "collect", uid=3, capture=True),
]
A["s04_shop_timer_farm"] = sp

# S05: residual stock shortage rejection
sp = base_spec(45, map_obj=syn_grid(), setup={"stock": 5.0}, capture_after=[5, 6])
sp["actions"] = [
    act(0, "place", bid="road", x=25, y=44),
    act(0, "place", bid="stall", x=25, y=42),  # uid3
    act(0, "advance", uid=3),
    act(1, "advance", uid=3),
    act(2, "advance", uid=3),
    act(3, "restock", uid=3, capture=True),   # reject stock (5 < 8)
    act(4, "do", uid=3, capture=True),        # resolves restock, reject stock
    act(5, "manual_state", uid=3, capture=True),
]
A["s05_shop_stock_shortage"] = sp

# S05b: zero-income collect (accessible shop, no residence demand)
sp2 = base_spec(45, map_obj=syn_grid(), capture_after=[5, 36, 37])
sp2["actions"] = [
    act(0, "place", bid="road", x=25, y=44),
    act(0, "place", bid="stall", x=25, y=42),
    act(0, "advance", uid=3),
    act(1, "advance", uid=3),
    act(2, "advance", uid=3),
    act(3, "restock", uid=3, capture=True),
    act(36, "manual_state", uid=3, capture=True),
    act(37, "collect", uid=3, capture=True),
]
A["s05b_zero_income_collect"] = sp2

# S06: agriculture timing, well bonus (road reach), harvest cap rejection
sp = base_spec(60, map_obj=syn_grid(), free_mode=True, setup={"stock": 395.0},
               capture_after=[1, 5, 6, 7, 36, 37, 38, 52])
sp["actions"] = [
    act(0, "place", bid="road", x=25, y=44),
    act(0, "place", bid="road", x=27, y=44),
    act(0, "place", bid="road", x=29, y=44),
    act(0, "place", bid="farm", x=25, y=40),   # uid5 adjacent road
    act(0, "place", bid="well", x=29, y=42),   # uid6 adjacent road (day2 via free_mode)
    act(5, "plant", uid=5, crop="wheat", capture=True),  # before tick5 -> farm still building
    act(6, "plant", uid=5, crop="wheat", capture=True),  # well+road => yield 7.5
    act(7, "harvest", uid=5, capture=True),
    act(36, "manual_state", uid=5, capture=True),
    act(37, "harvest", uid=5, capture=True),   # cap 400, stock 395 + 7.5 > 400 -> reject cap
    act(37, "plant", uid=5),                   # busy (still ripe)
    act(37, "harvest", uid=5, capture=True),
    act(52, "place", bid="road", x=31, y=44, quiet=True),
]
A["s06_agriculture_well_cap"] = sp

# S06b: agriculture normal harvest + carrot cycle + clock tower road reach
sp = base_spec(80, map_obj=syn_grid(), free_mode=True, setup={"funds": 3000.0}, capture_after=[5, 6, 33, 34, 37, 38, 50, 51, 52, 53, 54])
sp["actions"] = [
    act(0, "place", bid="road", x=25, y=44),
    act(0, "place", bid="road", x=27, y=44),
    act(0, "place", bid="road", x=29, y=44),
    act(0, "place", bid="farm", x=25, y=40),        # uid5
    act(0, "place", bid="clock_tower", x=31, y=40), # uid6 adjacent road only after road x31
    act(0, "place", bid="road", x=31, y=44, quiet=True),  # uid7
    act(6, "plant", uid=5, crop="wheat", capture=True),   # cycle 30/1.15 = 26.087
    act(34, "harvest", uid=5, capture=True),   # ripe at 32.087 -> tick33 -> state t=34
    act(34, "plant", uid=5, crop="carrot"),    # cycle 15/1.15 = 13.043, ripe 47.043
    act(38, "manual_state", uid=5, capture=True),
    act(50, "manual_state", uid=5, capture=True),
    act(52, "manual_state", uid=5, capture=True),
    act(54, "harvest", uid=5, capture=True),
]
A["s06b_agriculture_clock"] = sp

# S07: R12 combos + overrides + cap bonus (sweet_corner) with free_mode
sp = base_spec(40, map_obj=syn_grid(), free_mode=True, setup={"funds": 9000.0, "stock": 100.0},
               capture_after=[0, 1, 2, 5, 6, 7, 8, 9])
roads = [(x, 44) for x in range(25, 67, 2)]  # 21 roads -> uids 2..22
acts = []
for (rx, ry) in roads:
    acts.append(act(0, "place", bid="road", x=rx, y=ry, quiet=True))
acts += [
    act(0, "place", bid="stall", x=25, y=42, capture=True),              # uid23
    act(0, "place", bid="orchard", x=27, y=38, capture=True),            # uid24 6x6
    act(0, "place", bid="bakery", x=33, y=38, capture=True),             # uid25 6x6
    act(0, "place", bid="villa", x=39, y=36, capture=True),              # uid26 8x8
    act(0, "place", bid="stilt_house", x=47, y=40, capture=True),        # uid27 4x4 (r12 cost 330)
    act(0, "place", bid="pottery_shop", x=51, y=40, capture=True),       # uid28 6x4 (price 46)
    act(0, "place", bid="coastal_restaurant", x=57, y=38, capture=True), # uid29 8x6 (sales 24)
    act(0, "advance", uid=23), act(0, "advance", uid=25), act(0, "advance", uid=27),
    act(0, "advance", uid=28), act(0, "advance", uid=29),
    act(1, "advance", uid=23), act(1, "advance", uid=25), act(1, "advance", uid=27),
    act(1, "advance", uid=28), act(1, "advance", uid=29),
    act(2, "advance", uid=23), act(2, "advance", uid=25), act(2, "advance", uid=27),
    act(2, "advance", uid=28), act(2, "advance", uid=29),  # stall/bakery/stilt/pottery/coastal open
    act(5, "advance", uid=26),
    act(6, "advance", uid=26),
    act(7, "advance", uid=26, capture=True),
    act(8, "advance", uid=26),
    act(9, "advance", uid=26, capture=True),  # villa 5/5 finished (8x8 area64 -> 5 stages)
    act(9, "manual_state", uid=23, capture=True),
    act(9, "manual_state", uid=24, capture=True),
    act(9, "manual_state", uid=25, capture=True),
    act(9, "manual_state", uid=26, capture=True),
    act(9, "manual_state", uid=27, capture=True),
    act(9, "manual_state", uid=28, capture=True),
    act(9, "manual_state", uid=29, capture=True),
]
sp["actions"] = acts
A["s07_r12_combos_overrides"] = sp

# S07b: country_market build_rebate combo (farm+ranch+market)
sp = base_spec(20, map_obj=syn_grid(), free_mode=True, setup={"funds": 5000.0, "stock": 100.0},
               capture_after=[0, 1, 5, 6, 7])
acts = []
for rx in range(17, 49, 2):  # 16 roads x17..48 -> uids 2..17
    acts.append(act(0, "place", bid="road", x=rx, y=44, quiet=True))
acts += [
    act(0, "place", bid="market", x=17, y=36, capture=True),  # uid18 8x8
    act(0, "place", bid="farm", x=25, y=40, capture=True),    # uid19
    act(0, "place", bid="ranch", x=31, y=38, capture=True),   # uid20 8x6
    act(6, "manual_state", uid=18, capture=True),
    act(6, "manual_state", uid=19, capture=True),
    act(6, "manual_state", uid=20, capture=True),
]
sp["actions"] = acts
A["s07b_country_market_rebate"] = sp

# S08: R12 routes with two shops and residences (decay weights + spill)
sp = base_spec(60, map_obj=syn_grid(), free_mode=True, setup={"funds": 3000.0},
               capture_after=[2, 3, 4, 6, 10, 20, 30, 34, 35, 36])
acts = []
for rx in range(25, 43, 2):  # 9 roads x25..40 -> uids 2..10
    acts.append(act(0, "place", bid="road", x=rx, y=44, quiet=True))
acts += [
    act(0, "place", bid="garden_cabin", x=21, y=38, capture=True),  # uid11 pop10 no_life, 4 stages
    act(0, "place", bid="garden_cabin", x=31, y=38, capture=True),  # uid12
    act(0, "place", bid="stall", x=27, y=42, capture=True),         # uid13
    act(0, "place", bid="bakery", x=37, y=38, capture=True),        # uid14
    act(0, "advance", uid=11), act(0, "advance", uid=12), act(0, "advance", uid=13), act(0, "advance", uid=14),
    act(1, "advance", uid=11), act(1, "advance", uid=12), act(1, "advance", uid=13), act(1, "advance", uid=14),
    act(2, "advance", uid=11), act(2, "advance", uid=12), act(2, "advance", uid=13), act(2, "advance", uid=14),
    act(3, "advance", uid=11), act(3, "advance", uid=12),  # both residences open after tick3
    act(3, "restock", uid=13, capture=True),
    act(3, "restock", uid=14, capture=True),
    act(10, "manual_state", uid=13, capture=True),
    act(10, "manual_state", uid=14, capture=True),
    act(36, "collect", uid=13, capture=True),
    act(36, "collect", uid=14, capture=True),
]
sp["actions"] = acts
A["s08_r12_routes_spill"] = sp

# S09: day crossing timers and stats reset (Day1 -> Day2)
sp = base_spec(150, map_obj=syn_grid(), free_mode=False, capture_after=[119, 120, 121, 128, 131, 139, 140, 141, 145])
sp["actions"] = [
    act(0, "place", bid="road", x=25, y=44),
    act(0, "place", bid="harbor_hut", x=21, y=44),   # uid3
    act(0, "place", bid="stall", x=25, y=42),        # uid4 adjacent road
    act(0, "place", bid="farm", x=17, y=40),         # uid5
    act(0, "advance", uid=3),
    act(0, "advance", uid=4),
    act(1, "advance", uid=3),
    act(1, "advance", uid=4),
    act(2, "advance", uid=4),
    act(3, "restock", uid=4),                 # open_at=3, timeout tick 33
    act(6, "plant", uid=5),                   # wheat ripe 36
    act(16, "collect", uid=3),                # next 30
    act(30, "collect", uid=3),                # next 44
    act(34, "collect", uid=4),                # timeout phase2 -> collect
    act(37, "harvest", uid=5),                # ripe tick36
    act(37, "plant", uid=5, crop="carrot"),   # ripe 52
    act(44, "collect", uid=3),
    act(52, "harvest", uid=5),
    act(52, "plant", uid=5, crop="wheat"),    # ripe 82
    act(58, "collect", uid=3),
    act(72, "collect", uid=3),
    act(82, "harvest", uid=5),
    act(82, "plant", uid=5, crop="wheat"),    # ripe 112
    act(86, "collect", uid=3),
    act(100, "collect", uid=3),
    act(110, "restock", uid=4),               # shop open crosses day boundary; timeout tick 140
    act(112, "harvest", uid=5),
    act(112, "plant", uid=5, crop="wheat"),   # ripe 142 (crosses day boundary)
    act(114, "collect", uid=3),               # next 128
    act(139, "manual_state", uid=4, capture=True),
    act(140, "manual_state", uid=4, capture=True),
    act(141, "collect", uid=4, capture=True),
    act(145, "harvest", uid=5, capture=True),
]
A["s09_day_boundary"] = sp

# S10: public facility road reach (connected clock vs near unconnected clock)
sp = base_spec(20, map_obj=syn_grid(), free_mode=True, setup={"funds": 3000.0}, capture_after=[5, 6, 7])
sp["actions"] = [
    act(0, "place", bid="road", x=25, y=44, quiet=True),
    act(0, "place", bid="road", x=27, y=44, quiet=True),
    act(0, "place", bid="road", x=29, y=44, quiet=True),
    act(0, "place", bid="road", x=31, y=44, quiet=True),
    act(0, "place", bid="harbor_hut", x=21, y=44, capture=True),   # uid6
    act(0, "place", bid="farm", x=25, y=40, capture=True),         # uid7
    act(0, "place", bid="clock_tower", x=31, y=40, capture=True),  # uid8 adj road row
    act(0, "place", bid="clock_tower", x=33, y=34, capture=True),  # uid9 near euclid but no road adj
    act(0, "advance", uid=6),
    act(1, "advance", uid=6),
    act(6, "plant", uid=7, crop="carrot", capture=True),  # expect cycle 15/1.15 (only road clock)
    act(7, "manual_state", uid=7, capture=True),
]
A["s10_public_road_reach"] = sp

# S11: real map basic manual flow (evidence on shipped map)
sp = base_spec(40, map_obj=None, capture_after=[0, 1, 15, 16, 20])
sp["actions"] = [
    act(0, "place", bid="road", x=25, y=44, capture=True),
    act(0, "place", bid="harbor_hut", x=21, y=44, capture=True),
    act(0, "place", bid="farm", x=4, y=40, capture=True),
    act(0, "advance", uid=3),
    act(1, "advance", uid=3),
    act(6, "plant", uid=4, crop="wheat"),
    act(16, "collect", uid=3),
    act(16, "manual_state", uid=3),
]
A["s11_real_map_manual"] = sp

# S12: manual=false auto path with r12 (sanity check for R12 port)
sp = base_spec(60, map_obj=syn_grid(), manual=False, free_mode=False, capture_after=[0, 1, 5, 6, 20, 40, 59])
sp["actions"] = [
    act(0, "place", bid="road", x=25, y=44),
    act(0, "place", bid="stall", x=25, y=42),
    act(0, "place", bid="farm", x=17, y=40),
    act(0, "place", bid="harbor_hut", x=21, y=44),
]
A["s12_auto_r12_sanity"] = sp

# S13-S16: A-E manual rule variants (accumulate / residence cycle / shop window+restock / combined)
CFGDIR = os.path.join(HERE, "configs")

sp = base_spec(70, map_obj=syn_grid(), config=os.path.join(CFGDIR, "C_accumulate.json"),
               capture_after=[0, 1, 15, 16, 44, 45, 46, 60])
sp["actions"] = [
    act(0, "place", bid="road", x=25, y=44),
    act(0, "place", bid="harbor_hut", x=21, y=44, capture=True),   # uid3
    act(0, "advance", uid=3),
    act(1, "advance", uid=3, capture=True),                          # finish, next=15
    act(16, "manual_state", uid=3, capture=True),
    act(30, "manual_state", uid=3, capture=True),
    act(44, "manual_state", uid=3, capture=True),
    act(45, "collect", uid=3, capture=True),                         # collects all accrued cycles
    act(46, "manual_state", uid=3, capture=True),
    act(60, "manual_state", uid=3, capture=True),
]
A["s13_cfg_C_accumulate"] = sp

sp = base_spec(62, map_obj=syn_grid(), config=os.path.join(CFGDIR, "B_residence_cycle.json"),
               capture_after=[1, 28, 29, 57, 58])
sp["actions"] = [
    act(0, "place", bid="road", x=25, y=44),
    act(0, "place", bid="harbor_hut", x=21, y=44, capture=True),   # uid3
    act(0, "advance", uid=3),
    act(1, "advance", uid=3, capture=True),                          # finish, next=29
    act(28, "collect", uid=3, capture=True),                         # not ready
    act(29, "collect", uid=3, capture=True),                         # ready, next=57
    act(57, "collect", uid=3, capture=True),
    act(58, "manual_state", uid=3, capture=True),
]
A["s14_cfg_B_cycle28"] = sp

sp = base_spec(67, map_obj=syn_grid(), config=os.path.join(CFGDIR, "D_shop_window.json"),
               capture_after=[2, 3, 4, 62, 63, 64])
sp["actions"] = [
    act(0, "place", bid="road", x=25, y=44),
    act(0, "place", bid="stall", x=25, y=42, capture=True),         # uid3
    act(0, "advance", uid=3),
    act(1, "advance", uid=3),
    act(2, "advance", uid=3, capture=True),                          # finish
    act(3, "restock", uid=3, capture=True),                          # batch 12 (base 8)
    act(62, "manual_state", uid=3, capture=True),
    act(63, "manual_state", uid=3, capture=True),                    # timeout 60s
    act(64, "collect", uid=3, capture=True),
]
A["s15_cfg_D_shop_window"] = sp

sp = base_spec(70, map_obj=syn_grid(), config=os.path.join(CFGDIR, "E_combined.json"),
               capture_after=[1, 3, 29, 30, 62, 63, 64])
sp["actions"] = [
    act(0, "place", bid="road", x=25, y=44),
    act(0, "place", bid="stall", x=25, y=42, capture=True),         # uid3
    act(0, "place", bid="harbor_hut", x=21, y=44, capture=True),    # uid4
    act(0, "advance", uid=3),
    act(0, "advance", uid=4),
    act(1, "advance", uid=3),
    act(1, "advance", uid=4, capture=True),
    act(2, "advance", uid=3, capture=True),
    act(3, "restock", uid=3, capture=True),                          # batch 12
    act(29, "collect", uid=4, capture=True),                         # cycle 28 -> next 57
    act(63, "manual_state", uid=3, capture=True),                    # timeout 60
    act(64, "collect", uid=3, capture=True),
]
A["s16_cfg_E_combined"] = sp

ALL = A
