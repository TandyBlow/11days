# -*- coding: utf-8 -*-
"""教程取证：校验逐帧日志、冷/热启动与变体结果，生成原版/试用版对比图与慢动作视频。"""
import csv
import json
import os
import sys

from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, os.path.join(ROOT, "Tools", "r6"))
import encode_video

OUT = os.path.join(ROOT, "_r6verify", "r6fix_tutorial")


def font(size, bold=False):
    for p in ("C:/Windows/Fonts/msyhbd.ttc" if bold else "C:/Windows/Fonts/msyh.ttc", "C:/Windows/Fonts/simhei.ttf"):
        if os.path.exists(p):
            try:
                return ImageFont.truetype(p, size)
            except Exception:
                pass
    return ImageFont.load_default()


def load_run(name):
    d = os.path.join(OUT, name)
    mpath = os.path.join(d, "_run.json")
    if not os.path.exists(mpath):
        return None
    m = json.load(open(mpath, encoding="utf-8"))
    res = None
    for fn in os.listdir(d):
        if fn.startswith("result_") and fn.endswith(".json"):
            res = json.load(open(os.path.join(d, fn), encoding="utf-8-sig"))
            m["resultFile"] = fn
    return {"manifest": m, "result": res}


def analyze_csv(path):
    if not os.path.exists(path):
        return None
    rows = list(csv.DictReader(open(path, encoding="utf-8")))
    stat = {"rows": len(rows), "tutorialRows": 0, "r5ActiveRows": 0, "r5HudRows": 0,
            "legacyVisibleDuringTutorial": 0, "dualHudRows": 0, "oldKiraTutorialRows": 0,
            "r5KiraTutorialRows": 0, "r5NotBuiltButActive": 0, "tutObjRows": 0,
            "firstTutorialFrame": None, "firstR5HudFrame": None, "firstSampleSceneFrame": None,
            "legacyDuringTutorialNames": [], "scenes": [], "handoffStates": []}
    prev_scene = None
    prev_handoff = None
    for r in rows:
        fr = int(r["frame"])
        tut = r["handoff"] == "Tutorial"
        legacy = int(r["legacyN"]) if r["legacyN"] not in ("", "-") else 0
        if r["scene"] != prev_scene:
            stat["scenes"].append({"frame": fr, "time": r["time"], "scene": r["scene"]})
            prev_scene = r["scene"]
        if r["scene"] == "SampleScene" and stat["firstSampleSceneFrame"] is None:
            stat["firstSampleSceneFrame"] = fr
        if r["handoff"] != prev_handoff:
            stat["handoffStates"].append({"frame": fr, "time": r["time"], "handoff": r["handoff"], "step": r["step"]})
            prev_handoff = r["handoff"]
        if tut:
            if stat["firstTutorialFrame"] is None:
                stat["firstTutorialFrame"] = fr
            stat["tutorialRows"] += 1
            if legacy > 0:
                stat["legacyVisibleDuringTutorial"] += 1
                if len(stat["legacyDuringTutorialNames"]) < 12 and r["legacyNames"] not in stat["legacyDuringTutorialNames"]:
                    stat["legacyDuringTutorialNames"].append(r["legacyNames"])
            if legacy > 0 and r["r5Hud"] == "1":
                stat["dualHudRows"] += 1
            if r["oldKira"] == "1":
                stat["oldKiraTutorialRows"] += 1
            if r["kiraVisible"] == "1":
                stat["r5KiraTutorialRows"] += 1
            if r["tutObj"] == "1":
                stat["tutObjRows"] += 1
        if r["r5Active"] == "1":
            stat["r5ActiveRows"] += 1
        if r["r5Hud"] == "1":
            stat["r5HudRows"] += 1
            if stat["firstR5HudFrame"] is None:
                stat["firstR5HudFrame"] = fr
        if r["r5Active"] == "1" and r["r5Built"] != "1":
            stat["r5NotBuiltButActive"] += 1
    return stat


def sheet(fixed_stills, orig_stills, dst):
    rows = [
        ("主菜单", orig_stills.get("menu"), fixed_stills.get("menu")),
        ("序章·牵手 CG", orig_stills.get("prologue"), fixed_stills.get("prologue")),
        ("过场云幕", orig_stills.get("cloud"), fixed_stills.get("cloud")),
        ("教程 step0（举牌）", orig_stills.get("tutorial"), fixed_stills.get("tutorial")),
        ("教程 step1（图鉴/道路卡）", None, fixed_stills.get("catalog")),
        ("教程 step3（铺路后）", None, fixed_stills.get("road")),
        ("第 1 天 HUD", orig_stills.get("day1"), fixed_stills.get("day1")),
    ]
    tw, th, pad, cap = 760, 428, 18, 38
    W = pad + 2 * (tw + pad)
    H = pad + len(rows) * (th + cap + pad) + 52
    img = Image.new("RGB", (W, H), (22, 21, 20))
    dr = ImageDraw.Draw(img)
    f_t, f_c = font(26, True), font(20)
    dr.text((pad, 14), "左：原版 R6 构建（059c719）    右：试用版 R6Fix（本分支）", font=f_t, fill=(245, 238, 226))
    y0 = 58
    for i, (title, a, b) in enumerate(rows):
        y = y0 + i * (th + cap + pad)
        dr.text((pad, y), title, font=f_c, fill=(255, 220, 160))
        for j, p in enumerate((a, b)):
            x = pad + j * (tw + pad)
            if p and os.path.exists(p):
                im = Image.open(p).convert("RGB").resize((tw, th), Image.LANCZOS)
                img.paste(im, (x, y + cap))
            else:
                dr.rectangle([x, y + cap, x + tw, y + cap + th], fill=(45, 42, 38))
                dr.text((x + 20, y + cap + 20), "未采集（该节点仅原版或仅试用版）", font=f_c, fill=(170, 160, 150))
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    img.save(dst)
    return dst


def main():
    names_fixed = ["cold1", "cold2", "cold3", "warm1", "warm2", "warm3", "skip", "reload1", "reload2"]
    pl_allow_fail = {"fixed_skip_button"}
    summary = {"runs": {}, "errors": []}
    for name in names_fixed + ["orig_cold", "orig_reload", "orig_reload_continue", "orig_fastclick",
                               "fixed_fastclick", "orig_skip_button", "fixed_skip_button", "orig_continue", "fixed_continue"]:
        run = load_run(name)
        if run is None:
            continue
        m, res = run["manifest"], run["result"]
        csv_path = m.get("framelog")
        stat = analyze_csv(csv_path) if csv_path else None
        pl_fails = []
        for fn, s in (m.get("summaries") or {}).items():
            for l in s.get("fails", []):
                pl_fails.append(fn + ": " + l)
        row = {"scenario": m.get("scenario"), "mode": m.get("mode"), "variant": m.get("variant"),
               "rc": m.get("rc"), "seconds": m.get("seconds"),
               "pass": (res or {}).get("pass"), "fail": (res or {}).get("fail"),
               "fails": (m.get("fails") or []) + pl_fails, "summaries": m.get("summaries"),
               "real_unchanged": m.get("real_unchanged"),
               "frames": len(os.listdir(m["frames"])) if m.get("frames") and os.path.isdir(m["frames"]) else 0,
               "framelog": stat}
        summary["runs"][name] = row
        if (m.get("rc") != 0 and name not in pl_allow_fail) or not m.get("real_unchanged") or ((res or {}).get("fail") or 0) != 0 or (pl_fails and name not in pl_allow_fail):
            summary["errors"].append("%s run failed rc=%s fail=%s pl_fails=%d" % (name, m.get("rc"), (res or {}).get("fail"), len(pl_fails)))
        if stat is not None and (name.startswith("cold") or name in ("skip", "reload1", "reload2")):
            if stat["legacyVisibleDuringTutorial"] or stat["dualHudRows"] or stat["oldKiraTutorialRows"] or stat["r5KiraTutorialRows"]:
                summary["errors"].append("%s tutorial frame log violation: legacy=%d dual=%d oldKira=%d r5Kira=%d" % (
                    name, stat["legacyVisibleDuringTutorial"], stat["dualHudRows"], stat["oldKiraTutorialRows"], stat["r5KiraTutorialRows"]))
            if stat["r5NotBuiltButActive"]:
                summary["errors"].append("%s r5 active before built: %d" % (name, stat["r5NotBuiltButActive"]))
            if name.startswith("cold"):
                if stat["tutorialRows"] == 0 or stat["tutObjRows"] == 0:
                    summary["errors"].append("%s tutorial rows=%d objRows=%d" % (name, stat["tutorialRows"], stat["tutObjRows"]))
            if name == "skip" and stat["tutorialRows"] == 0:
                summary["errors"].append("%s tutorial rows=0" % name)
        if stat is not None and name.startswith("warm"):
            if stat["tutorialRows"] != 0:
                summary["errors"].append("%s warm unexpectedly has tutorial rows=%d" % (name, stat["tutorialRows"]))

    c1 = os.path.join(OUT, "cold1")
    oc = os.path.join(OUT, "orig_cold")
    fixed_stills = {
        "menu": os.path.join(c1, "full9_00_menu.png"),
        "prologue": os.path.join(c1, "full9_01_prologue_hand.png"),
        "cloud": os.path.join(c1, "full9_02_prologue_cloud.png"),
        "tutorial": os.path.join(c1, "full9_03_tutorial.png"),
        "catalog": os.path.join(c1, "full9_03b_tutorial_catalog.png"),
        "road": os.path.join(c1, "full9_03c_tutorial_road.png"),
        "day1": os.path.join(c1, "entry_town_day1.png"),
    }
    orig_stills = {
        "menu": os.path.join(oc, "full9_00_menu.png"),
        "prologue": os.path.join(oc, "full9_01_prologue_hand.png"),
        "cloud": os.path.join(oc, "full9_02_prologue_cloud.png"),
        "tutorial": os.path.join(oc, "full9_03_tutorial.png"),
        "day1": os.path.join(oc, "entry_town_day1.png"),
    }
    cmp_path = sheet(fixed_stills, orig_stills, os.path.join(OUT, "annotated", "original_vs_fixed.png"))
    summary["comparison"] = cmp_path
    # 慢动作视频（15fps 采集按 7fps 编码 ≈ 0.47x）
    vids = {}
    for name, outname in (("cold1", "tutorial_slowmo_fixed.mp4"), ("orig_cold", "tutorial_original.mp4"),
                          ("skip", "tutorial_skip_fixed.mp4"), ("reload2", "tutorial_reload_fixed.mp4"),
                          ("orig_reload", "tutorial_reload_original.mp4"), ("warm1", "tutorial_warm_fixed.mp4")):
        fdir = os.path.join(OUT, name, "frames")
        if os.path.isdir(fdir) and any(f.startswith("f_") for f in os.listdir(fdir)):
            dst = os.path.join(OUT, "videos", outname)
            os.makedirs(os.path.dirname(dst), exist_ok=True)
            encode_video.encode(fdir, dst, fps=7.0)
            vids[name] = dst
    summary["videos"] = vids
    with open(os.path.join(OUT, "summary.json"), "w", encoding="utf-8") as f:
        json.dump(summary, f, ensure_ascii=False, indent=1)
    print(json.dumps({"errors": summary["errors"], "runs": {k: {kk: v[kk] for kk in ("rc", "pass", "fail", "seconds", "frames")} for k, v in summary["runs"].items()},
                      "comparison": cmp_path, "videos": vids}, ensure_ascii=False, indent=1))
    sys.exit(1 if summary["errors"] else 0)


if __name__ == "__main__":
    main()
