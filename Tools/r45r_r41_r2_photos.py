# -*- coding: utf-8 -*-
"""Wikimedia Commons search / download for R4.1 rock reference photos."""
import argparse
import html
import json
import os
import re
import time
import urllib.parse
import urllib.request

from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BASE = os.path.join(ROOT, "ArtSource", "R45Evidence", "R4.1")
OUT = os.path.join(BASE, "r2_inputs")
WORK = os.path.join(OUT, "_work", "photos")
API = "https://commons.wikimedia.org/w/api.php"
UA = "R41RockReference/1.0 (local art study)"

QUERIES = {
    "rockA": ["glacial erratic boulder", "granite tor rock formation", "large sandstone boulder",
              "rock monolith formation", "sea stack rock"],
    "rockB": ["bedded sandstone cliff", "stratified rock cliff", "horizontal strata cliff",
              "sedimentary rock layers cliff"],
}
OK_LIC = ("public domain", "pd-", "cc0", "cc by", "cc-by", "no restrictions", "pd")


def api(params):
    url = API + "?" + urllib.parse.urlencode(params)
    req = urllib.request.Request(url, headers={"User-Agent": UA})
    return json.loads(urllib.request.urlopen(req, timeout=60).read().decode())


def strip_tags(s):
    return html.unescape(re.sub(r"<[^>]+>", "", s or "")).strip()


def lic_ok(short):
    s = short.lower()
    return any(s.startswith(k) or k in s for k in OK_LIC)


def search_all():
    os.makedirs(WORK, exist_ok=True)
    out = {}
    for sample, queries in QUERIES.items():
        seen = {}
        for q in queries:
            data = api({"action": "query", "format": "json", "generator": "search",
                        "gsrsearch": "filetype:bitmap " + q, "gsrnamespace": 6, "gsrlimit": 25,
                        "prop": "imageinfo", "iiprop": "url|size|mime|extmetadata", "iiurlwidth": 900})
            pages = data.get("query", {}).get("pages", {})
            for pid, p in pages.items():
                ii = (p.get("imageinfo") or [{}])[0]
                if pid in seen or not ii:
                    continue
                md = ii.get("extmetadata", {})
                lic = strip_tags(md.get("LicenseShortName", {}).get("value", ""))
                if not lic_ok(lic):
                    continue
                if ii.get("width", 0) < 1200 or ii.get("mime") not in ("image/jpeg", "image/png"):
                    continue
                seen[pid] = {
                    "index": 0, "pageid": pid, "title": p.get("title", ""),
                    "width": ii.get("width"), "height": ii.get("height"),
                    "thumb": ii.get("thumburl"),
                    "url": ii.get("url"),
                    "license": lic,
                    "license_url": strip_tags(md.get("LicenseUrl", {}).get("value", "")),
                    "artist": strip_tags(md.get("Artist", {}).get("value", "")),
                    "credit": strip_tags(md.get("Credit", {}).get("value", "")),
                    "page": ii.get("descriptionurl", ""),
                    "query": q,
                }
            time.sleep(0.4)
        cands = list(seen.values())
        for i, c in enumerate(cands):
            c["index"] = i
        out[sample] = cands
        thumbs = []
        for c in cands[:24]:
            path = os.path.join(WORK, "%s_%02d.jpg" % (sample, c["index"]))
            try:
                req = urllib.request.Request(c["thumb"], headers={"User-Agent": UA})
                with urllib.request.urlopen(req, timeout=60) as r, open(path, "wb") as f:
                    f.write(r.read())
                c["thumb_file"] = path
                thumbs.append(c)
            except Exception as e:
                print("thumb fail", c["title"], e)
        sheet = os.path.join(WORK, sample + "_sheet.jpg")
        make_sheet(thumbs, sheet)
        print("%s: %d candidates, sheet %s" % (sample, len(cands), sheet))
        with open(os.path.join(WORK, sample + "_candidates.json"), "w", encoding="utf-8") as f:
            json.dump(out[sample], f, ensure_ascii=False, indent=1)


def make_sheet(cands, path):
    cols, cw, ch = 4, 320, 260
    rows = (len(cands) + cols - 1) // cols
    im = Image.new("RGB", (cols * cw, max(1, rows) * ch), (245, 245, 245))
    d = ImageDraw.Draw(im)
    font = ImageFont.truetype("C:/Windows/Fonts/arialbd.ttf", 20)
    small = ImageFont.truetype("C:/Windows/Fonts/arial.ttf", 14)
    for i, c in enumerate(cands):
        x, y = (i % cols) * cw, (i // cols) * ch
        try:
            t = Image.open(c["thumb_file"]).convert("RGB")
            t.thumbnail((cw - 8, ch - 48))
            im.paste(t, (x + (cw - t.width) // 2, y + 26))
        except Exception:
            pass
        d.rectangle([x, y, x + cw - 1, y + ch - 1], outline=(180, 180, 180))
        d.rectangle([x, y, x + 60, y + 24], fill=(0, 0, 0))
        d.text((x + 4, y + 1), "%02d" % c["index"], font=font, fill=(255, 255, 0))
        d.text((x + 4, y + ch - 20), c["license"][:46], font=small, fill=(60, 60, 60))
    im.save(path, quality=88)


def download():
    with open(os.path.join(WORK, "photo_pick.json"), encoding="utf-8") as f:
        pick = json.load(f)
    photos = os.path.join(OUT, "photos")
    os.makedirs(photos, exist_ok=True)
    sources = {}
    for sample in ("rockA", "rockB"):
        p = pick[sample]
        cands = json.load(open(os.path.join(WORK, sample + "_candidates.json"), encoding="utf-8"))
        c = [x for x in cands if x["index"] == p["index"]][0]
        data = api({"action": "query", "format": "json", "pageids": c["pageid"], "prop": "imageinfo",
                    "iiprop": "url|size|mime|extmetadata", "iiurlwidth": 1600})
        page = list(data["query"]["pages"].values())[0]
        ii = page["imageinfo"][0]
        url = ii.get("thumburl") or ii["url"]
        ext = ".jpg" if (ii.get("mime") == "image/jpeg") else ".png"
        fname = "%s_ref_%s%s" % (sample, c["pageid"], ext)
        dst = os.path.join(photos, fname)
        req = urllib.request.Request(url, headers={"User-Agent": UA})
        with urllib.request.urlopen(req, timeout=120) as r, open(dst, "wb") as f:
            f.write(r.read())
        im = Image.open(dst)
        sources[sample] = {
            "file": "photos/" + fname,
            "title": c["title"],
            "page": c["page"],
            "download_url": url,
            "artist": c["artist"] or "(not stated)",
            "license": c["license"],
            "license_url": c["license_url"],
            "dimensions": list(im.size),
            "why": p["why"],
        }
        print("saved", dst, im.size)
    with open(os.path.join(photos, "sources.json"), "w", encoding="utf-8") as f:
        json.dump(sources, f, ensure_ascii=False, indent=1)
    print("sources.json written")


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("mode", choices=["search", "download"])
    a = ap.parse_args()
    if a.mode == "search":
        search_all()
    else:
        download()
