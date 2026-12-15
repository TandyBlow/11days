"""Full 9-day scripted games (P1 / NG+ / save-restore) with fixed action queues."""
from gen_fixtures import Case
from gen_place import run_policy, enable_planned


def it(t, bid, mode="fountain", **kw):
    d = {"t": t, "bid": bid, "mode": mode}
    d.update(kw)
    return d


def near(target, max_dist, road=True, **kw):
    return {"target": target, "max_dist": max_dist, "road": road, **kw}


def p1_items():
    D2, D3, D4, D5, D6, D7, D8, D9 = 120, 240, 360, 480, 600, 720, 840, 960
    return [
        it(0, "harbor_hut", "coast"),
        it(0, "farm"),
        it(0, "stall", "near", **near("harbor_hut", 5)),
        it(0, "garden_cabin"),
        it(0, "big_tree", "adj", target="harbor_hut", road=False),
        it(0, "harbor_hut", "coast"),
        it(0, "big_tree", "adj", target="garden_cabin", road=False),
        it(0, "garden_cabin"),
        it(0, "stall", "near", **near("garden_cabin", 5)),
        it(0, "farm"),
        it(0, "bench", "near", **near("garden_cabin", 5, road=False)),
        it(0, "harbor_hut", "coast"),
        it(0, "garden_cabin", optional=True),
        it(0, "farm"),
        it(D2, "stone_house"),
        it(D2, "bakery", "near", **near("farm", 8)),
        it(D2, "orchard"),
        it(D2, "flowerbed", "near", **near("stone_house", 6, road=False)),
        it(D2, "grocery", "near", **near("stone_house", 6)),
        it(D2, "farm"),
        it(D2, "well", "near", **near("farm", 8, road=False)),
        it(D3, "stilt_house", "shallow"),
        it(D3, "clinic", "near", **near("stone_house", 12, road=False)),
        it(D3, "fishery", "fishery", road=False),
        it(D3, "fish_shop", "near", **near("fishery", 10)),
        it(D3, "stone_house"),
        it(D3, "lamp", "near", **near("garden_cabin", 6, road=False)),
        it(D3, "farm"),
        it(D3, "stone_house", optional=True),
        it(D4, "courtyard_house"),
        it(D4, "big_tree", "near", **near("courtyard_house", 6, road=False)),
        it(D4, "flowerbed", "near", **near("courtyard_house", 6, road=False)),
        it(D4, "market", "near", **near("stone_house", 16, road=False)),
        it(D4, "flower_shop", "near", **near("harbor_hut", 6)),
        it(D4, "farm"),
        it(D5, "row_house"),
        it(D5, "row_house", "adj", target="row_house", optional=True),
        it(D5, "cafe", "near", **near("harbor_hut", 8), optional=True),
        it(D5, "ranch"),
        it(D5, "farm", "near", **near("ranch", 8)),
        it(D5, "farm", "near", **near("ranch", 8)),
        it(D5, "bench", "near", **near("harbor_hut", 5, road=False)),
        it(D5, "stone_house", optional=True),
        it(D6, "villa", "coast"),
        it(D6, "big_tree", "near", **near("villa", 10, road=False)),
        it(D6, "lamp", "near", **near("villa", 10, road=False)),
        it(D6, "pottery_shop", optional=True),
        it(D6, "clock_tower", "near", **near("farm", 14, road=False)),
        it(D6, "garden_cabin", optional=True),
        it(D7, "apartment", "near", **near("clinic", 8), optional=True),
        it(D7, "coastal_restaurant", "coast", optional=True),
        it(D7, "lookout", "near", **near("stall", 18, road=False)),
        it(D7, "harbor_hut", "coast"),
        it(D7, "farm"),
        it(D8, "cafe", "near", **near("garden_cabin", 8), optional=True),
        it(D8, "row_house", "near", **near("row_house", 2), optional=True),
        it(D8, "garden_cabin", optional=True),
        it(D9, "harbor_hut", "coast"),
        it(D9, "stone_house", optional=True),
    ]


def p2_items():
    """Lean reinvestment queue for NG+: coast huts + stalls, then save 7000 for heart_of_sea."""
    D = lambda day: (day - 1) * 120
    items = [
        it(0, "harbor_hut", "coast"),
        it(0, "stall", "near", **near("harbor_hut", 5)),
        it(0, "harbor_hut", "coast"),
        it(0, "stall", "near", **near("harbor_hut", 5), target_index=1),
        it(0, "garden_cabin", is_true=True),
        it(0, "stall", "near", **near("garden_cabin", 5)),
        it(0, "farm"),
        it(0, "harbor_hut", "coast"),
        it(0, "stall", "near", **near("harbor_hut", 5), target_index=2),
        it(0, "harbor_hut", "coast", optional=True),
        it(0, "stall", "near", **near("harbor_hut", 5), target_index=3, optional=True),
        it(0, "garden_cabin", optional=True),
        it(0, "stall", "near", **near("garden_cabin", 5), optional=True),
        it(0, "harbor_hut", "coast", optional=True),
        it(0, "stall", "near", **near("harbor_hut", 5), target_index=4, optional=True),
        it(D(2), "stone_house"),
        it(D(2), "harbor_hut", "coast", optional=True),
        it(D(2), "stall", "near", **near("harbor_hut", 5), target_index=5, optional=True),
        it(D(2), "orchard"),
        it(D(2), "stone_house", optional=True),
        it(D(2), "harbor_hut", "coast", is_true=True, optional=True),
        it(D(2), "stall", "near", **near("harbor_hut", 5), target_index=6, optional=True),
        it(D(3), "harbor_hut", "coast", optional=True),
        it(D(3), "stall", "near", **near("harbor_hut", 5), target_index=7, optional=True),
        it(D(3), "garden_cabin", is_true=True, optional=True),
        it(D(3), "stall", "near", **near("garden_cabin", 5), optional=True),
        it(D(3), "harbor_hut", "coast", optional=True),
        it(D(3), "stall", "near", **near("harbor_hut", 5), target_index=8, optional=True),
        it(D(4), "harbor_hut", "coast", optional=True),
        it(D(4), "stall", "near", **near("harbor_hut", 5), target_index=9, optional=True),
        it(D(4), "stone_house", is_true=True, optional=True),
        it(D(5), "harbor_hut", "coast", optional=True),
        it(D(5), "stall", "near", **near("harbor_hut", 5), target_index=10, optional=True),
        it(D(5), "row_house", optional=True),
        it(D(5), "harbor_hut", "coast", optional=True),
        it(D(6), "harbor_hut", "coast", optional=True),
        it(D(6), "stall", "near", **near("harbor_hut", 5), target_index=11, optional=True),
        it(D(6), "stone_house", is_true=True, optional=True),
        it(D(7), "heart_of_sea", "near", **near("harbor_hut", 18, road=False)),
        it(D(7), "garden_cabin", is_true=True, optional=True),
        it(D(7), "stone_house", is_true=True, optional=True),
        it(D(8), "cafe", "near", **near("garden_cabin", 8), is_true=True, optional=True),
        it(D(8), "farm"),
        it(D(8), "row_house", is_true=True, optional=True),
        it(D(8), "harbor_hut", "coast", is_true=True, optional=True),
        it(D(9), "apartment", "near", **near("garden_cabin", 8), optional=True),
        it(D(9), "garden_cabin", optional=True),
    ]
    return items


def full_9day_p1():
    c = Case("full_9day_p1", "scripted 9-day first playthrough, fixed action queue, 30/60/120 FPS checked",
             playthrough=1, fps=True)
    enable_planned(c)
    run_policy(c, p1_items(), 1080)
    return c


def full_9day_p2():
    c = Case("full_9day_p2", "scripted 9-day NG+ with mixed normal/true buildings and heart_of_sea",
             playthrough=2, fps=True)
    enable_planned(c)
    run_policy(c, p2_items(), 1080)
    return c


def save_restore():
    c = Case("save_restore", "mid-game export/import roundtrip at t=400 in a full 9-day game", playthrough=1)
    items = p1_items()
    enable_planned(c)
    state = run_policy(c, items, 400)
    c.checkpoint()
    run_policy(c, items, 1080, state=state)
    return c


def build_games():
    return [full_9day_p1(), full_9day_p2(), save_restore()]
