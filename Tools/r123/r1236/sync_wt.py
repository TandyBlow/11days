# -*- coding: utf-8 -*-
"""Copy working-tree changes (git status) from the D: worktree to the C: build worktree."""
import os
import shutil
import subprocess
import sys

SRC = r"D:\others\TapTapGameJam\11days_r123"
DST = sys.argv[1] if len(sys.argv) > 1 else r"C:\UnityLibs\r123\wt_r1236"
ALLOW = ("Assets/", "ProjectSettings/", "Packages/", "Tools/", "docs/")


def main():
    out = subprocess.check_output(["git", "-C", SRC, "status", "--porcelain"], text=True, encoding="utf-8", errors="replace")
    n = 0
    for line in out.splitlines():
        if len(line) < 4:
            continue
        st, path = line[:2], line[3:].strip()
        if path.startswith('"') and path.endswith('"'):
            path = path[1:-1].encode("latin1", "ignore").decode("gbk", "replace")
        if " -> " in path:
            path = path.split(" -> ")[-1]
        path = path.replace("\\", "/")
        if not path.startswith(ALLOW):
            continue
        s = os.path.join(SRC, path)
        d = os.path.join(DST, path)
        try:
            if "D" in st and not os.path.exists(s):
                continue
            if os.path.isdir(s):
                continue
            os.makedirs(os.path.dirname(d), exist_ok=True)
            shutil.copy2(s, d)
            n += 1
        except Exception as e:
            print("skip", path, e)
    print("synced", n, "files to", DST)


if __name__ == "__main__":
    main()
