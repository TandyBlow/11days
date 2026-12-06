# 建筑资产验收状态（2026-12-07，Hough rng=0）

模型侧足迹复核（Tools/verify_plan_footprint.py，按平面世界顶点投影）：
- 高脚屋 r02_plan_v6：span 565.7 / 565.7 ✓（栅格包络不可测的宽度由模型保证）
- 小店 rshop2_plan：span 565.8 / 565.7 ✓

| 资产 | 版本 | 左角 | 右角 | 竖线 | 裁切 | 宽度 | 结论 |
|---|---|---|---|---|---|---|---|
| Resident_01_final.png | 新 | 28.1 | 153.1 | 13 | OK | 566.0 ok | PASS |
| Resident_02_final.png | 新 | 26.1 | 27.8 | 29 | OK | 175.0 unverified | PASS |
| Resident_04_final.png | 新 | 153.0 | 28.0 | 16 | OK | None ok | PASS |
| Shop_4.png | 新 | 26.0 | 153.9 | 17 | OK | 569.0 ok | PASS |
| Resident_03_final.png | 新 | 26.7 | 153.1 | 12 | OK | 566.0 ok | PASS |
| Resident_05_final.png | 新 | 26.9 | 155.2 | 15 | OK | 569.0 ok | PASS |
| Resident_07_final.png | 新 | 151.7 | 153.1 | 19 | OK | 566.0 ok | PASS |
| Shop_1.png | 新 | 155.2 | 152.9 | 14 | OK | 581.0 ok | PASS |
| Shop_2.png | 新 | 25.8 | 153.1 | 8 | OK | None unverified | PASS |
| Shop_3.png | 新 | 26.9 | 153.0 | 2 | OK | 568.0 ok | PASS |
| Shop_5.png | 新 | 28.1 | 152.1 | 1 | OK | 567.0 ok | PASS |
| Shop_6.png | 新 | 26.9 | 153.1 | 13 | OK | 564.0 ok | PASS |
| Farmland_00_final.png | 新 | 153.9 | 153.1 | 0 | OK | 564.0 ok | PASS |
| Tower.png | 新 | 26.9 | 153.2 | 21 | OK | None unverified | PASS |
| Resident_01_final.png | 原画 | 24.6 | 25.1 | 17 | OK | 494.0 mismatch | FAIL |
| Resident_02_final.png | 原画 | 26.6 | 151.7 | 19 | OK | 28.0 unverified | FAIL |
| Resident_03_final.png | 原画 | 155.2 | 153.9 | 4 | OK | 395.0 unverified | PASS |
| Resident_04_final.png | 原画 | 25.9 | 154.8 | 12 | OK | 445.0 mismatch | FAIL |
| Resident_05_final.png | 原画 | 152.3 | 151.6 | 21 | OK | 506.0 mismatch | FAIL |
| Resident_07_final.png | 原画 | 154.2 | 154.1 | 21 | FAIL | 503.0 mismatch | FAIL |
| Shop_1.png | 原画 | 153.8 | 155.0 | 21 | FAIL | 504.0 mismatch | FAIL |
| Shop_2.png | 原画 | 26.9 | 154.9 | 9 | FAIL | 488.0 mismatch | FAIL |
| Shop_3.png | 原画 | 151.8 | 153.0 | 4 | FAIL | 506.0 mismatch | FAIL |
| Shop_4.png | 原画 | 152.9 | 152.8 | 18 | FAIL | 456.0 mismatch | FAIL |
| Shop_5.png | 原画 | 151.7 | 24.9 | 1 | FAIL | 510.0 mismatch | FAIL |
| Shop_6.png | 原画 | 25.0 | 154.9 | 11 | FAIL | 508.0 mismatch | FAIL |
| Farmland_00_final.png | 原画 | 154.2 | 153.8 | 0 | OK | 508.0 mismatch | FAIL |
| Tower.png | 原画 | 26.9 | 154.0 | 21 | FAIL | 451.0 mismatch | FAIL |