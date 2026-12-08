# R42 P4 — integration and regression

Date: 2026-12-08. Branch `experiment/r42-art-recovery`.

## Scope and limitation

The official default is the hand-painted 2D route. The P2/P3 new-asset route is now integrated
behind the gated `-r42sprites` candidate route: 15 building types (four P2 offline sprites, ten
P3 structures including FarmLand_01, and the P3 tree), imported at 100 PPU with their anchors.
The road, fountain and heart remain 2D (road autotiling, 8x8 landmark canvas). The R41
presentation route is kept as a secondary integrated candidate. **No official rendering was
replaced**; both candidates are opt-in.

The P1 URP lighting scene and the P2 normal/depth/AO/glass passes remain in their independent/
offline form (see P2 evidence below). The main-game sprite route uses the color sprites because
the built-in pipeline has no Sprite-Lit/Secondary Textures path.

## P2 offline passes and comparison

- Per building: `ArtSource/R42Sprites/<bungalow|hut|shop|tower>/` contains `color.png`,
  `normal.png`, `depth.png`, `ao.png`, `glass.png`, `shadow.png`, `shadow_raw.png`,
  `silhouette.png`, `anchors.json`. The P2 README lists the same passes.
- Sprite version vs R41 real-time 3D at the same camera: `ArtSource/R42Evidence/P2-sprites/unity/`
  has `p2_25/70/95.png`, `c_25/70/95.png`, `compare_25/70/95.png` and `compare_means.json`.
  The P2 README reports the mean-RGB comparison; this is the required side-by-side, not a
  performance comparison.
- The main-game candidate uses `color.png` only; the normal/depth/AO/glass passes are the URP/
  offline outputs and are not consumed by the built-in sprite route.

## Build

- `Builds/Windows_R42/第十一日.exe`: final sprite-route build Succeeded at 19:26:52,
  **436 MB**, 00:00:20.8. It adds the 15 P2/P3 sprite assets and the gated `-r42sprites`
  component; normal play still defaults to the 2D route.
- The 14:41:49 build (408 MB, 00:00:45.8) added the gated `-loadsave` perf branch to
  `R41DensityTest`; the R41 same-save table was measured on it.
- The 14:06 build (00:02:06.4) has the same gameplay/art and was used for the 447/15/55/16 test
  runs and the ending/autoplay runs; `Game.dll`/`resources.assets` were refreshed then, so the
  P0 restored island/roads are in all three builds.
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
| PlayMode full (19:28–19:35) | **355 / 356**; the one failure is the known Zenject `TestSceneContextEvents` fixture missing its scene (non-game) | `playmode_full_355of356.txt` |

The full PlayMode suite completes with 355 passes; the single failure is the Zenject plugin
fixture with a missing test scene (documented in the R42 test report, not a game case). No game
test failed. The combined Economy/TownLife/Kira/UiFix group still hangs when launched as one
group; each suite passes alone.

## Dense saves

All runs use `-savedir`; the real save SHA is unchanged.

| Input | Content | Result | Evidence |
| -- | -- | -- | -- |
| `_simshots/r36_dense/save_balanced` (SHA `c1a09677…`) | 132 buildings / 215 pop, day 9 | **bad ending**; final save day 9, 132 buildings, 780 pop; `ngplus.unlocked` set | `bad132.log` |
| `_simshots/r36_dense/save` (SHA `3a8a05b9…`) | 57 buildings / 280 pop, day 1 | **bad ending**; final save day 9, 64 buildings, 280 pop; `ngplus.unlocked` set | `bad57.log` |
| `_simshots/r42/autoplay_run/savegame.json` (pre-P0 good town) | day 9, 72 buildings, 110 pop | **good ending**; finale 73 buildings, 24 attackable, 120 pop, 100 monsters; `ngplus.unlocked` set | `good.log` |
| `_simshots/r32_debug/save`, day set to 8 (NG+) | 49 buildings, 10 pop, `Resident_03_True` | **true ending** with `-buildmode heart`; the game deletes the save after the ending | `true.log` |
| same 132 save + `-r42sprites` | P2/P3 sprite candidate | **bad ending**; `[R42Sprites]` swap logs | `bad132_sprites.log` |
| same 57 save + `-r42sprites` | P2/P3 sprite candidate | **bad ending** | `bad57_sprites.log` |
| same good town + `-r42sprites` | P2/P3 sprite candidate | **good ending** | `good_sprites.log` |
| same NG+ true input + `-r42sprites` | P2/P3 sprite candidate | **true ending** | `true_sprites.log` |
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

### Same-save original vs P2/P3 sprite candidate (`-r42sprites`)

The candidate is the gated P2/P3 sprite route: 15 building types (four P2, ten P3, the tree),
color sprites at 100 PPU with their anchors. Both routes load the **same save copy**, fit the
**same camera** to the building transforms, warm up, then sample 320 frames with VSync off and no
frame cap. `FrameTimingManager` returned no GPU timing (`frameTimings=1`).

| Save | 2D avg / p95 / p99 | P2/P3 sprite candidate avg / p95 / p99 | gfx |
| -- | -- | -- | -- |
| 57 buildings / 280 pop | **1.27 / 2.25 / 2.73 ms** | **1.50 / 2.46 / 3.50 ms** | 93 / 93 MB |
| 132 buildings / 215 pop | **1.35 / 2.59 / 3.98 ms** | **2.34 / 5.78 / 9.61 ms** | 112 / 112 MB |

Evidence: `perf_save_2d_57.txt`, `perf_save_sprites_57.txt`, `perf_save_2d_132.txt`,
`perf_save_sprites_132.txt`; raw logs `perf_2d_57b.log`, `perf_sprites_57b.log`,
`perf_2d_132b.log`, `perf_sprites_132b.log`. The sprite candidate is 1.2x the 2D cost at 57 and
1.7x at 132; its worst p99 is **9.61 ms**, max 13.10 ms, both below the **16.67 ms** 60 FPS
budget. **The actual P2/P3 candidate passes the performance condition.** The decision remains
**no default swap**: the candidate is opt-in (`-r42sprites`) and its art is awaiting
user/external review; normal play stays on the hand-painted 2D route.

### Same-save original vs R41 route (secondary)

The R41 presentation route (`-r41presentation`: four 3D buildings + R41 ground/lighting, 2D
remainder) is the pre-existing integrated candidate. It was measured on the 14:41 build with the
same camera/sample method:

| Save | 2D avg / p95 / p99 | R41 candidate avg / p95 / p99 | gfx |
| -- | -- | -- | -- |
| 57 buildings / 280 pop | 1.72 / 3.01 / 4.04 ms | 2.01 / 3.11 / 4.34 ms | 93 / 100 MB |
| 132 buildings / 215 pop | 1.43 / 2.70 / 3.83 ms | 2.67 / 4.19 / 5.63 ms | 112 / 120 MB |

Evidence: `perf_save_r41_57.txt`, `perf_save_r41_132.txt`; the 2D comparison files from that build
are in the earlier commit. It also passes 60 FPS; it is secondary because the P2/P3 sprites are
the new assets under review.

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

- The P2/P3 sprite candidate is integrated behind `-r42sprites`; the dense/three-endings/NG+
  runs pass with it (132/57 bad, good, true logs), and the same-save frame comparison passes
  the 60 FPS budget. The full PlayMode suite is **355/356**; the one failure is the known Zenject
  plugin fixture with a missing test scene (non-game).
- The default remains the hand-painted 2D route. The P2/P3 candidate is opt-in and its art is
  awaiting user/external review; **no official swap** was made. The R41 route is secondary.
- The P1 URP lighting and the P2 normal/depth/AO/glass passes remain offline; the main-game
  candidate uses the color sprites. No art pass is claimed.
