# -*- coding: utf-8 -*-
"""持有互斥量运行 Unity 测试（EditMode/PlayMode），输出 XML/JSON 摘要。

用法: python Tools/r6fix/run_unity_tests.py --platform EditMode [--asm Tests.EditMode] [--filter FountainZoneTests] [--name r6fix_edit]
"""
import argparse
import contextlib
import json
import os
import subprocess
import sys
import time
import xml.etree.ElementTree as ET

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
UNITY = r"D:\software\unity\2022.3.27f1c1\Editor\Unity.exe"
sys.path.insert(0, HERE)
from mutex_run import NamedMutex


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--platform", default="EditMode")
    ap.add_argument("--asm", default="")
    ap.add_argument("--filter", default="")
    ap.add_argument("--name", default="")
    ap.add_argument("--out", default=os.path.join(ROOT, "_r6verify", "r6fix_tests"))
    ap.add_argument("--timeout", type=int, default=2400)
    ap.add_argument("--no-mutex", action="store_true")
    a = ap.parse_args()
    os.makedirs(a.out, exist_ok=True)
    tag = a.name or (a.platform + ("_" + os.path.basename(a.asm) if a.asm else "") + ("_" + a.filter if a.filter else ""))
    xml = os.path.join(a.out, "tests_%s.xml" % tag)
    log = os.path.join(a.out, "tests_%s.log" % tag)
    for p in (xml, log):
        if os.path.exists(p):
            os.remove(p)
    cmd = [UNITY, "-batchmode", "-projectPath", ROOT, "-runTests", "-testPlatform", a.platform]
    if a.asm:
        cmd += ["-assemblyNames", a.asm]
    if a.filter:
        cmd += ["-testFilter", a.filter]
    cmd += ["-testResults", xml, "-logFile", log]
    with (contextlib.nullcontext() if a.no_mutex else NamedMutex()):
        t0 = time.time()
        proc = subprocess.Popen(cmd, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        seen_at = None
        while time.time() - t0 < a.timeout:
            if proc.poll() is not None:
                break
            if os.path.exists(xml) and os.path.getsize(xml) > 0:
                if seen_at is None:
                    seen_at = time.time()
                elif time.time() - seen_at > 5:
                    proc.kill()
                    break
            time.sleep(1)
        try:
            proc.wait(timeout=15)
        except Exception:
            proc.kill()
    info = {"case": tag, "platform": a.platform, "asm": a.asm, "filter": a.filter,
            "rc": proc.returncode, "seconds": round(time.time() - t0, 1), "xml": xml}
    if os.path.exists(xml):
        try:
            root = ET.parse(xml).getroot()
            info.update({k: root.attrib.get(k) for k in ("total", "passed", "failed", "skipped", "result")})
            info["failed_names"] = [tc.attrib.get("fullname") or tc.attrib.get("name")
                                    for tc in root.iter("test-case") if tc.attrib.get("result") == "Failed"]
            info["failures"] = []
            for tc in root.iter("test-case"):
                if tc.attrib.get("result") != "Failed":
                    continue
                msg = tc.find(".//failure/message")
                if msg is not None and msg.text:
                    info["failures"].append({"name": tc.attrib.get("fullname") or tc.attrib.get("name"), "message": msg.text.strip()[:1200]})
        except Exception as e:
            info["parse_error"] = str(e)
    else:
        info["error"] = "no xml"
        if os.path.exists(log):
            info["log_tail"] = open(log, encoding="utf-8", errors="ignore").read()[-3000:]
    print(json.dumps(info, ensure_ascii=False, indent=1))
    summary = os.path.join(a.out, "summary_%s.json" % tag)
    json.dump(info, open(summary, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    sys.exit(0 if info.get("failed") in (None, "0") and "error" not in info and info.get("failed_names") == [] else 1)


if __name__ == "__main__":
    main()
