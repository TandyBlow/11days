# R42 P4 — integration and regression

Date: 2026-12-08. Branch `experiment/r42-art-recovery`.

## Scope and limitation

The official default is the hand-painted 2D route. P1 (URP 14 lighting) and P2 (offline sprites)
live in the independent `_simshots/p1_urp14` project; P3 produces structure renders, not an
integrated art pass. Neither P2 nor P3 is integrated, so the **new-asset route** has no same-save
comparison yet.

To still execute the required same-save comparison, the integrated R41 presentation route
(`-r41presentation`: four 3D buildings + R41 ground/lighting, 2D remainder) is measured against
the 2D route on the same dense saves. That is the only full-game candidate rendering scheme in
this build. No official rendering was replaced.

## Build

- `Builds/Windows_R42/第十一日.exe`: final same-save-perf build Succeeded at 14:41:49,
  408 MB, 00:00:45.8 (`build-report.txt`). It adds only the gated `-loadsave` perf branch to
  `R41DensityTest`; normal play is unchanged.
- The 14:06 build (00:02:06.4) has the same gameplay/art and was used for the 447/15/55/16 test
  runs and the ending/autoplay runs; `Game.dll`/`resources.assets` were refreshed then, so the
  P0 restored island/roads are in both builds.
- The launcher exe itself kept its 11:31 timestamp (incremental copy); the refreshed data files
  are the build content.

## Test suites

| Suite | Result | Evidence |
| -- | -- | -- |
| EditMode full | **447 / 447** (14:23:10) | `editmode_447.txt` |
| PlayMode filtered: Lighting/GroundLayer/SaveIsolation | **15 / 15** (14:24:09) | `playmode_filtered_15.txt` |
| PlayMode `UiFixTests` alone | **5 / 5** (14:32:23) | `playmode_uifix_5.txt` |
| PlayMode `EconomyTests` alone | **18 / 18** (14:34:01) | `playmode_economy_18.txt` |
| PlayMode `TownLifeTests` alone | **1 / 1** (14:34:45) | `playmode_townlife_1.txt` |
| PlayMode `KiraTests` alone | **12 / 12** (14:35:46) | `playmode_kira_12.txt` |
| PlayMode `EndingTourTests` alone | **4 / 4** (14:36:16) | `playmode_endingtour_4.txt` |
| PlayMode `FinaleTests` alone (incl. high-population/finale paths) | **16 / 16** (14:39:35) | `playmode_finale_16.txt` |
| PlayMode: Economy/TownLife/Kira/UiFix together | started 14:19:42, no `run finished`; stopped | `test-run-trace.log` |
| PlayMode full (earlier attempt) | Finale suite hang, known issue | `test-run-trace.log` |

The partial PlayMode suite is the known Finale/high-population hang; no failure was produced,
so it is recorded as not completed rather than passed.

## Dense saves

All runs use `-savedir`; the real save SHA is unchanged.

| Input | Content | Result | Evidence |
| -- | -- | -- | -- |
| `_simshots/r36_dense/save_balanced` (SHA `c1a09677…`) | 132 buildings / 215 pop, day 9 | **bad ending**; final save day 9, 132 buildings, 780 pop; `ngplus.unlocked` set | `bad132.log` |
| `_simshots/r36_dense/save` (SHA `3a8a05b9…`) | 57 buildings / 280 pop, day 1 | **bad ending**; final save day 9, 64 buildings, 280 pop; `ngplus.unlocked` set | `bad57.log` |
| `_simshots/r42/autoplay_run/savegame.json` (pre-P0 good town) | day 9, 72 buildings, 110 pop | **good ending**; finale 73 buildings, 24 attackable, 120 pop, 100 monsters; `ngplus.unlocked` set | `good.log` |
| `_simshots/r32_debug/save`, day set to 8 (NG+) | 49 buildings, 10 pop, `Resident_03_True` | **true ending** with `-buildmode heart`; the game deletes the save after the ending | `true.log` |
| new game, 30x defense, GPU batchmode | — | bad ending | `bad_newgame_gpu.log` |
| new game, 30x defense, pre-P0 R42 build | — | good ending (historical reference) | `good_r42prep0.log` |

The two dense towns lose the day-10 defense; the known-good town wins. The new-game outcome
changes with GPU vs `-nographics`/frame timing, so it is recorded as autoplay data, not as a
rendering pass/fail.

Two concurrent autoplay processes caused an `IOException` on the shared
`Acceptance_20261202/logs/strategy_defense_build_s0.csv`; the affected true attempt is kept in
`true_attempt_sharingviolation.log`. Runs were then serialized and the true ending passed.
Several runs keep their player process alive after the ending log; each was stopped after the
result was written.

## Performance, 1920x1080, same machine

### Same-save original vs integrated candidate

The candidate is the integrated R41 presentation route (`-r41presentation`: four 3D buildings +
R41 ground/lighting, 2D remainder). Both routes load the **same save copy**, fit the **same
camera** to the building transforms, warm up, then sample 320 frames with VSync off and no frame
cap. `FrameTimingManager` returned no GPU timing (`frameTimings=1`), so these are frame times and
CPU main-thread times.

| Save | 2D avg / p95 / p99 | R41 candidate avg / p95 / p99 | gfx |
| -- | -- | -- | -- |
| 57 buildings / 280 pop | **1.72 / 3.01 / 4.04 ms** | **2.01 / 3.11 / 4.34 ms** | 93 / 100 MB |
| 132 buildings / 215 pop | **1.43 / 2.70 / 3.83 ms** | **2.67 / 4.19 / 5.63 ms** | 112 / 120 MB |

Evidence: `perf_save_2d_57.txt`, `perf_save_r41_57.txt`, `perf_save_2d_132.txt`,
`perf_save_r41_132.txt`; raw logs `perf_2d_57.log` etc. The candidate is 1.2x the 2D cost at 57
and 1.9x at 132, but both are far inside the **16.67 ms** 60 FPS budget. The performance condition
does not block the candidate. The decision is still **no swap**: the P2/P3 new-asset route is not
integrated and is awaiting art review; the R41 route remains opt-in by flag.

### Synthetic density harness

The `-r41density N` harness spawns N buildings in the shipped 2D route and reports
`FrameTimingManager` frame times. `frameTimings=1` means GPU timing was unavailable; the CPU main
thread still measured.

| N | avg | p95 | p99 | gfx | Evidence |
| --: | --: | --: | --: | --: | -- |
| 57 (current P0 build) | **1.40 ms** | **2.73** | **3.38** | 93 MB | `perf57.log` |
| 132 (current P0 build) | **1.28 ms** | **2.23** | **2.80** | 95 MB | `perf132.log` |
| 57 (R42 pre-P0 build) | 1.21 ms | 2.20 | 2.93 | 93 MB | `perf57_r42prep0.txt` |

The 60 FPS frame budget is 16.67 ms; all synthetic samples are far below it. The current
57-building result is 0.19 ms slower than the pre-P0 R42 sample; both are measurement-level
differences on this harness.

## Interactions

- The autoplay exercises building placement/upgrade, economy, combat and all three endings.
- Hover fade, demolition, upgrade and load visuals were verified in R41 and are unchanged by
  P0 (asset-only island/roads plus the day tint). Evidence remains in `_simshots/r41/`
  (`R41_p1e_hover_on/off.png`, `build_shop.png`, `demolish_shop.png`, `upgrade_hut.png`,
  `load_hut_bungalow.png`).
- The individual PlayMode suites pass: filtered **15/15**, UiFix **5/5**, Economy **18/18**,
  TownLife **1/1**, Kira **12/12**, EndingTour **4/4**, FinaleTests **16/16** (including the
  high-population/finale paths): **71/71** cases run. The combined
  Economy/TownLife/Kira/UiFix run hung, so the full 73-case suite is not claimed; each suite
  passes alone. The autoplay covers the three endings and NG+.

## Save isolation

- Real save: `C:\Users\26494\AppData\LocalLow\玉振翼工作室\第十一日\savegame.json`
  SHA256 `c15e99d1dc42eb89bb87f2b00b42385ab56a68020469b39f4217f1deea8ea841`, before and after.
- Dense input SHAs and the edited true input are in `save_hashes.txt`; each run used its own
  `-savedir` and the game's `SaveIsolationBootstrap`.
- No test wrote to the real save directory.

## Reproduce

```powershell
# build (editor method; the scheduled build runs on the next editor update)
BuildTool.ScheduleBuildR42()

# suites (editor)
R41TestRunner.StartEdit("")
R41TestRunner.StartPlay("LightingTests;GroundLayerTests;SaveIsolationPlayTests")

# 1080p frame time
Builds\Windows_R42\第十一日.exe -batchmode -r41density 57 -savedir _simshots\r42_p4\perf57 `
  -screen-width 1920 -screen-height 1080 -screen-fullscreen 0 -logFile _simshots\r42_p4\perf57.log
Builds\Windows_R42\第十一日.exe -batchmode -r41density 132 -savedir _simshots\r42_p4\perf132 `
  -screen-width 1920 -screen-height 1080 -screen-fullscreen 0 -logFile _simshots\r42_p4\perf132.log

# same-save original vs integrated R41 candidate (copy the save into each -savedir first)
Builds\Windows_R42\第十一日.exe -batchmode -r41density 57 -loadsave `
  -savedir _simshots\r42_p4\perf_2d_57 -screen-width 1920 -screen-height 1080 `
  -screen-fullscreen 0 -logFile _simshots\r42_p4\perf_2d_57.log
Builds\Windows_R42\第十一日.exe -batchmode -r41density 57 -loadsave -r41presentation `
  -savedir _simshots\r42_p4\perf_r41_57 -screen-width 1920 -screen-height 1080 `
  -screen-fullscreen 0 -logFile _simshots\r42_p4\perf_r41_57.log
# repeat with -r41density 132 and perf_2d_132 / perf_r41_132

# endings (copy the input save into the isolated dir first)
第十一日.exe -batchmode -nographics -loadsave -savedir <iso> -autoplay -autostrategy defense `
  -timescale 30 -logFile <log>                       # dense / good
第十一日.exe -batchmode -nographics -loadsave -savedir <iso> -autoplay -buildmode heart `
  -timescale 30 -daylen 3 -logFile <log>             # NG+ true
```

## Review / next

- The three endings and NG+ work on the current build; the two dense towns lose under the
  defense autoplay.
- The integrated R41 presentation candidate is measured on the same dense saves and is well
  inside 60 FPS. Performance is not the blocker. The P2/P3 new-asset route is not integrated;
  its same-save comparison needs the art review and integration, and no official swap was made.
- P1/P2 art and the P3 structure renders are for user/external review. No art pass is claimed.
