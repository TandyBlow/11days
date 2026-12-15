# -*- coding: utf-8 -*-
import json
from pathlib import Path

root = Path(__file__).resolve().parents[2] / "_simshots/r53"
w, c = root / "warp04", root / "clean04"
(c / "layouts").mkdir(parents=True, exist_ok=True)
d = json.loads((w / "layouts/r53_warp04_8x8_single.json").read_text(encoding="utf-8"))
d["buildings"][0]["buildingName"] = "r53_clean04_8x8"
(c / "layouts/r53_clean04_8x8_single.json").write_text(json.dumps(d, ensure_ascii=False, indent=1), encoding="utf-8")
shots = json.loads((w / "shotplan.json").read_text(encoding="utf-8"))
s0 = [s for s in shots["shots"] if s["name"] == "single_8x8"][0]
s1 = dict(s0)
s1["name"] = "single_8x8_clean"
s1["grid"] = False
s1["layout"] = (c / "layouts/r53_clean04_8x8_single.json").resolve().as_posix()
plan = {"outDir": c.resolve().as_posix(), "shots": [s1], "stopPlayWhenDone": True}
(c / "shotplan.json").write_text(json.dumps(plan, ensure_ascii=False, indent=1), encoding="utf-8")
print("ok", plan["outDir"])
