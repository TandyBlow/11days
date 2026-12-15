# -*- coding: utf-8 -*-
"""Write the interactive verification plan (start layout with road only + shot plan with interactDir)."""
import json
from pathlib import Path

root = Path(__file__).resolve().parents[2]
out = root / "_simshots/r53/interact"
out.mkdir(parents=True, exist_ok=True)


def item(name, x, y, state=3, stock=0):
    return {"buildingName": name, "gridX": x, "gridY": y, "currentState": state, "timer": 10.0,
            "stockCounter": stock, "cropType": 1, "constructionStage": -1, "rotation": 0}


layout = {"version": 1, "buildings": [item("Road_01", 40, y) for y in range(30, 55, 2)]}
lp = out / "start_layout.json"
lp.write_text(json.dumps(layout, ensure_ascii=False, indent=1), encoding="utf-8")
plan = {"outDir": out.resolve().as_posix(), "shots": [], "stopPlayWhenDone": True,
        "interactDir": out.resolve().as_posix(), "interactLayout": lp.resolve().as_posix()}
(out / "shotplan.json").write_text(json.dumps(plan, ensure_ascii=False, indent=1), encoding="utf-8")
print("ok", out)
