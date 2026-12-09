# Build the R45 review folder (composites + Chinese index) from the evidence images.
import os, sys, shutil
from PIL import Image, ImageDraw, ImageFont, ImageOps

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
EV = os.path.join(ROOT, "ArtSource", "R45Evidence")
B = os.path.join(EV, "B")
OUT = os.path.join(ROOT, "ArtReview_R45")
CONCEPT = os.path.join(ROOT, "概念图.png")
COMMIT = sys.argv[1] if len(sys.argv) > 1 else "5697c65"

FONT_PATH = "C:/Windows/Fonts/msyh.ttc"
if not os.path.exists(FONT_PATH):
    FONT_PATH = "C:/Windows/Fonts/simhei.ttf"

def F(sz):
    return ImageFont.truetype(FONT_PATH, sz)

def sec(name):
    p = os.path.join(OUT, name)
    os.makedirs(p, exist_ok=True)
    return p

def load(p):
    return Image.open(p).convert("RGB")

def fit(im, w, h):
    return ImageOps.contain(im, (w, h), Image.LANCZOS)

def panel(path, w=1280, h=720):
    im = fit(load(path), w, h)
    bg = Image.new("RGB", (w, h), (233, 226, 212))
    bg.paste(im, ((w - im.width) // 2, (h - im.height) // 2))
    return bg

def row(paths, labels, out, w=1280, h=720, caption=None):
    n = len(paths)
    gap, head, cap = 18, 58, 40 if caption else 18
    canvas = Image.new("RGB", (n * w + (n + 1) * gap, head + h + cap + gap), (244, 239, 228))
    d = ImageDraw.Draw(canvas)
    for i, (p, l) in enumerate(zip(paths, labels)):
        x = gap + i * (w + gap)
        d.text((x, 12), l, font=F(30), fill=(58, 47, 38))
        canvas.paste(panel(p, w, h), (x, head))
    if caption:
        d.text((gap, head + h + 8), caption, font=F(20), fill=(111, 98, 84))
    canvas.save(out)

def sheet(paths, labels, out, cols=3, w=640, h=360, title=None):
    rows = (len(paths) + cols - 1) // cols
    gap, head = 14, 52 if title else 14
    cap = 34
    canvas = Image.new("RGB", (cols * w + (cols + 1) * gap, head + rows * (h + cap) + gap), (244, 239, 228))
    d = ImageDraw.Draw(canvas)
    if title:
        d.text((gap, 12), title, font=F(28), fill=(47, 111, 102))
    for i, (p, l) in enumerate(zip(paths, labels)):
        r, c = divmod(i, cols)
        x = gap + c * (w + gap)
        y = head + r * (h + cap)
        canvas.paste(panel(p, w, h), (x, y))
        d.text((x, y + h + 4), l, font=F(20), fill=(58, 47, 38))
    canvas.save(out)

def copy(src, folder, name=None):
    dst = os.path.join(OUT, folder, name or os.path.basename(src))
    shutil.copy2(src, dst)
    return dst

def rel(p):
    return os.path.relpath(p, OUT).replace("\\", "/")

os.makedirs(OUT, exist_ok=True)

# 01 overall
sec("01_整体画风")
copy(CONCEPT, "01_整体画风", "concept_origin.png")
copy(os.path.join(B, "b_day_lit_full.png"), "01_整体画风", "b_day_lit_full.png")
row([CONCEPT, os.path.join(B, "b_day_lit_full.png")],
    ["概念图（原画，原始分辨率见链接）", "当前 B 场景 · Day · URP Lit"],
    os.path.join(OUT, "01_整体画风", "对照_概念图_vs_B场景.png"),
    caption="左：概念图。右：程序化地形 + R40 合并建筑 + Quaternius 树 + 环形水深海面。两侧都保留原始文件。")

# 02 lighting
sec("02_光照")
names = ["day", "dusk", "night"]
labels = {"day": "白天", "dusk": "黄昏", "night": "夜晚"}
for t in names:
    for mode in ["lit", "custom"]:
        copy(os.path.join(B, f"b_{t}_{mode}_full.png"), "02_光照", f"b_{t}_{mode}_full.png")
        copy(os.path.join(B, f"b_{t}_{mode}_close.png"), "02_光照", f"b_{t}_{mode}_close.png")
    row([os.path.join(B, f"b_{t}_lit_full.png"), os.path.join(B, f"b_{t}_custom_full.png")],
        [f"{labels[t]} · URP Lit", f"{labels[t]} · Cyanilux 式自定义光照"],
        os.path.join(OUT, "02_光照", f"对照_{t}_Lit_vs_Custom.png"),
        caption="同机位、同场景，只替换建筑/地形/树的材质。近景对照在各自目录里，原始图可点开。")

# 03 surfaces
sec("03_地表材质")
surf = [("existing", "现有高清贴图"), ("local", "本地烘焙"), ("layered", "A0a 分层材质")]
for key, name in surf:
    copy(os.path.join(B, f"b_surf_{key}_full.png"), "03_地表材质", f"b_surf_{key}_full.png")
    copy(os.path.join(B, f"b_surf_{key}.png"), "03_地表材质", f"b_surf_{key}_close.png")
row([os.path.join(B, f"b_surf_{k}_full.png") for k, _ in surf],
    [n + " · 全景" for _, n in surf],
    os.path.join(OUT, "03_地表材质", "对照_全景_三方案.png"), w=800, h=450,
    caption="现有高清贴图是整岛剪影 atlas，直接铺地会大面积变黑；本地烘焙与 A0a 分层可用。")
row([os.path.join(B, f"b_surf_{k}.png") for k, _ in surf],
    [n + " · 局部" for _, n in surf],
    os.path.join(OUT, "03_地表材质", "对照_局部_三方案.png"), w=800, h=450,
    caption="同一近景机位，只换地表底色/分层材质。")

# 04 normals
sec("04_法线")
norm = [("mesh", "网格法线"), ("baked", "烘焙法线"), ("detail", "细节法线")]
for key, name in norm:
    copy(os.path.join(B, f"b_norm_rock_{key}.png"), "04_法线", f"b_norm_rock_{key}.png")
row([os.path.join(B, f"b_norm_rock_{k}.png") for k, _ in norm],
    [n + " · 岩壁近景" for _, n in norm],
    os.path.join(OUT, "04_法线", "对照_三方案_岩壁.png"), w=800, h=450,
    caption="同一岩壁近景：仅网格法线 / 细节高度烘焙 / 可平铺细节法线。看崖面小起伏与阴影颗粒。")

# 05 beach
sec("05_沙滩")
copy(os.path.join(B, "b_beach_wide_full.png"), "05_沙滩", "b_beach_wide_full.png")
copy(os.path.join(B, "b_beach_narrow_full.png"), "05_沙滩", "b_beach_narrow_full.png")
row([os.path.join(B, "b_beach_wide_full.png"), os.path.join(B, "b_beach_narrow_full.png")],
    ["当前沙滩宽度（BeachMaxW 3.8）", "收窄沙滩（BeachMaxW 2.2）"],
    os.path.join(OUT, "05_沙滩", "对照_沙滩宽度.png"),
    caption="只改沙滩坡宽参数，其他参数不变。看岛的整体轮廓与崖壁占比。")

# 06 motion
sec("06_实时表现")
copy(os.path.join(B, "zoom.mp4"), "06_实时表现", "zoom.mp4")
copy(os.path.join(B, "daycycle.mp4"), "06_实时表现", "daycycle.mp4")
frames = os.path.join(ROOT, "_simshots", "r45_urp3d", "ReviewFrames")
if os.path.exists(os.path.join(frames, "zoom", "f_000.png")):
    shutil.copy2(os.path.join(frames, "zoom", "f_000.png"), os.path.join(OUT, "06_实时表现", "zoom_cover.png"))
if os.path.exists(os.path.join(frames, "daycycle", "f_000.png")):
    shutil.copy2(os.path.join(frames, "daycycle", "f_000.png"), os.path.join(OUT, "06_实时表现", "daycycle_cover.png"))

# 07 external techniques
def a_dir(name):
    p = sec(os.path.join("07_外部技术复现", name))
    return p

p = a_dir("A0a_分层材质")
a0 = os.path.join(EV, "A0a", "v2")
a0sel = ["a0a_bungalow_layer_base.png", "a0a_bungalow_layer_edge.png", "a0a_bungalow_layer_moss.png",
         "a0a_bungalow_normal_whiteout.png", "a0a_bungalow_normal_rnm.png", "a0a_island_full_dbg0.png"]
for n in a0sel:
    copy(os.path.join(a0, n), os.path.join("07_外部技术复现", "A0a_分层材质"), n)
shutil.copy2(os.path.join(EV, "A0a", "README.md"), p)
if os.path.exists(os.path.join(a0, "params.json")):
    shutil.copy2(os.path.join(a0, "params.json"), p)
sheet([os.path.join(a0, n) for n in a0sel],
      ["仅底色层", "边缘磨损层", "苔藓层", "白边法线混合", "RNM 法线混合", "整岛分层效果"],
      os.path.join(p, "A0a_分层材质_拼图.png"), cols=3,
      title="A0a · B2 岛 + 平房的分层材质（实验工程渲染）")

p = a_dir("A0b_自定义光照")
a0b = os.path.join(EV, "A0b")
a0bsel = ["a0b_lit_island_dbg0.png", "a0b_custom_island_dbg0.png", "a0b_lit_bungalow_dbg0.png", "a0b_custom_bungalow_dbg0.png"]
for n in a0bsel:
    copy(os.path.join(a0b, n), os.path.join("07_外部技术复现", "A0b_自定义光照"), n)
shutil.copy2(os.path.join(a0b, "README.md"), p)
sheet([os.path.join(a0b, n) for n in a0bsel],
      ["Lit · 岛", "Cyanilux · 岛", "Lit · 平房", "Cyanilux · 平房"],
      os.path.join(p, "A0b_光照对照_拼图.png"), cols=2,
      title="A0b · URP Lit 与自定义光照（同机位同参数）")

p = a_dir("A2_Kuwahara")
a2 = os.path.join(EV, "A2")
a2sel = ["a2_before_island.png", "a2_k5_island.png", "a2_k8_island.png",
         "a2_before_bungalow.png", "a2_k5_bungalow.png", "a2_k5_p2_bungalow.png"]
for n in a2sel:
    copy(os.path.join(a2, n), os.path.join("07_外部技术复现", "A2_Kuwahara"), n)
shutil.copy2(os.path.join(a2, "README.md"), p)
sheet([os.path.join(a2, n) for n in a2sel],
      ["岛 · 处理前", "岛 · k5", "岛 · k8", "平房 · 处理前", "平房 · k5", "平房 · k5 两 pass"],
      os.path.join(p, "A2_Kuwahara_拼图.png"), cols=3,
      title="A2 · TxN/Acerola Kuwahara（URP 14 移植）")

p = a_dir("A3_水面")
a3 = os.path.join(EV, "A3")
a3sel = ["a3_water_main.png", "a3_water_close.png", "a3_water_dbg2.png", "a3_water_dbg3.png"]
for n in a3sel:
    copy(os.path.join(a3, n), os.path.join("07_外部技术复现", "A3_水面"), n)
shutil.copy2(os.path.join(a3, "README.md"), p)
sheet([os.path.join(a3, n) for n in a3sel],
      ["水面 · 主视图", "水面 · 近景", "浅水因子", "泡沫"],
      os.path.join(p, "A3_水面_拼图.png"), cols=2,
      title="A3 · 解析浅滩水深 + 泡沫 + 带状高光")

p = a_dir("A5_树木")
a5 = os.path.join(EV, "A5")
a5sel = ["a5_trees_line.png", "a5_tree_close.png"]
for n in a5sel:
    copy(os.path.join(a5, n), os.path.join("07_外部技术复现", "A5_树木"), n)
shutil.copy2(os.path.join(a5, "README.md"), p)
sheet([os.path.join(a5, n) for n in a5sel],
      ["五棵树一排（已竖直）", "单棵近景"],
      os.path.join(p, "A5_树木_拼图.png"), cols=2,
      title="A5 · Quaternius 风格化树（CC0）")

for name, src in [("A1_插件调查", "A1"), ("A4_MNPR源码研究", "A4")]:
    p = sec(os.path.join("07_外部技术复现", name))
    rp = os.path.join(EV, src, "README.md")
    if os.path.exists(rp):
        shutil.copy2(rp, os.path.join(p, "README.md"))

# 08 A0a applied to B
sec("08_A0a应用到B")
copy(os.path.join(B, "b_surf_layered_full.png"), "08_A0a应用到B", "全景.png")
copy(os.path.join(B, "b_surf_layered.png"), "08_A0a应用到B", "局部.png")
row([os.path.join(B, "b_surf_layered_full.png"), os.path.join(B, "b_surf_layered.png")],
    ["A0a 分层材质 · B 场景全景", "A0a 分层材质 · 地面近景"],
    os.path.join(OUT, "08_A0a应用到B", "对照_分层材质_全景与局部.png"),
    caption="在 B 的程序化地形网格上重新烘焙 UV2/UV3 顶点遮罩，再接 A0a 材质；不是 A0a 原始平房视图。")

# reports
p = sec("报告")
for n in ["R45-PLAN.md", "R45-RESEARCH-NORMS.md", "R45-A0a-homestead-mapping.md", "R45-B-STATUS.md"]:
    src = os.path.join(ROOT, "docs", n)
    if os.path.exists(src):
        shutil.copy2(src, p)
os.makedirs(os.path.join(p, "params"), exist_ok=True)
for src, name in [(os.path.join(B, "params.json"), "B_params.json"),
                  (os.path.join(EV, "A0a", "v2", "params.json"), "A0a_params.json")]:
    if os.path.exists(src):
        shutil.copy2(src, os.path.join(p, "params", name))

# README
readme = """# R45 美术评审材料

- 日期：2026-12-09
- 分支：experiment/r42-art-recovery
- 场景/证据提交：5697c65（R45-A/B）
- 评审材料对应提交：@@COMMIT@@
- 入口：`中文索引.html`

目录：
- 01_整体画风：概念图与 B 场景并排
- 02_光照：day/dusk/night 的 Lit 与 Cyanilux 同机位对照（含近景原图）
- 03_地表材质：现有高清贴图 / 本地烘焙 / A0a 分层，全景与局部
- 04_法线：网格 / 烘焙 / 细节，岩壁近景
- 05_沙滩：当前宽度与收窄对照
- 06_实时表现：zoom.mp4、daycycle.mp4
- 07_外部技术复现：A0a / A0b / A2 / A3 / A5 的渲染拼图与 README；A1/A4 只有调查/源码研究
- 08_A0a应用到B：A0a 分层材质在 B 地形上的全景与局部
- 报告：R45 计划、研究规范、A0a 对应表、B 状态、params

本目录只做评审呈现，不改画风、不进入 C/D/E、不修改主工程。
""".replace("@@COMMIT@@", COMMIT)
open(os.path.join(OUT, "README.md"), "w", encoding="utf-8").write(readme)

# HTML index
def fig(src, cap, orig=None, cls=""):
    a = f'<a href="{orig}">原始图</a>' if orig else ""
    return (f'<figure class="{cls}"><img loading="lazy" src="{src}" alt="{cap}">'
            f'<figcaption>{cap}　{a}</figcaption></figure>')

html = """<!doctype html>
<html lang="zh-CN">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>第十一日 · R45 美术评审</title>
<style>
  :root{--paper:#f4efe4;--paper2:#fbf8f1;--ink:#3a2f26;--muted:#6f6254;--teal:#2f6f66;--line:#d8cfbf;--warn:#9a5a3c;--ok:#3f7a55}
  *{box-sizing:border-box}
  body{margin:0;background:var(--paper);color:var(--ink);font-family:"Microsoft YaHei","PingFang SC","Noto Sans CJK SC",sans-serif;line-height:1.65}
  header{padding:44px 6vw 26px;background:linear-gradient(180deg,#efe7d8,#f4efe4);border-bottom:1px solid var(--line)}
  h1{margin:0 0 6px;font-size:34px;letter-spacing:.04em}
  .sub{color:var(--muted);font-size:15px}
  main{max-width:1280px;margin:0 auto;padding:28px 24px 80px}
  section{margin:38px 0}
  h2{font-size:24px;margin:0 0 6px;padding-bottom:8px;border-bottom:2px solid var(--teal);display:inline-block}
  h3{font-size:19px;margin:22px 0 10px}
  p{margin:8px 0}
  .lede{color:var(--muted);max-width:1000px}
  .howto{display:grid;grid-template-columns:repeat(auto-fit,minmax(300px,1fr));gap:14px;margin-top:14px}
  .card{background:var(--paper2);border:1px solid var(--line);border-radius:10px;padding:16px 18px;box-shadow:0 2px 0 rgba(80,60,40,.05)}
  .card h4{margin:0 0 6px;font-size:16px;color:var(--teal)}
  .card ul{margin:6px 0 0 18px;padding:0}
  .card li{margin:3px 0}
  .grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(280px,1fr));gap:18px;margin-top:16px}
  figure{margin:0;background:var(--paper2);border:1px solid var(--line);border-radius:10px;overflow:hidden}
  figure img{display:block;width:100%;height:auto;background:#e9e2d4}
  figure video{display:block;width:100%;height:auto;background:#e9e2d4}
  figcaption{padding:10px 12px;font-size:13px;color:var(--muted)}
  .meta{font-size:13px;color:var(--muted);margin-top:6px}
  .tag{display:inline-block;font-size:12px;padding:1px 8px;border-radius:999px;border:1px solid var(--line);margin-right:6px;color:var(--muted);background:#fffaf0}
  .tag.ok{color:var(--ok);border-color:#b9d6c2}
  .tag.warn{color:var(--warn);border-color:#e0c3ad}
  table{width:100%;border-collapse:collapse;margin:12px 0;font-size:14px;background:var(--paper2)}
  th,td{border:1px solid var(--line);padding:9px 10px;text-align:left;vertical-align:top}
  th{background:#efe8da;font-weight:600}
  code{background:#efe8da;padding:1px 5px;border-radius:4px;font-size:.92em}
  .compare{display:grid;grid-template-columns:repeat(3,1fr);gap:10px;margin-top:14px}
  .compare figure img{height:340px;object-fit:contain}
  .note{background:#fff7e6;border-left:4px solid #d9a441;padding:12px 16px;border-radius:6px;margin:14px 0;font-size:14px}
  footer{max-width:1280px;margin:0 auto;padding:0 24px 60px;color:var(--muted);font-size:13px}
  @media (max-width:760px){.compare{grid-template-columns:1fr}.compare figure img{height:auto}}
</style>
</head>
<body>
<header>
  <h1>第十一日 · R45 美术评审目录</h1>
  <div class="sub">2026-12-09 · 分支 <code>experiment/r42-art-recovery</code> · 场景/证据提交 <code>5697c65</code> · 材料提交 <code>@@COMMIT@@</code> · B9 暂不通过，等待逐张画面评审</div>
</header>
<main>

<section>
  <h2>先看这里</h2>
  <div class="howto">
    <div class="card">
      <h4>本轮只提供画面</h4>
      <ul>
        <li>R45-0/A/B 已在独立 URP 14 工程完成；主工程未改。</li>
        <li>没有购买笔触插件、没有安装新软件、没有进入 C/D/E。</li>
        <li>所有对照图都是同机位、同场景，只换一个变量。</li>
      </ul>
    </div>
    <div class="card">
      <h4>建议顺序</h4>
      <ul>
        <li>先看 01 整体画风，再看 02 光照三组。</li>
        <li>然后 03 地表材质、04 法线、05 沙滩。</li>
        <li>最后看 06 视频、07 外部技术复现、08 A0a 应用到 B。</li>
      </ul>
    </div>
    <div class="card">
      <h4>怎么打开原始图</h4>
      <ul>
        <li>每张对照图下方都有“原始图”链接，1280×720 原分辨率。</li>
        <li>概念图保留 2738×2370 原图。</li>
        <li>视频是 1280×720 H.264，可直接在页面里播放。</li>
      </ul>
    </div>
  </div>
  <div class="note">B9 暂不通过：本页不做“哪个更好”的结论。地形画风、光照基线、地表方案、沙滩比例都由你看完画面后决定。</div>
</section>

<section>
  <h2>01 整体画风</h2>
  <p class="lede">左侧是概念图；右侧是当前 B 场景（Day · URP Lit）。右侧是程序化地形，不是最终手绘地表；建筑是 R40 相机投影贴图的合并 mesh，树是 Quaternius CC0。</p>
  %(fig_concept)s
</section>

<section>
  <h2>02 光照</h2>
  <p class="lede">同一场景、同一机位，只切换 URP Lit 与 Cyanilux 式自定义光照。自定义版本把明暗压成 band，Lit 保留连续梯度；近景原图在同目录。</p>
  %(fig_light)s
</section>

<section>
  <h2>03 地表材质</h2>
  <p class="lede">三种地表方案：现有高清贴图直接铺地、本地烘焙反照率、A0a 分层材质。现有贴图是全岛剪影 atlas，直接铺地会大面积变黑；这不是画风结论，是素材边界。</p>
  %(fig_surf)s
</section>

<section>
  <h2>04 法线</h2>
  <p class="lede">岩壁近景，三种法线来源。看崖面小起伏、阴影颗粒和贴图拉伸，不看数值。</p>
  %(fig_norm)s
</section>

<section>
  <h2>05 沙滩宽度</h2>
  <p class="lede">只改沙滩坡宽（BeachMaxW 3.8 → 2.2），其他参数不变。看岛的整体轮廓、崖壁占比和沙滩存在感。</p>
  %(fig_beach)s
</section>

<section>
  <h2>06 实时表现</h2>
  <p class="lede">1280×720 H.264。zoom 是从全景推到建筑近景；daycycle 是白天→黄昏→夜晚的连续变化。</p>
  <div class="grid">
    <figure><video controls preload="metadata" poster="06_实时表现/zoom_cover.png" src="06_实时表现/zoom.mp4"></video><figcaption>zoom.mp4 · 60 帧 · 2.5 s</figcaption></figure>
    <figure><video controls preload="metadata" poster="06_实时表现/daycycle_cover.png" src="06_实时表现/daycycle.mp4"></video><figcaption>daycycle.mp4 · 72 帧 · 3 s</figcaption></figure>
  </div>
</section>

<section>
  <h2>07 外部技术复现</h2>
  <p class="lede">A0a 分层材质、A0b 自定义光照、A2 Kuwahara、A3 水面、A5 树木的原始渲染拼图与 README。A1 是插件/开源调查，A4 是 MNPR 源码研究，这两项没有渲染输出。A0a 拼图里的“白边 / RNM”两格是法线调试视图（debug 8），不是最终颜色；分层效果看前三格和整岛。</p>
  %(fig_ext)s
</section>

<section>
  <h2>08 A0a 应用到 B</h2>
  <p class="lede">把 A0a 的分层材质接到 B 的程序化地形上，重新烘焙 UV2/UV3 顶点遮罩。不是 A0a 原始平房视图；看它在大场景里是否还成立。</p>
  %(fig_apply)s
</section>

<section>
  <h2>待你决定</h2>
  <table>
    <tr><th>问题</th><th>看哪张</th></tr>
    <tr><td>地形画风：程序化地形先作为 B 基线，还是先补手绘/水彩地表层？</td><td>01、03、08</td></tr>
    <tr><td>光照基线：URP Lit 还是 Cyanilux 式 band？</td><td>02 三组、06 daycycle</td></tr>
    <tr><td>地表方案：本地烘焙还是 A0a 分层？</td><td>03 全景/局部、08</td></tr>
    <tr><td>沙滩比例：当前宽度还是收窄？</td><td>05</td></tr>
    <tr><td>笔触插件：暂不购买；等 C 阶段再判断是否必要。</td><td>07 A0a/A0b、06 zoom</td></tr>
  </table>
</section>

</main>
<footer>R45 评审材料 · 生成脚本 Tools/build_r45_review.py · 原始证据 ArtSource/R45Evidence · 本页不替代美术判断。</footer>
</body>
</html>
"""

fig_concept = fig("01_整体画风/对照_概念图_vs_B场景.png", "概念图 vs 当前 B 场景（Day · URP Lit）", "01_整体画风/concept_origin.png") + \
              fig("01_整体画风/b_day_lit_full.png", "B 场景全景原始图 · Day · URP Lit", "01_整体画风/b_day_lit_full.png")
fig_light = "".join(fig(f"02_光照/对照_{t}_Lit_vs_Custom.png", f"{labels[t]} · Lit 与 Cyanilux 同机位", f"02_光照/b_{t}_lit_full.png") for t in names)
fig_surf = fig("03_地表材质/对照_全景_三方案.png", "三种地表方案 · 全景") + \
           fig("03_地表材质/对照_局部_三方案.png", "三种地表方案 · 局部") + \
           fig("03_地表材质/b_surf_layered_full.png", "A0a 分层 · 全景原始图", "03_地表材质/b_surf_layered_full.png")
fig_norm = fig("04_法线/对照_三方案_岩壁.png", "三种法线 · 岩壁近景")
fig_beach = fig("05_沙滩/对照_沙滩宽度.png", "当前 vs 收窄沙滩")
fig_ext = fig("07_外部技术复现/A0a_分层材质/A0a_分层材质_拼图.png", "A0a · 分层材质（底色/边缘/苔藓/白边/RNM）") + \
          fig("07_外部技术复现/A0b_自定义光照/A0b_光照对照_拼图.png", "A0b · URP Lit vs Cyanilux") + \
          fig("07_外部技术复现/A2_Kuwahara/A2_Kuwahara_拼图.png", "A2 · Kuwahara（URP 14）") + \
          fig("07_外部技术复现/A3_水面/A3_水面_拼图.png", "A3 · 水面") + \
          fig("07_外部技术复现/A5_树木/A5_树木_拼图.png", "A5 · Quaternius 树")
fig_apply = fig("08_A0a应用到B/对照_分层材质_全景与局部.png", "A0a 分层材质在 B 地形上")

repl = {"%(commit)s": COMMIT, "@@COMMIT@@": COMMIT, "%(fig_concept)s": fig_concept, "%(fig_light)s": fig_light,
        "%(fig_surf)s": fig_surf, "%(fig_norm)s": fig_norm, "%(fig_beach)s": fig_beach,
        "%(fig_ext)s": fig_ext, "%(fig_apply)s": fig_apply}
for k, v in repl.items():
    html = html.replace(k, v)
open(os.path.join(OUT, "中文索引.html"), "w", encoding="utf-8").write(html)
print("review ->", OUT)
