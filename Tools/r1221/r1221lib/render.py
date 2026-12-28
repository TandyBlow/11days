# -*- coding: utf-8 -*-
"""Map rendering for R12.2.1: unified legend day maps, category-only maps, compressed collages."""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
R1221 = os.path.dirname(HERE)
TOOLS = os.path.dirname(R1221)
ROOT = os.path.dirname(TOOLS)
for _p in (os.path.join(TOOLS, "r120"), os.path.join(TOOLS, "r1201"),
           os.path.join(TOOLS, "r8"), os.path.join(TOOLS, "EconomyR3")):
    if _p not in sys.path:
        sys.path.insert(0, _p)

from r120lib import metrics as rmetrics  # noqa: E402

CAT_CODES = {"road": 6, "residence": 7, "commerce": 8, "production": 9, "public": 10, "scenery": 11}
PALETTE = ["#000000", "#4f9bd1", "#9cc6e8", "#8a8a8a", "#e8e2d0", "#d9c9a3",
           "#6b6b6b", "#f2c14e", "#e4572e", "#76b041", "#3f88c5", "#a44a3f"]


def render_day_map(sim, path, title):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    return rmetrics.render_category_map(sim, path, title=title)


def render_category_only(sim, cat, path, title=None):
    import matplotlib
    matplotlib.use("Agg")
    import matplotlib.pyplot as plt
    from matplotlib.colors import ListedColormap
    from matplotlib.patches import Patch

    os.makedirs(os.path.dirname(path), exist_ok=True)
    g = rmetrics.category_grid(sim)
    target = CAT_CODES.get(cat)
    colors = [
        "#ffffff",  # 0 unused
        "#dbe8f2",  # 1 sea light
        "#e6f0f7",  # 2 shallow light
        "#d0d0d0",  # 3 rock
        "#f4f0e4",  # 4 buildable
        "#ebe0c6",  # 5 plaza
        "#b8b8b8",  # 6 road muted
        "#e9e3d6",  # 7 other residence muted
        "#e9e3d6",  # 8 other commerce muted
        "#e9e3d6",  # 9 other production muted
        "#e9e3d6",  # 10 other public muted
        "#e9e3d6",  # 11 other scenery muted
    ]
    if target is not None:
        colors[target] = PALETTE[target]
    cmap = ListedColormap(colors)
    fig, ax = plt.subplots(figsize=(7.2, 8.2), dpi=110)
    ax.imshow(g, origin="upper", interpolation="nearest", cmap=cmap, vmin=0, vmax=11)
    ax.set_title(title or ("R12.2.1 %s only" % cat), fontsize=10)
    ax.legend(handles=[Patch(facecolor=colors[target], label=cat),
                       Patch(facecolor=colors[4], label="buildable"),
                       Patch(facecolor=colors[6], label="road")],
              loc="upper right", fontsize=7, framealpha=0.85)
    fig.tight_layout()
    fig.savefig(path)
    plt.close(fig)
    return path


def make_collage(items, out_path, cols=5, thumb_w=360):
    """items: list of (image_path, label). Saves compressed JPEG."""
    from PIL import Image, ImageDraw
    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    imgs = []
    for path, label in items:
        im = Image.open(path).convert("RGB")
        h = int(round(im.height * thumb_w / float(im.width)))
        im = im.resize((thumb_w, h), Image.LANCZOS)
        imgs.append((im, label))
    if not imgs:
        raise ValueError("empty collage")
    rows = (len(imgs) + cols - 1) // cols
    th = max(im.height for im, _ in imgs)
    label_h = 22
    canvas = Image.new("RGB", (cols * thumb_w, rows * (th + label_h)), "white")
    draw = ImageDraw.Draw(canvas)
    for i, (im, label) in enumerate(imgs):
        r, c = divmod(i, cols)
        x, y = c * thumb_w, r * (th + label_h)
        canvas.paste(im, (x, y + label_h))
        draw.text((x + 4, y + 4), str(label), fill="black")
    canvas.save(out_path, quality=85, optimize=True)
    return out_path
