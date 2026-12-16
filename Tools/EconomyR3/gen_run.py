"""Build all fixtures from the reference engine and write one JSON per case."""
import json
import os
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

from gen_fixtures import OUTDIR  # noqa: E402
from gen_singles import build_singles  # noqa: E402
from gen_specials import build_specials  # noqa: E402
from gen_games import build_games  # noqa: E402


def main(only=None):
    os.makedirs(OUTDIR, exist_ok=True)
    t0 = time.time()
    cases = []
    if only:
        names = set(only)
    else:
        names = None
    builders = [("singles", build_singles), ("specials", build_specials), ("games", build_games)]
    index = []
    for label, fn in builders:
        group = fn()
        for c in group:
            if names is not None and c.name not in names:
                continue
            d = c.to_dict()
            path = os.path.join(OUTDIR, c.name + ".json")
            with open(path, "w", encoding="utf-8", newline="\n") as f:
                json.dump(d, f, ensure_ascii=False, separators=(",", ":"))
            size = os.path.getsize(path)
            exp = d["expected"]
            summ = exp.get("summary")
            extra = ""
            if summ:
                extra = (f" final_funds={summ['final_funds']} final_stock={summ['final_stock']} "
                         f"pop={summ['final_pop']} income={summ['total_income']} "
                         f"heart={summ['heart_built']} true={summ['final_true_buildings']} "
                         f"softlock={summ['softlock']}")
            print(f"{c.name:28s} ticks={d['ticks']:4d} actions={len(d['actions']):3d} "
                  f"daily={len(exp['daily'])} size={size:7d}{extra}")
            index.append({"name": c.name, "desc": c.desc, "ticks": d["ticks"],
                          "actions": len(d["actions"]), "playthrough": d["playthrough"],
                          "restore": d.get("restore_at"), "fps": bool(d.get("fps_check"))})
    if names is None:
        with open(os.path.join(HERE, "fixtures", "index.json"), "w", encoding="utf-8") as f:
            json.dump({"schema": "economy-r3-fixture-index-1", "cases": index}, f, ensure_ascii=False, indent=1)
    print(f"done {len(index)} cases in {time.time() - t0:.1f}s")


if __name__ == "__main__":
    main(sys.argv[1:] or None)
