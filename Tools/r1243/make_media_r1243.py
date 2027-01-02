# -*- coding: utf-8 -*-
"""Assemble R12.4.3 review images, frame metrics and videos from final evidence."""
import argparse, bisect, csv, glob, io, json, os, shutil, subprocess
from PIL import Image, ImageDraw, ImageFont, ImageStat

ROOT = r"D:\others\TapTapGameJam\11days_r1243"
FONT_CAND = [os.path.join(ROOT, "Assets", "MaoKenZhuYuanTi-MaokenZhuyuanTi-2.ttf"),
             os.path.join(ROOT, "Assets", "Waterline", "Resources", "Waterline", "Fonts", "NotoSerifCJKsc-Light.otf")]
OLD = r"D:\others\TapTapGameJam\11days_r123\_r1242verify\final"
W, H = 1280, 720
FIN = ""
OUT = ""
WHEEL = ""


def font(sz):
    for p in FONT_CAND:
        if os.path.exists(p):
            try:
                return ImageFont.truetype(p, sz)
            except Exception:
                pass
    return ImageFont.load_default()


def read_csv(path):
    if not os.path.exists(path):
        return []
    with io.open(path, encoding="utf-8-sig", newline="") as f:
        return list(csv.DictReader(f))


def write_csv(path, header, rows):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with io.open(path, "w", encoding="utf-8-sig", newline="") as f:
        f.write(",".join(header) + "\n")
        for r in rows:
            cells = []
            for v in r:
                s = "" if v is None else str(v)
                cells.append('"' + s.replace('"', '""') + '"' if any(c in s for c in ',"\n\r') else s)
            f.write(",".join(cells) + "\n")


def load_img(path):
    if not os.path.exists(path):
        return None
    try:
        return Image.open(path).convert("RGB")
    except Exception:
        return None


def fit(im, w, h, bg=(18, 18, 22)):
    r = min(w / im.width, h / im.height)
    nw, nh = max(1, int(im.width * r)), max(1, int(im.height * r))
    out = Image.new("RGB", (w, h), bg)
    out.paste(im.resize((nw, nh), Image.LANCZOS), ((w - nw) // 2, (h - nh) // 2))
    return out


def wrap_text(dr, text, fnt, maxw):
    lines, cur = [], ""
    for ch in text:
        if ch == "\n":
            lines.append(cur); cur = ""; continue
        if cur and dr.textlength(cur + ch, font=fnt) > maxw:
            lines.append(cur); cur = ch
        else:
            cur += ch
    if cur:
        lines.append(cur)
    return lines


def slide(title, sub="", note="", w=W, h=H):
    im = Image.new("RGB", (w, h), (246, 241, 230))
    dr = ImageDraw.Draw(im)
    dr.rectangle([0, 0, w, 12], fill=(64, 130, 140))
    dr.text((64, h // 2 - 120), title, fill=(30, 44, 56), font=font(42))
    if sub:
        fsub = font(22)
        y = h // 2 - 44
        for ln in wrap_text(dr, sub, fsub, w - 136)[:3]:
            dr.text((68, y), ln, fill=(60, 80, 92), font=fsub)
            y += 31
    if note:
        dr.text((68, h // 2 + 66), note, fill=(110, 120, 124), font=font(18))
    return im


def grid(panels, path, cols=4, cw=420, ch=236, title="", sub="", pad=14):
    rows = (len(panels) + cols - 1) // cols
    top = 78 if title else 10
    lab = 32
    cw_total = cols * cw + (cols + 1) * pad
    ch_total = top + rows * (ch + lab + pad) + pad
    cv = Image.new("RGB", (cw_total, ch_total), (22, 24, 30))
    dr = ImageDraw.Draw(cv)
    if title:
        dr.text((pad + 6, 10), title, fill=(240, 238, 230), font=font(28))
    if sub:
        dr.text((pad + 6, 46), sub, fill=(178, 188, 190), font=font(16))
    f = font(15)
    for i, (name, im) in enumerate(panels):
        r, c = divmod(i, cols)
        x = pad + c * (cw + pad)
        y = top + r * (ch + lab + pad)
        if im is not None:
            cv.paste(fit(im, cw, ch), (x, y))
        else:
            dr.rectangle([x, y, x + cw, y + ch], fill=(60, 40, 40))
            dr.text((x + 10, y + 10), "missing", fill=(255, 200, 200), font=f)
        lines = name.split("\n")
        for li, ln in enumerate(lines[:2]):
            dr.text((x + 2, y + ch + 3 + li * 17), ln, fill=(226, 226, 218) if li == 0 else (170, 190, 190), font=f)
    cv.save(path, optimize=True)
    return cv.size


class Stage:
    def __init__(self, root, name):
        self.dir = os.path.join(root, "_r1243verify", "media_frames", name)
        if os.path.isdir(self.dir):
            shutil.rmtree(self.dir)
        os.makedirs(self.dir, exist_ok=True)
        self.n = 0
        self.slides = []

    def add(self, im, hold=1, label=None):
        if im is None:
            return
        if label:
            self.slides.append({"title": label, "t": round(self.n / 30.0, 2)})
        im = fit(im, W, H)
        for _ in range(max(1, hold)):
            im.save(os.path.join(self.dir, "%05d.jpg" % self.n), quality=93)
            self.n += 1

    def slide(self, title, sub="", note="", hold=42):
        self.slides.append({"title": title, "t": round(self.n / 30.0, 2)})
        self.add(slide(title, sub, note), hold)

    def frames(self, d, hold=1, max_frames=0, label=None, holds=None):
        fs = sorted(glob.glob(os.path.join(d, "f_*.jpg")))
        if max_frames > 0:
            fs = fs[:max_frames]
        if label and fs:
            self.slides.append({"title": label, "t": round(self.n / 30.0, 2)})
        for i, p in enumerate(fs):
            im = load_img(p)
            if im is not None:
                self.add(im, hold=(holds[i] if holds and i < len(holds) else hold))
        return len(fs)

    def encode(self, path, crf=26):
        cmd = ["ffmpeg", "-y", "-loglevel", "error", "-framerate", "30", "-start_number", "0",
               "-i", os.path.join(self.dir, "%05d.jpg"), "-c:v", "libx264", "-preset", "medium",
               "-crf", str(crf), "-pix_fmt", "yuv420p", "-movflags", "+faststart", path]
        subprocess.run(cmd, check=True)
        return {"frames": self.n, "seconds": round(self.n / 30.0, 2), "bytes": os.path.getsize(path), "slides": self.slides}


def vp_xy(pt, w, h):
    return (pt[0] * w, (1.0 - pt[1]) * h)


def transition_times(meta, n):
    marks = meta.get("marks") or []
    anchors = {}
    for m in marks:
        fr = int(m.get("frame", 0)); rs = float(m.get("rel_s", 0) or 0)
        if 0 <= fr < n:
            anchors[fr] = max(anchors.get(fr, -1e9), rs)
    dt = 1.0 / float(meta.get("target_fps") or 30)
    if not anchors:
        return [k * dt for k in range(n)]
    ks = sorted(anchors)
    times = [0.0] * n
    for k in ks:
        times[k] = anchors[k]
    for k in range(ks[0] - 1, -1, -1):
        times[k] = anchors[ks[0]] - (ks[0] - k) * dt
    for a, b in zip(ks, ks[1:]):
        for k in range(a + 1, b):
            times[k] = anchors[a] + (anchors[b] - anchors[a]) * (k - a) / (b - a)
    for k in range(ks[-1] + 1, n):
        times[k] = anchors[ks[-1]] + (k - ks[-1]) * dt
    return times


def transition_holds(fdir):
    fs = sorted(glob.glob(os.path.join(fdir, "f_*.jpg")))
    mp = os.path.join(fdir, "r123_record.json")
    if not fs or not os.path.exists(mp):
        return len(fs), None
    meta = json.load(open(mp, encoding="utf-8-sig"))
    times = transition_times(meta, len(fs))
    holds = []
    for k in range(len(fs)):
        dt = (times[k + 1] - times[k]) if k + 1 < len(fs) else 1.0 / 30
        holds.append(max(1, min(300, int(round(dt * 30)))))
    return len(fs), holds


def build_geometry(scr):
    csvp = os.path.join(FIN, "geometry", "r1243_geometry", "geometry_screens.csv")
    rows = read_csv(csvp)
    shots = {}
    for r in rows:
        shots.setdefault(r["shot"], []).append(r)
    src = os.path.join(FIN, "geometry", "r1243_geometry")
    colors = {"quad": (0, 235, 255), "quadA": (255, 220, 40), "quadB": (255, 140, 30),
              "roadcell": (255, 0, 220), "building": (255, 235, 0)}

    def over(name):
        im = load_img(os.path.join(src, name))
        if im is None:
            return None
        dr = ImageDraw.Draw(im)
        w, h = im.size
        for r in shots.get(name, []):
            kind = r["label"]
            pts = [vp_xy((float(r["vp%dx" % i]), float(r["vp%dy" % i])), w, h) for i in range(4)]
            pts = [(min(max(x, -w), 2 * w), min(max(y, -h), 2 * h)) for x, y in pts]
            col = colors.get(kind, (255, 255, 255))
            dr.line(pts + [pts[0]], fill=col, width=4)
            for j, (x, y) in enumerate(pts):
                dr.ellipse([x - 5, y - 5, x + 5, y + 5], fill=col)
        return im

    panels = []
    for name, lab in (("geom_e.png", "东向 道路→广场 连接片叠图"), ("geom_n.png", "北向 道路→广场 连接片叠图"),
                      ("geom_w.png", "西向 道路→广场 连接片叠图"), ("geom_s.png", "南向 道路→广场 连接片叠图"),
                      ("geom_corner.png", "两路拐角：A/B 片各自贴合"), ("geom_straight.png", "直行并排：两片矩形/梯形共用边"),
                      ("geom_building_road.png", "B 道路接建筑：连接片/道路末端/可见基座叠图"), ("geom_building_road.png", "B 道路接建筑（干净截图）")):
        panels.append((lab, over(name) if "干净" not in lab else load_img(os.path.join(src, name))))
    panels.append(("E 广场边缘预览在铺装之上", load_img(os.path.join(src, "layer_preview_edge.png"))))
    panels.append(("E 高楼+矮楼在广场铺装之上", load_img(os.path.join(src, "layer_buildings.png"))))
    sz = grid(panels, os.path.join(scr, "geometry.png"), cols=4, cw=420, ch=236,
              title="R12.4.3 B 道路接缝 & E 广场图层（最终构建实机）",
              sub="叠图颜色：青=quad 片，黄/橙=quadA/quadB，品红=道路末端格，黄=可见建筑基座；坐标为视口归一化取点")
    return {"size": sz}


def build_dust(scr):
    rows = read_csv(os.path.join(FIN, "construction", "r1243_construction", "construction_overlays.csv"))
    src = os.path.join(FIN, "construction", "r1243_construction")
    cols = {"cover": (120, 255, 80), "visible": (0, 225, 255), "neighbor": (255, 150, 0)}

    def over(name, bld):
        im = load_img(os.path.join(src, name))
        if im is None:
            return None
        dr = ImageDraw.Draw(im)
        w, h = im.size
        for r in rows:
            if r["building"] != bld or r["kind"] not in cols:
                continue
            x0 = float(r["vminx"]) * w
            x1 = float(r["vmaxx"]) * w
            y0 = (1.0 - float(r["vmaxy"])) * h
            y1 = (1.0 - float(r["vminy"])) * h
            dr.rectangle([x0, y0, x1, y1], outline=cols[r["kind"]], width=3)
        return im

    panels = [
        ("G harbor_hut 峰值烟尘：绿=烟尘覆盖框\n青=不透明轮廓并集 橙=邻楼", over("r1243_dust_hold_harbor_hut.png", "harbor_hut")),
        ("G stall 峰值烟尘：绿=烟尘覆盖框\n青=不透明轮廓并集 橙=邻楼", over("r1243_dust_hold_stall.png", "stall")),
        ("G harbor_hut 建成：邻楼完好", load_img(os.path.join(src, "r1243_dust_done_harbor_hut.png"))),
        ("G stall 建成：邻楼完好", load_img(os.path.join(src, "r1243_dust_done_stall.png"))),
    ]
    sz = grid(panels, os.path.join(scr, "dust.png"), cols=2, cw=620, ch=349,
              title="R12.4.3 G 施工烟尘：按不透明轮廓并集适配（峰值 0.604s + 邻楼对照）",
              sub="绿框=烟尘覆盖范围，青框=旧/新贴图非透明轮廓并集，橙框=邻近建筑 bounds；overlap=0.000")
    return {"size": sz}


def build_speed(scr):
    rows_out = []
    panels = []
    for tag, w, h in (("speed_720", 1280, 720), ("speed_1080", 1920, 1080), ("speed_narrow", 720, 1280)):
        src = os.path.join(FIN, tag, "r1243_speed")
        rows = read_csv(os.path.join(src, "speed_metrics.csv"))
        by_state = {r["state"]: r for r in rows if r["state"].startswith("cycle")}
        file_map = {"cycle1": ("r1243_speed_0.png", "1×"), "cycle2": ("r1243_speed_1.png", "2×"), "cycle0": ("r1243_speed_2.png", "0×")}
        for st in ("cycle0", "cycle1", "cycle2"):
            r = by_state.get(st)
            fname, lab = file_map[st]
            im = load_img(os.path.join(src, fname))
            if im is None or r is None:
                panels.append((lab + " missing", None))
                continue
            w, h = im.size
            cx = float(r["badge_cx"])
            cy = h - float(r["badge_cy"])
            half = max(26, int(float(r["badge_diameter_px"]) * 1.15) + 10)
            x0 = max(0, min(w - 2 * half, int(cx - half)))
            y0 = max(0, min(h - 2 * half, int(cy - half)))
            crop = im.crop((x0, y0, x0 + 2 * half, y0 + 2 * half)).resize((220, 220), Image.LANCZOS)
            dot = ImageDraw.Draw(crop)
            wx = (cx - x0) * 220.0 / (2 * half)
            wy = (cy - y0) * 220.0 / (2 * half)
            dot.line([(wx - 16, wy), (wx + 16, wy)], fill=(0, 200, 220), width=1)
            dot.line([(wx, wy - 16), (wx, wy + 16)], fill=(0, 200, 220), width=1)
            panels.append(("%s %s | 居中 %.2fpx 留白 L/R %.2f/%.2f | 直径 %.1f 热区 %sx%s" % (
                r["screen"], lab, float(r["center_err_px"]), float(r["glyph_left_px"]), float(r["glyph_right_px"]),
                float(r["badge_diameter_px"]), r["hit_w"], r["hit_h"]), crop))
            rows_out.append(r)
    # custom grid with square cells
    cols, cw, ch, pad, top, lab = 3, 250, 250, 16, 78, 48
    rows_n = (len(panels) + cols - 1) // cols
    cv = Image.new("RGB", (cols * cw + (cols + 1) * pad, top + rows_n * (ch + lab + pad) + pad), (22, 24, 30))
    dr = ImageDraw.Draw(cv)
    dr.text((pad + 6, 10), "R12.4.3 H 倍速徽章：0×/1×/2× 字形居中与留白", fill=(240, 238, 230), font=font(24))
    dr.text((pad + 6, 46), "窄屏720x1080 / 720p / 1080p；青十字=徽章圆心；字号20u、字距-3；设置开关前后不变", fill=(178, 188, 190), font=font(14))
    f = font(14)
    for i, (name, im) in enumerate(panels):
        r, c = divmod(i, cols)
        x = pad + c * (cw + pad)
        y = top + r * (ch + lab + pad)
        if im is not None:
            cv.paste(im, (x + (cw - im.width) // 2, y + (ch - im.height) // 2))
        else:
            dr.rectangle([x, y, x + cw, y + ch], fill=(60, 40, 40))
        parts = name.split(" | ")
        for li, ln in enumerate(parts[:2]):
            dr.text((x + 2, y + ch + 4 + li * 19), ln, fill=(228, 228, 220) if li == 0 else (168, 195, 198), font=f)
    cv.save(os.path.join(scr, "speed.png"), optimize=True)
    return {"size": cv.size, "rows": len(rows_out)}


def build_frame_metrics(data_dir):
    header = ["series", "frame", "time_s", "phase", "luma", "distort", "cover", "fade_alpha",
              "cam_x", "cam_y", "ortho", "target_x", "target_y", "glow_x", "glow_y", "dev_px", "cam_move_px"]
    out = []

    def add_trans(series, d, old=False):
        d = d if os.path.isabs(d) else os.path.join(FIN, d)
        csvs = sorted(glob.glob(os.path.join(d, "transition_frames_*.csv")))
        fdirs = sorted(glob.glob(os.path.join(d, "frames_transition_*")))
        if not csvs or not fdirs:
            return 0
        rows = read_csv(csvs[0])
        fs = sorted(glob.glob(os.path.join(fdirs[0], "f_*.jpg")))
        meta = {}
        mp = os.path.join(fdirs[0], "r123_record.json")
        if os.path.exists(mp):
            meta = json.load(open(mp, encoding="utf-8-sig"))
        times = transition_times(meta, len(fs))
        click_rel = 0.0
        for m in meta.get("marks") or []:
            if m.get("name") == "clicked":
                try:
                    click_rel = float(m.get("rel_s", 0) or 0)
                except Exception:
                    click_rel = 0.0
                break
        ts = []
        for r in rows:
            try:
                ts.append(float(r.get("time") or 0))
            except Exception:
                ts.append(0.0)
        n = 0
        for k, fp in enumerate(fs):
            im = load_img(fp)
            if im is None:
                continue
            luma = ImageStat.Stat(im.convert("L")).mean[0]
            rt = times[k] - click_rel if k < len(times) else 0.0
            if ts:
                j = bisect.bisect_left(ts, rt)
                if j <= 0:
                    j = 0
                elif j >= len(ts):
                    j = len(ts) - 1
                elif abs(ts[j] - rt) > abs(ts[j - 1] - rt):
                    j -= 1
                r = rows[j]
            else:
                r = {}
            out.append([series, k, "%.3f" % rt, "", "%.2f" % luma,
                        r.get("distort", ""), r.get("cover", ""), r.get("fade_alpha", ""),
                        "", "", "", "", "", "", "", "", ""])
            n += 1
        return n

    counts = {}
    counts["r1243_new"] = add_trans("r1243_new", "trans_new/r1243_transition")
    counts["r1243_new_slow"] = add_trans("r1243_new_slow", "trans_new_slow/r1243_transition")
    counts["r1243_continue"] = add_trans("r1243_continue", "trans_cont/r1243_transition")
    counts["r1243_cont_slow"] = add_trans("r1243_cont_slow", "trans_cont_slow/r1243_transition")
    counts["old_r1242_new"] = add_trans("old_r1242_new", os.path.join(OLD, "t_new", "r1241_transition"), old=True)
    counts["old_r1242_continue"] = add_trans("old_r1242_continue", os.path.join(OLD, "t_cont", "r1241_transition"), old=True)
    tut = read_csv(os.path.join(FIN, "tutorial", "r1243_tutorial", "tutorial_frame_metrics.csv"))
    if tut:
        w0 = float(tut[0]["wall_ms"])
        for r in tut:
            out.append(["r1243_tutorial", r["frame"], "%.3f" % ((float(r["wall_ms"]) - w0) / 1000.0), r["phase"],
                        "", "", "", "", r["cam_x"], r["cam_y"], r["ortho"], r["target_x"], r["target_y"],
                        r["glow_x"], r["glow_y"], r["dev_px"], r["cam_move_px"]])
        counts["r1243_tutorial"] = len(tut)
    write_csv(os.path.join(data_dir, "frame_metrics.csv"), header, out)
    return counts


def build_videos(vid_dir, rep):
    os.makedirs(vid_dir, exist_ok=True)

    st = Stage(ROOT, "01_transition")
    seqs = [("trans_new", "A 进岛过渡：新游戏（快加载）", "扭曲 1.35 / 渐暗 0→1 / 全黑保持 0.12s+ / 无硬切"),
            ("trans_new_slow", "A 进岛过渡：新游戏（慢加载 +1.2s）", "加载未完继续渐暗并保持全黑，不闪回菜单"),
            ("trans_cont", "A 进岛过渡：继续游戏（快加载）", "沿用旧时长量级：扭曲/渐暗/全黑后再切场景"),
            ("trans_cont_slow", "A 进岛过渡：继续游戏（慢加载 +1.2s）", "连续采帧，无跳帧或提前揭示")]
    for tag, title, sub in seqs:
        d = os.path.join(FIN, tag, "r1243_transition")
        fdirs = sorted(glob.glob(os.path.join(d, "frames_transition_*")))
        st.slide(title, sub, "R12.4.3 最终构建 1280x720 连续采帧，按真实帧间隔回放", hold=36)
        if fdirs:
            cnt, holds = transition_holds(fdirs[0])
            st.frames(fdirs[0], hold=1, holds=holds)
    rep["01_transition"] = st.encode(os.path.join(vid_dir, "01_transition.mp4"), 26)

    st = Stage(ROOT, "02_placement")
    st.slide("C / D 摆放预览", "持续拖岛跨格与格边停留：框填充 0.520 恒定、同帧吸附、无脉冲闪烁；指针跟随提示已移除，确认/取消保留（录像 0.5× 慢放）", hold=48)
    st.frames(os.path.join(FIN, "rec_preview"), hold=2)
    st.slide("F 教程光框跟随", "落地同帧拖动 → 快速反向 → 释放后平滑滑动 → 双指缩放/还原：逐帧目标投影与光框中心偏差 dev=0.00px（录像 0.25× 慢放）", hold=48)
    st.frames(os.path.join(FIN, "rec_tutorial"), hold=4)
    rep["02_placement"] = st.encode(os.path.join(vid_dir, "02_placement.mp4"), 26)

    st = Stage(ROOT, "03_construction")
    st.slide("G 施工烟尘与阶段推进", "harbor_hut、stall：每段 3.0s，0.60s 切图烟尘满遮挡；按不透明轮廓并集适配，不吞邻楼，连点不重复推进（完整录像 0.5× 慢放）", hold=48)
    st.frames(os.path.join(FIN, "rec_construction"), hold=2)
    rep["03_construction"] = st.encode(os.path.join(vid_dir, "03_construction.mp4"), 26)

    recd = os.path.join(FIN, "rec_wheel_active")
    wman_path = os.path.join(WHEEL, "r1243_wheel", "_wheel_run.json")
    wres = json.load(open(wman_path, encoding="utf-8-sig")) if os.path.exists(wman_path) else {}
    ok_wheel = bool(recd) and os.path.isdir(recd) and any(f.startswith("f_") for f in os.listdir(recd))
    if ok_wheel:
        st = Stage(ROOT, "04_window")
        st.slide("I 窗口滚轮缩放：真实桌面事件", "Windows 窗口模式：指针在客户区内外/四边/标题栏/失焦/切回/跨屏/窗口缩放/UI 上滚轮；录像仅游戏画面 RT，不含桌面", hold=48)
        meta = json.load(open(os.path.join(recd, "r123_record.json"), encoding="utf-8"))
        marks = [m for m in meta.get("marks", []) if m.get("name") not in ("wheel_start", "done")]
        wrows = read_csv(os.path.join(WHEEL, "r1243_wheel", "wheel_frames.csv"))
        wsum = {r["case"]: r for r in read_csv(os.path.join(WHEEL, "r1243_wheel", "wheel_summary.csv"))}
        cases = []
        for r in wrows:
            if not cases or cases[-1] != r["case"]:
                cases.append(r["case"])
        stats = {}
        for c in cases:
            rs = [r for r in wrows if r["case"] == c]
            wr = [r for r in rs if abs(float(r["raw_wheel"])) > 1e-6]
            stats[c] = {
                "ortho0": float(rs[0]["ortho"]), "ortho1": float(rs[-1]["ortho"]),
                "wsum": sum(float(r["raw_wheel"]) for r in wr),
                "cur": (rs[len(rs) // 2]["cursor_x"] + "," + rs[len(rs) // 2]["cursor_y"]),
                "uni": (rs[len(rs) // 2]["unity_mx"] + "," + rs[len(rs) // 2]["unity_my"]),
                "fo": max(int(r["focused"]) for r in wr) if wr else max(int(r["focused"]) for r in rs),
                "in": max(int(r["inside"]) for r in wr) if wr else max(int(r["inside"]) for r in rs),
                "ui": max(int(r["over_ui"]) for r in wr) if wr else max(int(r["over_ui"]) for r in rs),
                "wf": len(wr),
            }
        mks = [(int(m["frame"]), m["name"]) for m in marks]
        fs = sorted(glob.glob(os.path.join(recd, "f_*.jpg")))
        f = font(14)
        for k, p in enumerate(fs):
            im = load_img(p)
            if im is None:
                continue
            cur = "boot"
            for fr, nm in mks:
                if fr <= k:
                    cur = nm
            s = stats.get(cur, {"ortho0": 0, "ortho1": 0, "wsum": 0, "cur": "?", "uni": "?", "fo": 0, "in": 0, "ui": 0, "wf": 0})
            sr = wsum.get(cur, {})
            verdict = "pass=" + (sr.get("passed", "?") or "?")
            cv = Image.new("RGB", (W, H), (14, 16, 20))
            cv.paste(im.resize((W - 18, int(im.height * (W - 18) / im.width)), Image.LANCZOS), (9, 0))
            dr = ImageDraw.Draw(cv)
            dr.text((8, H - 42), "case=%s  聚焦%s 客户区%s UI%s  wheel=%.2f (%d frames)  光标(%s) Unity(%s)" % (
                cur, s["fo"], s["in"], s["ui"], s["wsum"], s["wf"], s["cur"], s["uni"]), fill=(238, 236, 220), font=f)
            dr.text((8, H - 21), "ortho %.4f → %.4f   Δ%.4f   %s   真实桌面注入  idle=%.0fs" % (
                s["ortho0"], s["ortho1"], s["ortho1"] - s["ortho0"], verdict, float(wman_path and wres.get("idle_before_start_s", 0))), fill=(170, 220, 220), font=f)
            st.add(cv, hold=2)
        rep["04_window"] = st.encode(os.path.join(vid_dir, "04_window.mp4"), 26)
        rep["04_window"]["wheel_cases"] = cases
    else:
        rep["04_window"] = {"missing": True, "rec": recd}


def write_wheel_data(data_dir):
    p = os.path.join(WHEEL, "r1243_wheel", "wheel_frames.csv")
    dst = os.path.join(data_dir, "wheel.csv")
    if os.path.exists(p):
        shutil.copyfile(p, dst)
        return {"rows": len(read_csv(dst)), "path": dst}
    return {"rows": 0}


def main():
    global FIN, OUT, WHEEL
    ap = argparse.ArgumentParser()
    ap.add_argument("--fin", default=os.path.join(ROOT, "_r1243verify", "final_special"))
    ap.add_argument("--wheel", default=os.path.join(ROOT, "_r1243verify", "final_wheel_active"))
    ap.add_argument("--out", required=True)
    ap.add_argument("--crf", type=int, default=26)
    a = ap.parse_args()
    FIN, WHEEL, OUT = a.fin, a.wheel, a.out
    scr = os.path.join(OUT, "screens")
    dat = os.path.join(OUT, "data")
    vid = os.path.join(OUT, "video")
    os.makedirs(scr, exist_ok=True)
    os.makedirs(dat, exist_ok=True)
    os.makedirs(vid, exist_ok=True)
    rep = {}
    rep["geometry"] = build_geometry(scr)
    rep["dust"] = build_dust(scr)
    rep["speed"] = build_speed(scr)
    rep["frame_metrics"] = build_frame_metrics(dat)
    rep["wheel_csv"] = write_wheel_data(dat)
    build_videos(vid, rep)
    io.open(os.path.join(OUT, "data", "media_summary.json"), "w", encoding="utf-8").write(json.dumps(rep, ensure_ascii=False, indent=1))
    print(json.dumps(rep, ensure_ascii=False, indent=1))


if __name__ == "__main__":
    main()
