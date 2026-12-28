# -*- coding: utf-8 -*-
import json
import os

RAW = r"D:\others\TapTapGameJam\11days_r1222b1\_r1222b1"
meta = {
    "probe_01": {"scenario": "r1222b1_probe", "game_dll_sha256": "f0b1a40ed494112f530af35135d1d0360d86e31e61a7958ff681ec2cf5f0e680",
                 "git_head": "65923b5ebc226823f40671f87d30c981bc2b4c7f", "note": "build1, old probe order and single-cell pan predicate"},
    "probe_02": {"scenario": "r1222b1_probe", "game_dll_sha256": "e54b88d80391e3d1c32d26e5faeb2a510075f669b77e61961687715fdd30eb86",
                 "git_head": "a0ddc7ddbcf90555dfbc8dcaaaf191bd9f6d6c6f", "note": "build2, probe order fixed (road first)"},
    "probe_03": {"scenario": "r1222b1_probe", "game_dll_sha256": "d412bd22560acb434bb7dafeb94d624f23212c36ae765e9d9459f251dd5f0399",
                 "git_head": "e3e3c73e2c6b8f2f4ceb04ccbeb7dbf2dd805fba", "note": "build3, whole-chunk pan target"},
    "probe_04": {"scenario": "r1222b1_probe", "game_dll_sha256": "5f783035efe4faa9e51690ce13e08980343133ab88edf1e0937c7b8511e98332",
                 "git_head": "ab1cfafc672dbd0e34e6148833abefb264e44ac8", "note": "build4, road step actT split + post-up path check"},
    "probe_05": {"scenario": "r1222b1_probe", "game_dll_sha256": "76b0cb51f589726f9461e12ecafea1974e03195e6bff9438c1a5b5183116ae36",
                 "git_head": "f8491ba029d402a3ad678cb5480e31423441e0d2", "note": "build5, exact engine tick on effect records"},
    "probe_06": {"scenario": "r1222b1_probe", "game_dll_sha256": "cc32ed933747bed9cf47043d97145613d2d133a8a493cb06854610b59d59d026",
                 "git_head": "e463cd14eb905bdb87bdf976cae0d07e1eeb67f9", "note": "build6 final, pre-card pan targets footprint center"},
}
for k, v in meta.items():
    with open(os.path.join(RAW, k, "_probe_meta.json"), "w", encoding="utf-8") as f:
        json.dump(v, f, ensure_ascii=False, indent=1)
p = r"D:\others\TapTapGameJam\11days_r1222b1\Tools\r1222b1\tests\test_r1222b1.py"
s = open(p, encoding="utf-8").read()
s = s.replace('probe_03', 'probe_06')
open(p, "w", encoding="utf-8").write(s)
print("ok")
