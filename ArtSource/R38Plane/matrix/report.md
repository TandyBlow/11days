# Round 38 生成方案对照矩阵（2026-12-07）

18 张（高脚屋/鱼店 × V1 Cheyenne 原画整图 img2img / V2 Cheyenne+结构参考 / V3 SDXL+结构参考 × 3 种子），单队列串行 1088 s。

## 原始记录

SETUP: 18 sequential runs = {hut, fishshop} x {V1, V2, V3} x seeds {380401, 380402, 380403}. Common params: 28 steps, cfg 6.0, euler_ancestral/karras, denoise 0.42, IP-Adapter 0.55 'ease in-out' (original ref), prompt/neg held constant from r38_spike_hut. V1: CHEYENNE_v22_VAE_baked, img2img from original sprite flattened over paper (512x671 hut / 512x489 shop), no ControlNet. V2: CHEYENNE_v22_VAE_baked, img2img from assembly flattened (640x1000 hut / 700x640 shop), union lineart ControlNet 0.55 on 0-85%, IP 0.55. V3: sd_xl_base_1.0, same graph as V2. ComfyUI 0.47.0, RTX 4060 Laptop 8 GB. Total wall 1088.0 s (18.1 min).

## 缺陷

- V1 fishshop seed stability: 380402 has blotchy red/brown awning artifacts; 380403 shows severe double-exposure/color-fringing and is unusable; 380401 is readable but has green fringe on the awning outline and a ghosted bottom-right edge. Only 1 of 3 seeds is close to shippable.
- V1 scale: fishshop baseW 389-414 vs target 566 (deficit -152..-177); hut baseW 299-406. V1 outputs stay at 512x664 / 512x488 canvases, so they cannot meet the 566 px footprint without resampling.
- Edge rule: 16 of 18 raw outputs touch a canvas edge. Exceptions: fishshop V2 380402 and 380403 (zero border pixels). Hut V2/V3 touch left+bottom structurally because the r02_v4 assembly itself does; several V1/V3 touches come from a faint connected background wash or 1-px specks.
- Hut right base angle is unmeasurable on all 9 hut runs (check_diamond right cols 0-38, threshold 40); hut V1 returns non-diamond slopes exactly like the original sprite, so check_diamond cannot judge hut V1 at all.
- FLUX was not attempted: C: has 9.29 GiB free vs ~17-18 GB for a minimal fp8 set, no FLUX models are installed, and no extra_model_paths is configured to use D:.

## 建议

- Fish shop: pursue V2 (CHEYENNE) or V3 (SDXL) - they are tied on the requested metrics (L26.57 / R153.43, dev 0, baseW 565-568 vs 566, 3/3 visually coherent) and both keep the assembly structure. Choose on style, not geometry. Drop V1 for production: 2 of 3 seeds are corrupted at denoise 0.42 and it sits ~1.4x below the base-width target.
- Hut: V2/V3 preserve the assembly and its base width 601-603 (+35..+37 vs 566, i.e. a 0.94 rescale would hit target), but inherit the assembly's left+bottom canvas contact. If the no-edge-touch rule is enforced, regenerate from the newer r02_v8_raw (760x1120; bbox 44,206-680,1004; bottom margin 115 px; baseW 581 = +15) or pad r02_v4 before generation; note r02_v8_raw's check_diamond right angle is 147.26 (6.17 deg off iso).
- Keep the structural-reference graph as the production base (V2/V3). Next iteration should test the building-specific r38_batch prompts instead of the generic repair prompt, and should fix the hut staging margins before judging quality.
- Use verify_iso (the project acceptance tool) for hut base angles; check_diamond alone cannot judge the hut shape (right side has fewer than 40 usable columns and stairs/stilts defeat the diamond fit).
- If FLUX is still wanted, free or redirect at least ~20 GB at the ComfyUI model root first; the 4.78 GiB redundant SDXL inpainting UNet alone is not enough and was left untouched per instructions.

## 遗留问题

- The 60-tolerance paper flood keeps faint background wash and isolated border specks. Raw bboxes therefore over-report edge contact, and fishshop V3's raw vertex/angles are corrupted by one left-edge pixel (vertex x=0, center_offset -348). The cleaned >=50 px-component measurements are the reliable geometry view and are saved in clean_analysis.json.
- The task's edge rule conflicts with the project pivot convention: calibrate_r38 documents bottom_margin 0 as correct (pivot 0.5,0), and both assembly inputs touch the canvas bottom. Most of the 16 raw disqualifications are this structural contact plus wash/specks, not accidental cropping.
- V1 canvases (512x664 hut, 512x488 shop) differ from V2/V3 (640x1000, 696x640), so base-width numbers are not directly comparable across variants; V1 would need about 1.4x upscaling to reach 566.
- check_diamond and verify_iso disagree on this art: a prior spike showed verify_iso 26.57 pass where check_diamond read 23.2. Use one tool consistently for acceptance; this matrix reports check_diamond as requested.
- Wall times are single sequential runs on a busy 8 GB laptop and include model load/cache effects (45.2-77.9 s). The V2-vs-V3 mean difference is within that spread and is not a reliable speed ranking.
- The generic r38_spike_hut prompt/negative was held constant for all variants; no building-specific prompt tuning was compared, so the results isolate generation approach, not prompt quality.
- ComfyUI was started for this task and left running on 127.0.0.1:8188 (pid 74520). All new files are in the working tree, uncommitted; matrix_log.json holds the raw records.