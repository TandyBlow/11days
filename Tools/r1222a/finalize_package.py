# -*- coding: utf-8 -*-
"""Refresh MANIFEST.json and SHA256SUMS.txt for the staged delivery package."""
import hashlib
import json
import os
import subprocess

ROOT = r"D:\others\TapTapGameJam\11days_r1222a"
PKG = os.path.join(ROOT, "deliver", "R12.2.2-A_真实经营基线与模拟器差异审查")
MAN = os.path.join(PKG, "MANIFEST.json")


def sha(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def git(args):
    try:
        return subprocess.check_output(["git"] + args, cwd=ROOT, stderr=subprocess.DEVNULL,
                                       text=True, encoding="utf-8").strip()
    except Exception as e:
        return "ERR:" + str(e)


def main():
    man = json.load(open(MAN, encoding="utf-8"))
    man["git_branch"] = git(["rev-parse", "--abbrev-ref", "HEAD"])
    man["git_head"] = git(["rev-parse", "HEAD"])
    for label, wt in (("formal_worktree_11days_r117", r"D:\others\TapTapGameJam\11days_r117"),
                      ("experiment_worktree_11days_r1222a", ROOT)):
        if os.path.isdir(wt):
            man.setdefault("git_state", {})[label] = {
                "branch": git(["-C", wt, "rev-parse", "--abbrev-ref", "HEAD"]),
                "head": git(["-C", wt, "rev-parse", "HEAD"]),
                "status_short": git(["-C", wt, "status", "--short"]).splitlines()[:80]}
    import sys
    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
    import r1222a_lib as L
    man["real_save_now"] = L.real_save_hashes()
    files = []
    for dp, dns, fns in os.walk(PKG):
        for f in fns:
            p = os.path.join(dp, f)
            rel = os.path.relpath(p, PKG).replace("\\", "/")
            if rel in ("MANIFEST.json", "SHA256SUMS.txt"):
                continue
            files.append({"path": rel, "size": os.path.getsize(p), "sha256": sha(p),
                          "category": rel.split("/")[0] if "/" in rel else "report"})
    files.sort(key=lambda z: z["path"])
    man["file_count"] = len(files)
    man["total_size_bytes"] = sum(f["size"] for f in files)
    man["files"] = files
    with open(MAN, "w", encoding="utf-8") as f:
        json.dump(man, f, ensure_ascii=False, indent=2)
    sums = []
    for dp, dns, fns in os.walk(PKG):
        for f in fns:
            if f == "SHA256SUMS.txt":
                continue
            p = os.path.join(dp, f)
            rel = os.path.relpath(p, PKG).replace("\\", "/")
            sums.append("%s  %s" % (sha(p), rel))
    sums.sort(key=lambda z: z.split("  ", 1)[1])
    with open(os.path.join(PKG, "SHA256SUMS.txt"), "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(sums) + "\n")
    print(json.dumps({"git_head": man["git_head"], "file_count": man["file_count"],
                      "total_size_bytes": man["total_size_bytes"], "sum_lines": len(sums)}, ensure_ascii=False))


if __name__ == "__main__":
    main()
