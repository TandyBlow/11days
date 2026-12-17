# -*- coding: utf-8 -*-
"""Run FlashbackR6-targeted or full EditMode/PlayMode Unity tests under the shared mutex."""
import json
import os
import subprocess
import sys
import time
import xml.etree.ElementTree as ET
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
MUTEX = HERE / "with_mutex.py"
UNITY = r"D:\software\unity\2022.3.27f1c1\Editor\Unity.exe"
OUT = ROOT / "docs" / "fbverify"
OUT.mkdir(parents=True, exist_ok=True)

CASES = {
    "fb_edit": ("EditMode", "Tests.EditMode", "FlashbackR6"),
    "fb_play": ("PlayMode", "Tests.PlayMode", "FlashbackR6"),
    "editmode_all": ("EditMode", None, None),
    "playmode_all": ("PlayMode", None, None),
}


def run_one(name):
    platform, asm, test_filter = CASES[name]
    xml = OUT / ("tests_%s.xml" % name)
    log = OUT / ("tests_%s.log" % name)
    for p in (xml, log):
        if p.exists():
            p.unlink()
    cmd = [sys.executable, str(MUTEX), UNITY, "-batchmode", "-projectPath", str(ROOT), "-runTests", "-testPlatform", platform]
    if asm:
        cmd += ["-assemblyNames", asm]
    if test_filter:
        cmd += ["-testFilter", test_filter]
    cmd += ["-testResults", str(xml), "-logFile", str(log)]
    proc = subprocess.Popen(cmd, cwd=str(ROOT))
    seen_at = None
    deadline = time.time() + 3600
    while time.time() < deadline:
        if proc.poll() is not None:
            break
        if xml.exists() and xml.stat().st_size > 0:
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
    info = {"case": name, "platform": platform, "asm": asm, "filter": test_filter, "rc": proc.returncode}
    if xml.exists():
        try:
            root = ET.parse(xml).getroot()
            info.update({k: root.attrib.get(k) for k in ("total", "passed", "failed", "skipped", "result")})
            info["failed_names"] = [tc.attrib.get("fullname") or tc.attrib.get("name")
                                    for tc in root.iter("test-case") if tc.attrib.get("result") == "Failed"]
            info["cases"] = [tc.attrib.get("fullname") or tc.attrib.get("name") for tc in root.iter("test-case")]
        except Exception as e:
            info["parse_error"] = str(e)
    else:
        info["error"] = "no xml"
        if log.exists():
            info["log_tail"] = log.read_text(encoding="utf-8", errors="ignore")[-2500:]
    print(json.dumps(info, ensure_ascii=False, indent=2))
    return info


if __name__ == "__main__":
    names = sys.argv[1:] or ["fb_edit", "fb_play"]
    out = []
    for n in names:
        out.append(run_one(n))
    summary_path = OUT / ("tests_summary_%s.json" % "_".join(names))
    summary_path.write_text(json.dumps(out, ensure_ascii=False, indent=2), encoding="utf-8")
    print("summary ->", summary_path)
