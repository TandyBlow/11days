# -*- coding: utf-8 -*-
"""Stage R12.1.3 UI feature evidence: combo/status/kira charts and copies."""
import csv, hashlib, json, shutil
from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
NAME = (ROOT / "_r1213/delivery_final/_current.txt").read_text(encoding="utf-8-sig").strip()
D = ROOT / "_r1213/delivery_final" / NAME
RES = ROOT / "Assets/Resources/R1213"


def sha(p):
    return hashlib.sha256(p.read_bytes()).hexdigest()


def main():
    rules = json.loads((ROOT / "Assets/Resources/EconomyR3/r12_rules.json").read_text(encoding="utf-8-sig"))
    # 02 combo
    p02 = D / "02_组合图鉴与提示"
    (p02 / "badges_256").mkdir(parents=True, exist_ok=True)
    with (p02 / "R1213_combo_rules.csv").open("w", newline="", encoding="utf-8-sig") as f:
        w = csv.writer(f)
        w.writerow(["id", "name", "members", "rewards", "effect", "desc", "badge_file", "badge_sha256", "badge_size"])
        for c in rules["combos"]:
            src = RES / "Combo" / (c["id"] + ".png")
            dst = p02 / "badges_256" / src.name
            shutil.copy2(src, dst)
            w.writerow([c["id"], c["name"], "|".join(c["members"]), json.dumps(c["rewards"], ensure_ascii=False),
                        c["effect"], c["desc"], str(dst.relative_to(ROOT)).replace("\\", "/"), sha(src), "256x256"])

    # 03 status
    p03 = D / "03_建筑状态提示"
    (p03 / "icons_128").mkdir(parents=True, exist_ok=True)
    notes = {
        "work": ("ER3Engine.StatusEntriesOf: state==0", "used", "施工中，phase=true，远景先隐藏"),
        "road_off": ("ER3Engine.StatusEntriesOf: road/未接路/未接喷泉", "used", "severity 100，最高优先"),
        "stock_empty": ("ER3Engine.StatusEntriesOf: shortage/缺货/仓库没货", "used", "severity 90/95，按缺粮/商店/仓库中文区分"),
        "low_visits": ("ER3Engine.StatusEntriesOf: 无商店/太远/商店忙/无顾客", "used", "severity 70，中文原因按住宅/商店区分"),
        "stock_full": ("ER3Engine.StatusEntriesOf: production 仓库满", "used", "severity 60，仅库存满且近 12s 溢出"),
        "combo": ("R5StatusOverlay: ComboFirstDiscovered", "used", "phase=true，severity 20，短时高亮"),
        "ready": ("R5StatusOverlay: BuildingReady", "used", "phase=true，severity 30，短时高亮"),
        "revenue_up": ("无可靠比较基线", "disabled", "收入上升需要同口径前后对照，当前引擎未暴露稳定基线；暂不启用，避免误报"),
        "revenue_down": ("无可靠比较基线", "disabled", "收入下降需比较基准，当前仅静态/瞬时字段；暂不启用，避免误报"),
    }
    with (p03 / "R1213_status_icon_mapping.csv").open("w", newline="", encoding="utf-8-sig") as f:
        w = csv.writer(f)
        w.writerow(["icon", "file", "sha256", "size", "rule_source", "runtime_status", "note"])
        for src in sorted((RES / "Status").glob("*.png")):
            dst = p03 / "icons_128" / src.name
            shutil.copy2(src, dst)
            ic = src.stem
            w.writerow([ic, str(dst.relative_to(ROOT)).replace("\\", "/"), sha(src), "128x128", notes[ic][0], notes[ic][1], notes[ic][2]])

    # 04 Kira
    p04 = D / "04_琪拉互动"
    for sub in ("Base", "Patch"):
        (p04 / "kira_assets" / sub).mkdir(parents=True, exist_ok=True)
        for src in sorted((RES / "Kira" / sub).glob("*.png")):
            shutil.copy2(src, p04 / "kira_assets" / sub / src.name)
    poses = ["Joy", "Think", "Map", "Sleepy"]
    cell = 150
    chart = Image.new("RGB", (cell * 9, cell * 4), (244, 240, 228))
    dr = ImageDraw.Draw(chart)
    with (p04 / "R1213_kira_pose_day_mapping.csv").open("w", newline="", encoding="utf-8-sig") as f:
        w = csv.writer(f)
        w.writerow(["pose", "day", "base_file", "patch_file", "patch_sha256", "chart_cell"])
        for r, pose in enumerate(poses):
            base = Image.open(RES / "Kira/Base" / (pose + ".png")).convert("RGBA")
            for day in range(1, 10):
                patch_path = RES / "Kira/Patch" / ("%s_D%02d.png" % (pose, day))
                if pose == "Joy" or day <= 1 or not patch_path.exists():
                    comp = base.copy()
                    pf, ps = "", ""
                else:
                    comp = base.copy()
                    patch = Image.open(patch_path).convert("RGBA")
                    pp = patch.load()
                    cp = comp.load()
                    for py in range(100):
                        for px in range(160):
                            c = pp[px, py]
                            if c[3] > 0:
                                cp[240 + px, 350 + py] = c
                    pf, ps = str(patch_path.relative_to(ROOT)).replace("\\", "/"), sha(patch_path)
                thumb = comp.resize((cell, cell), Image.LANCZOS)
                bg = Image.new("RGB", (cell, cell), (244, 240, 228))
                bg.paste(thumb, (0, 0), thumb)
                chart.paste(bg, ((day - 1) * cell, r * cell))
                dr.text(((day - 1) * cell + 3, r * cell + 2), "%s D%d" % (pose, day), fill=(60, 40, 20))
                w.writerow([pose, day, "Assets/Resources/R1213/Kira/Base/%s.png" % pose, pf, ps, "%d,%d" % ((day - 1) * cell, r * cell)])
    chart.save(p04 / "kira_4x9_eye_chart.jpg", quality=90)
    print("ui charts written", D)


if __name__ == "__main__":
    main()
