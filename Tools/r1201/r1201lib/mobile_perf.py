# -*- coding: utf-8 -*-
"""Phase 10: mobile operation cadence model and isolated compute benchmarks (desktop Python, not mobile)."""
import copy
import io
import json
import math
import os
import random
import sys
import time
from collections import Counter, defaultdict

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))

from r1201lib import common as C  # noqa: E402
from r1201lib import districts as D  # noqa: E402
from r1201lib import memory as MEM  # noqa: E402
from r1201lib.sim_ext import sim_from_config, make_r1201_sim  # noqa: E402
from r120lib.policies import TownStrategy  # noqa: E402

PHASE10_DIR = os.path.join(C.WORK, "phase10")
CADENCES = [3, 5, 8, 10, 15, 20]
STRATS = ["balanced", "needs", "redevelopment", "move_loop", "demolish50"]
SEEDS = [1101, 1102, 1103]

# Real-player operation mix (each slot = one real operation after `cadence` seconds).
REAL_MIX = [("build", 0.42), ("menu", 0.16), ("hesitate", 0.14), ("cancel", 0.05),
            ("camera", 0.09), ("misclick", 0.05), ("replan", 0.06), ("need_open", 0.03)]


class _Noop(TownStrategy):
    def __init__(self):
        super().__init__("idle", skill="optimizer", seed=0)

    def act(self, sim):
        self.call_n += 1


def run_cadence_job(job):
    t0 = time.time()
    try:
        cadence = float(job["cadence"])
        strat_kind = job["strategy"]
        seed = int(job["seed"])
        sim = sim_from_config("B1")
        need = D.NeedSystem(**{
            "partition": "D2", "generation": "B", "cap": 2, "duration": 2, "reward": "mixed",
            "funds_amount": 300.0, "ongoing_pct": 0.05, "ongoing_days": 2, "memory_pts": 1,
            "mixed_funds": 150.0, "mixed_ongoing_pct": 0.04}) if strat_kind == "needs" else None
        if need is not None:
            strat = D.NeedSolverStrategy("balanced", system=need, seed=seed, skill="optimizer", quota=2)
        elif strat_kind == "redevelopment":
            strat = TownStrategy("redevelopment", skill="optimizer", seed=seed)
        elif strat_kind in ("move_loop", "demolish50"):
            from r1201lib import econ2
            strat = econ2.make_strategy({"name": strat_kind, "base": "balanced", "skill": "optimizer",
                                         "seed": seed, "mode": strat_kind})
        else:
            strat = TownStrategy("balanced", skill="optimizer", seed=seed)
        strat.bind(sim)
        noop = _Noop()
        rng = random.Random(seed * 1000 + int(cadence))
        names = [m[0] for m in REAL_MIX]
        cum = []
        acc = 0.0
        for _, w in REAL_MIX:
            acc += w
            cum.append(acc)
        total = int(sim.rules["days"]) * int(sim.rules["day_seconds"])
        day_seconds = int(sim.rules["day_seconds"])
        slots = []
        tnext = cadence
        while tnext < total - 1e-9:
            slots.append(tnext)
            tnext += cadence
        slot_i = 0
        counts = Counter()
        daily = defaultdict(lambda: Counter())
        day_builds = defaultdict(int)
        day_moves = defaultdict(int)
        day_dem = defaultdict(int)
        day_ops = defaultdict(int)
        day_needs_open = {}
        day_pressure = defaultdict(int)
        win_pressure = defaultdict(int)
        last_replan_buildings = 0
        buildings_per_replan = []
        pressure_slots = 0
        cur_day_open = 0
        while sim.t < total - 1e-9:
            # run sim to next scheduled real operation
            while sim.t < total - 1e-9 and (slot_i >= len(slots) or sim.t < slots[slot_i] - 1e-9):
                if sim.t % day_seconds == 0:
                    if sim.day > 1:
                        pass
                    if need is not None:
                        need.on_day_start(sim)
                sim._tick(noop)
            if slot_i >= len(slots):
                break
            slot_t = slots[slot_i]
            slot_i += 1
            if abs(sim.t - slot_t) > 1.5:
                # tick granularity may jump; only execute if slot is close to current time
                if sim.t > slot_t + 2.0:
                    continue
            r = rng.random()
            kind = names[-1]
            for nm, c in zip(names, cum):
                if r <= c:
                    kind = nm
                    break
            day = int(sim.day)
            counts["real_ops"] += 1
            day_ops[day] += 1
            high = (need is not None and len(need.open) >= 2) or (sim.funds < 40)
            if high:
                pressure_slots += 1
                counts["pressure_ops"] += 1
                day_pressure[day] += 1
                win_pressure[int(slot_t // 30)] += 1
            if kind == "build":
                nb0 = len([b for b in sim.buildings if not b.is_road])
                uids0 = set(b.uid for b in sim.buildings)
                pos0 = {b.uid: (b.x, b.y) for b in sim.buildings}
                if hasattr(strat, "last_need_id"):
                    strat.last_need_id = None
                ok = strat._one_action(sim)
                uids1 = set(b.uid for b in sim.buildings)
                new_ids = uids1 - uids0
                removed_ids = uids0 - uids1
                moved_ids = [u for u in (uids0 & uids1)
                             if (sim.by_uid[u].x, sim.by_uid[u].y) != pos0[u]]
                if moved_ids:
                    counts["moves"] += len(moved_ids)
                    day_moves[day] += len(moved_ids)
                if removed_ids:
                    counts["demolishes"] += len(removed_ids)
                    day_dem[day] += len(removed_ids)
                nb1 = len([b for b in sim.buildings if not b.is_road])
                if need is not None and getattr(strat, "last_need_id", None) is not None and ok:
                    new_bs = [b for b in sim.buildings if b.uid in new_ids]
                    need.mark_solver_action(sim, strat.last_need_id, new_bs)
                    counts["need_actions"] += 1
                if ok:
                    counts["pure_commands"] += 1
                    counts["build_cmds"] += 1
                    if nb1 > nb0:
                        counts["buildings_added"] += (nb1 - nb0)
                        day_builds[day] += (nb1 - nb0)
                else:
                    counts["failed_commands"] += 1
                    if sim.funds < 60:
                        counts["wait_for_funds"] += 1
                        daily[day]["wait_for_funds"] += 1
            elif kind == "menu":
                counts["menu_opens"] += 1
            elif kind == "hesitate":
                counts["hesitate"] += 1
            elif kind == "cancel":
                counts["cancel"] += 1
            elif kind == "camera":
                counts["camera_moves"] += 1
            elif kind == "misclick":
                counts["misclick"] += 1
                counts["failed_commands"] += 1
            elif kind == "replan":
                counts["replans"] += 1
                ncur = len([b for b in sim.buildings if not b.is_road and b.state == 1])
                buildings_per_replan.append(ncur - last_replan_buildings)
                last_replan_buildings = ncur
                if need is not None:
                    day_needs_open[day] = len(need.open)
            elif kind == "need_open":
                counts["need_menu_opens"] += 1
            daily[day]["menu_opens"] += (1 if kind == "menu" else 0)
            daily[day]["need_open"] += (1 if kind == "need_open" else 0)
            daily[day]["misclick"] += (1 if kind == "misclick" else 0)
            daily[day]["replan"] += (1 if kind == "replan" else 0)
        if need is not None:
            need.finalize(sim)
        sim._finalize_game()
        row = C.summarize(sim, strat, t0, full=False)
        row.pop("counts", None)
        row.pop("first_build_day", None)
        _sd = sim.summary_data
        row["waiting_ticks"] = int(_sd.get("wait_broke", 0) + _sd.get("wait_can_buy", 0))
        row["idle_ticks"] = int(_sd.get("idle_ticks", 0))
        row["saving_ticks"] = int(_sd.get("saving_ticks", 0))
        open_needs_end = len(need.open) if need is not None else 0
        max_sim = need.max_simultaneous if need is not None else 0
        nsum = need.summary() if need is not None else {}
        completed = nsum.get("completed", 0)
        for _k in ("moves", "demolishes", "need_actions"):
            counts[_k] += 0
        row.update(dict(counts))
        row.update({"cadence": cadence, "strategy": strat_kind, "seed": seed, "valid": True, "error": None,
                    "day_seconds_assumed": day_seconds,
                    "daily_ops_mean": round(counts["real_ops"] / 9.0, 2),
                    "daily_builds_mean": round(counts["buildings_added"] / 9.0, 2),
                    "daily_pure_cmds_mean": round(counts["pure_commands"] / 9.0, 2),
                    "daily_moves_mean": round(counts["moves"] / 9.0, 2),
                    "daily_demolishes_mean": round(counts["demolishes"] / 9.0, 2),
                    "daily_menu_opens_mean": round(counts["menu_opens"] / 9.0, 2),
                    "daily_need_actions_mean": round(counts["need_actions"] / 9.0, 2),
                    "daily_need_menu_opens_mean": round(counts["need_menu_opens"] / 9.0, 2),
                    "peak_pressure_window_ops": max(win_pressure.values()) if win_pressure else 0,
                    "peak_pressure_window_start_s": (max(win_pressure.items(), key=lambda kv: kv[1])[0] * 30) if win_pressure else None,
                    "peak_pressure_day": max(day_pressure.items(), key=lambda kv: kv[1])[0] if day_pressure else None,
                    "peak_pressure_day_ops": max(day_pressure.values()) if day_pressure else 0,
                    "day9_coverage": row.get("coverage_total"),
                    "daily_builds_json": json.dumps({str(k): v for k, v in sorted(day_builds.items())}),
                    "daily_ops_json": json.dumps({str(k): v for k, v in sorted(day_ops.items())}),
                    "buildings_per_replan_mean": round(C.mean(buildings_per_replan), 2) if buildings_per_replan else None,
                    "high_pressure_share": round(pressure_slots / max(1, counts["real_ops"]), 3),
                    "needs_created": nsum.get("needs_created", 0), "needs_completed": completed,
                    "needs_completed_natural": nsum.get("completed_natural", 0),
                    "needs_completed_active": nsum.get("completed_active", 0),
                    "needs_expired": nsum.get("expired", 0),
                    "needs_max_simultaneous": max_sim, "needs_open_at_end": open_needs_end,
                    "wall_s": round(time.time() - t0, 2),
                    "daily_pressure_json": json.dumps({str(k): v for k, v in sorted(day_pressure.items())})})
        row.pop("counts", None)
        return row
    except Exception as e:
        import traceback
        return {"valid": False, "error": str(e), "trace": traceback.format_exc()[-400:], "cadence": job.get("cadence"),
                "strategy": job.get("strategy"), "seed": job.get("seed")}


def cadence_jobs():
    jobs = []
    for cad in CADENCES:
        for st in STRATS:
            for sd in SEEDS:
                jobs.append({"job_id": "cad_%s_%s_%d" % (cad, st, sd), "cadence": cad, "strategy": st, "seed": sd})
    return jobs


# ---------------- isolated compute benchmarks ----------------
def _synthetic_sim(n_buildings, dense_roads=False):
    sim = make_r1201_sim(flags={"m1": True, "m2": "C", "m3": False, "m4": True},
                         params={"m1": {"trigger": "C", "c_dist": 12, "stack_mode": "independent_cap"},
                                 "m2": {"range": 20, "halflife": 10.0, "decay": "exp"}}, tutorial=False)
    W, H, legal = C.legal_cells()
    from r120lib import baseline
    plaza = set(baseline.PLAZA_CELLS)
    cells = sorted(legal)
    occ_used = set()
    placed = 0
    want = ["farm", "row_house", "stilt_house", "bakery", "grocery", "garden_cabin", "cafe", "flower_shop",
            "well", "clinic", "big_tree", "bench", "lamp", "flowerbed"]
    bids = [b for b in want if b in sim.by_id]
    small = sorted([b for b, d in sim.by_id.items()
                    if b != "fountain" and d.get("cat") != "road" and not b.startswith("r61_")
                    and int(d.get("w", 9)) * int(d.get("h", 9)) <= 4],
                   key=lambda b: (int(sim.by_id[b]["w"]) * int(sim.by_id[b]["h"]), b))
    tiny = (small[:4] or ["well", "bench"])
    bi = 0
    # roads first: a grid of road cells in free cells
    road_target = (int(n_buildings * 1.5) if dense_roads else max(8, n_buildings // 5))
    r_placed = 0
    for c in cells:
        if r_placed >= road_target:
            break
        y, x = divmod(c, W)
        if (x, y) in plaza:
            continue
        try:
            b = sim.place("road", x, y, free=True, quiet=True, active=True)
        except Exception:
            b = None
        if b is not None:
            r_placed += 1
    # buildings
    guard = 0
    while placed < n_buildings and guard < 20000:
        guard += 1
        bid = bids[bi % len(bids)]
        bi += 1
        d = sim.by_id[bid]
        w, h = int(d["w"]), int(d["h"])
        placed_ok = False
        for _ in range(40):
            c = cells[(guard * 37 + _ * 131 + bi * 17) % len(cells)]
            y, x = divmod(c, W)
            if x + w > W or y + h > H:
                continue
            try:
                if not sim.can_place(bid, x, y):
                    continue
                b = sim.place(bid, x, y, free=True, quiet=True, active=True, crop="pumpkin" if bid == "farm" else None)
            except Exception:
                b = None
            if b is not None:
                placed += 1
                placed_ok = True
                break
        if not placed_ok:
            # fallback tiny buildings
            for fb in tiny + ["well", "bench"]:
                if fb not in sim.by_id:
                    continue
                done = False
                for _ in range(60):
                    c = cells[(guard * 53 + _ * 97) % len(cells)]
                    y, x = divmod(c, W)
                    try:
                        if sim.can_place(fb, x, y):
                            b = sim.place(fb, x, y, free=True, quiet=True, active=True)
                            if b is not None:
                                placed += 1
                                done = True
                                break
                    except Exception:
                        pass
                if done:
                    break
    sim.dirty_routes = True
    try:
        sim._recompute()
    except Exception:
        pass
    return sim, placed, r_placed


def _time_fn(fn, repeat=3):
    ts = []
    for _ in range(repeat):
        t0 = time.perf_counter()
        try:
            fn()
        except Exception:
            return None
        ts.append((time.perf_counter() - t0) * 1000.0)
    ts.sort()
    return round(ts[len(ts) // 2], 2)


def benchmarks():
    from r1201lib import battle2 as B
    from r1201lib import combos2
    from r120lib import combos as combos1
    out = []
    for n, dense in [(50, False), (100, False), (200, False), (300, False), (500, False), (200, True), (500, True)]:
        sim, nplaced, nroads = _synthetic_sim(n, dense_roads=dense)
        road_uids = [b.uid for b in sim.buildings if b.is_road]

        def full_recompute():
            sim.dirty_routes = True
            sim._recompute()

        def light_recompute():
            sim.dirty_routes = False
            sim._recompute()

        def partition():
            D.partition_residences(sim, "D2")

        def road_distance():
            sim.dirty_routes = True
            sim._compute_roads()

        def combo_detect():
            try:
                combos1.detect_combos(sim, sim.p.get("m1") or {})
            except Exception:
                combos2.detect_v2(sim, {"rule": "C1", "c_dist": 12, "stack_mode": "independent_cap",
                                        "reward_profile": "current16", "strength": 1.0})

        def service_alloc():
            sim._compute_buffs()

        mem = MEM.MemorySystem(k="K8")

        def memory_update():
            m2 = MEM.MemorySystem(k="K8")
            m2.on_day(sim, 9)

        def place_one():
            for bid in ("flowerbed", "bench", "lamp", "well"):
                for c in sorted(C.legal_cells()[2]):
                    y, x = divmod(c, sim.w)
                    try:
                        if sim.can_place(bid, x, y):
                            sim.place(bid, x, y, free=True, quiet=True, active=True)
                            return
                    except Exception:
                        pass

        def remove_road():
            if road_uids:
                sim.demolish(road_uids[-1], quiet=True)
                sim.dirty_routes = True
                sim._recompute()

        def merge_split():
            # remove a road (split) and restore by placing it back (merge)
            if road_uids:
                uid = road_uids[len(road_uids) // 2]
                b = sim.by_uid.get(uid)
                if b is not None:
                    x, y = b.x, b.y
                    sim.demolish(uid, quiet=True)
                    sim.dirty_routes = True
                    sim._recompute()
                    D.partition_residences(sim, "D2")
                    sim.place("road", x, y, free=True, quiet=True, active=True)
                    sim.dirty_routes = True
                    sim._recompute()

        out.append({
            "n_buildings": nplaced, "n_roads": nroads, "dense_roads": int(dense),
            "full_recompute_ms": _time_fn(full_recompute),
            "light_incremental_ms": _time_fn(light_recompute),
            "district_partition_ms": _time_fn(partition),
            "road_distance_ms": _time_fn(road_distance),
            "combo_detect_ms": _time_fn(combo_detect),
            "service_alloc_ms": _time_fn(service_alloc),
            "memory_update_ms": _time_fn(memory_update),
            "place_one_building_ms": _time_fn(place_one),
            "remove_road_recompute_ms": _time_fn(remove_road),
            "district_split_merge_ms": _time_fn(merge_split),
        })
    return out


def _cold_battle_ms():
    """C# render-free battle run times recorded by Phase 6/7 (desktop, not mobile)."""
    vals = []
    for p in (os.path.join(C.WORK, "phase6", "rows.jsonl"), os.path.join(C.WORK, "phase7", "rows.jsonl")):
        if not os.path.exists(p):
            continue
        for line in io.open(p, encoding="utf-8"):
            try:
                r = json.loads(line)
            except Exception:
                continue
            if r.get("run_ms") is not None:
                vals.append(float(r["run_ms"]))
    if not vals:
        return {"n": 0}
    vals.sort()
    return {"n": len(vals), "mean_ms": round(sum(vals) / len(vals), 1), "p50_ms": round(vals[len(vals) // 2], 1),
            "p95_ms": round(vals[int(len(vals) * 0.95)], 1), "max_ms": round(vals[-1], 1)}


def run_phase10(workers=10):
    C.ensure_dir(PHASE10_DIR)
    jobs = cadence_jobs()
    rows = C.run_jobs("phase10_ops", jobs, "r1201lib.mobile_perf:run_cadence_job", workers=workers, log_every=10)
    C.write_csv(os.path.join(C.RESULTS, "R1201_mobile_ops.csv"), rows)
    bench = benchmarks()
    C.write_csv(os.path.join(C.RESULTS, "R1201_perf_bench.csv"), bench)
    battle = _cold_battle_ms()
    C.jdump(os.path.join(PHASE10_DIR, "battle_ms.json"), battle)
    agg = []
    g = defaultdict(list)
    for r in rows:
        if r.get("valid"):
            g[(r["cadence"], r["strategy"])].append(r)
    for (cad, st), rs in sorted(g.items()):
        agg.append({"cadence": cad, "strategy": st, "n": len(rs),
                    "real_ops_mean": C.mean([r.get("real_ops") for r in rs]),
                    "pure_commands_mean": C.mean([r.get("pure_commands") for r in rs]),
                    "menu_opens_mean": C.mean([r.get("menu_opens") for r in rs]),
                    "hesitate_mean": C.mean([r.get("hesitate") for r in rs]),
                    "cancel_mean": C.mean([r.get("cancel") for r in rs]),
                    "camera_moves_mean": C.mean([r.get("camera_moves") for r in rs]),
                    "misclick_mean": C.mean([r.get("misclick") for r in rs]),
                    "replans_mean": C.mean([r.get("replans") for r in rs]),
                    "failed_commands_mean": C.mean([r.get("failed_commands") for r in rs]),
                    "wait_for_funds_mean": C.mean([r.get("wait_for_funds") for r in rs]),
                    "daily_ops_mean": C.mean([r.get("daily_ops_mean") for r in rs]),
                    "daily_builds_mean": C.mean([r.get("daily_builds_mean") for r in rs]),
                    "buildings_per_replan_mean": C.mean([r.get("buildings_per_replan_mean") for r in rs]),
                    "high_pressure_share": C.mean([r.get("high_pressure_share") for r in rs]),
                    "need_actions_mean": C.mean([r.get("need_actions") for r in rs]),
                    "needs_completed_mean": C.mean([r.get("needs_completed") for r in rs]) or 0,
                    "needs_completed_natural_mean": C.mean([r.get("needs_completed_natural") for r in rs]) or 0,
                    "needs_completed_active_mean": C.mean([r.get("needs_completed_active") for r in rs]) or 0,
                    "needs_expired_mean": C.mean([r.get("needs_expired") for r in rs]) or 0,
                    "needs_max_simultaneous_mean": C.mean([r.get("needs_max_simultaneous") for r in rs]),
                    "final_funds_mean": C.mean([r.get("final_funds") for r in rs]),
                    "net_assets_mean": C.mean([r.get("net_assets") for r in rs]),
                    "final_pop_mean": C.mean([r.get("final_pop") for r in rs]),
                    "coverage_total_mean": C.mean([r.get("coverage_total") for r in rs]),
                    "effective_served_mean": C.mean([r.get("effective_served") for r in rs]),
                    "served_rate_mean": C.mean([r.get("served_rate") for r in rs]),
                    "wait_ticks_mean": C.mean([r.get("waiting_ticks") for r in rs]),
                    "daily_moves_mean": C.mean([r.get("daily_moves_mean") for r in rs]),
                    "daily_demolishes_mean": C.mean([r.get("daily_demolishes_mean") for r in rs]),
                    "daily_menu_opens_mean": C.mean([r.get("daily_menu_opens_mean") for r in rs]),
                    "daily_need_actions_mean": C.mean([r.get("daily_need_actions_mean") for r in rs]),
                    "peak_pressure_window_ops_mean": C.mean([r.get("peak_pressure_window_ops") for r in rs]),
                    "peak_pressure_day_mean": C.mean([r.get("peak_pressure_day") for r in rs]),
                    "peak_pressure_day_ops_mean": C.mean([r.get("peak_pressure_day_ops") for r in rs])})
    C.write_csv(os.path.join(C.RESULTS, "R1201_mobile_ops_agg.csv"), agg)
    lines = ["# R12.0.1 Phase 10：移动端操作节奏与性能基准（摘要）", ""]
    lines.append("说明：操作节奏模型假设 1 模拟秒 = 1 实际秒、1 个游戏日 = 120 秒；玩家每 `cadence` 秒执行 1 次真实操作，"
                 "其中建造指令 42%、看菜单 16%、犹豫 14%、取消 5%、转镜头 9%、误触 5%、重新规划 6%、查看需求 3%。"
                 "`pure_commands` 仅统计实际成功下达的建造/需求指令，`real_ops` 统计全部真实操作。"
                 "本阶段性能数据是桌面 Python 隔离计时，不是手机实测，也禁止用固定倍率换算成手机耗时；未构建 Android、未做真机验收。")
    lines.append("")
    lines.append("| 间隔s | 策略 | 均真实操作/局 | 均纯指令/局 | 均菜单/局 | 均需求动作/局 | 日建造 | 日搬迁 | 日拆除 | 日菜单 | 日需求动作 | 每重规划建筑 | 高压占比 | 峰值30s高压ops | 高压日(ops) | 需求完成(自动/主动/过期) | 资金 | 净资产 | 人口 | 第九日覆盖率 | 有效服务 | 等待ticks |")
    lines.append("|---:|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---|---:|---:|---:|---:|---:|---:|---:|")
    for a in agg:
        def gv(k):
            v = a.get(k)
            return 0 if v in (None, "") else v
        pday = ("-" if a.get("peak_pressure_day_mean") is None
                else "%s(%.1f)" % (a["peak_pressure_day_mean"], gv("peak_pressure_day_ops_mean")))
        lines.append("| %g | %s | %.0f | %.0f | %.0f | %.1f | %.1f | %.1f | %.1f | %.1f | %.1f | %.1f | %.2f | %.1f | %s | %.1f(%.1f/%.1f) | %.0f | %.0f | %.1f | %.3f | %.1f | %.0f |" % (
            gv("cadence"), a["strategy"], gv("real_ops_mean"), gv("pure_commands_mean"), gv("menu_opens_mean"),
            gv("need_actions_mean"), gv("daily_builds_mean"), gv("daily_moves_mean"), gv("daily_demolishes_mean"),
            gv("daily_menu_opens_mean"), gv("daily_need_actions_mean"), gv("buildings_per_replan_mean"),
            gv("high_pressure_share"), gv("peak_pressure_window_ops_mean"), pday,
            gv("needs_completed_mean"), gv("needs_completed_natural_mean"), gv("needs_expired_mean"),
            gv("final_funds_mean"), gv("net_assets_mean"), gv("final_pop_mean"), gv("coverage_total_mean"),
            gv("effective_served_mean"), gv("wait_ticks_mean")))
    lines.append("")
    lines.append("## 隔离计算耗时（桌面 Python，毫秒，3 次中位数；全量重算 vs 仅增益增量、分区、路距、组合检测、服务分配、记忆更新、放置/拆路）")
    lines.append("")
    lines.append("| 建筑 | 道路 | 密集 | 全量重算 | 增量增益 | 分区 | 路距 | 组合检测 | 服务分配 | 记忆更新 | 放一栋 | 拆路重算 | 拆合街区 |")
    lines.append("|---:|---:|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|")
    for b in bench:
        def f(k):
            v = b.get(k)
            return "-" if v is None else "%.2f" % v
        lines.append("| %d | %d | %s | %s | %s | %s | %s | %s | %s | %s | %s | %s | %s |" % (
            b["n_buildings"], b["n_roads"], "是" if b["dense_roads"] else "否", f("full_recompute_ms"),
            f("light_incremental_ms"), f("district_partition_ms"), f("road_distance_ms"), f("combo_detect_ms"),
            f("service_alloc_ms"), f("memory_update_ms"), f("place_one_building_ms"),
            f("remove_road_recompute_ms"), f("district_split_merge_ms")))
    lines.append("")
    lines.append("C# 无渲染战斗（第六/七阶段记录，桌面）：%s" % json.dumps(battle, ensure_ascii=False))
    lines.append("")
    io.open(os.path.join(C.RESULTS, "R1201_mobile_perf_summary.md"), "w", encoding="utf-8", newline="\n").write("\n".join(lines))
    return {"ops_rows": len(rows), "bench_rows": len(bench), "battle": battle}
