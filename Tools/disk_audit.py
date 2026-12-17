#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""磁盘审计：默认只读扫描并输出分类报告，不删除任何文件。"""
import argparse
import datetime
import json
import os
import shutil
import stat
from collections import defaultdict
from pathlib import Path

GIB = 1024 ** 3
REPARSE = getattr(stat, "FILE_ATTRIBUTE_REPARSE_POINT", 0x400)
R6_RECLAIMABLE = ("Bee/Android", "Bee/artifacts/Android", "Bee/artifacts/objcopy_5lmi", "PlayerDataCache/Android")


def _skip(entry):
    try:
        if entry.is_symlink():
            return True
        st = entry.stat(follow_symlinks=False)
        return bool(getattr(st, "st_file_attributes", 0) & REPARSE)
    except OSError:
        return True


def dir_size(path):
    total = 0
    files = 0
    stack = [str(path)]
    while stack:
        try:
            with os.scandir(stack.pop()) as it:
                for e in it:
                    try:
                        if _skip(e):
                            continue
                        if e.is_dir(follow_symlinks=False):
                            stack.append(e.path)
                        elif e.is_file(follow_symlinks=False):
                            total += e.stat(follow_symlinks=False).st_size
                            files += 1
                    except OSError:
                        pass
        except OSError:
            pass
    return total, files


def scan_project(root):
    top = defaultdict(int)
    top_files = defaultdict(int)
    lib = defaultdict(int)
    builds = defaultdict(int)
    verify = defaultdict(int)
    git = defaultdict(int)
    for cur, dirs, files in os.walk(root, followlinks=False):
        keep = []
        for d in dirs:
            p = os.path.join(cur, d)
            try:
                st = os.lstat(p)
                if stat.S_ISLNK(st.st_mode) or (getattr(st, "st_file_attributes", 0) & REPARSE):
                    continue
                keep.append(d)
            except OSError:
                pass
        dirs[:] = keep
        rel = os.path.relpath(cur, root)
        parts = [] if rel == "." else rel.split(os.sep)
        for fn in files:
            try:
                sz = os.path.getsize(os.path.join(cur, fn))
            except OSError:
                continue
            key = parts[0] if parts else "(root files)"
            top[key] += sz
            top_files[key] += 1
            if key == "Library":
                if len(parts) >= 2 and parts[1] == "Bee":
                    if len(parts) >= 3 and parts[2] == "Android":
                        lib["Bee/Android"] += sz
                    elif len(parts) >= 4 and parts[2] == "artifacts" and parts[3] == "Android":
                        lib["Bee/artifacts/Android"] += sz
                    elif len(parts) >= 4 and parts[2] == "artifacts" and parts[3] == "objcopy_5lmi":
                        lib["Bee/artifacts/objcopy_5lmi"] += sz
                    elif len(parts) >= 3 and parts[2] == "artifacts":
                        lib["Bee/artifacts/other"] += sz
                    else:
                        lib["Bee/other"] += sz
                elif len(parts) >= 3 and parts[1] == "PlayerDataCache":
                    sub = parts[2] if parts[2] in ("Android", "Win64") else "other"
                    lib["PlayerDataCache/" + sub] += sz
                elif len(parts) >= 2:
                    lib[parts[1]] += sz
                else:
                    lib["(Library root files)"] += sz
            elif key == "Builds":
                builds[parts[1] if len(parts) >= 2 else "(root files)"] += sz
            elif key == "_r6verify":
                verify[parts[1] if len(parts) >= 2 else "(root files)"] += sz
            elif key == ".git":
                git[parts[1] if len(parts) >= 2 else "(root files)"] += sz
    return dict(top), dict(top_files), dict(lib), dict(builds), dict(verify), dict(git)


def fmt(n):
    return f"{n / GIB:8.2f} GiB"


def main():
    ap = argparse.ArgumentParser(description="11days 磁盘审计（仅扫描，不删除）")
    ap.add_argument("--root", default=str(Path(__file__).resolve().parents[1]), help="Unity 工程根目录")
    ap.add_argument("--json", help="可选：输出 JSON 报告路径")
    ap.add_argument("--top", type=int, default=20, help="目录排行榜条数")
    args = ap.parse_args()
    root = Path(args.root).resolve()
    parent = root.parent
    now = datetime.datetime.now().strftime("%Y-%m-%d %H:%M:%S")
    usage = shutil.disk_usage(root)
    free_gib = usage.free / GIB
    if free_gib < 20:
        disk_state = "低于 20 GiB：暂停非必要的大型构建"
    elif free_gib < 30:
        disk_state = "低于 30 GiB：报告风险"
    else:
        disk_state = "正常"

    top, top_files, lib, builds, verify, git = scan_project(root)
    top_total = sum(top.values())
    known = ("Bee/Android", "Bee/artifacts/Android", "Bee/artifacts/objcopy_5lmi", "PlayerDataCache/Android")
    lib_reclaim = sum(lib.get(k, 0) for k in known)
    lib_keep = sum(lib.values()) - lib_reclaim
    verify_reclaim = verify.get("vid_frames", 0)
    r6_reclaim = lib_reclaim + verify_reclaim

    siblings = {}
    if parent.is_dir():
        for p in sorted(parent.iterdir()):
            if p.is_dir() and p.resolve() != root and not _skip(p):
                is_wt = (p / ".git").is_file()
                siblings[p.name] = (*dir_size(p), is_wt)

    gradle = Path(os.environ.get("USERPROFILE", str(Path.home()))) / ".gradle" / "caches"
    gradle_size = dir_size(gradle) if gradle.is_dir() else None

    out = []
    out.append("11days 磁盘审计（仅扫描，不删除）")
    out.append(f"时间: {now}")
    out.append(f"工程: {root}")
    out.append(f"{root.drive or root.anchor} 可用: {free_gib:.2f} GiB / 总计 {usage.total / GIB:.2f} GiB —— {disk_state}")
    out.append("")
    out.append("[工程顶层目录]")
    for k, v in sorted(top.items(), key=lambda kv: -kv[1])[: args.top]:
        out.append(f"  {k:<28} {fmt(v)}  files={top_files.get(k, 0)}")
    out.append(f"  {'合计':<28} {fmt(top_total)}")
    out.append("")
    out.append("[Library 分类]")
    for k in sorted(lib, key=lambda x: -lib[x]):
        tag = "可重建" if k in known else "保留"
        out.append(f"  {k:<28} {fmt(lib[k])}  {tag}")
    out.append(f"  Library 合计 {fmt(sum(lib.values()))}（可重建 {lib_reclaim / GIB:.2f} GiB）")
    out.append("")
    out.append("[Builds 子目录]")
    for k, v in sorted(builds.items(), key=lambda kv: -kv[1]):
        out.append(f"  {k:<28} {fmt(v)}")
    out.append("")
    out.append("[_r6verify 子目录 Top]")
    for k, v in sorted(verify.items(), key=lambda kv: -kv[1])[: args.top]:
        tag = "录制中间帧（可重建）" if k == "vid_frames" else "回归数据/保留"
        out.append(f"  {k:<28} {fmt(v)}  {tag}")
    out.append(f"  _r6verify 合计 {fmt(sum(verify.values()))}（中间帧 {verify_reclaim / GIB:.2f} GiB）")
    out.append(f"  R6 已知可重建缓存合计: {r6_reclaim / GIB:.2f} GiB")
    out.append("")
    out.append("[.git 分类]")
    for k, v in sorted(git.items(), key=lambda kv: -kv[1]):
        out.append(f"  {k:<28} {fmt(v)}")
    out.append("")
    out.append("[同级目录]")
    for k, (b, f, is_wt) in sorted(siblings.items(), key=lambda kv: -kv[1][0])[: args.top]:
        flag = "旧工作树" if is_wt else ("旧工程" if k.startswith("11days_") else "")
        out.append(f"  {k:<28} {fmt(b)}  files={f}  {flag}")
    if not siblings:
        out.append("  （无）")
    out.append("")
    out.append("[共享缓存（不在本工程清理范围）]")
    if gradle_size:
        out.append(f"  {gradle}  {fmt(gradle_size[0])}  files={gradle_size[1]}")
    else:
        out.append("  ~/.gradle/caches 不存在")
    out.append("  注：Android SDK/NDK/JDK 与 Unity Android 模块属于安装目录，不在此脚本删除范围。")
    text = "\n".join(out)
    print(text)

    if args.json:
        data = {
            "time": now,
            "root": str(root),
            "free_bytes": usage.free,
            "total_bytes": usage.total,
            "free_gib": round(free_gib, 4),
            "disk_state": disk_state,
            "top": {k: {"bytes": v, "files": top_files.get(k, 0)} for k, v in top.items()},
            "library": lib,
            "builds": builds,
            "r6verify": verify,
            "git": git,
            "r6_reclaimable_bytes": r6_reclaim,
            "siblings": {k: {"bytes": v[0], "files": v[1], "is_worktree": v[2]} for k, v in siblings.items()},
            "gradle_cache_bytes": gradle_size[0] if gradle_size else None,
        }
        Path(args.json).write_text(json.dumps(data, ensure_ascii=False, indent=2), encoding="utf-8")
        print(f"JSON 已写入: {args.json}")


if __name__ == "__main__":
    main()
