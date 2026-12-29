"""Generate 5 generic construction prop sprites (temporary placeholders).

Watercolor-ish props only: stakes, bricks, material piles, low and full
scaffold. No half-finished houses. Output: 512x512 RGBA PNG, transparent bg.
"""
import math
import os
import random
import sys

from PIL import Image, ImageDraw, ImageFilter

SS = 2
SIZE = 512
W = SIZE * SS


def c(r, g, b, a=255):
    return (r, g, b, a)


WOOD = c(150, 108, 72)
WOOD_D = c(112, 78, 52)
WOOD_L = c(186, 148, 104)
BRICK = c(170, 92, 70)
BRICK_D = c(128, 66, 50)
STONE = c(150, 146, 138)
STONE_D = c(112, 108, 102)
SAND = c(214, 190, 140)
SAND_D = c(184, 158, 110)
ROPE = c(196, 174, 122)
TARP = c(126, 152, 148)
TARP_D = c(98, 124, 122)
METAL = c(110, 114, 118)


def jitter(px, rng, amt=10):
    return tuple(max(0, min(255, v + rng.randint(-amt, amt))) for v in px[:3]) + (px[3],)


def blob(layer, pts, fill, rng, outline=None, outline_w=4, jit=8):
    """Filled polygon with slightly jittered vertices and paper grain."""
    col = jitter(fill, rng, jit)
    d = ImageDraw.Draw(layer)
    d.polygon(pts, fill=col, outline=(outline or tuple(max(0, v - 40) for v in fill[:3]) + (255,)))
    if outline_w > 1:
        d.line(pts + [pts[0]], fill=outline or tuple(max(0, v - 40) for v in fill[:3]) + (255,), width=outline_w, joint="curve")


def rect(layer, x0, y0, x1, y1, fill, rng, outline_w=5):
    blob(layer, [(x0, y0), (x1, y0), (x1, y1), (x0, y1)], fill, rng, outline_w=outline_w)


def ellipse(layer, cx, cy, rx, ry, fill, rng, outline_w=4):
    d = ImageDraw.Draw(layer)
    col = jitter(fill, rng, 6)
    d.ellipse([cx - rx, cy - ry, cx + rx, cy + ry], fill=col,
              outline=tuple(max(0, v - 45) for v in fill[:3]) + (255,), width=outline_w)


def plank_h(layer, x0, x1, y, t, fill, rng):
    rect(layer, x0, y, x1, y + t, fill, rng, 4)
    d = ImageDraw.Draw(layer)
    d.line([(x0 + 8, y + t * 0.55), (x1 - 8, y + rng.randint(0, 4) + t * 0.35)],
           fill=tuple(max(0, v - 30) for v in fill[:3]) + (200,), width=3)


def post(layer, x, y0, y1, t, fill, rng):
    rect(layer, x - t * 0.5, y0, x + t * 0.5, y1, fill, rng, 5)
    d = ImageDraw.Draw(layer)
    d.line([(x - t * 0.15, y0 + 10), (x - t * 0.1, y1 - 10)], fill=(WOOD_L[0], WOOD_L[1], WOOD_L[2], 150), width=3)


def ground_blotches(layer, cx, base_y, half_w, rng):
    # soft dirt patch
    d = ImageDraw.Draw(layer, "RGBA")
    for _ in range(10):
        rx = rng.randint(int(half_w * 0.5), int(half_w * 1.05))
        ry = rng.randint(18, 42)
        ox = rng.randint(-int(half_w * 0.55), int(half_w * 0.55))
        d.ellipse([cx + ox - rx, base_y - ry + rng.randint(-8, 8), cx + ox + rx, base_y + ry], fill=(158, 138, 108, 46))
    layer_f = layer.filter(ImageFilter.GaussianBlur(3 * SS))
    layer.paste(layer_f)


def shade(layer, cx, base_y, rx, rng):
    d = ImageDraw.Draw(layer, "RGBA")
    d.ellipse([cx - rx, base_y - 26 * SS, cx + rx, base_y + 20 * SS], fill=(60, 52, 40, 58))
    layer.paste(layer.filter(ImageFilter.GaussianBlur(4 * SS)))


def s1(layer, rng):
    # stage 1: wooden stakes and rope outline
    cx, base = W // 2, int(W * 0.82)
    ground_blotches(layer, cx, base, 300 * SS, rng)
    xs = [cx - 240 * SS, cx - 80 * SS, cx + 80 * SS, cx + 240 * SS]
    ys = [base + 2 * SS, base - 6 * SS, base - 4 * SS, base + 4 * SS]
    d = ImageDraw.Draw(layer)
    for i, x in enumerate(xs):
        h = (120 + (i % 2) * 26) * SS
        post(layer, x, ys[i] - h, ys[i], 22 * SS, WOOD, rng)
    for i in range(len(xs) - 1):
        d.line([(xs[i], ys[i] - 96 * SS), (xs[i + 1], ys[i + 1] - 106 * SS)], fill=ROPE, width=6 * SS)
    # second inner stake pair
    for x, oy in [(cx - 160 * SS, 6 * SS), (cx + 160 * SS, 2 * SS)]:
        post(layer, x, base - oy - 78 * SS, base - oy, 18 * SS, WOOD_L, rng)


def s2(layer, rng):
    # stage 2: bricks pile + sand heap + foundation lines
    cx, base = W // 2, int(W * 0.84)
    ground_blotches(layer, cx, base, 290 * SS, rng)
    d = ImageDraw.Draw(layer)
    # foundation strips
    plank_h(layer, cx - 250 * SS, cx + 250 * SS, base - 26 * SS, 22 * SS, STONE, rng)
    plank_h(layer, cx - 210 * SS, cx + 70 * SS, base - 74 * SS, 20 * SS, STONE_D, rng)
    # sand heap
    ellipse(layer, cx + 150 * SS, base - 110 * SS, 110 * SS, 62 * SS, SAND, rng)
    ellipse(layer, cx + 120 * SS, base - 120 * SS, 52 * SS, 30 * SS, SAND_D, rng)
    # brick rows
    bx0, by0 = cx - 220 * SS, base - 150 * SS
    for row in range(3):
        for col in range(4 - row % 2):
            x = bx0 + col * 54 * SS + (26 * SS if row % 2 else 0)
            y = by0 + row * 26 * SS
            col_fill = BRICK if (row + col) % 2 == 0 else BRICK_D
            rect(layer, x, y, x + 48 * SS, y + 22 * SS, col_fill, rng, 3)
    # small trowel/bucket
    ellipse(layer, cx + 6 * SS, base - 52 * SS, 28 * SS, 30 * SS, c(120, 128, 132), rng)
    d.line([(cx - 8 * SS, base - 80 * SS), (cx + 10 * SS, base - 112 * SS)], fill=METAL, width=7 * SS)


def s3(layer, rng):
    # stage 3: material piles + timber frame rising
    cx, base = W // 2, int(W * 0.84)
    ground_blotches(layer, cx, base, 300 * SS, rng)
    d = ImageDraw.Draw(layer)
    # timber frame posts and beams
    left, right = cx - 210 * SS, cx + 210 * SS
    post(layer, left, base - 250 * SS, base - 10 * SS, 30 * SS, WOOD, rng)
    post(layer, right, base - 250 * SS, base - 10 * SS, 30 * SS, WOOD, rng)
    post(layer, cx - 60 * SS, base - 190 * SS, base - 10 * SS, 24 * SS, WOOD_L, rng)
    plank_h(layer, left - 14 * SS, right + 14 * SS, base - 260 * SS, 28 * SS, WOOD_D, rng)
    plank_h(layer, left, right, base - 170 * SS, 22 * SS, WOOD_L, rng)
    # diagonal braces
    d.line([(left + 8 * SS, base - 168 * SS), (left + 8 * SS, base - 20 * SS)], fill=WOOD_D, width=14 * SS)
    d.line([(right - 8 * SS, base - 168 * SS), (right - 8 * SS, base - 20 * SS)], fill=WOOD_D, width=14 * SS)
    # lumber pile
    for i in range(4):
        plank_h(layer, cx + 80 * SS, cx + 250 * SS, base - 40 * SS - i * 18 * SS, 16 * SS, WOOD_L if i % 2 else WOOD, rng)
    # sand + bricks left
    ellipse(layer, cx - 120 * SS, base - 62 * SS, 84 * SS, 44 * SS, SAND, rng)
    rect(layer, cx - 240 * SS, base - 72 * SS, cx - 196 * SS, base - 50 * SS, BRICK, rng, 3)
    rect(layer, cx - 238 * SS, base - 50 * SS, cx - 194 * SS, base - 28 * SS, BRICK_D, rng, 3)


def s4(layer, rng):
    # stage 4: low scaffold with planks + partial walls
    cx, base = W // 2, int(W * 0.85)
    ground_blotches(layer, cx, base, 310 * SS, rng)
    d = ImageDraw.Draw(layer)
    # low wall blocks
    rect(layer, cx - 230 * SS, base - 110 * SS, cx + 40 * SS, base - 16 * SS, c(196, 178, 150), rng, 4)
    for i in range(3):
        rect(layer, cx - 226 * SS + i * 88 * SS, base - 106 * SS + (i % 2) * 4 * SS, cx - 146 * SS + i * 88 * SS, base - 24 * SS, c(178, 156, 126), rng, 3)
    # scaffold: 3 posts, 2 levels
    xs = [cx - 250 * SS, cx - 20 * SS, cx + 214 * SS]
    for x in xs:
        post(layer, x, base - 330 * SS, base - 10 * SS, 22 * SS, WOOD, rng)
    for lv, y in enumerate([base - 196 * SS, base - 330 * SS]):
        plank_h(layer, xs[0] - 24 * SS, xs[-1] + 24 * SS, y, 20 * SS, WOOD_L if lv == 0 else WOOD, rng)
        d.line([(xs[0], y + 12 * SS), (xs[1], y + 12 * SS)], fill=ROPE, width=5 * SS)
        d.line([(xs[1], y + 12 * SS), (xs[2], y + 12 * SS)], fill=ROPE, width=5 * SS)
    d.line([(xs[0] + 8 * SS, base - 190 * SS), (xs[1] - 8 * SS, base - 22 * SS)], fill=WOOD_D, width=12 * SS)
    d.line([(xs[1] + 8 * SS, base - 326 * SS), (xs[2] - 8 * SS, base - 204 * SS)], fill=WOOD_D, width=10 * SS)
    # bricks on plank
    for i in range(3):
        rect(layer, xs[1] + 20 * SS + i * 46 * SS, base - 362 * SS, xs[1] + 60 * SS + i * 46 * SS, base - 340 * SS, BRICK if i % 2 else BRICK_D, rng, 3)


def s5(layer, rng):
    # stage 5: full scaffold + tarp + ladder, near finished envelope
    cx, base = W // 2, int(W * 0.86)
    ground_blotches(layer, cx, base, 320 * SS, rng)
    d = ImageDraw.Draw(layer)
    # core block silhouette (plain plastered shell, no roof)
    rect(layer, cx - 220 * SS, base - 250 * SS, cx + 190 * SS, base - 14 * SS, c(206, 190, 164), rng, 5)
    rect(layer, cx - 200 * SS, base - 232 * SS, cx + 170 * SS, base - 120 * SS, c(190, 172, 146), rng, 3)
    # tarp over right half
    blob(layer, [(cx - 10 * SS, base - 330 * SS), (cx + 220 * SS, base - 318 * SS), (cx + 244 * SS, base - 90 * SS), (cx + 6 * SS, base - 104 * SS)], TARP, rng, outline_w=4)
    d.line([(cx + 30 * SS, base - 300 * SS), (cx + 60 * SS, base - 120 * SS)], fill=(TARP_D[0], TARP_D[1], TARP_D[2], 200), width=8 * SS)
    d.line([(cx + 150 * SS, base - 306 * SS), (cx + 170 * SS, base - 116 * SS)], fill=(TARP_D[0], TARP_D[1], TARP_D[2], 200), width=8 * SS)
    # scaffold posts/front planks
    xs = [cx - 268 * SS, cx - 20 * SS, cx + 230 * SS]
    for x in xs:
        post(layer, x, base - 350 * SS, base - 10 * SS, 24 * SS, WOOD, rng)
    for y in [base - 180 * SS, base - 300 * SS, base - 348 * SS]:
        plank_h(layer, xs[0] - 20 * SS, xs[-1] + 20 * SS, y, 18 * SS, WOOD_L, rng)
    # ladder
    ly0, ly1 = base - 6 * SS, base - 320 * SS
    lx = cx - 300 * SS
    d.line([(lx, ly0), (lx + 18 * SS, ly1)], fill=WOOD_D, width=9 * SS)
    d.line([(lx + 40 * SS, ly0), (lx + 58 * SS, ly1)], fill=WOOD_D, width=9 * SS)
    for i in range(7):
        t = i / 7.0
        yy = ly0 + (ly1 - ly0) * t
        xx = lx + 18 * SS * t
        d.line([(xx, yy), (xx + 40 * SS, yy)], fill=WOOD, width=6 * SS)
    # left low wall with bricks
    rect(layer, cx - 240 * SS, base - 96 * SS, cx - 40 * SS, base - 20 * SS, c(188, 170, 142), rng, 3)
    rect(layer, cx + 110 * SS, base - 50 * SS, cx + 240 * SS, base - 24 * SS, BRICK, rng, 3)


DRAWERS = [s1, s2, s3, s4, s5]


def render(idx, seed):
    rng = random.Random(seed)
    layer = Image.new("RGBA", (W, W), (0, 0, 0, 0))
    shade(layer, W // 2, int(W * 0.85), 300 * SS, rng)
    DRAWERS[idx](layer, rng)
    img = layer.resize((SIZE, SIZE), Image.LANCZOS)
    # subtle paper grain on alpha
    return img


def main(out_dir):
    os.makedirs(out_dir, exist_ok=True)
    for i in range(5):
        img = render(i, 1230 + i)
        p = os.path.join(out_dir, f"generic_s{i + 1}.png")
        img.save(p)
        print(p, img.size)


if __name__ == "__main__":
    main(sys.argv[1])
