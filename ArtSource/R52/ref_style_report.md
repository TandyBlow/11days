# R52 参考美术盘点与风格结论 (Reference Art Inventory, Read-Only Audit)

Sources: `G:\我的云端硬盘\11days-review\TownWatercolor_20261215\01_水彩空岛.png`, `02_繁花小镇.png` (both 1347×1167 RGB). Viewed full-frame plus 11 supplied 2× crops (`_simshots/r52/ref_crops/`, offsets resolved by SIFT into original pixels — see `crop_offsets.json`) and 9 grid-tiled 2× zooms + 10 targeted 2× zooms (`tiles/`, `view/`). All coordinates below are original 1347×1167 px, origin top-left.
Companion data: `ref_palette.json` (42 sampled hex colors with method/coords), `ref_buildings.json` (35 entries), `ref_elements.json` (44 element types), `extent_stats.json`.

---

## 1. Visual language of 01_水彩空岛 (empty island)

**Composition.** Full-bleed watercolor sea with no sky. Diamond-shaped island centered ~ (680, 560): diamond corners ≈ top (715, 60), left (~160, 610), right (~1195, 560), front (~700, 1000); island mask ≈ 43.6 % of frame. The two back cliff arms converge into a V-shaped rock mass at top center (apex ~ (700, 300)); sea shows top-left and top-right beyond the arms. A big open meadow wedges up into the V. Lower-left is a sandy beach with a curved lane of foam; the front edge carries a pointed sea-stack rock spire (~617–730, 915–1000), boulders (787–870, 895–945) and a second rock block on the right coast (1095–1215, 465–585). Right side has blocky cliff outcrops stepping down from the right corner.

**Sea.** Four readable depth bands plus foam:
- deep sea `#0480dc` (shadow troughs `#0277d4`/`#006dc9`, wave highlights `#1f91e7`–`#34a0ef`);
- mid sea `#2297e5` (`#0581d9`–`#2ea1ed`);
- shallow turquoise `#46c6cf` (`#35c5d8`, brightest aqua `#77d1c9`, edge `#25aac4`);
- underwater reefs `#1694b6` (`#0e9ed2`/`#017ec9`) — organic dark-teal patches sitting inside the turquoise shallows, mostly lower-left, front and right of the spire;
- foam `#f4fcfb` (mint-tinted edges `#d2efdc`/`#cef0eb`) — broken, hand-brushed white strokes: concentric swirls around rocks, parallel wavy lines following the beach, scattered commas in open shallow water. Never a closed outline.
Water is painted with visible directional wash strokes (diagonal/horizontal streaks of slightly lighter and darker blue), not smooth gradients.

**Cliffs.** Rounded, faceted rock blocks; warm sunlit faces `#fedf94`/`#f5d18b`/`#fada87` (mid-peach `#f4ca84`), shadows are cool violet-grey `#8f8ba0` (warm half-tone `#c4a48a`, `#ae9b96`), never black. Cracks drawn as thin darker warm lines. A dusty fringe of yellow-green foliage sits in every ledge and crevice. Cliff tops are loaded with pillowy foliage masses (light `#cfdc34`, mid `#709627`, dark `#34601e`) and pink flower clusters (`#e7a4aa`/`#ed90af`) — heaviest along the top ridge and both corner tips.

**Beach & grass.** Sand is bright cream-gold `#fde48d` with a wet/edge tone `#fcd974`; dry sand brushes blend into grass with soft ragged fringes and tiny white foam edging. Meadow is a bright yellow-green that shares its highlight with foliage: light `#d6e133`/`#e2e836`, mid `#bed334`/`#cddc33`, shadow `#93b52e`/`#a1c038`, deepest under-cliff green `#658837`. Subtle diagonal brush bands, occasional darker dabs, sparse tiny white wildflowers.

**Lighting, line, surface.** Sun from upper-left: cliff left/top facets lit, right/bottom facets lavender-shaded; rock spire lit left, shadowed right; contact shading pools at cliff bases. Line work is minimal and colored (warm brown/darker local hue, ~1 px), used for rock cracks, leaf clusters and roof tile accents — no black ink outline. Surface shows watercolor paper tooth and soft pigment granulation; no bloom, no DOF, no vignette. Camera: diorama view ~45° down, verticals vertical.

---

## 2. Visual language of 02_繁花小镇 (town)

Same diamond island silhouette (mask ≈ 49.4 % of frame), almost entirely built/cultivated; sea visible top-left, top-right and along the right/lower-right coast with the same foam-ringed turquoise shallows, reefs, boulders and the front rock spire.

**Building grammar (35 distinct buildings catalogued — 24 houses/house-shops, 5 shops, 2 public, 1 kiln-craft shop, 1 cafe, 1 windmill, 1 barn).**
- **Walls:** warm cream stucco everywhere: lit `#fcebc6` (highlight `#fbf1d0`), shadow `#d1a476` / `#e3ad69`; peach/ochre pilasters and cornice bands. No stone/brick facades except the kiln. Half-timbering is absent; the only timber-frame building is the red barn (`#982f1c` with white X-braces).
- **Roofs:** mixed, never uniform. Terracotta barrel tile `#ec8142` (lit `#eba257`, mid `#cd7437`, groove `#855327`, shadow `#9b4723`); blue-slate `#5f7692` (shadow `#29384f`, mid `#445e7d`); verdigris teal-green on the town hall `#407064` (shadow `#245252`, highlight `#7e9c73`) with cream ridge ornaments and gold trim; moss/olive green `#a0a660` (shadow `#7b7329`); golden-ochre ~`#eebb34` (approx.); pink-terracotta; grey-lavender slate on the barn `#9698a8`. Tile rows are individually highlighted with cream/peach dabs; roofs carry many dormers, brick chimneys with terracotta pots, and white ridge/trim.
- **Windows/doors:** arched or rectangular multi-pane windows with cream surrounds, dark blue-grey glass `#37485c` (deep `#29384f`, sky reflection `#5c8bae`), green louvered shutters on nearly every house, wooden doors `#9f632e` (dark `#5a3814`), flower boxes with pink/red blooms.
- **Awnings:** striped fabric awnings are the signature retail element: red/white `#e9644a`, blue/white `#7eb7d1`, yellow/white `#f9c42d`, green/white ~`#bce6a5..7fbf6a`, orange, pink-red `#e6726f`; sloped, usually on the SW/street face; 12+ instances + 2 freestanding stalls.
- **Softening:** climbing roses on walls/pergolas/arches, potted plants, hanging flower boxes, laundry lines, cone topiaries in terracotta pots, white picket fences.
- **Archetypes present:** white-stucco terracotta-roof houses w/ dormers; blue-slate double-dormer houses; garden cottage w/ picket fence & flower cart; rose-arch cottage; terraced row of 6 shop-houses with alternating roof colours (blue, red, green, ochre, terracotta, pink) and awnings; clock-tower town hall (2.5 storey, 178×223 px, arched door with 3 steps, teal spire); red barn + white lattice windmill; produce shop w/ wide red awning & crates; ribbed-dome rotunda kiosk; yellow-awning café/bakery with cup sign; blue-slate corner shop with two awnings; moss-green roof house; pottery kiln shop (arched brick kiln glowing `#fca731`, shelves of amphorae/pots, timber gable roof); front cottage with vine pergola & round dining table.

**Town zones (approx. px):**
| Zone | Extent | Content |
|---|---|---|
| Back-left farm | x 440–660, y 315–505 | windmill (442–527, 330–465), red barn (568–658, 315–420), haystack, wheat / lavender / cabbage plots, white rail fences, orange trees w/ ladder |
| Center north (public) | x 600–900, y 365–700 | town hall (632–810, 365–588), café terraces w/ cream parasols (598–690, 515–580) & (792–845, 535–580), three-tier fountain (687–762, 587–662), radial plaza (600–845, 560–715), 2 benches, 2+ lamps, flower ring |
| Left-corner residential | x 225–485, y 392–678 | 6 houses (L1–L6) along a winding lane; stone steps to beach; lamps; picket-fenced garden |
| Upper residential | x 418–598, y 497–575 | 2 terracotta houses, rose pergola, laundry |
| Upper-right terraced row | x 765–992, y 325–463 | attached row R1–R6 + second row R7–R9 on parallel street |
| Right-corner upper | x 940–1072, y 455–545 | blue-slate cottage, red-awning shop, tucked against cliff & orange trees |
| Right commercial | x 818–1170, y 470–735 | produce shop, rotunda kiosk, yellow-awning café, double-awning corner shop, 2 striped stalls, crates/pots, street lamps, quay |
| Lower-right craft/coast | x 820–988, y 675–842 | green-roof house, yellow-awning shop, pottery kiln, boulders, foam |
| Lower-center residential | x 448–725, y 618–892 | D1 big rose-pergola house, D2, D3 blue double-dormer house, picket fences, rose arch gate |
| Front edge | x 690–870, y 787–905 | F1 cottage + vine pergola table; rock spire, boulders, daisies, hydrangea |
| Water/coast | pier (1077–1235, 688–748), sailboat (1205–1310, 635–730) | wooden pier w/ posts, ladder, lantern; moored sailboat |

**Streets & paving.** Warm cream/peach flagstone: lit `#efc183` / `#fcd79f` / `#f9d396`, highlight `#f3e9c9` / path cream `#f5e2ad`, joints & shadow `#bb8553` (deep `#7a5228` / `#9a6f42`). Plaza paving is radial rings around the fountain; residential lanes are 22–30 px winding strips with soft grass/flower borders; commercial street is 35–45 px wide; no kerbs, no lane markings. A cream stone-block quay edge (`#f3e0b0`) runs along the shore near the pier.

**Street life & props.** Black wrought-iron lantern posts (9; 35–45 px tall, warm glow `#f7ce96`, core `#fffbe6`), wood-slat benches w/ iron frames (3), white picket fences w/ rose arches (4+), post-and-rail farm fences, A-frame chalkboard, 2 striped produce stalls (green/white, red/white) with tilted crates, parasols `#fdf5db`, round tables/chairs, barrels, wicker baskets, terracotta pots, coffee-cup sign, laundry lines, flower cart, ~24 villagers (14–18 px tall; blue/teal dresses + white aprons + straw hats for women, vests for men, children; at fountain, stalls, lanes, gardens; some carrying baskets).

**Vegetation.** Sunlit yellow-green round street trees (`#cfdc34`/`#e7e00d` light, `#709627`/`#658316` mid, `#34601e`/`#3a5b15` dark; 55–75 px tall); orange trees with fruit `#e47802` (10); pink flowering trees/bushes `#ed90af` at cliff tops, paths, kiln; rose arches/pergolas; hydrangea `#aa96e8`; daisy patches `#fcfaee`; cone topiaries/cypress; lavender patches `#997ebe`; farm crops wheat `#f9c31c`, lavender, cabbage.

**Lighting & line.** Same upper-left sun throughout: SW/front-left roof slopes and left walls warm-lit; right/east walls and under-awning zones in warm-peach or mauve shadow (`#d1a476`, `#bb8553`); short soft contact shadows pooled down-right of each building; dark accents confined to ironwork (`~#2b2622`), window glass and deep foliage. Thin warm-brown contour edges plus dense highlight dabs (roof tiles, leaves, foam, blossom dots). No cast shadow long enough to cross streets; no atmospheric haze.

---

## 3. Quantification: town vs island, building scale

- Island mask bbox: 01 (114, 36)–(1248, 1032) = 43.6 % of frame; 02 (110, 33)–(1305, 1084) = 49.4 % of frame (02 mask +13 % vs 01 — buildings/trees overhang the shore; silhouette landmarks are nearly identical, so R52 should keep 01's outline and treat 02's extra pixel mass as overhang).
- Silhouette spans (02 land runs): y80 x613–821; y320 x224–1051; y560 x157–1244; y720 x146–1300; y880 x212–1124; y1040 x506–775.
- Town asset bbox (union of 35 building bboxes, includes awnings/gardens, excludes outer fences): **x 225–1170, y 315–892 → 945 × 577 px = 70.2 % × 49.4 % of frame**; that is ~74 % of island width and ~55 % of island height, leaving: cliff/flowering ridge band y 33–315 (back), beach & spire zone x 240–620 y 700–1000 (lower-left) and coastal rock/sea margins (right).
- Pixel-class coverage of 02 island (HSV heuristic, ±5 %): built/roof/road/wall ~28 %, green (trees/grass/crops) ~29 %, sand ~7 %, remainder cliff/boulders/shadow. Building-bbox area sums to 310,779 px = 19.8 % of frame / 40 % of island (bbox overlap included).
- Building sizes: width 45–178 px (median 77), height 63–223 px (median 85). Height by class: cottages/single-storey houses & shops 78–120 px (median ~90); two-storey houses 120–160 px (median ~135); town hall 223 px (tower; body ~140 px); windmill 135 px incl. sails (tower 85); barn 105; rotunda kiosk 102; kiln shed 112; café pavilion 106.
- Scale to island: typical house ≈ 7–9 % of island width and 9–14 % of island height; town hall ≈ 15 % width / 23 % height; row houses are 45–60 px wide (attached, no gap); detached houses 75–150 px wide; lanes 22–30 px (≈ 25–35 % of a house width), main street 35–45 px, plaza ~240 px diameter (~65 % of town hall width).
- Density reference: 02 fits **35 buildings + 2 stalls + 6 parasol/terrace setups** on one island — consistent with the R52 "mature town 40–60" target; building footprints visibly touch/overlap in projection, so at game scale the grid must hold ~35–60 lots with narrow lanes and continuous street walls (row-house rhythm), not isolated dioramas.

---

## 4. Projection & scale caveats (concept errors NOT to copy)

- The concepts are loose 3/4 diorama illustrations, not a strict grid: facades face three different directions (SW, S, SE) in the same street, parallel lanes converge, row houses vary in footprint and storey height, and building ground planes are tilted steeper than the island ground (~55–60° vs ~45°) — a generative inconsistency.
- R52 must extract the **style grammar** (proportions, materials, palette, features, rhythms, density, lighting) and re-project onto the established 2:1 45°-rotated grid with one orthographic camera and up-axis. Do not copy concept positions, orientations, relative sizes or perspective as a layout; do not let building bases tilt independent of the grid.
- Transferable proportion rules: storey height ≈ 0.42–0.48 × building height; roof takes ~38–45 % of house silhouette height; ridge length ≈ 1.3–1.6 × facade width; dormers ~0.22–0.3 × roof width; awnings 10–16 % of height, covering ground-floor front; door ≈ 0.35–0.4 of single-storey height; chimneys protrude ~8–12 % above ridge; row units 45–60 px ≈ 0.75–0.9 × detached house width.

---

## 5. What R52 must reproduce

1. **Island (01):** diamond outline + V-converging back cliffs + left-front beach + front rock spire + open meadow; 4-band sea (deep `#0480dc` → mid `#2297e5` → shallow `#46c6cf` → reef `#1694b6`) with broken white foam `#f4fcfb` and underwater reef patches; warm `#fedf94` lit / violet-grey `#8f8ba0` shadow cliffs under lush yellow-green `#cfdc34`/`#709627`/`#34601e` tops with pink flower clusters; bright cream sand `#fde48d`→`#fcd974`; meadow `#d6e133`/`#bed334`/`#93b52e` with brush-band variation and tiny wildflowers; visible watercolor paper tooth and directional wash strokes in sea and grass; animated water that keeps the original strokes (shimmer/foam drift/reef shimmer), not whole-background distortion.
2. **Buildings (02 grammar):** cream stucco walls `#fcebc6`/`#d1a476`; mixed roofs — terracotta `#ec8142`/`#cd7437`, blue slate `#5f7692`/`#29384f`, verdigris teal `#407064` (public landmark), moss green `#a0a660`, ochre; dormers, chimneys with pots, green shutters, arched doors, flower boxes; striped awnings (red, blue, yellow, green, orange, pink); rose vines, pergolas, laundry, white picket fences; the 10 requested archetypes map directly to: terracotta-roof stucco house (D1/L1), blue-slate double-dormer house (D3), garden cottage (L3), striped-awning fish/produce shop (C1/stalls), round-kiln pottery shop (C8), café/bakery with outdoor tables & parasols (C9/C4), windmill + fields (back-left), fountain plaza (center), clock-tower public building (town hall), street trees + flower beds.
3. **Land use:** building lot = house + yard (white picket fence, flower beds, topiary, stone path; yards consume ~25–40 % of lot frontage); commercial frontage = awning + crates/shelves/pots/table on the street side; separately manage building body, props, contact shadow, footprint. Roof/colour variants per type to break repetition; zone identity: back-left farm, center-north landmark, west/south-west residential, east/south-east commercial + craft + quay.
4. **Roads & life:** warm flagstone `#efc183`/`#f5e2ad` with `#bb8553` joints; radial plaza; 22–30 px lanes, 35–45 px main street, quay edge + wooden pier + sailboat; lamps w/ warm glow, benches, fences, flower beds, stalls, crates, parasols/tables, laundry, ~20+ villagers; adjacency-driven kerbless grass/flower transitions and edge variants that never change build rules.
5. **Light:** single upper-left sun; highlight `#fedf94`-family warmth on lit faces, cool violet-grey + warm-peach shadows, short soft contact shadows to lower-right, no black outlines.

## 6. What to avoid

- Do NOT copy concept building positions/orientations/perspective or the 3-direction facade mix; no per-building rotation/scale/offset outside the grid.
- No HD-2D/pixel art, no tilt-shift/DOF/bloom/vignette, no miniature-model look, no heavy black outlines, no flat vector cel look.
- No uniform red-tile + wood-wall + pointed-roof houses; no repeated identical assets back-to-back; no isolated buildings on bare grass (R51 acceptance failure).
- No flat static background or whole-image warping animation; no baked full-town concept background; no repeating tiled textures, hard seams, blurry upscales (must survive camera zoom).
- No muddy/desaturated or neon palette; no deep black shadows; no large unbroken roof/ground surfaces without tile/flagstone/brush detail.
- Avoid deep dark diamond/contact-shadow artefacts under flat buildings (R51 bug); contact shadow must hug footprint and align with upper-left light.
