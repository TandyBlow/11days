# -*- coding: utf-8 -*-
"""Verify local and uploaded R12.4 review package against SHA256SUMS.txt."""
import hashlib, io, json, os, subprocess, sys


def sha(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def verify(root, label):
    sums = os.path.join(root, "SHA256SUMS.txt")
    rows = []
    for line in io.open(sums, encoding="utf-8").read().splitlines():
        if not line.strip():
            continue
        h, rel = line.split("  ", 1)
        rows.append((h, rel))
    ok = 0
    bad = []
    for h, rel in rows:
        p = os.path.join(root, rel.replace("/", os.sep))
        if os.path.exists(p) and sha(p) == h:
            ok += 1
        else:
            bad.append(rel)
    extra = []
    listed = set(r for _, r in rows)
    for base, _, fs in os.walk(root):
        for f in fs:
            rel = os.path.relpath(os.path.join(base, f), root).replace("\\", "/")
            if rel != "SHA256SUMS.txt" and rel not in listed:
                extra.append(rel)
    total = sum(os.path.getsize(os.path.join(root, r.replace("/", os.sep))) for _, r in rows)
    vids = []
    for rel in sorted(listed):
        if rel.endswith(".mp4"):
            p = os.path.join(root, rel.replace("/", os.sep))
            try:
                out = subprocess.check_output(["ffprobe", "-v", "error", "-show_entries",
                                               "format=duration,size:stream=codec_name,width,height,r_frame_rate",
                                               "-of", "json", p]).decode()
                j = json.loads(out)
                vids.append({"file": rel, "duration": j["format"]["duration"], "size": j["format"]["size"],
                             "stream": j["streams"][0]})
            except Exception as ex:
                vids.append({"file": rel, "error": str(ex)})
    print(json.dumps({"label": label, "ok": ok, "bad": bad, "extra": extra,
                      "files": len(rows) + 1, "bytes": total + os.path.getsize(sums), "videos": vids},
                     ensure_ascii=False, indent=1))
    return not bad


if __name__ == "__main__":
    verify(sys.argv[1], sys.argv[2] if len(sys.argv) > 2 else "local")
