# R12.0.1 Phase 8：对抗策略与自动搜索（摘要）

命名对抗策略 41 个（每策略 train/valid/holdout 各 3 种子 = 369 局）；随机参数搜索 12000 局（1 种子），验证 153 局，留出 72 局。搜索空间：16 个基础策略 × 5 技能档 × 节奏/每次动作数 × 限制/移动/第九日改动/只做需求/空过模式 × 二周目。

有效局：主评估 369/369，搜索 12000/12000，验证 153/153，留出 72/72。

## 命名策略按目标前三（训练集）

| 目标 | 方向 | 第1 | 第2 | 第3 |
|---|---|---|---|---|
| final_funds | max | district_focus (50579.2) | needs_first (41757.3) | balanced (39606.1) |
| total_income | max | district_focus (98403.9) | needs_first (89539.0) | balanced (85762.4) |
| net_assets | max | district_focus (85273.4) | needs_first (76916.2) | balanced (73149.9) |
| final_pop | max | high_pop_residential (1204.0) | day9_mass_demolish_50 (1056.7) | balanced (1021.7) |
| coverage_total | max | extreme_fast (0.8) | district_focus (0.7) | needs_first (0.7) |
| effective_served | max | high_pop_residential (804.5) | district_focus (775.7) | day9_mass_demolish_50 (767.7) |
| memory_events | max | extreme_fast (1632.7) | high_pop_residential (1228.0) | high_density (1225.7) |
| memory_diversity | max | mixed (82.3) | combo_first (64.3) | repeated_same_combo (64.3) |
| final_buildings | max | extreme_fast (513.0) | defense_first (364.7) | day9_defense_build (361.7) |
| richness | max | mixed (56.3) | combo_first (30.0) | repeated_same_combo (30.0) |
| actions_low | min | only_needs (3.0) | no_development (3.0) | cheap_repeat (30.7) |
| waiting_low | min | no_commerce (0.0) | few_residences (5.0) | beautify_first (73.3) |
| idle_low | min | first_time_player (0.0) | novice_first_time (0.0) | low_frequency_cadence3 (0.0) |
| defense_cover | max | first_time_player (0.2) | novice_first_time (0.2) | low_frequency_cadence3 (0.2) |

## 留出最终候选（按目标）

| 目标 | 候选 | 验证均值 | 留出均值 | 配置要点 |
|---|---|---:|---:|---|
| final_funds | srch_04077 | 48394.10 | 48522.85 | {"name": "srch_04077", "base": "residence", "skill": "optimizer", "playthrough": 1, "params": {"cadence": 1, "per_call": 2}, "mode": null, "opts": null} |
| total_income | srch_03574 | 100665.90 | 96766.96 | {"name": "srch_03574", "base": "residence", "skill": "extreme", "playthrough": 2, "params": {"cadence": 1, "per_call": 2}, "mode": null, "opts": null} |
| net_assets | srch_04077 | 84831.20 | 82901.55 | {"name": "srch_04077", "base": "residence", "skill": "optimizer", "playthrough": 1, "params": {"cadence": 1, "per_call": 2}, "mode": null, "opts": null} |
| final_pop | srch_05051 | 1601.33 | 1619.67 | {"name": "srch_05051", "base": "compact", "skill": "optimizer", "playthrough": 1, "params": {"cadence": 1, "per_call": 2}, "mode": "demolish90", "opts": null} |
| coverage_total | srch_08708 | 0.84 | 0.85 | {"name": "srch_08708", "base": "district", "skill": "optimizer", "playthrough": 1, "params": {"cadence": 1, "per_call": 2}, "mode": null, "opts": null} |
| effective_served | srch_05051 | 1287.33 | 1232.60 | {"name": "srch_05051", "base": "compact", "skill": "optimizer", "playthrough": 1, "params": {"cadence": 1, "per_call": 2}, "mode": "demolish90", "opts": null} |
| memory_events | srch_11180 | 1898.67 | 1901.00 | {"name": "srch_11180", "base": "mixed_city", "skill": "novice", "playthrough": 1, "params": {"cadence": 1, "per_call": 2}, "mode": null, "opts": null} |
| memory_diversity | srch_03571 | 82.67 | 81.00 | {"name": "srch_03571", "base": "mixed_city", "skill": "optimizer", "playthrough": 1, "params": {"cadence": 1, "per_call": 1}, "mode": null, "opts": null} |
| final_buildings | srch_06440 | 549.00 | 549.33 | {"name": "srch_06440", "base": "redevelopment", "skill": "novice", "playthrough": 2, "params": {"cadence": 1, "per_call": 2}, "mode": "restricted", "opts": {}} |
| richness | srch_03571 | 56.33 | 56.33 | {"name": "srch_03571", "base": "mixed_city", "skill": "optimizer", "playthrough": 1, "params": {"cadence": 1, "per_call": 1}, "mode": null, "opts": null} |
| actions_low | srch_00015 | 3.00 | 3.00 | {"name": "srch_00015", "base": "expansion", "skill": "novice", "playthrough": 1, "params": {"cadence": 2, "per_call": 1}, "mode": "idle", "opts": null} |
| waiting_low | srch_00088 | 0.00 | 0.00 | {"name": "srch_00088", "base": "road_exploit", "skill": "ng_defender", "playthrough": 1, "params": {"cadence": 1, "per_call": 1}, "mode": "restricted", "opts":  |
| idle_low | srch_10665 | 0.00 | 0.00 | {"name": "srch_10665", "base": "district", "skill": "optimizer", "playthrough": 1, "params": {"cadence": 1, "per_call": 1}, "mode": null, "opts": null} |
| defense_cover | srch_10665 | 0.19 | 0.19 | {"name": "srch_10665", "base": "district", "skill": "optimizer", "playthrough": 1, "params": {"cadence": 1, "per_call": 1}, "mode": null, "opts": null} |
