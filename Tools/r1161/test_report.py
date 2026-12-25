# -*- coding: utf-8 -*-
"""Parse Unity test XML into a compact JSON summary."""
import json
import sys
import xml.etree.ElementTree as ET

r = ET.parse(sys.argv[1]).getroot()
out = {k: r.attrib.get(k) for k in ("total", "passed", "failed", "skipped", "result")}
fails = []
for tc in r.iter("test-case"):
    if tc.attrib.get("result") == "Failed":
        m = tc.find(".//failure/message")
        fails.append({"name": tc.attrib.get("fullname") or tc.attrib.get("name"),
                      "msg": (m.text or "").strip() if m is not None else ""})
out["fails"] = fails
if len(sys.argv) > 2:
    json.dump(out, open(sys.argv[2], "w", encoding="utf-8"), ensure_ascii=False, indent=1)
print(json.dumps(out, ensure_ascii=False)[:6000])
