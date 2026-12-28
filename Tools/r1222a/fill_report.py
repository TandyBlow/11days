# -*- coding: utf-8 -*-
"""Fill real-sample numbers, git and package stats into 00 acceptance report."""
import hashlib
import json
import os
import re
import subprocess

ROOT = r"D:\others\TapTapGameJam\11days_r1222a"
DOCS = os.path.join(ROOT, "docs", "r1222a")
PKG = os.path.join(ROOT, "deliver", "R12.2.2-A_真实经营基线与模拟器差异审查")
AN = os.path.join(ROOT, "_r1222a", "analysis")


def sha(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def git(args):
    try:
        return subprocess.check_output(["git"] + args, cwd=ROOT, stderr=subprocess.DEVNULL,
                                       text=True, encoding="utf-8").strip()
    except Exception as e:
        return "ERR:" + str(e)


def num(x, fmt="{:.2f}"):
    if x is None:
        return "—"
    return fmt.format(float(x))


def main():
    real = json.load(open(os.path.join(AN, "real.json"), encoding="utf-8"))
    samples = real["samples"]
    rep = {"__GIT_HEAD__": git(["rev-parse", "HEAD"])}
    head = rep["__GIT_HEAD__"]
    remote = git(["ls-remote", "--heads", "origin", "experiment/r1222-real-baseline"])
    rep["__GIT_PUSH__"] = ("远端已确认该分支指向 %s" % remote.split()[0]) if remote and remote.startswith(head) else \
        ("远端未匹配当前 HEAD：%s" % remote if remote else "未确认推送")
    notes = []
    for sid, tag in (("B2_planned_5101", "B2"), ("B3_planned_5102", "B3"),
                     ("C2_highcov_5101", "C2"), ("C3_highcov_5102", "C3")):
        s = samples.get(sid) or {}
        fm = s.get("final_metrics") or {}
        off = s.get("raw_summary") or {}
        man = s.get("manifest") or {}
        res = man.get("result_pass_fail") or {}
        deny = s.get("deny_log_counts") or {}
        rep["__%s_ACT__" % tag] = str(fm.get("actions", "—"))
        rep["__%s_BLD__" % tag] = "%d (%d/%d)" % (fm.get("nonroad_nonfountain_active", 0),
                                                   fm.get("functional_active", 0), fm.get("scenery_active", 0))
        rep["__%s_ROAD__" % tag] = "%d (%d)" % (fm.get("road_blocks", 0), fm.get("road_cells", 0))
        rep["__%s_COV__" % tag] = num(fm.get("coverage_total"), "{:.4f}")
        rep["__%s_POP__" % tag] = str(fm.get("pop", "—"))
        rep["__%s_FUNDS__" % tag] = num(fm.get("funds"))
        inc = fm.get("total_income") if fm.get("total_income") is not None else off.get("cumulative_income")
        sp = fm.get("total_spend") if fm.get("total_spend") is not None else off.get("cumulative_spend")
        rep["__%s_INC__" % tag] = "%s / %s" % (num(inc), num(sp, "{:.0f}"))
        rep["__%s_RESULT__" % tag] = "pass%s/fail%s; UI步骤失败记%s; day%s" % (
            res.get("pass", "?"), res.get("fail", "?"), deny.get("FAILED ", 0), fm.get("day", "?"))
        notes.append("%s：log FAILED 步 %s、road_pre-card_bad %s、preview mismatch %s；实际执行步数少于计划（道路1步失败、部分构建步骤因preview mismatch/no build button bounds/catalog did not open失败），终局以raw引擎导出为准" % (
            sid, deny.get("FAILED ", 0), deny.get("road pre-card bad", 0), deny.get("preview mismatch", 0)))
    rep["__BC_SAMPLE_NOTES__"] = "B/C 样本 UI 步骤失败摘要（来自 player.log `[R5Full9] FAILED` 计数，真实记录未删改）：" + "；".join(notes) + "。"
    man = json.load(open(os.path.join(PKG, "MANIFEST.json"), encoding="utf-8"))
    extra = [os.path.join(PKG, "MANIFEST.json"), os.path.join(PKG, "SHA256SUMS.txt")]
    total_files = man["file_count"] + sum(1 for p in extra if os.path.exists(p))
    total_bytes = man["total_size_bytes"] + sum(os.path.getsize(p) for p in extra if os.path.exists(p))
    rep["__PKG_STATS__"] = "文件 %d 个（含 MANIFEST.json 与 SHA256SUMS.txt；SHA256SUMS.txt 覆盖除自身外全部 %d 个文件），总计 %.2f MiB（%d 字节）" % (
        total_files, total_files - 1, total_bytes / 1048576.0, total_bytes)
    rep["__PKG_SIZE_NOTE__"] = ("总容量低于 UI/交互任务 15 MB 建议值与 40 MB 上限" if total_bytes <= 15 * 1048576
                                else ("总容量高于 15 MB 建议值但低于 40 MB 上限，因原始 JSON/快照/日志与必要证据保留；见 08 索引" if total_bytes <= 40 * 1048576
                                      else "总容量超过 40 MB 常规上限，按任务'原始数据不得省略'保留并说明"))
    # verify sha
    bad = []
    n = 0
    for line in open(os.path.join(PKG, "SHA256SUMS.txt"), encoding="utf-8"):
        line = line.rstrip("\n")
        if not line:
            continue
        h, rel = line.split("  ", 1)
        p = os.path.join(PKG, rel)
        n += 1
        if not os.path.exists(p) or sha(p) != h:
            bad.append(rel)
    rep["__SHA_RESULT__"] = "校验 %d 个文件，%s" % (n, "全部通过（0 个不匹配）" if not bad else "不匹配：" + ",".join(bad))
    p = os.path.join(DOCS, "00_验收报告.md")
    t = open(p, encoding="utf-8").read()
    for k, v in rep.items():
        t = t.replace(k, v)
    open(p, "w", encoding="utf-8", newline="\n").write(t)
    os.makedirs(PKG, exist_ok=True)
    open(os.path.join(PKG, "00_验收报告.md"), "w", encoding="utf-8", newline="\n").write(t)
    left = re.findall(r"__[A-Z0-9_]+__", t)
    print(json.dumps({"filled": len(rep), "left": left, "pkg_files": man["file_count"],
                      "pkg_bytes": man["total_size_bytes"], "sha_bad": bad}, ensure_ascii=False))


if __name__ == "__main__":
    main()
