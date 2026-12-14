# -*- coding: utf-8 -*-
"""Assemble R52 review folder on the cloud drive and write the Chinese index.html."""
import json
import os
import shutil
from pathlib import Path

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
SHOTS = ROOT / "_simshots/r52/shots"
LAY = ROOT / "_simshots/r52/layouts"
TOOLS = ROOT / "_simshots/r52/tools"
SRC_REF = Path(r"G:/我的云端硬盘/11days-review/TownWatercolor_20261215")
DEST = SRC_REF / "round52_20261215"

DESC = {
    "res01": ("Resident_01", "红瓦白墙住宅", "奶油灰泥墙、橙陶瓦双坡顶、绿色百叶、花箱、石烟囱、白栅栏与花圃；4×4。"),
    "res02": ("Resident_02", "蓝瓦双层住宅", "两层、蓝石板屋顶（带老虎窗）、绿百叶与花箱、白栅栏；4×4。"),
    "res03": ("Resident_03", "带庭院的小住宅", "赭黄瓦小屋 + 石院墙与木门、院内粉花树、石板路；庭院感偏弱，见待确认。"),
    "res04": ("Resident_04", "带钟楼的公共建筑", "两层大厅 + 方形钟楼（钟面、钟室、铜绿尖顶与红旗）、拱门石阶、花坛；4×4。"),
    "res05": ("Resident_05", "双翼合院", "后翼蓝石板两层 + 前翼陶瓦单层，院内石砌水池与粉花树、木门；4×4。"),
    "res06": ("Resident_06", "带露台的大宅", "铜绿屋顶 + 中央山墙、木阳台、拱门、露台栏杆、小喷泉池与绿篱；4×4。"),
    "com01": ("Commercial_01", "路边摊", "红白/粉白条纹伞棚、木柜台、蔬果木箱与木桶、挂招、铺石小广场；4×4。"),
    "com02": ("Commercial_02", "带露天桌椅的面包店", "橙陶瓦小屋、黄白条纹遮阳棚、橱窗、露台双伞桌椅、A 字牌；4×4。"),
    "com03": ("Commercial_03", "双层咖啡馆", "蓝石板双层、红白条纹长篷、落地橱窗、露台三把条纹伞与桌椅；4×4。"),
    "com04": ("Commercial_04", "条纹遮阳棚鱼店", "蓝石板顶、蓝白条纹遮阳棚、鱼形招牌、冰槽鱼箱、木桶与铺石露台；4×4。"),
    "com05": ("Commercial_05", "圆形窑炉陶罐店", "陶瓦小屋 + 粘土色圆窑（拱形火口、冒烟口、圆顶）、陶罐与花盆陈列；4×4。"),
    "com06": ("Commercial_06", "两层大店", "铜绿山墙大屋顶、宽幅红白条纹遮阳棚 + 大招牌、陈列橱窗、黄白篷货摊与货箱；4×4。"),
    "deco01": ("Decoration_01", "行道树与花坛", "粉色花树 + 圆形花坛 + 白色栅栏环 + 小木凳；2×2。"),
    "deco02": ("Decoration_02", "喷泉广场", "多层石雕喷泉（水柱与喷溅）+ 同心圆浅暖色铺地、四角花坛/树、灯柱与长椅；8×8。"),
    "deco03": ("Decoration_03", "海洋之心·穹顶温室", "铜绿大穹顶与肋线、金顶饰、环形柱廊与拱窗、两翼、玫瑰拱门与花坛；8×8。"),
    "deco04": ("Decoration_04", "瞭望塔", "圆形石塔 + 木挑廊栏杆 + 铜绿锥顶与红旗、拱门、灌木花丛与路牌；4×4。"),
    "farm01": ("FarmLand_01", "风车农田（三段生长）", "小麦田垄、木栅栏、小风车、南瓜与稻草人；三段：可收获/生长中/待种植。"),
}
ORDER = ["res01", "res02", "res03", "res04", "res05", "res06", "com01", "com02", "com03", "com04", "com05", "com06",
         "deco01", "deco02", "deco03", "deco04", "farm01"]

CSS = """
:root{--paper:#fbf7ee;--ink:#2d2a24;--mut:#6d6455;--line:#e4d8c4;--acc:#c8613a;--blue:#1f6f9c;--card:#fffdf8}
*{box-sizing:border-box}
body{margin:0;background:var(--paper);color:var(--ink);font:15px/1.7 "Microsoft YaHei","PingFang SC",sans-serif}
header{padding:28px 4vw 18px;border-bottom:1px solid var(--line);background:linear-gradient(180deg,#fff9ec,#fbf7ee)}
h1{margin:0 0 6px;font-size:26px;letter-spacing:.5px}
.sub{color:var(--mut);font-size:13.5px}
nav{position:sticky;top:0;z-index:5;background:rgba(251,247,238,.94);backdrop-filter:blur(6px);border-bottom:1px solid var(--line);padding:8px 4vw;display:flex;gap:16px;flex-wrap:wrap}
nav a{color:var(--blue);text-decoration:none;font-size:13.5px}
nav a:hover{text-decoration:underline}
main{max-width:1360px;margin:0 auto;padding:10px 4vw 60px}
section{padding:26px 0 8px;border-bottom:1px dashed var(--line)}
h2{font-size:20px;margin:0 0 6px}
h3{font-size:16px;margin:18px 0 6px}
p{margin:6px 0}
.secdesc{color:var(--mut);font-size:13.5px;margin-bottom:10px}
.cards{display:grid;grid-template-columns:repeat(auto-fit,minmax(190px,1fr));gap:10px;margin:12px 0}
.card{background:var(--card);border:1px solid var(--line);border-radius:10px;padding:12px 14px}
.card b{display:block;font-size:20px;color:var(--acc)}
.card span{font-size:12.5px;color:var(--mut)}
.pair{display:grid;grid-template-columns:1fr 1fr;gap:12px}
.pair figure,.tri figure{margin:0}
figure{margin:10px 0}
figure img{width:100%;border-radius:8px;border:1px solid var(--line);display:block;cursor:zoom-in;background:#fff}
figcaption{font-size:12.5px;color:var(--mut);margin-top:4px}
.grid2{display:grid;grid-template-columns:1fr 1fr;gap:12px}
.grid3{display:grid;grid-template-columns:repeat(3,1fr);gap:12px}
.grid4{display:grid;grid-template-columns:repeat(4,1fr);gap:10px}
.bcard{background:var(--card);border:1px solid var(--line);border-radius:10px;padding:10px 12px 4px}
.bcard h4{margin:0 0 2px;font-size:15px}
.bcard .meta{font-size:12px;color:var(--mut);margin-bottom:6px}
.bcard .shots{display:grid;grid-template-columns:1fr 1fr;gap:6px}
.bcard .shots img{width:100%;border-radius:6px;border:1px solid var(--line);cursor:zoom-in}
.thumbs img{width:100%;border-radius:6px;border:1px solid var(--line);cursor:zoom-in}
table{border-collapse:collapse;width:100%;font-size:13px;margin:8px 0}
th,td{border:1px solid var(--line);padding:5px 8px;text-align:left;background:#fff}
th{background:#f5eddc}
code{background:#f3ead9;padding:1px 5px;border-radius:4px;font-size:12.5px}
pre{background:#2f2a24;color:#f4efe4;padding:12px 14px;border-radius:8px;overflow:auto;font-size:12.5px;line-height:1.6}
ul{margin:6px 0;padding-left:22px}
li{margin:3px 0}
.tag{display:inline-block;font-size:11.5px;padding:1px 7px;border-radius:99px;background:#f0e2cd;color:#7a4d2c;margin-right:4px}
.warn{background:#fff4e5;border:1px solid #f0c99b;border-radius:8px;padding:10px 14px}
.ok{background:#eef7ee;border:1px solid #bcd9bc;border-radius:8px;padding:10px 14px}
.footer{padding:18px 4vw 40px;color:var(--mut);font-size:12.5px;text-align:center}
#lightbox{position:fixed;inset:0;background:rgba(20,18,14,.88);display:none;align-items:center;justify-content:center;z-index:50;padding:20px}
#lightbox img{max-width:96vw;max-height:94vh;border-radius:6px}
#lightbox button{position:absolute;top:14px;right:20px;font-size:26px;background:none;border:0;color:#fff;cursor:pointer}
@media(max-width:900px){.pair,.grid2,.grid3,.grid4{grid-template-columns:1fr}}
"""

JS = """
const lb=document.getElementById('lightbox'),li=lb.querySelector('img');
document.querySelectorAll('figure img,.bcard .shots img,.thumbs img').forEach(im=>{
  im.addEventListener('click',()=>{li.src=im.src;lb.style.display='flex';});
});
lb.addEventListener('click',()=>{lb.style.display='none';});
document.addEventListener('keydown',e=>{if(e.key==='Escape')lb.style.display='none';});
"""


def copyf(src, rel):
    src = Path(src)
    if not src.exists():
        print("MISSING", src)
        return False
    dst = DEST / rel
    dst.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(src, dst)
    return True


def fig(rel, cap):
    return f'<figure><img src="{rel}" alt="{cap}" loading="lazy"><figcaption>{cap}</figcaption></figure>'


def main():
    DEST.mkdir(parents=True, exist_ok=True)
    # refs
    copyf(SRC_REF / "01_水彩空岛.png", "refs/01_水彩空岛.png")
    copyf(SRC_REF / "02_繁花小镇.png", "refs/02_繁花小镇.png")
    # island / plans
    copyf(SHOTS / "old_island_1080_far.png", "island/old_island_far.png")
    copyf(SHOTS / "old_island_1080_normal.png", "island/old_island_normal.png")
    for n in ["final_empty_far", "final_empty_normal",
              "final_plan_old", "final_plan_A", "final_plan_A_grid", "final_plan_B25", "final_plan_B50", "final_plan_C"]:
        copyf(SHOTS / f"{n}.png", f"island/{n}.png")
    # buildings
    show = []
    for k in ORDER:
        name, title, desc = DESC[k]
        copyf(SHOTS / f"showcase_{k}.png", f"buildings/showcase_{k}.png")
        copyf(SHOTS / f"showcase_{k}_grid.png", f"buildings/showcase_{k}_grid.png")
    copyf(SHOTS / "showcase_farm_grow.png", "buildings/showcase_farm_grow.png")
    copyf(SHOTS / "showcase_farm_plant.png", "buildings/showcase_farm_plant.png")
    # towns
    for n in ["final_ref_close", "final_ref_close2", "final_ref_normal", "final_ref_normal_grid", "final_ref_wide", "final_ref_far", "final_ref_far_grid",
              "final_initial_normal", "final_initial_far", "final_mid_normal", "final_mid_far",
              "final_dense_normal", "final_dense_wide", "final_dense_far"]:
        copyf(SHOTS / f"{n}.png", f"towns/{n}.png")
    for i in range(1, 21):
        copyf(SHOTS / f"final_random_{i:02d}.png", f"towns/random/final_random_{i:02d}.png")
    # layouts & source info
    for f in sorted(LAY.glob("*.json")):
        copyf(f, f"layouts/{f.name}")
    copyf(LAY / "index.txt", "layouts/index.txt")
    copyf(ROOT / "_simshots/r52/island/island_build_info.json", "layouts/island_build_info.json")
    for f in sorted((ROOT / "_simshots/r52/showcase").glob("*.json")):
        copyf(f, f"layouts/showcase/{f.name}")
    copyf(ROOT / "_simshots/r52/shotlists/final_town_meta.json", "layouts/final_town_meta.json")
    copyf(ROOT / "_simshots/r52/showcase/showcase_index.json", "layouts/showcase_index.json")

    summary = json.loads((LAY / "summary.json").read_text(encoding="utf-8"))

    # html blocks
    cards = f"""
<div class="cards">
  <div class="card"><b>5073</b><span>可建格（运行时实测，方案 A 多边形 + origin (-4.10,-12.422)）</span></div>
  <div class="card"><b>17 类 / 19 张</b><span>建筑、装饰、农田三段新水彩精灵（1200²，PPU100，锚点 600,1150）</span></div>
  <div class="card"><b>16</b><span>暖色水彩石板路 16 向拼接块（566×283）</span></div>
  <div class="card"><b>5476×4740</b><span>水彩空岛底图（PPU200）+ 54.8×47.4 world 绗缝海面背景</span></div>
  <div class="card"><b>25</b><span>合法布局：参考镇、10/26/51/75 栋四档 + 20 个随机布局</span></div>
  <div class="card"><b>1920×1080</b><span>评审截图分辨率；新增 -hideui 隐藏 UI 开关</span></div>
</div>"""

    refs_html = f"""
<div class="pair">
  {fig('refs/01_水彩空岛.png', '参考 01 · 水彩空岛（1347×1167）')}
  {fig('refs/02_繁花小镇.png', '参考 02 · 繁花小镇（1347×1167）')}
</div>
<ul>
  <li><b>01 的用法</b>：经审计确认 01 与旧 <code>island_hand.png</code> 是同一构图的重绘（land mask 相似配准 IoU 0.948，s=0.98545 / θ=-0.531°），因此直接用 01 作为整幅岛屿+近海底图，世界矩形保持 27.38×23.70 world 不变。</li>
  <li><b>02 的用法</b>：只取风格语法与密度（奶油灰泥墙、混色屋顶、条纹遮阳棚、花箱/百叶、喷泉广场、农田风车），不复制其位置/朝向/比例/透视；全部小镇由真实建筑数据在 2:1 网格上搭建。</li>
  <li><b>风格要点</b>：左上暖光、右下冷紫影、水彩纸纹与晕染、细彩线而非黑描边；海水深蓝→青绿分层、白浪花笔触、暖色岩壁、黄绿草地与沙草过渡。</li>
</ul>"""

    island_html = f"""
<div class="pair">
  {fig('island/old_island_far.png', '旧：基线岛屿底图（island_hand + OceanR22，-r52old；建筑/路面已是 R52 新素材，ortho 11.5）')}
  {fig('island/final_empty_far.png', '新：水彩空岛底图 + 绗缝海面（ortho 11.5，1920×1080）')}
</div>
<div class="pair">
  {fig('island/old_island_normal.png', '旧：基线底图 + 旧地面细节层（-r52old，ortho 4.4）')}
  {fig('island/final_empty_normal.png', '新：常规视距（ortho 4.4，无建筑）')}
</div>
<ul>
  <li><b>底图</b>：<code>01_水彩空岛</code> → Real-ESRGAN <code>realesrgan-x4plus-anime</code> ×4（5388×4668）→ 按审计配准矩阵（s=0.98545, θ=-0.531°, t=(75.96,106.04)）Lanczos 贴到 5476×4740 画布，与 60 点草地多边形世界坐标最大误差 5e-5 world。</li>
  <li><b>海面分层</b>：<code>island_r52_mask.png</code>（1369×1185）R=开阔海、G=近岸渐变、B=浪花白笔触、A=陆地。着色器 <code>Round52/IslandSea</code> 只在海面（mask）做缓慢明暗漂移、稀疏闪光、浪花呼吸、近岸水线闪动，不改陆地像素、不做整图扭曲。</li>
  <li><b>远处海面</b>：<code>island_r52_backdrop.png</code>（2738×2370，PPU50 → 54.8×47.4 world）从底图纯海面区域选取 176px 块做最小误差绗缝，放在岛屿层后 −20 层；底图四边 0.035 uv 噪声羽化过渡，远景不再出现方块边界。</li>
  <li><b>替换范围</b>：<code>IslandStyleR52</code> 接管 <code>island_draw_1</code> 精灵与材质；旧 <code>IslandStyleR21</code>（旧海/旧泡沫/旧影）与 <code>IslandScenery/TownProps/StreetLanterns/DoorstepPaths</code> 在 R52 资源存在时自动停用；命令行 <code>-r52old</code> 可随时回退旧观感做对比。</li>
  <li><b>已知</b>：远景海面（绗缝背景）白色浪花笔触密度略高于底图，缩放最远时两者纹理可分辨；近景完全由底图覆盖。海面动画为实时着色器，静帧无法呈现，需运行 <code>freebuild</code> 观察。</li>
</ul>"""

    plan_img = lambda k: f'island/final_plan_{k}.png'
    plans_html = f"""
<p class="secdesc">同一布局（ref_town，51 栋 + 368 路面）叠加不同可建区多边形；面板为运行时实测读数（屏幕左上角）。脚本 <code>R52InspectOverlay</code> 支持自由建造里按 <code>1..5</code> 切换，或启动参数 <code>-r52inspect old|A|B25|B50|C</code>。网格 100×130 / cellSize 0.2 / 旋转 45° 全程未改。</p>
<div class="pair">
  {fig(plan_img('old'), '旧多边形（33 点，106.9 world²）')}
  {fig(plan_img('A'), '方案 A：按 01 草地收敛（60 点，105.8 world²）← 采用')}
</div>
<div class="grid3">
  {fig(plan_img('B25'), '方案 B25：草地 + 崖脚 0.49 world（52 点，130.4 world²）')}
  {fig(plan_img('B50'), '方案 B50：草地 + 崖脚 0.99 world（50 点，143.4 world²）')}
  {fig(plan_img('C'), '方案 C：B25 + 02 新增陆地/码头（92 点，160.5 world²）')}
</div>
<table>
  <tr><th>方案</th><th>面积 world²</th><th>格数（中心在内）</th><th>4×4 栋数 @45% / 60% 覆盖</th><th>本机实测</th><th>代价</th></tr>
  <tr><td>旧多边形</td><td>106.9</td><td>5065</td><td>142 / 189</td><td>旧场景</td><td>基线；有 217 格落在崖脚/沙滩</td></tr>
  <tr><td><b>A（采用）</b></td><td>105.8</td><td>5073（运行时实测）</td><td>143 / 191</td><td>已落地：场景多边形 + origin 微调</td><td>零美术成本，与 01 草地 95%+ 吻合</td></tr>
  <tr><td>B25</td><td>130.4</td><td>5941（审计估算）</td><td>167 / 222</td><td>仅叠图对比</td><td>需把崖脚 25px 重绘成草地</td></tr>
  <tr><td>B50</td><td>143.4</td><td>6668（审计估算）</td><td>187 / 250</td><td>仅叠图对比</td><td>需把崖脚 50px 重绘成草地</td></tr>
  <tr><td>C</td><td>160.5</td><td>6806（审计估算）</td><td>191 / 255</td><td>仅叠图对比</td><td>需重绘海岸/新增陆地与码头</td></tr>
</table>
<ul>
  <li><b>容量对照</b>：40/60/80 栋 4×4 分别占 640/960/1280 格（占方案 A 的 12.6%/18.9%/25.2%），配合 2 格宽路网（参考镇 368 格路面）仍余余地；本轮 dense_80 为 75 栋非道路 + 368 路面。</li>
  <li><b>屏幕度量（1920×1080）</b>：px/world = 1080/(2·ortho)；ortho 4.4 → 122.7 px/world，4×4 足迹菱形 138.9×69.4 px，单栋视觉高约 190–260 px；全岛在 ortho ≥ 11.85 完整入画。</li>
  <li><b>未做</b>：B/C 的崖脚与海岸重绘本轮未执行（需改动底图美术），因此正式场景只用 A；若要更高密度（80 栋住宅+8×8 地标），下一步建议 B25 + 局部重绘崖脚草地。</li>
</ul>"""

    bcards = []
    for k in ORDER:
        name, title, desc = DESC[k]
        if k == "farm01":
            shots = f"""<div class="shots">
              <img src="buildings/showcase_farm01.png" alt="收获">
              <img src="buildings/showcase_farm_grow.png" alt="生长中">
              <img src="buildings/showcase_farm_plant.png" alt="待种植">
              <img src="buildings/showcase_farm01_grid.png" alt="网格"></div>"""
        else:
            shots = f"""<div class="shots">
              <img src="buildings/showcase_{k}.png" alt="{title}">
              <img src="buildings/showcase_{k}_grid.png" alt="{title} 网格叠加"></div>"""
        foot = {"deco01": "2×2", "deco02": "8×8", "deco03": "8×8"}.get(k, "4×4")
        bcards.append(f'<div class="bcard"><h4>{title} <span class="tag">{name}</span></h4><div class="meta">{foot} · 1024 导引 → 1200² 成品</div>{shots}<p style="font-size:12.5px;margin:6px 0 6px">{desc}</p></div>')
    buildings_html = f"""
<p class="secdesc">每张卡片左为正常观感、右为游戏内 F6 网格/足迹/精灵包围盒叠加（同机位同布局，ortho 1.38 ≈ 2× 常规近景）。</p>
<div class="grid2">{''.join(bcards)}</div>
<h3>统一契约与管线</h3>
<ul>
  <li><b>画布契约</b>：沿用 R51 的 1200×1200、PPU100、prefab 根缩放 0.2、pivot (0.5,(h−1150)/h)、锚点 (600,1150)、4×4 足迹菱形宽 565.7 px；8×8 与 2×2 使用同一 k（1 格=120.7×60.3 px）。覆盖原 <code>Assets/Art/TownArt/Sprite_*.png</code>，现有 prefab/BoxCollider/数据引用不动。</li>
  <li><b>导引图</b> <code>Tools/r52/iso_guide.py</code> + <code>guide_r52.py</code>：以 2:1 等距投影画街区/屋顶/门窗/遮阳棚/条纹/栅栏/花坛等体块，输出 color / line / depth 三张 1024 图。</li>
  <li><b>生成</b> <code>Tools/r52/gen_r52.py</code>：ComfyUI + <code>animagine-xl-3.1</code>，IP-Adapter plus（参考 02 局部裁切 512，ease in-out 0.45），ControlNet Union（depth 0.75 + lineart 0.65，end 0.9），以导引 color 做 img2img（denoise 0.85），30 步 euler_ancestral/karras，cfg 6.0，1024²。</li>
  <li><b>抠图与对位</b>：rembg <code>isnet-general-use</code> 去底，不再做自由缩放，固定 1024→1200（×1.1719）；res01/res02 实测 alpha 包围盒与导引轮廓误差 ≤2 px，锚点/足迹精确落位。</li>
  <li><b>接地修正</b>：R52 模式跳过 <code>GroundShadow.Attach</code>（R51 的暗菱形软影/土台/接触环），改由精灵自带的手绘阴影与花圃/栅栏/路面承担接地；网格叠加图可见足迹与精灵底边对齐，无下移黑菱形。</li>
</ul>
<div class="warn"><b>需人工判断</b>：单生成批次每类只用了 1 个种子，风格在“清晰细线水彩（res01/02/04、com02/04、deco01）”与“柔和水粉（res03、com05）”之间略有摆动；res03 庭院墙较弱、com05 左侧有个别紫色笔触、com01 摊档占画布较小。是否接受该画风、哪些需要重抽/重画，请人工评审后指定。</div>"""

    def town_meta(label):
        return ""

    def comp(counts):
        out = []
        for k, v in sorted(counts.items()):
            if k == "Road_01":
                continue
            short = (k.replace("Decoration_", "装饰").replace("Resident_", "宅").replace("Commercial_", "商")
                     .replace("FarmLand_", "农").replace("Road_", "路"))
            out.append("%s×%s" % (short, v))
        return "、".join(out)

    tier_rows = "".join(
        "<tr><td>%s</td><td>%s</td><td>%s</td><td>%.0f%%</td><td>%s</td></tr>" % (
            s["name"], s["nonroad"], s["roads"], s["coverage"] * 100, comp(s["counts"]))
        for s in summary)
    random_thumbs = "".join(f'<figure><img src="towns/random/final_random_{i:02d}.png" alt="random {i}" loading="lazy"><figcaption>random_{i:02d}</figcaption></figure>' for i in range(1, 21))
    towns_html = f"""
<p class="secdesc">全部由 <code>layouts/*.json</code>（版本 1，建筑名/格坐标/状态）经游戏真实 <code>BuildManager.LoadLayoutPreset</code> 载入；无逐截图摆位。参考镇与所有布局均由 <code>Tools/r52/gen_layouts_r52.py</code> 按 2 格模块路网 + 分区权重生成，并逐格校验“可建 + 不重叠”。</p>
<h3>参考镇（ref_town = mature_52：51 栋非道路 + 368 路面，覆盖 44% 可建格）</h3>
<div class="pair">
  {fig('towns/final_ref_close.png', '近景 ortho 3.1（喷泉广场—西侧住宅）')}
  {fig('towns/final_ref_close2.png', '近景 ortho 3.1（商业街一侧）')}
</div>
<div class="pair">
  {fig('towns/final_ref_normal.png', '常规游玩距离 ortho 4.4')}
  {fig('towns/final_ref_normal_grid.png', '常规距离 + F6 网格/足迹/包围盒')}
</div>
<div class="pair">
  {fig('towns/final_ref_wide.png', '广角 ortho 6.9')}
  {fig('towns/final_ref_far.png', '全岛远景 ortho 11.5')}
</div>
<h3>规模梯度：初始 10 栋 → 中期 26 栋 → 成熟 51 栋 → 高密度 75 栋</h3>
<div class="grid3">
  {fig('towns/final_initial_normal.png', 'initial_10 · 常规 ortho 4.4（10 栋：2 宅+蓝瓦+庭院+摊+面包店+农田+喷泉+2 树，120 路面）')}
  {fig('towns/final_initial_far.png', 'initial_10 · 远景 ortho 9.0')}
  {fig('towns/final_mid_normal.png', 'mid_25 · 常规（26 栋，236 路面）')}
  {fig('towns/final_mid_far.png', 'mid_25 · 远景 ortho 9.6')}
  {fig('towns/final_dense_normal.png', 'dense_80 · 常规（75 栋非道路，368 路面，覆盖 51%）')}
  {fig('towns/final_dense_far.png', 'dense_80 · 全岛远景 ortho 11.5')}
</div>
<h3>20 个随机合法布局（全部同一生成器不同种子/街距；覆盖 40%–57% 可建格）</h3>
<div class="grid4 thumbs">{random_thumbs}</div>
<h3>布局统计（<code>layouts/summary.json</code>）</h3>
<table><tr><th>布局</th><th>非道路栋数</th><th>路面块(2×2)</th><th>建筑+路面占可建格</th><th>组成</th></tr>{tier_rows}</table>
<div class="ok"><b>合法性核验</b>：生成器对每个布局断言：每个建筑/路面的所有 2×2 格均在方案 A 可建掩膜内且互不重叠（25/25 通过）；游戏内载入参考镇 419 个对象，Player.log 无错误；方案 A 的运行时格数 5073 与生成器掩膜一致。</div>
"""

    checks_html = f"""
<h3>本轮验证</h3>
<ul>
  <li><b>运行</b>：<code>Builds/Windows_FreeBuild/第十一日.exe -freebuild</code>；全部截图在 <code>-savedir _simshots/r52/setup_iso</code> 隔离存档下运行，真实存档 SHA256 = <code>c15e99d1…8ea841</code> 未变。</li>
  <li><b>截图开关</b>：新增 <code>-hideui</code>（隐藏全部 Canvas）用于无 UI 美术截图；<code>-shotlist</code> 行格式 <code>layout|outPrefix|ortho|camX|camY</code>，同时输出正常与 F6 叠加两张；<code>-screen-width 1920 -screen-height 1080 -screen-fullscreen 0</code> 输出 1080p。</li>
  <li><b>检查场景</b>：<code>-r52inspect A|old|B25|B50|C</code>（或游戏内按 1–5）绘制方案多边形，左上角 OnGUI 实测：多边形点数、运行时格数、网格 100×130/0.2、相机 ortho、px/world、4×4 菱形像素、屏幕与精灵信息。</li>
  <li><b>未改玩法</b>：经济常量、手工管理规则、剧情、塔防、镜头控制、建造菜单均未改；<code>GridSystem</code> 尺寸/格距未变，只换 <code>MyBuildableArea</code> 多边形与 <code>gridOrigin</code> 微调（-4.10,-12.422）。</li>
</ul>
<h3>未覆盖 / 需人工确认</h3>
<div class="warn">
<ul>
  <li><b>美术验收归人工</b>：本页仅呈现实际运行截图与数据；风格是否达到“清新明亮的日系夏日水彩插画”目标、哪些建筑/路面/海面需返工，由人工评审决定。</li>
  <li><b>未做</b>：夜间/黄昏截图（自由建造默认白天，未接入时间参数）；实机操作录像未录入本目录（可用 <code>freebuild/启动自由建造.bat</code> 直接游玩验证 F6 网格、拆建、保存/读取与拖动视角）；帧率/内存未测；B25/B50/C 方案未做崖脚重绘；每类建筑仅 1 个外观变体。</li>
  <li><b>观感风险</b>：绗缝远景海面纹理比底图略密；新精灵整体比旧 R51 精灵略小、重复摆放同款明显；地块草坪透明处直接透出底图草地（未额外铺草坪块）。</li>
  <li><b>可运行包</b>：<code>freebuild/</code> 为最终剪裁版（剔除未跟踪的旧大图后打包），如与本地 <code>Builds/Windows_FreeBuild</code> 大小不同属正常。</li>
</ul>
</div>"""

    run_html = f"""
<h3>运行</h3>
<pre>cd freebuild
启动自由建造.bat            :: 等价于 第十一日.exe -freebuild
:: 可选参数示例
第十一日.exe -freebuild -savedir D:\\tmp\\r52_save
第十一日.exe -freebuild -screen-width 1920 -screen-height 1080 -screen-fullscreen 0
第十一日.exe -freebuild -shotlist shotlists/final_town.txt -hideui -savedir D:\\tmp\\r52_save
第十一日.exe -freebuild -r52inspect B25 -hideui -savedir D:\\tmp\\r52_save
第十一日.exe -freebuild -r52old -hideui -savedir D:\\tmp\\r52_save
:: 游戏内：F6 网格/足迹调试层；1–5 切换检查方案（带 -r52inspect 时）</pre>
<h3>源码与复现</h3>
<ul>
  <li><b>分支/提交</b>：<code>experiment/town-watercolor-r52</code>（基线 c80b8c4，本地提交）。</li>
  <li><b>岛屿</b>：<code>Assets/Resources/IslandR52/{'{'}island_r52_plate,island_r52_backdrop,island_r52_mask{'}'}.png</code>，<code>Assets/Resources/Shaders/R52IslandSea.shader</code>，<code>Assets/Scripts/IslandStyleR52.cs</code>，<code>Assets/Resources/R52/plans.json</code>，<code>Assets/Scripts/R52InspectOverlay.cs</code>。</li>
  <li><b>场景</b>：<code>Assets/Scenes/SampleScene.unity</code>（MyBuildableArea 60 点 + gridOrigin）。</li>
  <li><b>建筑</b>：<code>Assets/Art/TownArt/Sprite_*.png</code>（覆盖 R51 同名文件）；导引与生成工具 <code>Tools/r52/</code>（<code>iso_guide.py / guide_r52_ext.py / guide_r52.py / gen_r52.py / cutout_sprite.py</code>）；原始生成图与抠图预览在 <code>_simshots/r52/gen/</code>（本地工作区）。</li>
  <li><b>道路</b>：<code>Tools/r52/warm_road_tiles.py</code> 对 R51 16 块路砖做暖色水彩色调映射与纸纹，覆盖 <code>Assets/Resources/Ground/Road/road_00..15.png</code>（保持 alpha/拼接）。</li>
  <li><b>布局</b>：<code>Tools/r52/gen_layouts_r52.py</code>、<code>gen_showcase_r52.py</code>、<code>gen_finalshots.py</code>；资料/审计/导引图在 <code>ArtSource/R52/</code>。</li>
  <li><b>复现顺序</b>：<code>python Tools/r52/build_island_r52.py</code>（需先 Real-ESRGAN ×4 出 c01_x4_anime.png）→ <code>python Tools/r52/guide_r52.py</code> → <code>python Tools/r52/gen_r52.py gen</code>（需 ComfyUI + 模型）→ <code>gen_r52.py cut</code> → 覆盖 TownArt → <code>gen_layouts_r52.py</code> → 构建 <code>BuildTool.BuildWindowsFreeBuild</code>。</li>
</ul>"""

    html = f"""<!doctype html>
<html lang="zh-CN"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>R52 水彩海岛与城镇 · 评审</title><style>{CSS}</style></head><body>
<header>
  <h1>《第十一日》R52 水彩海岛与城镇美术重构 · 评审</h1>
  <div class="sub">分支 experiment/town-watercolor-r52（基线 c80b8c4）· 2026-12-15 · 截图均为游戏实机 1920×1080（特别注明除外）</div>
</header>
<nav>
  <a href="#overview">概览</a><a href="#refs">参考目标</a><a href="#island">水彩岛屿</a><a href="#plans">网格与方案</a>
  <a href="#buildings">建筑图鉴</a><a href="#towns">小镇实拍</a><a href="#checks">验证与待确认</a><a href="#run">运行与源码</a>
</nav>
<main>
  <section id="overview"><h2>概览</h2>
    <p class="secdesc">本轮把目标参考 01 落成可运行的 2D 水彩岛屿底图（含局部海面动画），建立“导引图 → 结构约束生成 → 抠图对位”的建筑管线并替换全部 17 类城镇精灵，改造暖色石板路，按 2:1 网格生成 25 个合法布局在游戏内实载验证。美术是否达标由人工评审决定。</p>
    {cards}
  </section>
  <section id="refs"><h2>参考目标</h2><div class="secdesc">两张 1347×1167 参考图；01 作为岛屿/海面目标，02 作为建筑与城镇密度语法目标。</div>{refs_html}</section>
  <section id="island"><h2>水彩岛屿</h2><div class="secdesc">对比旧基线（island_hand + OceanR22）与新水彩空岛底图。</div>{island_html}</section>
  <section id="plans"><h2>网格与可建区方案</h2><div class="secdesc">Phase 1：原岛 / 方案 A / B25 / B50 / C 同一布局实拍对比与运行时测量。</div>{plans_html}</section>
  <section id="buildings"><h2>建筑图鉴（17 类 / 19 张）</h2><div class="secdesc">正常观感 + F6 网格/足迹/包围盒叠加（每栋附 4 格道路展示拼接与接地）。</div>{buildings_html}</section>
  <section id="towns"><h2>小镇实拍</h2><div class="secdesc">参考镇、四档规模与 20 个随机合法布局；全部经真实建造系统布局数据载入。</div>{towns_html}</section>
  <section id="checks"><h2>验证、待确认与限制</h2>{checks_html}</section>
  <section id="run"><h2>运行与源码</h2>{run_html}</section>
</main>
<div class="footer">《第十一日》R52 水彩海岛与城镇 · 实机截图与数据 · 2026-12-15 · 本页仅作评审呈现，不是美术验收结论</div>
<div id="lightbox" aria-hidden="true"><button type="button" aria-label="关闭">×</button><img alt="预览"></div>
<script>{JS}</script>
</body></html>"""
    (DEST / "index.html").write_text(html, encoding="utf-8")
    print("review written:", DEST / "index.html", "size", len(html))


if __name__ == "__main__":
    main()
