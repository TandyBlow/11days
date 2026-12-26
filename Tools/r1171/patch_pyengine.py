# -*- coding: utf-8 -*-
"""R11.7.1: port plaza rules into econlab/engine.py (can_place, road root seeds, walk-through-plaza routes)."""
from pathlib import Path

p = Path(__file__).resolve().parents[2] / "Tools/EconomyR3/econlab/engine.py"
s = p.read_text(encoding="utf-8")


def rep(a, b):
    global s
    assert a in s, a[:80]
    s = s.replace(a, b, 1)


if "fountain_zone" not in s:
    i = s.find("import ")
    s = s[:i] + "from . import fountain_zone as fz\n" + s[i:]

rep('''        if d.get("limit"):
            n = sum(1 for b in self.buildings if b.bid == bid and b.uid != ignore_uid)
            if n >= d["limit"]:
                return False
        cat = d["cat"]''', '''        if d.get("limit"):
            n = sum(1 for b in self.buildings if b.bid == bid and b.uid != ignore_uid)
            if n >= d["limit"]:
                return False
        if bid != "fountain" and fz.hits_plaza(x, y, w, h):
            return False
        cat = d["cat"]''')

old_seed = s[s.find("    def _root_seed_indices(self, f):"):s.find("    def _road_adj_live(self, b):")]
new_seed = '''    def _root_seed_indices(self, f):
        W, H = self.w, self.h
        ra = self.road_at
        seeds = []
        for x in range(fz.CENTER_X - fz.RADIUS - 2, fz.CENTER_X + fz.RADIUS + 2):
            for y in range(fz.CENTER_Y - fz.RADIUS - 2, fz.CENTER_Y + fz.RADIUS + 2):
                if x < 0 or y < 0 or x >= W or y >= H:
                    continue
                i = y * W + x
                if ra[i] >= 0 and (fz.is_plaza_cell(x, y) or fz.is_adjacent_to_plaza(x, y)):
                    seeds.append(i)
        return seeds

'''
assert old_seed.startswith("    def _root_seed_indices")
s = s.replace(old_seed, new_seed, 1)

old_hub = s[s.find("            # 喷泉广场作为路网枢纽"):s.find("            shop_maps = []")]
s = s.replace(old_hub, "", 1)

rep('''                        if i in hub and di + hub_jump <= limit:
                            ndh = di + hub_jump
                            for hc in hub:
                                if ndh < dget(dist, hc, INF):
                                    dist[hc] = ndh
                                    buckets[ndh].append(hc)
                        if nd > limit:
                            continue
                        x = i % W
                        y = i // W
                        if x > 0:
                            j = i - 1
                            if j in root and nd < dget(dist, j, INF):
                                dist[j] = nd
                                buckets[nd].append(j)
                        if x + 1 < W:
                            j = i + 1
                            if j in root and nd < dget(dist, j, INF):
                                dist[j] = nd
                                buckets[nd].append(j)
                        if y > 0:
                            j = i - W
                            if j in root and nd < dget(dist, j, INF):
                                dist[j] = nd
                                buckets[nd].append(j)
                        if y + 1 < H:
                            j = i + W
                            if j in root and nd < dget(dist, j, INF):
                                dist[j] = nd
                                buckets[nd].append(j)''', '''                        if nd > limit:
                            continue
                        x = i % W
                        y = i // W
                        if x > 0:
                            j = i - 1
                            if (j in root or fz.is_plaza_cell(x - 1, y)) and nd < dget(dist, j, INF):
                                dist[j] = nd
                                buckets[nd].append(j)
                        if x + 1 < W:
                            j = i + 1
                            if (j in root or fz.is_plaza_cell(x + 1, y)) and nd < dget(dist, j, INF):
                                dist[j] = nd
                                buckets[nd].append(j)
                        if y > 0:
                            j = i - W
                            if (j in root or fz.is_plaza_cell(x, y - 1)) and nd < dget(dist, j, INF):
                                dist[j] = nd
                                buckets[nd].append(j)
                        if y + 1 < H:
                            j = i + W
                            if (j in root or fz.is_plaza_cell(x, y + 1)) and nd < dget(dist, j, INF):
                                dist[j] = nd
                                buckets[nd].append(j)''')
p.write_text(s, encoding="utf-8")
print("engine patched", s.count("fz."))
