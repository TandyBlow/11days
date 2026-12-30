# -*- coding: utf-8 -*-
"""R12.3.5 disk audit: report only, never deletes anything."""
import csv
import hashlib
import io
import json
import os
import shutil
import subprocess
import sys
import time
from concurrent.futures import ThreadPoolExecutor

OUT = os.environ.get("R1235_DISK_OUT", r"C:\r1235\work\disk")
TAP = r"D:\others\TapTapGameJam"
R123 = os.path.join(TAP, "11days_r123")
G_REVIEW = r"G:\\\u6211\u7684\u4e91\u7aef\u786c\u76d8\\11days-review"
G_TASKS = os.path.join(G_REVIEW, "02_\u5f00\u53d1\u4efb\u52a1")
G_TASKS = r"G:\我的云端硬盘\11days-review\02_开发任务"
G_REVIEW = r"G:\我的云端硬盘\11days-review"
C_UNITY = r"C:\UnityLibs"
C_WORK = r"C:\r1235"
# R12.3 family review folders kept out of the audit size report if they do not exist
SKIP_DIR_NAMES = {".git", "node_modules", "__pycache__"}


def is_link(entry):
    try:
        if entry.is_symlink():
            return True
        st = entry.stat(follow_symlinks=False)
        return bool(getattr(st, "st_file_attributes", 0) & 0x400)
    except OSError:
        return False


def dir_size(path, max_files=None):
    size = 0
    files = 0
    dirs = 0
    stack = [path]
    while stack:
        d = stack.pop()
        try:
            with os.scandir(d) as it:
                for e in it:
                    try:
                        if is_link(e):
                            continue
                        if e.is_dir(follow_symlinks=False):
                            if e.name in SKIP_DIR_NAMES:
                                continue
                            dirs += 1
                            stack.append(e.path)
                        elif e.is_file(follow_symlinks=False):
                            files += 1
                            size += e.stat(follow_symlinks=False).st_size
                            if max_files and files >= max_files:
                                return size, files, dirs
                    except OSError:
                        pass
        except OSError:
            pass
    return size, files, dirs


def dir_size_entries(path):
    out = []
    try:
        with os.scandir(path) as it:
            for e in it:
                if is_link(e):
                    out.append((e.name, "link", 0))
                    continue
                if e.is_dir(follow_symlinks=False):
                    s, nf, nd = dir_size(e.path)
                    out.append((e.name, "dir", s, nf))
                elif e.is_file(follow_symlinks=False):
                    out.append((e.name, "file", e.stat(follow_symlinks=False).st_size, 1))
    except OSError:
        pass
    out.sort(key=lambda x: x[2], reverse=True)
    return out


def fmt_mb(n):
    return round(n / (1024.0 * 1024.0), 2)


def git(args, cwd):
    try:
        r = subprocess.run(["git"] + args, cwd=cwd, capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=30)
        return r.stdout.strip()
    except Exception as ex:
        return "ERR " + str(ex)


def collect():
    os.makedirs(OUT, exist_ok=True)
    t0 = time.time()
    info = {"generated_at": time.strftime("%Y-%m-%d %H:%M:%S"), "scan_seconds": 0}
    disks = {}
    for k, p in (("C", "C:\\"), ("D", "D:\\"), ("G", "G:\\")):
        try:
            u = shutil.disk_usage(p)
            disks[k] = {"total_bytes": u.total, "used_bytes": u.used, "free_bytes": u.free,
                        "free_gib": round(u.free / (1024 ** 3), 2), "total_gib": round(u.total / (1024 ** 3), 2)}
        except Exception as ex:
            disks[k] = {"error": str(ex)}
    info["disks"] = disks

    # worktrees from active repo (shared worktree metadata)
    wt_raw = git(["worktree", "list", "--porcelain"], R123)
    worktrees = []
    cur = {}
    for line in wt_raw.splitlines():
        if line.startswith("worktree "):
            if cur:
                worktrees.append(cur)
            cur = {"path": line[9:].strip()}
        elif line.startswith("HEAD "):
            cur["head"] = line[5:].strip()
        elif line.startswith("branch "):
            cur["branch"] = line[7:].strip()
        elif line.strip() == "detached":
            cur["detached"] = True
    if cur:
        worktrees.append(cur)
    wt_paths = {os.path.normcase(os.path.abspath(w["path"])) for w in worktrees}

    # TapTapGameJam top-level
    tap_children = []
    top_dirs = []
    try:
        with os.scandir(TAP) as it:
            for e in it:
                if e.is_dir(follow_symlinks=False):
                    top_dirs.append(e.path)
    except OSError:
        pass
    def scan_child(p):
        s, nf, nd = dir_size(p)
        return p, s, nf, nd
    with ThreadPoolExecutor(max_workers=6) as ex:
        results = list(ex.map(scan_child, top_dirs))
    for p, s, nf, nd in sorted(results, key=lambda x: -x[1]):
        name = os.path.basename(p)
        d = {"name": name, "path": p, "size_bytes": s, "size_mb": fmt_mb(s), "files": nf,
             "is_git_worktree": os.path.normcase(os.path.abspath(p)) in wt_paths}
        tap_children.append(d)
    info["tap_children"] = tap_children

    # detailed worktree info
    info["worktrees"] = []
    for w in worktrees:
        p = w["path"]
        entry = dict(w)
        entry["exists"] = os.path.isdir(p)
        if entry["exists"]:
            s, nf, nd = dir_size(p)
            entry["size_bytes"] = s
            entry["size_mb"] = fmt_mb(s)
            entry["files"] = nf
            entry["dirty_lines"] = len([x for x in git(["status", "--porcelain"], p).splitlines() if x.strip()])
            entry["ahead"] = git(["rev-list", "--count", "@{u}..HEAD"], p) if w.get("branch") else "n/a"
            entry["behind"] = git(["rev-list", "--count", "HEAD..@{u}"], p) if w.get("branch") else "n/a"
            entry["heavy"] = {}
            for sub in ("Builds", "Library", "Temp", "Logs", "obj", "ArtSource", "_r123verify", "ArtReview_R44", "ArtReview_R48", "ArtReview_R49", "ArtReview_R50"):
                sp = os.path.join(p, sub)
                if os.path.lexists(sp):
                    st = os.lstat(sp)
                    if os.path.islink(sp):
                        entry["heavy"][sub] = {"link": os.readlink(sp)}
                    elif os.path.isdir(sp):
                        ss, sn, _ = dir_size(sp)
                        entry["heavy"][sub] = {"size_bytes": ss, "size_mb": fmt_mb(ss), "files": sn}
                    else:
                        entry["heavy"][sub] = {"file_bytes": st.st_size}
        info["worktrees"].append(entry)

    # r123 detail (non-symlink children)
    r123_children = []
    for e in dir_size_entries(R123):
        nm = e[0]
        item = {"name": nm, "kind": e[1], "size_bytes": e[2], "size_mb": fmt_mb(e[2])}
        if e[1] == "dir":
            item["files"] = e[3]
        r123_children.append(item)
    info["r123_children"] = r123_children
    r123_lib = os.path.join(R123, "Library")
    info["r123_library_link"] = os.readlink(r123_lib) if os.path.islink(r123_lib) else None

    # C Unity libs and work
    info["c_unity"] = [{"name": x[0], "size_bytes": x[2], "size_mb": fmt_mb(x[2])} for x in dir_size_entries(C_UNITY)] if os.path.isdir(C_UNITY) else []
    info["c_work"] = [{"name": x[0], "size_bytes": x[2], "size_mb": fmt_mb(x[2])} for x in dir_size_entries(C_WORK)] if os.path.isdir(C_WORK) else []

    # G review tree
    g_top = []
    if os.path.isdir(G_REVIEW):
        with os.scandir(G_REVIEW) as it:
            for e in it:
                if e.is_dir(follow_symlinks=False):
                    s, nf, nd = dir_size(e.path)
                    g_top.append({"name": e.name, "path": e.path, "size_bytes": s, "size_mb": fmt_mb(s), "files": nf})
        g_top.sort(key=lambda x: -x["size_bytes"])
    info["g_top"] = g_top
    g_tasks = []
    if os.path.isdir(G_TASKS):
        with os.scandir(G_TASKS) as it:
            for e in it:
                if is_link(e):
                    continue
                if e.is_dir(follow_symlinks=False):
                    s, nf, nd = dir_size(e.path)
                    g_tasks.append({"name": e.name, "path": e.path, "kind": "dir", "size_bytes": s, "size_mb": fmt_mb(s), "files": nf})
                elif e.is_file(follow_symlinks=False):
                    ss = e.stat(follow_symlinks=False).st_size
                    g_tasks.append({"name": e.name, "path": e.path, "kind": "file", "size_bytes": ss, "size_mb": fmt_mb(ss), "files": 1})
        g_tasks.sort(key=lambda x: -x["size_bytes"])
    info["g_tasks"] = g_tasks

    # G task detail: per-task files top-level & zip archives
    zips = []
    for root in (G_TASKS, TAP):
        if not os.path.isdir(root):
            continue
        for dp, dn, fn in os.walk(root):
            # limit depth: G tasks 2 levels, TAP 2 levels; skip heavy dirs
            rel = os.path.relpath(dp, root)
            depth = 0 if rel == "." else rel.count(os.sep) + 1
            if depth >= (2 if root == G_TASKS else 1):
                dn[:] = []
            dn[:] = [d for d in dn if d not in ("Library", "Temp", "obj", ".git", "node_modules", "Logs", "Builds", "ArtSource")]
            for f in fn:
                if f.lower().endswith((".zip", ".7z", ".rar", ".tar", ".tar.gz")):
                    p = os.path.join(dp, f)
                    try:
                        zips.append({"path": p, "size_bytes": os.stat(p).st_size})
                    except OSError:
                        pass
    info["archives"] = zips

    # duplicate videos under TAP worktrees and G tasks
    cands = []
    def add_videos(root, max_depth=4, cap=40000):
        n = 0
        for dp, dn, fn in os.walk(root):
            rel = os.path.relpath(dp, root)
            depth = 0 if rel == "." else rel.count(os.sep) + 1
            if depth >= max_depth:
                dn[:] = []
            dn[:] = [d for d in dn if d not in ("Library", "Temp", "obj", ".git", "node_modules", "Logs")]
            for f in fn:
                if f.lower().endswith((".mp4", ".webm", ".mov", ".avi", ".mkv", ".gif")):
                    p = os.path.join(dp, f)
                    try:
                        st = os.stat(p)
                        if st.st_size >= 256 * 1024:
                            cands.append((p, st.st_size))
                            n += 1
                            if n >= cap:
                                return
                    except OSError:
                        pass
    for p in wt_paths:
        if os.path.isdir(p):
            add_videos(p, 4)
    if os.path.isdir(G_TASKS):
        add_videos(G_TASKS, 3)
    by_size = {}
    for p, s in cands:
        by_size.setdefault(s, []).append(p)
    dup_groups = []
    video_bytes = sum(s for _, s in cands)
    hashed = 0
    for s, paths in by_size.items():
        if len(paths) < 2:
            continue
        by_hash = {}
        for p in paths:
            try:
                h = hashlib.sha256()
                with open(p, "rb") as f:
                    for chunk in iter(lambda: f.read(1 << 20), b""):
                        h.update(chunk)
                hashed += 1
                by_hash.setdefault(h.hexdigest(), []).append(p)
            except OSError:
                pass
        for h, ps in by_hash.items():
            if len(ps) > 1:
                dup_groups.append({"size_bytes": s, "sha256": h, "paths": ps, "redundant_bytes": s * (len(ps) - 1)})
    dup_groups.sort(key=lambda g: -g["redundant_bytes"])
    info["video_scan"] = {"candidates": len(cands), "candidate_bytes": video_bytes, "hashed": hashed,
                          "duplicate_groups": len(dup_groups), "redundant_bytes": sum(g["redundant_bytes"] for g in dup_groups)}
    info["duplicate_videos"] = dup_groups[:300]

    # candidate table
    rows = []
    def add_row(path, category, size_bytes, recoverable, risk, evidence, recommendation="report_only"):
        rows.append({"path": path, "category": category, "size_bytes": size_bytes, "size_mb": fmt_mb(size_bytes),
                     "recoverable_from": recoverable, "risk": risk, "evidence": evidence,
                     "recommendation": recommendation})
    for w in info["worktrees"]:
        if not w["exists"]:
            continue
        p = w["path"]
        if os.path.normcase(os.path.abspath(p)) == os.path.normcase(os.path.abspath(R123)):
            continue
        dirty = w.get("dirty_lines", 0)
        ahead = w.get("ahead", "0")
        cat = "worktree"
        risk = "high" if dirty > 0 else ("medium" if ahead not in ("0", "n/a") else "low")
        add_row(p, cat, w.get("size_bytes", 0), "git branch %s commit %s" % (w.get("branch", ""), w.get("head", "")),
                risk, "dirty=%d ahead=%s behind=%s; worktree remove" % (dirty, ahead, w.get("behind", "?")),
                "candidate: verify pushed then git worktree remove")
        for sub, hv in (w.get("heavy") or {}).items():
            if "size_bytes" in hv and hv["size_bytes"] >= 50 * 1024 * 1024:
                cat2 = "unity_build" if sub == "Builds" else ("unity_cache" if sub in ("Library", "Temp", "obj", "Logs") else "task_output")
                add_row(os.path.join(p, sub), cat2, hv["size_bytes"], "recreate/rebuild or gitignored",
                        "medium" if cat2 == "unity_build" else "low", "inside worktree %s" % os.path.basename(p),
                        "candidate: remove after worktree decision" if cat2 != "unity_build" else "candidate: rebuildable build")
    for c in r123_children:
        nm = c["name"]
        if c["kind"] == "dir" and nm in ("_r123verify", "_staging_r123", "_incoming_art_b", "_incoming_art_r123", "_r1213", "_r1222b1"):
            add_row(os.path.join(R123, nm), "temp_verification" if nm in ("_r123verify", "_r1213", "_r1222b1") else "incoming_staging",
                    c["size_bytes"], "partial; verify no unique art/log before removal", "medium",
                    "r123 workspace non-git dir, files=%d" % c.get("files", 0), "candidate: archive unique evidence locally then clean")
        if c["kind"] == "dir" and nm in ("ArtReview_R44", "ArtReview_R48", "ArtReview_R49", "ArtReview_R50", "ArtReview_Audit", "ArtReview_R48Review", "ArtReview_R49C"):
            add_row(os.path.join(R123, nm), "historical_review", c["size_bytes"], "likely duplicated on G review or gitignored", "medium",
                    "r123 local review folder", "candidate: confirm cloud copies then remove")
    for z in zips:
        if z["size_bytes"] >= 1024 * 1024:
            add_row(z["path"], "source_archive", z["size_bytes"], "zip source", "low", "archive file", "report_only")
    for g in dup_groups:
        for p in g["paths"][1:]:
            add_row(p, "duplicate_video", g["size_bytes"], g["paths"][0], "low", "sha256=%s matches %s" % (g["sha256"][:16], g["paths"][0]), "candidate: remove duplicate copy")
    for nm in ("11days-archive", "11days-backup-20261217"):
        p = os.path.join("D:\\", nm)
        if os.path.isdir(p):
            s, nf, nd = dir_size(p)
            add_row(p, "backup_dir", s, "backup snapshot", "high", "D root backup folder, files=%d" % nf, "report_only: user decides")
    for cw in info.get("c_work", []):
        if cw["name"] in ("work", "legacy_pacing"):
            add_row(os.path.join(C_WORK, cw["name"]), "local_work", cw["size_bytes"], "local temp evidence", "low",
                    "C work dir", "candidate: keep until package verified")
    if info.get("c_unity"):
        for cu in info["c_unity"]:
            p = os.path.join(C_UNITY, cu["name"])
            add_row(p, "unity_library_other_drive", cu["size_bytes"], "reimported by Unity", "medium",
                    "C drive Unity Library (r123 Library junction target), not D free space", "candidate: Unity reimports; do not delete during active work")
    rows.sort(key=lambda r: -r["size_bytes"])
    info["candidates"] = rows
    info["scan_seconds"] = round(time.time() - t0, 1)
    with io.open(os.path.join(OUT, "disk_audit.json"), "w", encoding="utf-8") as f:
        json.dump(info, f, ensure_ascii=False, indent=1)
    with io.open(os.path.join(OUT, "disk_candidates.csv"), "w", encoding="utf-8", newline="") as f:
        w = csv.DictWriter(f, fieldnames=["path", "category", "size_bytes", "size_mb", "recoverable_from", "risk", "evidence", "recommendation"])
        w.writeheader()
        for r in rows:
            w.writerow(r)
    print("done", info["scan_seconds"], "s; disks", {k: v.get("free_gib") for k, v in disks.items()}, "candidates", len(rows))
    return info


if __name__ == "__main__":
    collect()
