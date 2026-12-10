# -*- coding: utf-8 -*-
"""R4.1 r2：带标签的候选对照拼图。"""
import os

import cv2
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
E = os.path.join(ROOT, "ArtSource", "R45Evidence", "R4.1")
BG = 205


def tile(items, h=420):
    cells = []
    for path, label in items:
        img = cv2.imread(path)
        assert img is not None, path
        s = h / float(img.shape[0])
        img = cv2.resize(img, (int(img.shape[1] * s), h), interpolation=cv2.INTER_AREA)
        pad = np.full((img.shape[0] + 34, img.shape[1] + 8, 3), BG, np.uint8)
        pad[34:34 + img.shape[0], 4:4 + img.shape[1]] = img
        cv2.putText(pad, label, (6, 24), cv2.FONT_HERSHEY_SIMPLEX, 0.62, (30, 30, 30), 1, cv2.LINE_AA)
        cells.append(pad)
    H = max(c.shape[0] for c in cells)
    cells = [np.vstack([c, np.full((H - c.shape[0], c.shape[1], 3), BG, np.uint8)]) for c in cells]
    return np.hstack(cells)


def main():
    inp = os.path.join(E, "r2_inputs")
    ren = os.path.join(E, "r2_triposr", "renders2")
    row_a = tile([
        (os.path.join(E, "crops", "rockA_topright_3x.png"), "A crop"),
        (os.path.join(inp, "rockA_cutout_wbg.png"), "A cutout"),
        (os.path.join(inp, "rockA_iso_repaint.png"), "A iso repaint"),
        (os.path.join(inp, "rockA_repaint.png"), "A repaint(full)"),
        (os.path.join(inp, "photos", "rockA_ref_45406670.jpg"), "A photo"),
    ], h=380)
    row_b = tile([
        (os.path.join(E, "crops", "rockB_west_bedding_3x.png"), "B crop"),
        (os.path.join(inp, "rockB_cutout_wbg.png"), "B cutout"),
        (os.path.join(inp, "rockB_iso_repaint.png"), "B iso repaint"),
        (os.path.join(inp, "rockB_repaint.png"), "B repaint(full)"),
        (os.path.join(inp, "photos", "rockB_ref_60349554.jpg"), "B photo"),
    ], h=380)
    W = max(row_a.shape[1], row_b.shape[1])
    rows = []
    for r in (row_a, row_b):
        if r.shape[1] < W:
            r = np.hstack([r, np.full((r.shape[0], W - r.shape[1], 3), BG, np.uint8)])
        rows.append(r)
    cv2.imwrite(os.path.join(E, "r2_inputs_sheet.png"), np.vstack(rows))
    print("wrote r2_inputs_sheet.png")

    names = ["rockA_cutout", "rockA_iso_rp", "rockA_repaint", "rockA_photo",
             "rockB_cutout", "rockB_iso_rp", "rockB_repaint", "rockB_photo"]
    rows = []
    for n in names:
        rows.append(tile([
            (os.path.join(ren, n + "_threequarter.png"), n + " 3/4"),
            (os.path.join(ren, n + "_front.png"), "front"),
            (os.path.join(ren, n + "_side.png"), "side"),
            (os.path.join(ren, n + "_turn3.png"), "turn3"),
        ], h=300))
    W = max(r.shape[1] for r in rows)
    rows = [np.hstack([r, np.full((r.shape[0], W - r.shape[1], 3), BG, np.uint8)]) if r.shape[1] < W else r for r in rows]
    cv2.imwrite(os.path.join(E, "r2_triposr_sheet.png"), np.vstack(rows))
    print("wrote r2_triposr_sheet.png")

    kdir = os.path.join(E, "r2_kenney")
    if os.path.isdir(kdir):
        items = []
        for f in sorted(os.listdir(kdir)):
            if f.endswith(".png"):
                items.append((os.path.join(kdir, f), f[:-4]))
        if items:
            cv2.imwrite(os.path.join(E, "r2_kenney_sheet.png"), tile(items, h=300))
            print("wrote r2_kenney_sheet.png")

    ph = os.path.join(E, "r2_polyhaven")
    rows = []
    for aid in ("rock_07", "rock_face_02"):
        cells = [
            (os.path.join(ph, "chk_" + aid + "_orig_front.png"), aid + " orig front"),
            (os.path.join(ph, "chk_" + aid + "_mod_front.png"), aid + " mod front"),
            (os.path.join(ph, "chk_" + aid + "_orig_turn0.png"), "orig 3/4"),
            (os.path.join(ph, "chk_" + aid + "_mod_turn0.png"), "mod 3/4"),
        ]
        if all(os.path.isfile(p) for p, _ in cells):
            rows.append(tile(cells, h=320))
    if rows:
        W = max(r.shape[1] for r in rows)
        rows = [np.hstack([r, np.full((r.shape[0], W - r.shape[1], 3), BG, np.uint8)])
                if r.shape[1] < W else r for r in rows]
        cv2.imwrite(os.path.join(E, "r2_polyhaven_mod_sheet.png"), np.vstack(rows))
        print("wrote r2_polyhaven_mod_sheet.png")


if __name__ == "__main__":
    main()
