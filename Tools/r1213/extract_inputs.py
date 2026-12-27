import os, sys, zipfile

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
RAW = os.path.join(ROOT, "_r1213", "inputs_raw")
OUT = os.path.join(ROOT, "_r1213", "unpacked")
PAIRS = [("ComboArt.zip", "combo"), ("KiraTown.zip", "kira_town"), ("KiraEyesD01-D09.zip", "kira_eyes")]

for zname, sub in PAIRS:
    zpath = os.path.join(RAW, zname)
    dest = os.path.join(OUT, sub)
    os.makedirs(dest, exist_ok=True)
    with zipfile.ZipFile(zpath) as z:
        for info in z.infolist():
            name = info.filename.replace("\\", "/")
            if name.endswith("/"):
                continue
            if name.startswith("/") or ".." in name.split("/"):
                raise SystemExit("unsafe path: " + name)
            target = os.path.join(dest, *name.split("/"))
            os.makedirs(os.path.dirname(target), exist_ok=True)
            with z.open(info) as src, open(target, "wb") as dst:
                dst.write(src.read())
    print(zname, "->", dest)
