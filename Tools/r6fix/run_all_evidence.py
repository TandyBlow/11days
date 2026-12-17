# -*- coding: utf-8 -*-
"""单次持锁顺序执行多个取证阶段，避免反复排队互斥量。"""
import argparse
import json
import os
import shutil
import subprocess
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, HERE)
from mutex_run import NamedMutex

PY = sys.executable
FIX = os.path.join(ROOT, "Builds", "Windows_R6Fix", "第十一日.exe")
ORIG = os.path.join(ROOT, "Builds", "Windows_R6", "第十一日.exe")
OUT = os.path.join(ROOT, "_r6verify", "r6fix_tutorial")
SAVES = os.path.join(ROOT, "_r6verify", "r6fix_saves")


def run(cmd, label, allow_fail=False):
    print("\n=== " + label + " ===", flush=True)
    t0 = time.time()
    rc = subprocess.call([PY] + cmd)
    print("=== %s rc=%s seconds=%.1f ===" % (label, rc, time.time() - t0), flush=True)
    if rc != 0 and not allow_fail:
        print(json.dumps({"stage_failed": label, "rc": rc}, ensure_ascii=False))
        sys.exit(rc)


def scen(label, scenario, exe=FIX, out=None, save=None, fresh=False, extra=None, frames=False, framelog=False, fps="15", timeout=600, allow_fail=False, width=1920, height=1080):
    out = out or os.path.join(OUT, label)
    save = save or os.path.join(SAVES, label)
    cmd = [os.path.join(HERE, "run_fix_scenario.py"), scenario, "--exe", exe, "--out", out, "--save", save,
           "--timeout", str(timeout), "--no-mutex", "--width", str(width), "--height", str(height)]
    if fresh:
        cmd.append("--fresh-save")
    if frames:
        cmd += ["--frames", os.path.join(out, "frames"), "--fps", fps]
    if framelog:
        cmd += ["--framelog", os.path.join(out, "frames.csv")]
    if extra:
        cmd += ["--"] + extra
    run(cmd, label, allow_fail)


def tutorial_stage(args):
    for d in (OUT, SAVES):
        os.makedirs(d, exist_ok=True)
    if args.only and args.only != "orig_cold":
        pass
    steps = args.only.split(",") if args.only else ["all"]
    do_all = "all" in steps

    def want(k):
        return do_all or k in steps

    if want("orig_cold"):
        scen("orig_cold", "r5_entry", exe=ORIG, fresh=True, frames=True, timeout=600)
    if want("cold"):
        scen("cold1", "r5_entry", fresh=True, frames=True, framelog=True)
        scen("cold2", "r5_entry", fresh=True, framelog=True)
        scen("cold3", "r5_entry", fresh=True, framelog=True)
    if want("warm"):
        warm_save = os.path.join(SAVES, "save_warm")
        src = os.path.join(SAVES, "cold1")
        if os.path.isdir(warm_save):
            shutil.rmtree(warm_save)
        shutil.copytree(src, warm_save)
        if not os.path.exists(os.path.join(warm_save, "savegame.json")):
            print(json.dumps({"error": "cold1 save missing savegame.json", "dir": warm_save}, ensure_ascii=False))
            if not args.only:
                sys.exit(2)
        scen("warm1", "r6_tutorial", save=warm_save, extra=["-r6tutmode", "warm"], frames=True, framelog=True)
        scen("warm2", "r6_tutorial", save=warm_save, extra=["-r6tutmode", "warm"], framelog=True)
        scen("warm3", "r6_tutorial", save=warm_save, extra=["-r6tutmode", "warm"], framelog=True)
    if want("skip"):
        scen("skip", "r6_tutorial", fresh=True, extra=["-r6tutmode", "skip"], frames=True, framelog=True)
    if want("reload"):
        reload_save = os.path.join(SAVES, "save_reload")
        scen("reload1", "r6_tutorial", fresh=True, save=reload_save, extra=["-r6tutmode", "reload1"], framelog=True)
        scen("reload2", "r6_tutorial", save=reload_save, extra=["-r6tutmode", "warm"], frames=True, framelog=True)
    if want("orig_reload"):
        rel_out = os.path.join(OUT, "orig_reload")
        rel_save = os.path.join(SAVES, "orig_reload")
        run([os.path.join(HERE, "orig_reload.py"), "--exe", ORIG, "--out", rel_out, "--save", rel_save,
             "--frames", os.path.join(rel_out, "frames"), "--fps", "15", "--timeout", "480"], "orig_reload")
        scen("orig_reload_continue", "r6_load_check", exe=ORIG, out=os.path.join(OUT, "orig_reload_continue"),
             save=rel_save, frames=True, timeout=300)
    if want("fastclick"):
        run([os.path.join(HERE, "run_pl_test.py"), "--exe", ORIG, "--mode", "flow", "--variant", "doubleclick",
             "--out", os.path.join(OUT, "orig_fastclick"), "--fresh-save", "--save", os.path.join(SAVES, "orig_fastclick"),
             "--timeout", "300", "--no-mutex"], "orig_fastclick")
        run([os.path.join(HERE, "run_pl_test.py"), "--exe", FIX, "--mode", "flow", "--variant", "doubleclick",
             "--out", os.path.join(OUT, "fixed_fastclick"), "--fresh-save", "--save", os.path.join(SAVES, "fixed_fastclick"),
             "--timeout", "300", "--no-mutex"], "fixed_fastclick")
        run([os.path.join(HERE, "run_pl_test.py"), "--exe", ORIG, "--mode", "flow", "--variant", "skip_button",
             "--out", os.path.join(OUT, "orig_skip_button"), "--fresh-save", "--save", os.path.join(SAVES, "orig_skip_button"),
             "--timeout", "300", "--no-mutex"], "orig_skip_button")
        run([os.path.join(HERE, "run_pl_test.py"), "--exe", FIX, "--mode", "flow", "--variant", "skip_button",
             "--out", os.path.join(OUT, "fixed_skip_button"), "--fresh-save", "--save", os.path.join(SAVES, "fixed_skip_button"),
             "--timeout", "300", "--no-mutex"], "fixed_skip_button", allow_fail=True)
        cont_save = os.path.join(SAVES, "orig_continue")
        if os.path.isdir(cont_save):
            shutil.rmtree(cont_save)
        shutil.copytree(os.path.join(ROOT, "_r6verify", "save_r5compat"), cont_save)
        run([os.path.join(HERE, "run_pl_test.py"), "--exe", ORIG, "--mode", "flow", "--variant", "continue",
             "--out", os.path.join(OUT, "orig_continue"), "--save", cont_save,
             "--timeout", "300", "--no-mutex"], "orig_continue")
        cont_save2 = os.path.join(SAVES, "fixed_continue")
        if os.path.isdir(cont_save2):
            shutil.rmtree(cont_save2)
        shutil.copytree(os.path.join(ROOT, "_r6verify", "save_r5compat"), cont_save2)
        run([os.path.join(HERE, "run_pl_test.py"), "--exe", FIX, "--mode", "flow", "--variant", "continue",
             "--out", os.path.join(OUT, "fixed_continue"), "--save", cont_save2,
             "--timeout", "300", "--no-mutex"], "fixed_continue")


def regression_stage(args):
    scen("reg_r5_touch", "r5_touch", fresh=True, timeout=420, width=1920, height=1080)
    save_fb = os.path.join(SAVES, "save_freebuild_check")
    if os.path.isdir(save_fb):
        shutil.rmtree(save_fb)
    os.makedirs(save_fb)
    shutil.copyfile(os.path.join(ROOT, "_r6verify", "fixtures", "r59_save", "freebuild_layout.json"),
                    os.path.join(save_fb, "freebuild_layout.json"))
    scen("reg_r6_freebuild_check", "r6_freebuild_check", save=save_fb, extra=["-freebuild"], timeout=300)
    scen("reg_r6_freebuild_probe", "r6_freebuild_probe", fresh=True, extra=["-freebuild"], timeout=300)
    save_skin = os.path.join(SAVES, "save_skin")
    scen("reg_r6_skin_save", "r6_skin_save", fresh=True, save=save_skin, timeout=360)
    scen("reg_r6_skin_load", "r6_skin_load", save=save_skin, timeout=300)
    scen("reg_r6_skin_restart", "r6_skin_restart", save=save_skin, timeout=300)
    scen("reg_r6_catalog", "r6_catalog", fresh=True, timeout=360)
    old_save = os.path.join(SAVES, "save_old_load")
    if os.path.isdir(old_save):
        shutil.rmtree(old_save)
    shutil.copytree(os.path.join(ROOT, "_r6verify", "save_r5_entry_r6"), old_save)
    scen("reg_r6_load_check_old", "r6_load_check", save=old_save, timeout=300)
    scen("reg_r5_res", "r5_res", fresh=True, timeout=420)


def tests_stage(args):
    t = os.path.join(HERE, "run_unity_tests.py")
    run([t, "--no-mutex", "--platform", "EditMode", "--name", "r6fix_editmode"], "tests EditMode all", allow_fail=True)
    run([t, "--no-mutex", "--platform", "EditMode", "--asm", "Tests.EconomyR3.EditMode", "--name", "r6fix_editmode_er3"], "tests EditMode EconomyR3", allow_fail=True)
    run([t, "--no-mutex", "--platform", "PlayMode", "--name", "r6fix_playmode"], "tests PlayMode all", allow_fail=True)
    run([t, "--no-mutex", "--platform", "PlayMode", "--asm", "Tests.EconomyR3.PlayMode", "--name", "r6fix_playmode_er3"], "tests PlayMode EconomyR3", allow_fail=True)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("stage")
    ap.add_argument("--only", default="")
    a = ap.parse_args()
    with NamedMutex():
        for st in a.stage.split(","):
            if st == "tutorial":
                tutorial_stage(a)
            elif st == "fountain":
                run([os.path.join(HERE, "run_fountain.py"), "--no-mutex"], "fountain", allow_fail=True)
            elif st == "regression":
                regression_stage(a)
            elif st == "tests":
                tests_stage(a)
            else:
                print(json.dumps({"error": "unknown stage " + st}))
                sys.exit(2)


if __name__ == "__main__":
    main()
