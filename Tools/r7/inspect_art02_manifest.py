# -*- coding: utf-8 -*-
"""Summarize Art02.1 manifest clip ids/states/directions (for integration checks)."""
import json
import sys
from collections import OrderedDict, defaultdict


def main():
    path = sys.argv[1]
    data = json.load(open(path, encoding="utf-8"))
    clips = data["clips"]
    print("meta:", json.dumps(data.get("meta"), ensure_ascii=False)[:600])
    print("counts:", data.get("counts"))
    by = defaultdict(lambda: OrderedDict())
    for c in clips:
        k = (c["kind"], c["sourceId"], c["state"])
        d = by[k]
        key = (c.get("direction") or "", c.get("variant") or "")
        d.setdefault(key, []).append((c["frame"], c["file"], c.get("loop"), c.get("pivot")))
    for kind in ("res", "kira", "fx", "relic"):
        print("\n==", kind)
        for (k, sid, state), dirs in by.items():
            if k != kind:
                continue
            desc = []
            for key, frames in dirs.items():
                frames.sort()
                dirs_s = key[0] or key[1] or "-"
                desc.append("%s:%d(%s loop=%s pivot=%s)" % (dirs_s, len(frames), frames[0][1], frames[0][2], frames[0][3]))
            print(k, sid, state, "|", " ".join(desc))


if __name__ == "__main__":
    main()
