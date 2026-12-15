# -*- coding: utf-8 -*-
"""R53 first batch review sync: baseline raw-reference shots to cloud Drive."""
import json, shutil
from pathlib import Path
from PIL import Image

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
BASE = ROOT / "_simshots/r53/baseline"
REF = Path(r"G:/我的云端硬盘/11days-review/TownWatercolor_20261215")
DEST = REF / "R53_庭院住宅_20261215"

SHOTS = [
    ("single_4x4", "单栋 4×4（原图直接缩放，未改结构）", "ortho 2.2"),
    ("single_5x5", "单栋 5×5", "ortho 2.2"),
    ("single_6x6", "单栋 6×6", "ortho 2.2"),
    ("single_7x7", "单栋 7×7", "ortho 2.2"),
    ("single_8x8", "单栋 8×8（接近原图原生像素比例）", "ortho 2.2"),
    ("single_8x8_normal", "单栋 8×8 · 常规游玩视距", "ortho 4.4"),
    ("single_8x8_far", "单栋 8×8 · 全岛远景", "ortho 10.5"),
    ("row5_6x6", "6×6 沿路五栋", "ortho 3.2"),
    ("row5_8x8", "8×8 沿路五栋", "ortho 3.9"),
    ("dense3x3_6x6", "6×6 三乘三密排", "ortho 3.3"),
    ("dense3x3_8x8", "8×8 三乘三密排", "ortho 4.2"),
]

CSS = """
:root{--paper:#fbf7ee;--ink:#2d2a24;--mut:#6d6455;--line:#e4d8c4;--acc:#c8613a;--blue:#1f6f9c;--card:#fffdf8}
*{box-sizing:border-box} body{margin:0;background:var(--paper);color:var(--ink);font:15px/1.7 "Microsoft YaHei","PingFang SC",sans-serif}
header{padding:26px 4vw 16px;border-bottom:1px solid var(--line);background:linear-gradient(180deg,#fff9ec,#fbf7ee)}
h1{margin:0 0 6px;font-size:26px} .sub{color:var(--mut);font-size:13.5px}
nav{position:sticky;top:0;z-index:5;background:rgba(251,247,238,.94);border-bottom:1px solid var(--line);padding:8px 4vw;display:flex;gap:16px;flex-wrap:wrap} nav a{color:var(--blue);text-decoration:none;font-size:13.5px}
main{max-width:1360px;margin:0 auto;padding:10px 4vw 50px} section{padding:24px 0 8px;border-bottom:1px dashed var(--line)}
h2{font-size:20px;margin:0 0 6px} h3{font-size:16px;margin:18px 0 6px} p{margin:6px 0} .secdesc{color:var(--mut);font-size:13.5px;margin-bottom:10px}
.pair{display:grid;grid-template-columns:1fr 1fr;gap:12px} .grid2{display:grid;grid-template-columns:1fr 1fr;gap:12px} .grid3{display:grid;grid-template-columns:repeat(3,1fr);gap:12px}
figure{margin:10px 0} figure img{width:100%;border-radius:8px;border:1px solid var(--line);display:block;cursor:zoom-in;background:#fff} figcaption{font-size:12.5px;color:var(--mut);margin-top:4px}
.warn{background:#fff4e5;border:1px solid #f0c99b;border-radius:8px;padding:10px 14px} .ok{background:#eef7ee;border:1px solid #bcd9bc;border-radius:8px;padding:10px 14px}
code{background:#f3ead9;padding:1px 5px;border-radius:4px;font-size:12.5px} ul{margin:6px 0;padding-left:22px} li{margin:3px 0}
#lightbox{position:fixed;inset:0;background:rgba(20,18,14,.9);display:none;align-items:center;justify-content:center;z-index:50;padding:20px} #lightbox img{max-width:96vw;max-height:94vh;border-radius:6px} #lightbox button{position:absolute;top:12px;right:20px;font-size:28px;background:none;border:0;color:#fff;cursor:pointer}
@media(max-width:900px){.pair,.grid2,.grid3{grid-template-columns:1fr}}
"""
JS = """
const lb=document.getElementById('lightbox'),li=lb.querySelector('img');
document.querySelectorAll('figure img').forEach(im=>im.addEventListener('click',()=>{li.src=im.src;lb.style.display='flex';}));
lb.addEventListener('click',()=>lb.style.display='none'); document.addEventListener('keydown',e=>{if(e.key==='Escape')lb.style.display='none';});
"""

def fig(rel, cap):
    return f'<figure><img src="{rel}" alt="{cap}" loading="lazy"><figcaption>{cap}</figcaption></figure>'

def main():
    DEST.mkdir(parents=True, exist_ok=True)
    (DEST/"refs").mkdir(exist_ok=True); (DEST/"baseline").mkdir(exist_ok=True)
    shutil.copy2(REF/"04_庭院住宅_造型主参考.png", DEST/"refs/04_庭院住宅_造型主参考.png")
    shutil.copy2(REF/"03_庭院住宅_配色与细节.png", DEST/"refs/03_庭院住宅_配色与细节.png")
    for fn in ["single_4x4","single_5x5","single_6x6","single_7x7","single_8x8","single_8x8_normal","single_8x8_far","row5_6x6","row5_8x8","dense3x3_6x6","dense3x3_8x8"]:
        src = BASE/(fn+".png")
        if not src.exists(): continue
        im = Image.open(src).convert("RGB").resize((1280,720), Image.Resampling.LANCZOS)
        im.save(DEST/"baseline"/(fn+".jpg"), quality=90)
    for fn in ["single_8x8_grid","single_6x6_grid","single_4x4_grid","row5_8x8_grid","dense3x3_8x8_grid","single_8x8_grid"]:
        src = BASE/(fn+".png")
        if not src.exists(): continue
        im = Image.open(src).convert("RGB").resize((1280,720), Image.Resampling.LANCZOS)
        im.save(DEST/"baseline"/(fn+".jpg"), quality=90)

    cards = []
    for key, title, view in SHOTS:
        cards.append(f'<div><h3>{title} <span style="color:var(--mut);font-weight:400;font-size:12.5px">· {view}</span></h3>{fig("baseline/"+key+".jpg", title+" · "+view)}</div>')
    grid_imgs = "".join(fig("baseline/"+fn+".jpg", cap) for fn, cap in [
        ("single_4x4_grid","4×4 单栋 · 网格调试叠加"),
        ("single_6x6_grid","6×6 单栋 · 网格调试叠加"),
        ("single_8x8_grid","8×8 单栋 · 网格调试叠加"),
        ("row5_8x8_grid","8×8 沿路五栋 · 网格调试叠加"),
        ("dense3x3_8x8_grid","8×8 三乘三密排 · 网格调试叠加"),
    ])
    html = f"""<!doctype html><html lang="zh-CN"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>R53 庭院住宅 · 第一批实机基线</title><style>{CSS}</style></head><body>
<header><h1>R53 庭院住宅 · 第一批实机基线</h1><div class="sub">2026-12-15 · 04 原图未经结构修改直接进入 R52 自由建造场景 · 1920×1080 相机 RT 截图（评审页为 1280 宽 JPG）</div></header>
<nav><a href="#status">当前状态</a><a href="#refs">参考原图</a><a href="#single">单栋与占地</a><a href="#mix">沿街与密排</a><a href="#grid">网格对照</a></nav>
<main>
<section id="status"><h2>当前状态</h2><div class="ok"><b>已完成：</b>R52 真实场景自由建造接入；04 原图按 4×4 / 5×5 / 6×6 / 7×7 / 8×8 五种占地直接安装；单栋、常规/全岛视距、沿路五栋、3×3 密排、网格叠加均为 Unity 实机截图。</div>
<div class="warn" style="margin-top:10px"><b>基线已确认的问题（后续逐一修正）：</b>
<ul><li><b>围栏/庭院投影偏差：</b>原图围栏边斜率 ±31.8°，Unity 2:1 网格为 ±26.57°，差约 5.2°；直接缩放后围栏左右角相对目标足迹偏上约 33px（8×8）/ 25px（6×6）。</li>
<li><b>半透明彩边：</b>原图 alpha 有约 17 万像素低于 8/255 的背景污染，9–249 区间带红/黄/绿边；在草地底色上形成黑/彩色轮廓。</li>
<li><b>草地衔接与阴影：</b>外缘仍是原图的硬切水彩边，需做清理、羽化与接触影复核，避免菱形色块/悬浮阴影。</li>
<li><b>占地与画质：</b>8×8 接近原图像素密度（缩放 0.968），6×6 需缩放 0.726；最终推荐占地需结合城镇尺度与细节再定。</li></ul></div>
<p class="secdesc">本页为早期基线留档，<b>不构成美术验收</b>。后续将在此目录补充清理版、分区域透视校正版、分层源文件、操作录像和最终对比。</p></section>
<section id="refs"><h2>参考原图</h2><div class="pair">{fig("refs/04_庭院住宅_造型主参考.png","04 造型主参考（原图）")}{fig("refs/03_庭院住宅_配色与细节.png","03 配色与细节（原图）")}</div></section>
<section id="single"><h2>单栋与占地</h2><div class="grid2">{''.join(cards[:7])}</div>
<p class="secdesc">8×8 最接近原图原生像素比例；6×6 在常规城镇尺度下略大于 R52 4×4 住宅视觉宽度，4×4 明显过小且细节损失。</p></section>
<section id="mix"><h2>沿路五栋与 3×3 密排</h2><div class="grid2">{''.join(cards[7:])}
{fig("baseline/row5_6x6.jpg","6×6 沿路五栋")}{fig("baseline/dense3x3_6x6.jpg","6×6 三乘三密排")}</div></section>
<section id="grid"><h2>网格叠加对照</h2><p class="secdesc">绿色线为建筑足迹菱形（2:1，与 Unity 网格一致），白线为每 4 格参考网格，红框为精灵包围盒，白十字为足迹锚点。</p><div class="grid2">{grid_imgs}</div></section>
</main><div id="lightbox"><button>×</button><img alt=""></div><script>{JS}</script></body></html>"""
    (DEST/"index.html").write_text(html, encoding="utf-8")
    print("synced", DEST, "files", sum(1 for _ in DEST.rglob("*") if _.is_file()))
if __name__=="__main__": main()
