# -*- coding: utf-8 -*-
"""Assemble local (non-sync) delivery folder for R12.2.2-B1 with MANIFEST.json and SHA256SUMS.txt."""
import glob
import hashlib
import json
import os
import shutil
import subprocess
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
import b1_lib as L  # noqa: E402

REPORTS = ["00_验收报告.md", "01_统一快照字段规范.md", "02_Python_Unity差异对照.md",
           "03_F9道路驱动修复报告.md", "04_建筑预览坐标修复报告.md", "09_测试记录.md"]
CSVS = ["05_实机样本逐日数据.csv", "06_UI操作耗时分析.csv", "06b_探针与回归操作耗时.csv",
        "07_失败动作明细.csv", "08_样本运行条件与SHA256.csv"]
SAMPLES = ["B_plan_01", "B_plan_02", "C_plan_01", "C_plan_02", "parity_full9"]


def sha256(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def git(*args):
    return subprocess.check_output(["git"] + list(args), cwd=L.WT, text=True, encoding="utf-8").strip()


def copy_file(src, dst):
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    shutil.copy2(src, dst)


def copy_tree_filtered(src, dst, skip_ext=(".pyc",), skip_dirs=("__pycache__",)):
    for dp, dns, fns in os.walk(src):
        dns[:] = [d for d in dns if d not in skip_dirs]
        for fn in fns:
            if fn.endswith(skip_ext):
                continue
            s = os.path.join(dp, fn)
            rel = os.path.relpath(s, src)
            copy_file(s, os.path.join(dst, rel))


def role_of(rel):
    top = rel.split(os.sep)[0].replace("\\", "/")
    if top == "raw":
        parts = rel.replace("\\", "/").split("/")
        return "raw/" + parts[1] if len(parts) > 1 else "raw"
    return top


def main():
    d = os.path.join(L.DOCS, "delivery")
    if os.path.isdir(d):
        shutil.rmtree(d)
    os.makedirs(d)
    missing = []
    for fn in REPORTS + CSVS:
        src = os.path.join(L.DOCS, fn)
        if not os.path.exists(src):
            missing.append(fn)
            continue
        copy_file(src, os.path.join(d, fn))
    if missing:
        print("missing docs:", missing)
        sys.exit(1)

    bdir = os.path.join(d, "builds")
    for src, name in ((os.path.join(L.DOCS, "build", "build_info.json"), "build_info.json"),
                      (os.path.join(L.DOCS, "build", "provenance10.json"), "provenance.json"),
                      (os.path.join(L.DOCS, "build", "provenance9.json"), "provenance_build9.json"),
                      (os.path.join(L.DOCS, "build", "build10.log"), "build.log"),
                      (os.path.join(L.DOCS, "build", "build9.log"), "build9.log")):
        copy_file(src, os.path.join(bdir, name))
    copy_file(os.path.join(os.path.dirname(L.EXE), "第十一日_Data", "Managed", "Game.dll"), os.path.join(bdir, "Game.dll"))

    for src in sorted(glob.glob(os.path.join(L.DOCS, "screens", "*"))):
        if os.path.isfile(src):
            copy_file(src, os.path.join(d, "screenshots", os.path.basename(src)))

    for name in SAMPLES:
        base = os.path.join(L.RAW, "real", name)
        if not os.path.exists(os.path.join(base, "collect_manifest.json")):
            continue
        rd = os.path.join(d, "raw", name)
        copy_file(os.path.join(base, "collect_manifest.json"), os.path.join(rd, "collect_manifest.json"))
        od = os.path.join(base, "out")
        for fn in ("r7_raw_natural_full9.json", "result_r7_full9.json", "player.log", "full9_report.json"):
            p = os.path.join(od, fn)
            if os.path.exists(p):
                copy_file(p, os.path.join(rd, fn))
        for p in sorted(glob.glob(os.path.join(od, "r1222b1", "*.json"))):
            copy_file(p, os.path.join(rd, "r1222b1", os.path.basename(p)))
        for p in sorted(glob.glob(os.path.join(base, "save_snapshots", "*.json"))):
            copy_file(p, os.path.join(rd, "save_snapshots", os.path.basename(p)))
        rp = os.path.join(L.DOCS, "replay", name, "replay_report.json")
        if os.path.exists(rp):
            copy_file(rp, os.path.join(rd, "replay_report.json"))
        vp = os.path.join(L.DOCS, "verify", name + ".json")
        if os.path.exists(vp):
            copy_file(vp, os.path.join(rd, "verify.json"))

    vsum = os.path.join(L.DOCS, "verify", "summary.json")
    if os.path.exists(vsum):
        copy_file(vsum, os.path.join(d, "raw", "verify_summary.json"))

    p5 = os.path.join(L.RAW, "probe_06")
    rd = os.path.join(d, "raw", "probe_06")
    for fn in ("r1222b1_probe_report.json",):
        p = os.path.join(p5, "out", fn)
        if os.path.exists(p):
            copy_file(p, os.path.join(rd, fn))
    for fn in ("_run.json", "result_r1222b1_probe.json", "player.log"):
        p = os.path.join(p5, "out", fn)
        if os.path.exists(p):
            copy_file(p, os.path.join(rd, fn))
    for p in sorted(glob.glob(os.path.join(p5, "out", "r1222b1", "*.json"))):
        copy_file(p, os.path.join(rd, "r1222b1", os.path.basename(p)))

    hist = os.path.join(d, "raw", "history")
    bf = os.path.join(L.DOCS, "raw_before")
    if os.path.isdir(bf):
        copy_tree_filtered(bf, os.path.join(hist, "before_driver"))
    for name in ("probe_01", "probe_02", "probe_03", "probe_04", "probe_05"):
        pd = os.path.join(L.RAW, name, "out")
        for fn in ("player.log", "result_r1222b1_probe.json", "_run.json"):
            p = os.path.join(pd, fn)
            if os.path.exists(p):
                copy_file(p, os.path.join(hist, name, fn))
        for p in sorted(glob.glob(os.path.join(pd, "r1222b1", "*.json"))):
            copy_file(p, os.path.join(hist, name, "r1222b1", os.path.basename(p)))
    extra_hist = (glob.glob(os.path.join(L.RAW, "real_aborted_*")) + glob.glob(os.path.join(L.RAW, "real", "real_aborted_*"))
                  + glob.glob(os.path.join(L.RAW, "real", "attempt*")) + glob.glob(os.path.join(L.RAW, "real", "diag_build7*")))
    for ad in sorted(extra_hist):
        name = os.path.basename(ad)
        outd = os.path.join(ad, "out")
        for fn in ("collect_manifest.json", "result_r7_full9.json", "_run.json"):
            p = os.path.join(ad, fn)
            if os.path.exists(p):
                copy_file(p, os.path.join(hist, name, fn))
        for fn in ("player.log", "full9_report.json", "r1222b1_probe_report.json"):
            p = os.path.join(outd, fn)
            if os.path.exists(p):
                copy_file(p, os.path.join(hist, name, fn))
        if not name.startswith("attempt1_build6_"):
            for p in sorted(glob.glob(os.path.join(outd, "r1222b1", "*.json"))):
                copy_file(p, os.path.join(hist, name, "r1222b1", os.path.basename(p)))
        if os.path.exists(os.path.join(ad, "_probe_meta.json")):
            copy_file(os.path.join(ad, "_probe_meta.json"), os.path.join(hist, name, "_probe_meta.json"))
    ref = os.path.join(L.DOCS, "ref_r1222a")
    if os.path.isdir(ref):
        copy_tree_filtered(ref, os.path.join(hist, "a_round_reference"))

    sc = os.path.join(d, "scripts")
    copy_tree_filtered(HERE, os.path.join(sc, "r1222b1"))
    for rel in ("Tools/r1162b/iso_runner.py", "Tools/r1162b/mutex_run.py", "Tools/r1162b/mutex_run.py",
                "Tools/r1222a/make_rescue_plans.py", "Tools/r1222a/r1222a_lib.py"):
        p = os.path.join(L.WT, rel)
        if os.path.exists(p):
            copy_file(p, os.path.join(sc, rel))
    head = git("rev-parse", "HEAD")
    patch = subprocess.check_output(["git", "diff", "49ee61fa..HEAD", "--", "Assets", "Tools"], cwd=L.WT)
    with open(os.path.join(sc, "r1222b1_changes.patch"), "wb") as f:
        f.write(patch)
    with open(os.path.join(sc, "commits.txt"), "w", encoding="utf-8") as f:
        f.write(git("log", "--format=%H %ad %s", "--date=iso", "49ee61fa..HEAD") + "\n")
        f.write("\nstatus:\n" + git("status", "--short"))

    files = []
    for dp, dns, fns in os.walk(d):
        for fn in sorted(fns):
            p = os.path.join(dp, fn)
            rel = os.path.relpath(p, d).replace("\\", "/")
            if rel in ("MANIFEST.json", "SHA256SUMS.txt"):
                continue
            files.append({"path": rel, "bytes": os.path.getsize(p), "sha256": sha256(p), "role": role_of(rel)})
    files.sort(key=lambda r: r["path"])
    binfo = L.load_json(os.path.join(L.DOCS, "build", "build_info.json"))
    vs = L.load_json(os.path.join(L.DOCS, "verify", "summary.json")) if os.path.exists(vsum) else {}
    manifest = {
        "schema": "r12222b1-delivery-1",
        "generated_at": time.strftime("%Y-%m-%dT%H:%M:%S"),
        "repo": "TandyBlow/11days",
        "branch": "experiment/r12222-b1-diagnostics",
        "head": head,
        "base": "49ee61fa1f2f628517b85d5af43d3e41f4c44ef9",
        "task_baseline": "456d19d9ad30f995e6646104659a6cff49c584a7",
        "build": {"exe_sha256": binfo.get("exe_sha256"), "game_dll_sha256": binfo.get("game_dll_sha256"),
                  "build_commit": binfo.get("build_commit"), "unity": binfo.get("unity"),
                  "provenance_revision": binfo.get("provenance_revision"), "log_sha256": binfo.get("log_sha256")},
        "samples_valid": vs.get("results"),
        "real_save_now": vs.get("real_save_now"),
        "file_count": len(files),
        "total_bytes": sum(r["bytes"] for r in files),
        "files": files,
    }
    with open(os.path.join(d, "MANIFEST.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, ensure_ascii=False, indent=1)
    sums = []
    for dp, dns, fns in os.walk(d):
        for fn in sorted(fns):
            p = os.path.join(dp, fn)
            rel = os.path.relpath(p, d).replace("\\", "/")
            if rel == "SHA256SUMS.txt":
                continue
            sums.append("%s  %s" % (sha256(p), rel))
    sums.sort(key=lambda s: s.split("  ", 1)[1])
    with open(os.path.join(d, "SHA256SUMS.txt"), "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(sums) + "\n")
    total = sum(os.path.getsize(os.path.join(dp, fn)) for dp, _, fns in os.walk(d) for fn in fns)
    print(json.dumps({"delivery": d, "files": len(sums) + 1, "total_bytes": total,
                      "total_mb": round(total / 1048576.0, 2), "head": head}, ensure_ascii=False))


if __name__ == "__main__":
    main()
