# -*- coding: utf-8 -*-
"""Run the EditMode / PlayMode test assemblies in batch mode and print pass/fail summary."""
import json
import os
import re
import subprocess
import sys
import time
import xml.etree.ElementTree as ET

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
UNITY = r"D:\software\unity\2022.3.27f1c1\Editor\Unity.exe"
OUT = os.path.join(ROOT, "docs", "MobileUIR5")

CASES = [
    ("editmode_all", "EditMode", None),
    ("editmode_r3", "EditMode", "Tests.EconomyR3.EditMode"),
    ("playmode_all", "PlayMode", None),
    ("playmode_r3", "PlayMode", "Tests.EconomyR3.PlayMode"),
    ("editmode_r5", "EditMode", "Tests.EditMode"),
    ("playmode_r5", "PlayMode", "Tests.PlayMode"),
]


def run_one(name, platform, asm):
    xml = os.path.join(OUT, "tests_%s.xml" % name)
    log = os.path.join(OUT, "tests_%s.log" % name)
    for p in (xml, log):
        if os.path.exists(p):
            os.remove(p)
    cmd = [UNITY, "-batchmode", "-projectPath", ROOT, "-runTests",
           "-testPlatform", platform]
    if asm:
        cmd += ["-assemblyNames", asm]
    cmd += ["-testResults", xml, "-logFile", log]
    proc = subprocess.Popen(cmd)
    seen_at = None
    deadline = time.time() + 1800
    while time.time() < deadline:
        if proc.poll() is not None:
            break
        if os.path.exists(xml) and os.path.getsize(xml) > 0:
            if seen_at is None:
                seen_at = time.time()
            elif time.time() - seen_at > 4:
                proc.kill()
                break
        time.sleep(1)
    try:
        proc.wait(timeout=10)
    except Exception:
        proc.kill()
    info = {"case": name, "platform": platform, "asm": asm, "rc": proc.returncode}
    if os.path.exists(xml):
        try:
            root = ET.parse(xml).getroot()
            info.update({k: root.attrib.get(k) for k in ("total", "passed", "failed", "skipped", "result")})
            failed = []
            for tc in root.iter("test-case"):
                if tc.attrib.get("result") == "Failed":
                    failed.append(tc.attrib.get("fullname") or tc.attrib.get("name"))
            info["failed_names"] = failed
        except Exception as e:
            info["parse_error"] = str(e)
    else:
        info["error"] = "no xml"
        if os.path.exists(log):
            tail = open(log, encoding="utf-8", errors="ignore").read()[-2000:]
            info["log_tail"] = tail
    print(json.dumps(info, ensure_ascii=False, indent=2))
    return info


if __name__ == "__main__":
    names = sys.argv[1:] or [c[0] for c in CASES]
    out = []
    for name, platform, asm in CASES:
        if name in names:
            out.append(run_one(name, platform, asm))
    with open(os.path.join(OUT, "tests_summary.json"), "w", encoding="utf-8") as f:
        json.dump(out, f, ensure_ascii=False, indent=2)
