"""Per-building single-mechanic cases (all 32 R2 buildings)."""
from gen_fixtures import Case
from gen_place import run_step

S = dict


def _near(target, max_dist, road=True, **kw):
    return {"target": target, "max_dist": max_dist, "road": road, **kw}


SINGLES = [
    ("harbor_hut", [("harbor_hut", "coast")], 150, {}),
    ("garden_cabin", [("garden_cabin", "fountain")], 150, {}),
    ("stone_house", [("stone_house", "fountain")], 150, {}),
    ("stilt_house", [("stilt_house", "shallow")], 150, {}),
    ("courtyard_house", [("courtyard_house", "fountain"),
                         ("big_tree", "near", _near("courtyard_house", 6, road=False)),
                         ("flowerbed", "near", _near("courtyard_house", 6, road=False)),
                         ("bench", "near", _near("courtyard_house", 6, road=False))], 170, {}),
    ("row_house", [("row_house", "fountain"),
                   ("row_house", "adj", {"target": "row_house"})], 170, {}),
    ("villa", [("villa", "coast"),
               ("big_tree", "near", _near("villa", 10, road=False)),
               ("flowerbed", "near", _near("villa", 10, road=False)),
               ("bench", "near", _near("villa", 10, road=False)),
               ("lamp", "near", _near("villa", 10, road=False))], 210, {}),
    ("apartment", [("clinic", "fountain"),
                   ("market", "near", _near("clinic", 3, road=False)),
                   ("apartment", "near", _near("market", 5))], 210, {}),
    ("stall", [("harbor_hut", "coast"),
               ("stall", "near", _near("harbor_hut", 5))], 140, {}),
    ("bakery", [("harbor_hut", "fountain"), ("farm", "fountain"),
                ("bakery", "near", _near("farm", 8))], 200, {}),
    ("grocery", [("harbor_hut", "fountain"),
                 ("grocery", "near", _near("harbor_hut", 6)),
                 ("farm", "fountain")], 170, {"stock": 0.5}),
    ("fish_shop", [("fishery", "fishery", {"road": False}),
                   ("fish_shop", "near", _near("fishery", 10)),
                   ("harbor_hut", "near", _near("fish_shop", 6))], 210, {}),
    ("flower_shop", [("harbor_hut", "fountain"),
                     ("flower_shop", "near", _near("harbor_hut", 6))], 180, {}),
    ("cafe", [("harbor_hut", "fountain"),
              ("big_tree", "near", _near("harbor_hut", 5, road=False)),
              ("flowerbed", "near", _near("harbor_hut", 5, road=False)),
              ("bench", "near", _near("harbor_hut", 5, road=False)),
              ("cafe", "near", _near("harbor_hut", 8))], 190, {}),
    ("pottery_shop", [("stall", "fountain"), ("grocery", "fountain"),
                      ("harbor_hut", "fountain"), ("pottery_shop", "fountain")], 190, {}),
    ("coastal_restaurant", [("coastal_restaurant", "coast"),
                            ("harbor_hut", "near", _near("coastal_restaurant", 8)),
                            ("big_tree", "near", _near("coastal_restaurant", 10, road=False)),
                            ("big_tree", "near", _near("coastal_restaurant", 10, road=False)),
                            ("big_tree", "near", _near("coastal_restaurant", 10, road=False)),
                            ("flowerbed", "near", _near("coastal_restaurant", 10, road=False)),
                            ("flowerbed", "near", _near("coastal_restaurant", 10, road=False)),
                            ("bench", "near", _near("coastal_restaurant", 10, road=False)),
                            ("lamp", "near", _near("coastal_restaurant", 10, road=False))], 220, {}),
    ("farm", [("farm", "fountain"),
              ("well", "near", _near("farm", 8, road=False)),
              ("clock_tower", "near", _near("farm", 14, road=False))], 230, {}),
    ("orchard", [("orchard", "fountain"),
                 ("well", "near", _near("orchard", 8, road=False)),
                 ("clock_tower", "near", _near("orchard", 14, road=False))], 320, {}),
    ("fishery", [("fishery", "fishery", {"road": False})], 170, {}),
    ("ranch", [("ranch", "fountain"),
               ("farm", "near", _near("ranch", 8)),
               ("farm", "near", _near("ranch", 8))], 250, {}),
    ("well", [("farm", "fountain"),
              ("well", "near", _near("farm", 8, road=False))], 160, {}),
    ("clinic", [("harbor_hut", "fountain"),
                ("clinic", "near", _near("harbor_hut", 12, road=False))], 190, {}),
    ("market", [("harbor_hut", "fountain"),
                ("stall", "near", _near("harbor_hut", 5)),
                ("market", "near", _near("harbor_hut", 16, road=False))], 190, {}),
    ("clock_tower", [("farm", "fountain"),
                     ("clock_tower", "near", _near("farm", 14, road=False))], 180, {}),
    ("lookout", [("harbor_hut", "fountain"),
                 ("stall", "near", _near("harbor_hut", 5)),
                 ("lookout", "near", _near("stall", 18, road=False))], 190, {}),
    ("big_tree", [("harbor_hut", "fountain"),
                  ("big_tree", "adj", {"target": "harbor_hut", "road": False})], 170, {}),
    ("flowerbed", [("cafe", "fountain"),
                   ("flowerbed", "adj", {"target": "cafe", "road": False}),
                   ("harbor_hut", "fountain")], 200, {}),
    ("bench", [("harbor_hut", "fountain"),
               ("stall", "near", _near("harbor_hut", 5)),
               ("bench", "near", _near("harbor_hut", 5, road=False))], 170, {}),
    ("lamp", [("harbor_hut", "fountain"),
              ("stall", "near", _near("harbor_hut", 5)),
              ("lamp", "near", _near("stall", 6, road=False))], 200, {}),
    ("fountain", [], 130, {}),
    ("heart_of_sea", [("harbor_hut", "fountain"),
                      ("stall", "near", _near("harbor_hut", 5)),
                      ("heart_of_sea", "near", _near("harbor_hut", 18, road=False))], 210, {"playthrough": 2}),
    ("road", [("harbor_hut", "fountain"),
              ("stall", "near", _near("harbor_hut", 5))], 140, {"road_case": True}),
]


def build_singles():
    cases = []
    for bid, steps, ticks, extra in SINGLES:
        extra = dict(extra)
        road_case = extra.pop("road_case", False)
        name = "b_" + bid
        if road_case:
            c = Case(name, f"road case: road blocks, connectivity and daily settlement", free_mode=False)
        else:
            c = Case(name, f"single building mechanics: {bid}", free_mode=True, funds=1000000, **extra)
        for st in steps:
            run_step(c, st)
        c.run(ticks)
        cases.append(c)
    return cases
