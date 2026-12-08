# R42 P1 — 2D lighting comparison (A / B / C)

Independent Unity 2022.3.27f1c1 + URP 14.0.11 project, not imported into the main project.
Same scene, camera and layout for all three; 1920x1080; day progress 0.25 / 0.70 / 0.95.

## Access to Happy Harvest

Blocked without a Unity account:

- `https://assetstore.unity.com/packages/templates/packs/happy-harvest-2d-sample-project-259218` -> 404
- Unity Cloud public repo `2d-game-farming` -> 302 to `auth.cloud.unity.com`
- Short link `https://www.u3d.as/36GF` -> no anonymous package

Fallback used, as allowed by the brief: Unity's official `2d-renderer-samples`
(`https://github.com/Unity-Technologies/2d-renderer-samples`, Unity 2020.3 / URP 10.3.2,
cloned under `_simshots/p1_ref/` and only read as a component reference).
The test project itself is URP 14.0.11; no preview packages from the sample are imported.

## Scene

Runtime-built from the restored P0 assets:

- island `Assets/Resources/IslandR21/island_hand.png` (R37 cliff kept)
- ocean / foam / water shadow from `Assets/Resources/Ground/Water/`
- 16 road sprites restored to R34; fountain `Decoration_02`
- four buildings: `Resident_01` (平房), `Resident_02` (高脚屋), `Commercial_04` (鱼店),
  `Decoration_04` (瞭望塔), scales from their prefabs (0.2 / 0.2 / 0.2 / 0.2, fountain 0.13)

Camera `(2.92, 0.69, -10)`, orthographic size 7.5. HUD / actors hidden. Window anchors taken
from `Assets/Data/Resident_01.asset`, `Resident_02.asset`, `Commercial_04.asset`.

## Variants

| Variant | Ground / sprites | Light |
| -- | -- | -- |
| A | R34 island + roads; `Sprite-Unlit-Default` | original 2D look approximated by a per-sprite day tint and warm glow sprites at window anchors |
| B | same R34 ground; `Sprite-Lit-Default` | Global Light 2D ambient, rotating soft sun beam (`Light2D` Sprite type, additive), local Point Light 2D at the existing window anchors + tower fire, stretched shadow sprites |
| C | main project R41 route (`IslandGroundV2`, `R41GroundContact`, 4x `R41ThreeDVisual`) | R41 original 3D sun / local lights / shadows |

URP 14's `Light2D.LightType` has `Parametric`, `Freeform`, `Sprite`, `Point`, `Global` — no
`Spot` enum. The sun is therefore a Sprite Light 2D with a soft beam cookie, rotated and
tinted by the day cycle. This is the closest existing URP 14 component to the brief's sun
spot; the 3D Spot path was not used because it does not light `Sprite-Lit-Default`.

The building shadows are stretched sprite ellipses driven by the day cycle (Happy Harvest
`UpdateShadow` behaviour), not infinite shadow casters.

## Results

`contact_25.png`, `contact_70.png`, `contact_95.png`; raw 1920x1080 in `A/`, `B/`, `C/`.
`lighting_stats.json` (mean channel values and A-vs-B diff):

| Day | A mean RGB | B mean RGB | C mean RGB | A-vs-B mean / p95 / >32 px |
| -- | -- | -- | -- | -- |
| 0.25 | 115.1, 155.6, 131.9 | 122.5, 162.7, 138.1 | 133.4, 153.4, 124.5 | 7.55 / 54 / 254,843 |
| 0.70 | 114.2, 136.0, 101.1 | 112.4, 131.1, 98.5 | 133.4, 153.4, 124.5 | 17.16 / 52 / 302,899 |
| 0.95 | 63.2, 98.9, 115.6 | 62.2, 98.2, 109.5 | 121.2, 144.0, 125.5 | 28.02 / 39 / 761,387 |

Observations, not art sign-off:

- B darkens with the Global Light 2D at 0.95 and shows warm local window/fire pools; A uses
  the same day curve as a per-sprite tint plus glow sprites. The A/B diff grows from 7.6 to
  28.0 mean channel delta as the sun sets.
- At 0.25/0.70 B's sun beam and stretched shadows are visible; at 0.70 the ambient is
  dimmed by 18% and the beam is warmer.
- C's R41 ground replacement changes the visible island footprint and material (outer ring,
  grass area) at the same camera. C stays much brighter at 0.95 (mean 121 vs 63 in A) and its
  3D buildings do not match the 2D art. Both were already recorded in the R42 route decision;
  they are visible here as the C column, not as a new judgement.
- A is a simplified original-lighting stand-in (unlit sprites + tint + glow dots), not the
  main project's full `Day1CelSprite`/grade stack. C includes the main project's
  `Day1ArtDirector` overlay; A/B deliberately have no full-screen watercolor filter.

## Reproduce

```bat
Unity.exe -batchmode -quit -createProject _simshots\p1_urp14
copy project\manifest.json _simshots\p1_urp14\Packages\manifest.json
copy project\P1Capture.cs _simshots\p1_urp14\Assets\P1\Scripts\
copy project\P1Setup.cs project\P1Scene.cs project\P1Build.cs _simshots\p1_urp14\Assets\P1\Editor\
rem copy the P0 island/water/road/building/fountain sprites into
rem _simshots\p1_urp14\Assets\P1\Resources\P1\Art\ (with .meta files)
Unity.exe -batchmode -quit -projectPath _simshots\p1_urp14 -executeMethod P1Setup.CreateAssets
Unity.exe -batchmode -quit -projectPath _simshots\p1_urp14 -executeMethod P1Scene.Create
Unity.exe -batchmode -quit -projectPath _simshots\p1_urp14 -executeMethod P1Build.Build
_simshots\p1_urp14\Builds\P1\P1.exe -p1out <out>\A -p1variants A -screen-width 1920 -screen-height 1080 -screen-fullscreen 0
_simshots\p1_urp14\Builds\P1\P1.exe -p1out <out>\B -p1variants B -screen-width 1920 -screen-height 1080 -screen-fullscreen 0
```

C is captured in the main project: create `_simshots/r41_presentation.flag`, enter Play Mode
on `SampleScene`, clear the layout, instantiate the four prefabs at the same world positions,
hide HUD/actors, set the camera and `DayLighting.ProgressOverride`, and
`ScreenCapture.CaptureScreenshot`. See `project/C_capture.md`. Remove the flag afterwards.

Real save SHA-256 before/after: `c15e99d1…` unchanged (`save_sha256.txt`); the C session ran in
an isolated temp save (`state/C_state.txt`).

## Status

A/B/C are evidence for user or external review. This commit does not declare the watercolour
or lighting quality passed, and does not replace the main project's default 2D route.
