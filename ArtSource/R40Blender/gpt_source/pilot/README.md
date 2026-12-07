# 11days building art pilot
- guide_43.png, guide_30.png: Blender actual orthographic model, 43° and 30° elevations, yaw 45°. 43° is an aesthetic candidate, not compatible with the existing 2:1 ground grid without adjustment.
- A_full.png: whole-image AI paintover. Aesthetic candidate; image geometry is not pixel-aligned.
- B_roof_pass.png and B_full.png: sequential localized AI edits. The roof intermediate follows the model closely; the second edit shifts the composition. No real hard mask was available in these tests.
- C_texture_day.png and C_texture_night.png: actual Blender renders using the four-quadrant AI material atlas. Geometry and camera unchanged. At threshold alpha>127, 1200x1200 foreground masks have IoU 1.0 and zero differing pixels. This verifies silhouette, not artistic quality.
- window_mask.png: rendered glass mask (white glass, black building, transparent exterior), and anchors.json (normalized coordinates with top-left origin) for smoke emitter, flag mount endpoints, ground center, 7 windows.
- pilot.blend and pilot_textured.blend: original model and material model, texture packed.
- build.py, texture.py, export.py: headless Blender scripts. Run from the extracted directory with Blender 4.3.
- No production game asset was replaced. No Unity test or training was run, no Google Drive upload.
