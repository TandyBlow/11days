import hashlib, os, sys, zipfile

src, dst = sys.argv[1], sys.argv[2]
os.makedirs(dst, exist_ok=True)
with zipfile.ZipFile(src) as z:
    names = z.namelist()
    print("entries", len(names))
    for n in names:
        print(" ", n)
    z.extractall(dst)

# verify SHA256SUMS if present
for root, _, files in os.walk(dst):
    for f in files:
        if f.lower() == "sha256sums.txt":
            sums_path = os.path.join(root, f)
            bad, ok = [], 0
            with open(sums_path, encoding="utf-8-sig") as fh:
                for line in fh:
                    line = line.strip()
                    if not line:
                        continue
                    parts = line.split(None, 1)
                    if len(parts) != 2:
                        continue
                    want, rel = parts[0].lower(), parts[1].lstrip("*")
                    rel = rel.replace("\\", "/")
                    p = os.path.join(root, rel)
                    if not os.path.exists(p):
                        alt = os.path.join(dst, rel.replace("../", ""))
                        p = alt if os.path.exists(alt) else p
                    if not os.path.exists(p):
                        bad.append((rel, "missing"))
                        continue
                    h = hashlib.sha256(open(p, "rb").read()).hexdigest()
                    if h == want:
                        ok += 1
                    else:
                        bad.append((rel, h))
            print("sha ok", ok, "bad", len(bad), bad[:5])
