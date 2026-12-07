# 11days C7–C10 watercolor experiment
Blender 4.3.2, 1200x1200, 43° orthographic elevation; no mesh/camera changes from C6. The existing game's 2:1 ground projection is not yet matched. No Unity install, model training or Drive upload.

- C7: world-space irregular wash/light-dependent pigment dilution, screen-space procedural paper grain and dry-brush attenuation. Each material has separate settings.
- C8: local 3px Gaussian wet-in-wet, premultiplied alpha normalization, controlled by material AOV WaterControl.
- C9: 7px neighborhood gradient produces a subtle darker pigment boundary. Original alpha restored.
- C10: stronger directional brush patches per material, varied pigment color, enhanced ambient occlusion; the clay roof became too orange. C9 is the preferred subdued baseline, neither is production quality.
- C9 and C10 night: lighting ramp substitution and window emission. No window spill or animation added.
- All six render outputs have identical alpha to C6. See verification.txt. RGB-MAE is a pixel-change measurement, not an art quality score.

## Reproduce
Keep the two folders arranged as archived. From their common parent:
    blender -b -t 6 -P 11days_watercolor/render.py
    blender -b -t 7 -P 11days_watercolor/accent.py
    python 11days_watercolor/verify.py
The two result blend files are daylight scenes with packed textures. Render scripts regenerate the nighttime results. Compositor output paths are set automatically by the scripts.

## Research reference
Montesdeoca et al. (2016), Art-directed Watercolor Rendered Animation, Eurographics Expressive, https://doi.org/10.2312/exp.20161063
We use a custom simplified approximation, not the authors' implementation. Their paper discusses object-space pigment variation and image-space edge darkening, bleeding, and granulation. Here paper grain is procedural rather than scanned paper; geometry remains fixed. No paper deformation is applied to the silhouette.
