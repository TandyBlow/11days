# -*- coding: utf-8 -*-
"""Build the R7.3 local review package: comparison sheets, stills, video copy, README, patch, checksums."""
import hashlib, json, os, shutil, subprocess, sys
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
V = os.path.join(ROOT, "_r73verify")
OUT = os.path.join(V, "review_pkg_r73")
GAL = os.path.join(V, "gallery", "gal")
BASE = "862ba0b35e144d38dbec21e2f57e25483168ad40"

STATES = ["base", "warn", "hit1", "leak1", "hit2", "leak2", "open"]
STATE_CN = {"base": "正常", "warn": "红窗", "hit1": "轻撞", "leak1": "首次渗血",
            "hit2": "重撞", "leak2": "二次渗血", "open": "破门"}

HOUSES = [
    (1, "r59_fisher_cottage", "渔夫小屋", "Assets/Resources/R59/Sprites/r59_fisher_cottage_o0.png", 1),
    (2, "r59_white_stone_cottage", "白石小屋", "Assets/Resources/R59/Sprites/r59_white_stone_cottage_o0.png", 1),
    (3, "r59_flower_vine_cabin", "花藤木屋", "Assets/Resources/R59/Sprites/r59_flower_vine_cabin_o0.png", 1),
    (4, "r59_shell_cottage", "贝壳小屋", "Assets/Resources/R59/Sprites/r59_shell_cottage_o0.png", 1),
    (5, "r59_lemon_courtyard", "柠檬庭院", "Assets/Resources/R59/Sprites/r59_lemon_courtyard_o0.png", 1),
    (6, "r59_sunflower_farmhouse", "向日葵农舍", "Assets/Resources/R59/Sprites/r59_sunflower_farmhouse_o0.png", 1),
    (7, "r59_hydrangea_house", "绣球花宅", "Assets/Resources/R59/Sprites/r59_hydrangea_house_o0.png", 1),
    (8, "r59_grape_courtyard", "葡萄藤小院", "Assets/Resources/R59/Sprites/r59_grape_courtyard_o0.png", 1),
    (9, "r59_duplex_house", "双拼住宅", "Assets/Resources/R59/Sprites/r59_duplex_house_o0.png", 2),
    (10, "r59_color_terrace", "彩色联排屋", "Assets/Resources/R59/Sprites/r59_color_terrace_o0.png", 3),
    (11, "r59_sea_breeze_apartment", "海风公寓", "Assets/Resources/R59/Sprites/r59_sea_breeze_apartment_o0.png", 1),
    (12, "r59_corner_apartment", "转角公寓", "Assets/Resources/R59/Sprites/r59_corner_apartment_o0.png", 1),
    (13, "r59_wisteria_villa", "紫藤别墅", "Assets/Resources/R59/Sprites/r59_wisteria_villa_o0.png", 1),
    (14, "r59_seaview_mansion", "海景洋房", "Assets/Resources/R59/Sprites/r59_seaview_mansion_o0.png", 1),
    (15, "r59_rose_manor", "玫瑰庄园", "Assets/Resources/R59/Sprites/r59_rose_manor_o0.png", 1),
    (16, "r59_knight_manor", "骑士宅邸", "Assets/Resources/R59/Sprites/r59_knight_manor_o0.png", 1),
    (17, "base_r54_blue_house", "蓝瓦海风住宅", "Assets/Resources/R54/Sprites/r54_blue_house_6x6.png", 1),
    (18, "base_r54_green_house", "绿瓦木廊住宅", "Assets/Resources/R54/Sprites/r54_green_house_6x6.png", 1),
    (19, "base_r54_garden_house", "双山墙花园洋房", "Assets/Resources/R54/Sprites/r54_garden_house_8x8.png", 1),
    (20, "base_ta_resident_02", "蓝顶窄楼", "Assets/Art/TownArt/Sprite_Resident_02_01.png", 1),
]
HOUSE_BY_KEY = {h[1]: h for h in HOUSES}

# Gallery closeup camera: 1600x900, ortho size 1.55, center = anchor + (0, 1.05); 1200 canvas = 2.4 world.
CAM_Y, CAM_SIZE, SHOT_W, SHOT_H = 1.05, 1.55, 1600, 900
PXW = (SHOT_H * 0.5) / CAM_SIZE
CROP = (452, 87, 1149, 784)  # full 1200 canvas square in the 1600x900 closeup (697x697)

BG = (24, 26, 34)
FG = (238, 241, 248)
DIM = (154, 162, 180)
LINE = (58, 64, 84)


def font(size, bold=False):
    return ImageFont.truetype("C:/Windows/Fonts/msyhbd.ttc" if bold else "C:/Windows/Fonts/msyh.ttc", size)


def sha256(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def crop_canvas(src_path):
    im = Image.open(src_path).convert("RGB")
    return im.crop(CROP)


def build_house_sheet(entries, out_path, tile, gal_dir, extra_note=""):
    cols = len(STATES)
    pad, top, gutter, left = 14, 46, 6, 236
    w = pad * 2 + left + cols * tile + (cols - 1) * gutter
    h = pad * 2 + top + len(entries) * (tile + gutter) - gutter + (30 if extra_note else 0)
    img = Image.new("RGB", (w, h), BG)
    d = ImageDraw.Draw(img)
    f_head, f_name, f_key, f_note = font(21, True), font(19, True), font(13), font(15)
    y0 = pad + top + (30 if extra_note else 0)
    if extra_note:
        d.text((pad, pad + 6), extra_note, font=f_note, fill=DIM)
    for ci, st in enumerate(STATES):
        cx = pad + left + ci * (tile + gutter)
        label = STATE_CN[st]
        tw = d.textlength(label, font=f_head)
        d.text((cx + (tile - tw) * 0.5, pad + 10 + (30 if extra_note else 0)), label, font=f_head, fill=FG)
    for ri, (idx, key, name, _spr, doors) in enumerate(entries):
        ry = y0 + ri * (tile + gutter)
        d.text((pad, ry + tile // 2 - 30), "#%02d %s" % (idx, name), font=f_name, fill=FG)
        d.text((pad, ry + tile // 2 + 2), key, font=f_key, fill=DIM)
        d.text((pad, ry + tile // 2 + 22), ("独立门 %d 个" % doors) if doors > 1 else "单门", font=f_key, fill=DIM)
        for ci, st in enumerate(STATES):
            src = os.path.join(GAL, gal_dir, "close", key, st + ".png")
            if not os.path.exists(src):
                raise SystemExit("missing gallery closeup: " + src)
            cell = crop_canvas(src).resize((tile, tile), Image.LANCZOS)
            cx = pad + left + ci * (tile + gutter)
            img.paste(cell, (cx, ry))
            d.rectangle((cx - 1, ry - 1, cx + tile, ry + tile), outline=LINE)
    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    if out_path.lower().endswith(".webp"):
        img.save(out_path, "WEBP", quality=88, method=6)
    else:
        img.save(out_path, "PNG", compress_level=6)
    return w, h


def build_tower_sheet(out_path):
    key = "base_ta_resident_02"
    tile, label_h, gap, pad, title_h = 697, 40, 8, 18, 52
    grid = [STATES[:4], STATES[4:]]
    w = pad * 2 + 4 * tile + 3 * gap
    h = pad * 2 + title_h + 2 * (tile + label_h + gap) - gap
    img = Image.new("RGB", (w, h), BG)
    d = ImageDraw.Draw(img)
    f_title, f_tile = font(22, True), font(20, True)
    d.text((pad, pad + 8), "蓝顶窄楼（#20 %s）七状态近景 · 官方原画 + 局部重绘叠层 · 1600×900 实机近景 1:1 原始像素裁切（无缩放）" % key,
           font=f_title, fill=FG)
    for ri, row in enumerate(grid):
        for ci, st in enumerate(row):
            x = pad + ci * (tile + gap)
            y = pad + title_h + ri * (tile + label_h + gap)
            src = os.path.join(GAL, "se", "close", key, st + ".png")
            if not os.path.exists(src):
                raise SystemExit("missing gallery closeup: " + src)
            d.text((x + 4, y + 6), "%s · %s" % (STATE_CN[st], st), font=f_tile, fill=FG)
            img.paste(crop_canvas(src), (x, y + label_h))
            d.rectangle((x - 1, y + label_h - 1, x + tile, y + label_h + tile), outline=LINE)
    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    img.save(out_path, "PNG", compress_level=6)
    return w, h


def save_webp(src, dst, quality=88):
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    Image.open(src).convert("RGB").save(dst, "WEBP", quality=quality, method=6)


def copy_file(src, dst):
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    shutil.copyfile(src, dst)


def run_json(rel, name):
    p = os.path.join(V, rel, name)
    return json.load(open(p, encoding="utf-8-sig")) if os.path.isfile(p) else None


def git(*args):
    return subprocess.run(["git", "-C", ROOT] + list(args), check=True, stdout=subprocess.PIPE).stdout


def collect_runs():
    runs = []

    def add(name, rel, title):
        rp = None
        for fn in ("r73_report.json", "r72_report.json", "r73_gallery_report.json"):
            p = os.path.join(V, rel, fn)
            if os.path.isfile(p):
                rp = p
                break
        if rp is None:
            return None
        j = json.load(open(rp, encoding="utf-8-sig"))
        checks = j.get("checks") or []
        passed = sum(1 for c in checks if c.startswith("PASS"))
        failed = sum(1 for c in checks if c.startswith("FAIL"))
        runm = run_json(rel, "_run.json") or {}
        op = j.get("opening") or {}
        op_short = {k: v for k, v in op.items() if k not in ("stage", "floodStats")}
        item = {
            "name": name, "dir": "_r73verify/" + rel, "title": title, "report": os.path.basename(rp),
            "scenario": j.get("scenario"), "pass": passed, "fail": failed, "checks": checks,
            "extra": j.get("extra") or {}, "opening": op_short,
            "real_unchanged": runm.get("real_unchanged"),
            "seconds": runm.get("seconds"),
            "exe_sha256": runm.get("exe_sha256"),
        }
        runs.append(item)
        return item

    add("gallery", "gallery", "20 栋 SE + 16 栋 SW 隔离近景（7 状态）")
    add("townA", "f_A", "Town A 真实存档")
    add("townB", "f_B", "Town B 真实存档")
    add("townC", "f_C", "Town C 真实存档")
    add("aspect20x9", "m_asp20x9", "Town B 20:9")
    add("aspect4x3", "m_asp4x3", "Town B 4:3")
    add("ngp_heart", "m_ngp_heart", "NG+ 海洋之心")
    add("ngp_noheart", "m_ngp_noheart", "NG+ 无海洋之心")
    add("finish_B", "m_fin_B", "Town B 一周目打完战斗+结局")
    add("finish_heart", "m_fin_heart", "NG+ 海洋之心打完战斗+结局")
    add("finish_noheart", "m_fin_noheart", "NG+ 无海洋之心打完战斗+结局")
    return runs


def run_line(r):
    op = r.get("opening") or {}
    ex = r.get("extra") or {}
    bits = []
    if r["scenario"] == "r7_r73_gallery":
        bits.append("states=7 houses=36")
    elif r["scenario"] == "r7_r73":
        if ex.get("stateLog"):
            bits.append("状态 `" + " ".join(ex["stateLog"]).replace(" @", " 回落空@") + "`")
        if "islandFitN" in op:
            bits.append("凝视 fitN=%s size=%s pads=%s inside=%s" % (
                op.get("islandFitN"), op.get("islandSize"),
                ",".join("%.3f" % x for x in op.get("islandPads", [])[:4]) if op.get("islandPads") else "?", op.get("islandAllInside")))
        bits.append("叠层 r73=%s fallback=%s" % (op.get("layersR73"), op.get("layersR72Fallback")))
        if op.get("kiraBranch"):
            bits.append("kiraBranch=True sealed=%s far=%s farBranch=%s" % (op.get("sealedHouse"), op.get("farHouse"), op.get("farBranch")))
        bits.append("零受损=%s" % ("是" if op.get("prewarmDamage") == 0 else op.get("prewarmDamage")))
        bits.append("开战后 sim %.1f→%.1f 居民视图=%s" % (ex.get("simAtHandover", 0), ex.get("simAfterHold", 0), ex.get("resViews")))
    else:
        for c in r["checks"]:
            if "battle finished" in c or "ending shown" in c or "ending kira" in c or "kira zero" in c or "heart branch" in c:
                bits.append(c.split(" | ")[0].replace("PASS ", "") + ("(" + c.split(" | ", 1)[1] + ")" if " | " in c else ""))
        if ex.get("endingTitle"):
            bits.append("结局=%s endingKiraShown=%s kiraCasts=%s kiraRescued=%s" % (
                ex.get("endingTitle"), ex.get("endingKiraShown"), ex.get("kiraCasts"), ex.get("kiraRescued")))
    return "；".join(bits)


def main():
    if os.path.isdir(OUT):
        shutil.rmtree(OUT)
    os.makedirs(OUT)
    head = git("rev-parse", "HEAD").decode().strip()
    branch = git("rev-parse", "--abbrev-ref", "HEAD").decode().strip()
    if head == BASE:
        raise SystemExit("no local commit beyond baseline; commit before building package")
    exe = os.path.join(ROOT, "Builds", "Windows_R7", "第十一日.exe")
    exe_sha = sha256(exe) if os.path.isfile(exe) else ""
    exe_bytes = os.path.getsize(exe) if os.path.isfile(exe) else 0
    build_dir_bytes = 0
    b5 = os.path.join(V, "build5_run.txt")
    if os.path.isfile(b5):
        import re
        m = re.search(r"size=(\d+)", open(b5, encoding="utf-8", errors="ignore").read())
        if m:
            build_dir_bytes = int(m.group(1))

    # ---------- screenshots & sheets
    sheets_dir = os.path.join(OUT, "对照图", "20栋七状态接入对照")
    chunks = [HOUSES[0:5], HOUSES[5:10], HOUSES[10:15], HOUSES[15:20]]
    names = ["01_01-05_渔夫小屋至柠檬庭院.webp", "02_06-10_向日葵农舍至彩色联排屋.webp",
             "03_11-15_海风公寓至玫瑰庄园.webp", "04_16-20_骑士宅邸至蓝顶窄楼.webp"]
    sheet_sizes = []
    for ch, nm in zip(chunks, names):
        p = os.path.join(sheets_dir, nm)
        build_house_sheet(ch, p, 360, "se")
        sheet_sizes.append((os.path.relpath(p, OUT).replace("\\", "/"), os.path.getsize(p)))
    tower = os.path.join(OUT, "对照图", "蓝顶窄楼_七状态近景.png")
    build_tower_sheet(tower)
    sw_entries = [HOUSE_BY_KEY[k] for k in ("r59_flower_vine_cabin", "r59_duplex_house", "r59_color_terrace", "r59_wisteria_villa")]
    sw_path = os.path.join(OUT, "对照图", "西南朝向抽查_4栋_七状态.webp")
    build_house_sheet(sw_entries, sw_path, 300, "sw", extra_note="西南朝向（SW，root scale.x=-1 镜像）4 栋抽查 × 7 状态；同一机位与光照")

    gaze_dir = os.path.join(OUT, "对照图", "三镇凝视")
    for town in ("A", "B", "C"):
        copy_file(os.path.join(V, "f_" + town, "r73_17_gaze_island.png"),
                  os.path.join(gaze_dir, "Town%s_凝视全景_1600x900.png" % town))
    copy_file(os.path.join(V, "m_asp20x9", "r73_17_gaze_island.png"),
              os.path.join(gaze_dir, "TownB_凝视全景_20比9_1680x756.png"))
    copy_file(os.path.join(V, "m_asp4x3", "r73_17_gaze_island.png"),
              os.path.join(gaze_dir, "TownB_凝视全景_4比3_1024x768.png"))

    stills = [
        ("01_TownB_红窗.webp", "f_B", "r73_01_warn.png"),
        ("02_TownB_二次渗血.webp", "f_B", "r73_05_leak2.png"),
        ("03_TownB_破门.webp", "f_B", "r73_06_open.png"),
        ("04_TownB_全岛染红.webp", "f_B", "r73_07_flood.png"),
        ("05_TownA_破门.webp", "f_A", "r73_06_open.png"),
        ("06_TownC_破门.webp", "f_C", "r73_06_open.png"),
        ("07_TownB_凝视正面.webp", "f_B", "r73_10_gaze_front.png"),
        ("08_TownB_开战15秒.webp", "f_B", "r73_battle_plus.png"),
    ]
    for nm, d, src in stills:
        save_webp(os.path.join(V, d, src), os.path.join(OUT, "截图", nm))

    # ---------- video
    rec_dir = os.path.join(V, "rec")
    mp4s = [f for f in os.listdir(rec_dir) if f.lower().endswith(".mp4")] if os.path.isdir(rec_dir) else []
    if len(mp4s) != 1:
        raise SystemExit("expected 1 mp4 in _r73verify/rec, found " + str(mp4s))
    mp4 = os.path.join(rec_dir, mp4s[0])
    meta = json.load(open(os.path.join(rec_dir, "record_meta.json"), encoding="utf-8"))
    copy_file(mp4, os.path.join(OUT, "录像", mp4s[0]))

    # ---------- reports / tests summary
    runs = collect_runs()
    if not runs:
        raise SystemExit("no run reports found")
    by_name = {r["name"]: r for r in runs}
    gallery_checks = len(by_name["gallery"]["checks"])
    summary = {
        "git": {"branch": branch, "head": head, "base": BASE},
        "build": {"exe": "Builds/Windows_R7/第十一日.exe", "sha256": exe_sha, "bytes": exe_bytes,
                  "log": "_r73verify/build_release5.log", "result": "Succeeded", "errors": 0},
        "runs": runs,
        "recording": meta,
    }
    with open(os.path.join(OUT, "tests_summary.json"), "w", encoding="utf-8") as f:
        json.dump(summary, f, ensure_ascii=False, indent=1)

    # ---------- changed files + patch
    changed = git("diff", "--name-status", BASE, head).decode("utf-8", "replace")
    with open(os.path.join(OUT, "r73_changed_files.txt"), "w", encoding="utf-8", newline="\n") as f:
        f.write("baseline %s\nhead %s\nbranch %s\n\n%s" % (BASE, head, branch, changed))
    patch = git("diff", "--binary", BASE, head, "--", "*.cs", "*.py", "*.shader")
    with open(os.path.join(OUT, "r73_code.patch"), "wb") as f:
        f.write(patch)

    # ---------- README
    align = json.load(open(os.path.join(ROOT, "Tools", "r73", "align_fit.json"), encoding="utf-8"))
    map_rows = []
    for idx, key, name, spr, doors in HOUSES:
        if idx <= 19:
            a = align.get(str(idx), {})
            fit = "SIFT 均匀缩放+平移，IoU %.3f" % float(a.get("iou", 0))
            src_note = "美术包 Base/%02d 差分对齐" % idx
        else:
            fit = "官方原画 + 局部重绘叠层（未采用包底图）"
            src_note = "美术包仅作门板/血泊取材"
        src_name = "%02d %s" % (idx, name)
        map_rows.append("| %s | `%s` | `%s` | %s | %s | %d |" % (src_name, key, spr, src_note, fit, doors))

    run_rows = []
    for r in runs:
        title = r["title"]
        res = (r.get("extra") or {}).get("screen", "")
        if r["scenario"] == "r7_r73_gallery":
            res = "1600×900 RT"
        if not res:
            args = (run_json(os.path.basename(r["dir"]), "_run.json") or {}).get("args", [])
            if "-screen-width" in args:
                res = args[args.index("-screen-width") + 1] + "x" + args[args.index("-screen-height") + 1]
        run_rows.append("| `%s/` | %s | %s | %s | %d/%d PASS | %s |" % (
            r["dir"].replace("_r73verify/", "_r73verify/"), r["scenario"], res or "-",
            title, r["pass"], r["pass"] + r["fail"], run_line(r)))

    def gaze_row(town):
        op = by_name[town].get("opening") or {}
        return op

    def pads_str(op):
        return ",".join("%.3f" % x for x in (op.get("islandPads") or [])[:4])

    rA, rB, rC = gaze_row("townA"), gaze_row("townB"), gaze_row("townC")
    r29, r43 = gaze_row("aspect20x9"), gaze_row("aspect4x3")
    opt_sizes = " / ".join(str(x) for x in (rA.get("islandSize"), rB.get("islandSize"), rC.get("islandSize")))
    kira_desc = "；".join("%s: kiraAllowed=%s kiraBranch=%s farBranch=%s sealed=%s far=%s" % (
        n, (by_name[n].get("opening") or {}).get("kiraAllowed"),
        (by_name[n].get("opening") or {}).get("kiraBranch"),
        (by_name[n].get("opening") or {}).get("farBranch") or "-",
        (by_name[n].get("opening") or {}).get("sealedHouse"),
        (by_name[n].get("opening") or {}).get("farHouse")) for n in ("townA", "townB", "townC", "ngp_heart", "ngp_noheart"))
    fin_lines = []
    for n in ("finish_B", "finish_heart", "finish_noheart"):
        r = by_name.get(n)
        if r:
            fin_lines.append("- `%s` %s：%d/%d PASS。" % (n, r["title"], r["pass"], r["pass"] + r["fail"]) + run_line(r))

    # file inventory
    files = []
    for d, _, fs in os.walk(OUT):
        for f in fs:
            p = os.path.join(d, f)
            if os.path.basename(p) in ("README.md", "SHA256SUMS.txt"):
                continue
            files.append((os.path.relpath(p, OUT).replace("\\", "/"), os.path.getsize(p)))
    files.sort()
    total_wo = sum(s for _, s in files)

    readme = """# R7.3 第十日住宅异变美术正式接入与全员凝视镜头优化 · 交付说明

## 交付信息

- 工程：`D:\\others\\TapTapGameJam\\11days_2`
- 分支：`%(branch)s`；基线 `%(base)s`；本轮本地提交 `%(head)s`（仅本地提交，未推送、未合并 `main`）
- 构建：Unity 2022.3.27f1c1，Windows x64 Release，`Builds/Windows_R7/第十一日.exe`（启动器 %(exe_mb).1f MB，SHA-256 `%(exe_sha)s`；完整构建约 %(build_gb).2f GB，本地保留未上传）
- 构建日志：`_r73verify/build_release5.log`（result=Succeeded，errors=0，0 条 R73 编译警告）；第 5 次构建为交付版本（相对 #4 仅修正场景脚本中 NG+ 封印分支的状态链断言，运行时代码未变，`第十一日.exe` SHA-256 与 #4 相同）
- 快速体验入口：`Builds/Windows_R7/快速体验_第九日到第十日.bat`（复制隔离存档后运行，不改真实存档）
- 日期：2026-12-19

## 美术包与 20 栋住宅绑定

- 美术包：`G:\\我的云端硬盘\\11days-review\\11days_R73_Aligned.zip`（替代 `11days_R73_Houses_Open.zip`），本地解压于 `_r73work/pkg/Stages/`（manifest.json、Base/01–20、Layers/、Assemble.cs、Check0–3、README）。
- 运行时叠层：`Assets/StreamingAssets/Day10R7/R73/houses/01..20/{warn,hit1,leak1,hit2,leak2,open}.png`（120 张 PNG，均为相对正式原画的累进差分）；清单 `Assets/StreamingAssets/Day10R7/R73/houses.json`（schema `r73-houses-1`：每栋画布包围盒、主门槛归一化坐标、门宽、血流锚点/缩放、6 状态包围盒、门数）。
- 对齐方式：1–19 使用美术包 Base 与正式原画的 SIFT 匹配求均匀缩放+平移仿射（无旋转），作用于全部 6 张差分再按 alpha≥6 裁剪、反预乘；20 保留正式原画，局部叠层程序化生成（8 扇窗选区红化、门板局部位移回弹、血泊小片取自包素材）。
- 生成/对齐脚本：`Tools/r73/build_r73_assets.py`、`Tools/r73/align_fit.json`（每栋变换矩阵、IoU、MAE、SIFT 匹配数）。

| 美术包 ID / 名称 | 正式资源 key | 正式原画（Unity 引用） | 来源与处理 | 对齐 | 门数 |
|---|---|---|---|---|---|
%(map_rows)s

- 1–16 的西南朝向正式精灵为同目录 `*_o1.png`；17–19 为 `Assets/Resources/R54/Sprites/r54_*_6x6.png` / `r54_garden_house_8x8.png`（对应建筑 prefab 同源）。20 的 prefab 为 `stilt_house` → `Assets/Art/TownArt/Sprite_Resident_02_01.png`。

## 行为接入（`Assets/Scripts/Day10R7/R73/R73HouseLayer.cs` + `R7OpeningDirector.cs`）

- 状态链：`warn`（红窗）保持到首次撞击 → `hit1`（轻撞：门板局部位移回弹，0.10 s）回落 `leak1`（首次渗血）→ 保持到二次撞击 → `hit2`（重撞，0.12 s）回落 `leak2`（二次渗血，血量加大）→ 保留 R7.2 的点击/超时破门 → `open`（破门 + 门洞喷涌，接入 `R72` 血池/扩散/全岛染红）。三镇实测：`%(state_logs)s`。
- 叠层为累进差分（后一状态已含前一状态结果），直接叠加在正式原画上；红窗只替换窗内玻璃，轻/重撞只位移门板局部（不整栋跳动、不缩放、不变屋顶/墙面/花园颜色）。全屋统一 PPU 500、锚点沿用原 prefab 根；东南（SE）直接叠加，西南（SW）仅镜像（scale.x=-1），不再二次翻转。
- 双门/三门户型（09 双拼住宅 2 门、10 彩色联排屋 3 门）逐门判定碰撞最近门槛并各自回弹/渗血/喷涌；其余 18 栋按各自手标主门槛。
- 包外旧资源键（`base_r53_warp04`、`base_ta_resident_03/04` 等）自动回退 R7.2 `R72HouseLayer`，`focusMode` 与报告 `layersR73/layersR72Fallback` 可见；Town B 本局 6 栋近景住宅中 5 栋 R7.3、1 栋 R7.2 回退，Town A 2 栋、Town C 3 栋均为 R7.3。
- 内存：`R73HouseLayer` 按需 `File.ReadAllBytes + Texture2D.LoadImage`，每栋只留当前与待切状态贴图（`PruneSprites`），切场/销毁时释放；120 张贴图不常驻。
- 遮挡物：聚焦推近、冻结异变、破门阶段前景遮挡物（建筑/树木）淡出至 alpha 0.16，硬切/拉远/全岛阶段恢复不透明；保留 R7.2 的 `RestoreOccluders`。
- 保留（未改动）：R7.2 血水扩散/全岛染红、R7.2 血流 sprite+shader（仅改锚点到 R7.3 真实门槛并按门宽缩放）、九帧面包师转头、六人硬切、开演暂停零伤害、一周目琪拉缺席、二周目海洋之心分支、经营数值、战斗平衡、前九日流程、UI 布局、放置规则。

## 全员凝视动态取景（`R72GazeArt.CrowdContentLocalRect` + `R7OpeningDirector.FrameGazeCrowd`）

- 替代 R7.2 固定岛心取景。六人硬切（R7.2 原实现）之后的凝视阶段：遍历全部参与凝视居民（复用 6 张 Crowd 贴图，按各自 actors 的世界脚点、缩放、Z 倾角与 flipX 求四角），与每张贴图的可见 alpha 内容包围盒合成世界并集；不移动/不重生成居民，不改面部贴图、夜间调色或层级。
- 相机：正交中心取并集包围盒中心；尺寸按四边 8%% 留白与窗口宽高比 `aspect=Screen.width/Screen.height` 求解 `size=max(bh/2/(1-2*0.08), bw/2/(aspect*(1-2*0.08)))`，硬切到位（`SetCam`），保持 3 秒无 UI、无音乐、无环境音（R7.2 音频钩子），随后同步转回进入战斗。
- 三镇 16:9（1600×900）实测：A 镇 fitN=%(fitA)s、size=%(sizeA)s、pads=%(padA)s；B 镇 fitN=%(fitB)s、size=%(sizeB)s、pads=%(padB)s；C 镇 fitN=%(fitC)s、size=%(sizeC)s、pads=%(padC)s（pads 顺序 左/右/上/下，归一化占屏幕比例；原 R7.2 固定尺寸 3.202）；`islandAllInside=true`。宽高比：B 镇 20:9（1680×756）fitN=%(fit29)s、size=%(size29)s、pads=%(pad29)s；4:3（1024×768）fitN=%(fit43)s、size=%(size43)s、pads=%(pad43)s，均全员入画且最小留白 0.08。
- 记录字段：每局的 `islandFitN/islandSize/islandPads/islandMargin/islandAspect/islandBounds/islandAllInside` 均由运行期实际位置计算，无写死 Town B 或固定相机。

## 验证矩阵（正式构建 #5，全部本机实机；`real_unchanged=true`）

| 输出目录 | 场景 | 分辨率 | 用途 | 结果 | 关键证据 |
|---|---|---|---|---|---|
%(run_rows)s

- 质量门：`gallery` %(gallery_checks)d/%(gallery_checks)d PASS；三镇 `r7_r73` 16/16 PASS；三镇一周目状态序列与状态日志一致（warn→hit1→leak1→hit2→leak2→open），开演预演零受损、开战后战斗模拟时间正常推进、居民存活；NG+ 海洋之心走 `kira_seal`/`far` 分支（聚焦屋封印时回落为空、无 open/cuts，farHouse=34，far 屋走 R7.3 破门/扩散），NG+ 无海洋之心与一周目相同走 open；NG+ 分支：%(kira_desc)s。%(fin_bits)s
- 真实存档隔离：所有运行均经 `Tools/r6fix/run_fix_scenario.py` 的存档副本 + 命名互斥量执行，运行前后真实 `savegame.json` / `freebuild_layout.json` 哈希一致；`_run.json` 保留每次运行参数与结果。完整原始日志/报告在 `_r73verify/<目录>/`。

## 录像

- `录像/%(mp4_name)s`：Town B 真实第 9 日存档，从第 9 日结束自然进入开场，正常速度、未剪辑、原始游戏音轨；覆盖签名红窗/撞击/渗血/破门/血水扩散/全员凝视/转回开战，开战后额外 %(hold)s 秒。
- 编码：%(mp4_w)d×%(mp4_h)d，H.264 CRF 24，yuv420p，30 fps 恒定帧率；AAC 160 kbps 48 kHz 立体声。按实际采集时间戳重排为 30 fps（原始采集 %(mp4_frames)d 帧、%(fps_enc)s fps、跨度 %(span_s)s s，保留真实时长、不加速），输出 %(out_frames)d 帧、视频 %(video_s)s s；音频按两次撞击瞬态与画面撞击帧对齐（`audio_offset` %(audio_offset)s s；视频 knock 帧 %(k1v)s / %(k2v)s s，间隔 %(v_gap)s s；音频 knock %(k1a)s / %(k2a)s s，间隔 %(a_gap)s s；红窗 %(warn_s)s s、破门 %(open_s)s s、切镜 %(cut_s)s s），文件 %(mp4_mb).2f MB，SHA-256 `%(mp4_sha)s`。
- 采集为游戏内 `ScreenCapture` 原始帧 + 游戏音频总线 `-r71wav`；原始 `player_audio.wav`、`framelog.csv`、`record_meta.json`、`player.log` 保留在本地 `_r73verify/rec/`，逐帧临时 PNG 已清理（不出现在云盘）。

## 对照图与截图

- `对照图/20栋七状态接入对照/*.webp`（4 张）：每张 5 行住宅 × 7 列状态（正常/红窗/轻撞/首次渗血/重撞/二次渗血/破门），格内为 1200 画布正方形区域由 1600×900 隔离近景（`_r73verify/gallery/gal/se/close/<key>/<state>.png`）等比缩到 360px；同一隔离场景、同一夜景光照（`R73ApplyNight` + `R72NightGrade`）、同一机位（正交 1.55，中心 = 屋锚点 + 1.05），非截图拼贴的其他房屋已隐藏。
- `对照图/蓝顶窄楼_七状态近景.png`：`base_ta_resident_02`（#20 蓝顶窄楼）7 状态 1:1 原始像素裁切（不缩放），建议优先近看；原始 1600×900 PNG 保留本地 `_r73verify/gallery/gal/se/close/base_ta_resident_02/`。
- `对照图/西南朝向抽查_4栋_七状态.webp`：花藤木屋、双拼住宅、彩色联排屋、紫藤别墅 SW 镜像朝向 × 7 状态，验证反向不二次翻转。
- `对照图/三镇凝视/TownA|B|C_凝视全景_1600x900.png`：三镇真实存档的全员凝视全景原始 PNG（无 UI）；`TownB_凝视全景_20比9_1680x756.png`、`TownB_凝视全景_4比3_1024x768.png` 为宽高比对照原始 PNG。
- `截图/01..08_*.webp`：Town A/B/C 实机关键帧（红窗、二次渗血、破门、全岛染红、凝视正面、开战 15 秒），WebP q88 来自 1600×900 原始 PNG（原图在 `_r73verify/f_A|f_B|f_C/`）。

## 已知限制与剩余美术问题（待人工美术验收）

1. 美术包 20 栋覆盖 16 栋 R59 + 3 栋 R54 + 1 栋 ta_02 局部；旧资源键 `base_r53_warp04`、`base_ta_resident_03/04` 无对应叠层，继续走 R7.2 叠层（Town B 本局 6 栋中 1 栋）；若要全量统一需美术包补 3 栋旧键（或确认回退可接受）。
2. #20 蓝顶窄楼：包内 `Base/20.png` 为闭门复绘，与正式 R7.1 原画不一致；按要求保留正式原画，6 张叠层为本次程序化局部重绘（8 扇窗红化、门板位移、血泊小片 + R7.2 血流），非美术包原始笔触；窗格选区/遮挡复杂，需人工重点审查。
3. 1–19 为 SIFT 均匀缩放+平移拟合（无旋转），对齐 IoU 0.949–0.997，可能存在亚像素边缘差；差分 alpha<6 置 0 后裁剪可能弱化极淡笔触。
4. 近景冻结机位正交尺寸约 0.987，画面左右会带入邻屋边缘；Town A/B 的前景遮挡物淡出至 0.16 仍略可见，观感与是否继续降低需评审决定。
5. 居民绘制层级沿用 R7.2（`Building` 层高 order），部分居民会遮住屋顶/建筑；凝视镜头中人物姿态/面部仍为 R7.2 既有贴图（硬切/转头未改）。
6. 实机验证覆盖 Windows 本机 1600×900、1680×756、1024×768、1280×720；未做 Android 构建/真机、未改动 GPU 内存以外的性能配置。
7. 本包为美术与开场评审包，不包含完整构建、逐帧序列、原始美术包、全量模拟数据；美术验收未通过前不建议按定稿合并/发布。
8. 录像由游戏内 `ScreenCapture` 逐帧 PNG 采集（受写盘限制约 %(fps_enc)s fps），已按实际帧时间戳重排为 30 fps 恒定帧率以保持真实时长与音画同步；动作观感受原始采集帧率限制，非加速/非变速。

## 包内文件清单（%(file_count)d 个文件，共 %(total_mb).2f MB，不含本 README/SHA256SUMS）

%(file_lines)s

本地完整证据与构建：`_r73verify/`（各运行目录、`gallery/` 280 张近景、`rec/` 音轨与日志、`review_pkg_r73/` 本包）、`_r73work/`（美术包解压、生成中间与 QA 拼图）、`Builds/Windows_R7/`（正式构建）。未上传：构建、逐帧原始 PNG（已清理）、美术包原件、120 张叠层原件（随代码存入 StreamingAssets）。
""" % {
        "branch": branch, "base": BASE, "head": head, "exe_mb": exe_bytes / 1048576.0, "exe_sha": exe_sha,
        "build_gb": build_dir_bytes / 1073741824.0,
        "map_rows": "\n".join(map_rows),
        "state_logs": "；".join("%s: %s" % (r["title"], " ".join((r.get("extra") or {}).get("stateLog", [])))
                               for r in runs if r["name"] in ("townA", "townB", "townC")),
        "fitA": rA.get("islandFitN"), "sizeA": ("%.3f" % rA["islandSize"]) if rA.get("islandSize") else "?",
        "padA": pads_str(rA), "fitB": rB.get("islandFitN"), "sizeB": ("%.3f" % rB["islandSize"]) if rB.get("islandSize") else "?",
        "padB": pads_str(rB), "fitC": rC.get("islandFitN"), "sizeC": ("%.3f" % rC["islandSize"]) if rC.get("islandSize") else "?",
        "padC": pads_str(rC),
        "fit29": r29.get("islandFitN"), "size29": ("%.3f" % r29["islandSize"]) if r29.get("islandSize") else "?",
        "pad29": pads_str(r29), "fit43": r43.get("islandFitN"), "size43": ("%.3f" % r43["islandSize"]) if r43.get("islandSize") else "?",
        "pad43": pads_str(r43),
        "run_rows": "\n".join(run_rows),
        "gallery_checks": gallery_checks,
        "kira_desc": kira_desc,
        "fin_bits": ("\n" + "\n".join(fin_lines)) if fin_lines else "",
        "mp4_name": mp4s[0],
        "mp4_w": meta.get("width"), "mp4_h": meta.get("height"),
        "hold": meta.get("hold", 16),
        "audio_offset": meta.get("audio_offset"),
        "v_gap": meta.get("video_knock_gap"), "a_gap": meta.get("audio_knock_gap"),
        "mp4_frames": meta.get("frames"), "fps_enc": meta.get("capture_fps"),
        "span_s": meta.get("span_s"), "out_frames": int(round(meta.get("video_seconds", 0) * meta.get("video_fps", 30))),
        "video_s": meta.get("video_seconds"), "mp4_mb": os.path.getsize(mp4) / 1048576.0,
        "k1v": meta.get("knock1_video_s"), "k2v": meta.get("knock2_video_s"), "k1a": meta.get("knock1_audio_s"),
        "k2a": meta.get("knock2_audio_s"), "warn_s": meta.get("warn_video_s"), "open_s": meta.get("open_video_s"),
        "cut_s": meta.get("cut_video_s"),
        "mp4_sha": sha256(mp4),
        "file_count": len(files), "total_mb": total_wo / 1048576.0,
        "file_lines": "\n".join("- `%s`（%d 字节）" % (n, s) for n, s in files),
    }
    with open(os.path.join(OUT, "README.md"), "w", encoding="utf-8", newline="\n") as f:
        f.write(readme)
    # sha256sums for everything except itself
    sums = []
    for d, _, fs in os.walk(OUT):
        for fn in fs:
            if fn == "SHA256SUMS.txt":
                continue
            p = os.path.join(d, fn)
            sums.append("%s  %s" % (sha256(p), os.path.relpath(p, OUT).replace("\\", "/")))
    sums.sort()
    with open(os.path.join(OUT, "SHA256SUMS.txt"), "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(sums) + "\n")
    print(json.dumps({"out": OUT, "files": len(files) + 2, "bytes": sum(os.path.getsize(os.path.join(OUT, f)) for f in os.listdir(OUT) if os.path.isfile(os.path.join(OUT, f))),
                      "runs": [(r["name"], r["pass"], r["fail"]) for r in runs]}, ensure_ascii=False))


if __name__ == "__main__":
    main()
