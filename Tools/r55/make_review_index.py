# -*- coding: utf-8 -*-
from pathlib import Path

REV = Path(r"G:/我的云端硬盘/11days-review/TownWatercolor_20261215/R55_广场评审")

html = r'''<!doctype html>
<html lang="zh-CN"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>R55 喷泉与广场评审</title>
<style>
:root{--bg:#f4f1e8;--card:#fffdf7;--ink:#2b2a26;--mut:#6b675c;--line:#ded8c8;--acc:#9a5a2f;--acc2:#3f6b46;}
*{box-sizing:border-box}
body{margin:0;background:var(--bg);color:var(--ink);font-family:"Microsoft YaHei","PingFang SC",system-ui,sans-serif;line-height:1.55}
header{background:#243026;color:#f2efdf;padding:26px 30px 22px}
header h1{margin:0 0 6px;font-size:24px;letter-spacing:.3px}
.sub{margin:0 0 12px;color:#c9d3c2;font-size:13px}
.sub code{color:#ffe39a}
.status{background:#33422f;border-left:4px solid #e2b45a;padding:8px 12px;font-size:14px;border-radius:4px}
main,section{max-width:1380px;margin:0 auto;padding:0 22px}
section{margin:26px auto 0;background:var(--card);border:1px solid var(--line);border-radius:10px;padding:18px 20px 20px}
h2{margin:0 0 10px;font-size:20px;color:var(--acc2);border-bottom:2px solid var(--line);padding-bottom:8px}
h3{margin:18px 0 8px;font-size:16px;color:var(--acc)}
ul{margin:8px 0 0 20px;padding:0}
li{margin:5px 0}
.note{color:var(--mut);font-size:14px;margin:4px 0 12px}
.hero{max-width:1380px;margin:22px auto 0;padding:0 22px;position:relative}
.hero img{display:block;width:100%;border-radius:10px;cursor:zoom-in;box-shadow:0 6px 24px rgba(0,0,0,.18)}
.herocap{background:#243026;color:#f2efdf;font-size:14px;padding:9px 14px;border-radius:0 0 10px 10px;margin-top:-4px}
.grid,.grid2,.grid3{display:grid;gap:14px;margin-top:10px}
.grid{grid-template-columns:repeat(auto-fill,minmax(320px,1fr))}
.grid2{grid-template-columns:repeat(auto-fit,minmax(420px,1fr))}
.grid3{grid-template-columns:repeat(auto-fit,minmax(360px,1fr))}
.videogrid{display:grid;grid-template-columns:repeat(auto-fit,minmax(560px,1fr));gap:16px;margin-top:10px}
figure{margin:0;background:#1c1c1a;border-radius:8px;overflow:hidden;border:1px solid #2c2c28}
figure.wide{margin-top:12px}
figure img{display:block;width:100%;height:auto;cursor:zoom-in;background:#1c1c1a}
figcaption{color:#e8e2cf;background:#2a2a26;font-size:13px;padding:7px 9px}
code{background:#ece6d4;padding:1px 5px;border-radius:4px;font-size:13px}
video{display:block;width:100%;max-height:640px;background:#000;border-radius:8px;margin:0}
.vwrap{background:#1c1c1a;border:1px solid #2c2c28;border-radius:8px;overflow:hidden}
.vwrap .vcap{color:#e8e2cf;background:#2a2a26;padding:7px 10px;font-size:13px}
#lightbox{position:fixed;inset:0;background:rgba(10,10,8,.92);display:none;align-items:center;justify-content:center;z-index:99;cursor:zoom-out;padding:20px}
#lightbox.on{display:flex}
#lightbox img{max-width:96vw;max-height:92vh;box-shadow:0 0 40px #000}
footer{max-width:1380px;margin:22px auto 40px;padding:0 22px;color:var(--mut);font-size:13px}
.badge{display:inline-block;background:#e6efe2;color:#2f5a38;border-radius:4px;padding:1px 6px;font-size:12px;margin-right:6px}
</style></head><body>

<header>
  <h1>R55 · 中心喷泉 / 贝壳圆形铺装 / 花坛・灌木・长椅・街灯 / 三品种树木 / 广场与街区</h1>
  <p class="sub">第十一日 · 2026-12-16 · 分支 <code>experiment/plaza-fountain-r55</code> · 基线 <code>experiment/town-street-r54</code> 提交 <code>50387c7</code> · 本地提交，未推送</p>
  <div class="status"><b>状态：</b>喷泉动态水效、圆形铺装、花坛/灌木/长椅/街灯、三品种树木、7 套合法布局、真实鼠标交互与树木遮挡恢复均已实机验证并交付；<b>美术验收待人工评审</b>。</div>
</header>

<div class="hero"><img src="00_广场主图/广场主图_日.jpg" alt="R55 广场主图" onclick="lb(this.src,this.alt)"><div class="herocap">R55 完整广场主图 · 中心喷泉 8×8 + 贝壳圆形铺装 + 花坛/灌木/长椅/街灯 + R54/R53 住宅商铺；全部经正式网格放置</div></div>

<section id="videos">
  <h2>首先：完整广场与昼夜动态录像</h2>
  <p class="note">同一实机相机、同一布局。昼夜渐变录像从黄金时刻过渡到夜晚，展示喷泉珍珠冷光、街灯逐盏渐亮、暖色光池；近景录像展示喷泉顶部弧线水柱、上碗细水帘、中下碗自然跌水、落水白花、扩散涟漪、水池流动与少量闪光。全部为 Unity 实机 RT / ScreenCapture 直出，未使用双图交替或整体扭曲。</p>
  <div class="videogrid">
    <div class="vwrap"><video controls preload="metadata" poster="01_动态录像/广场昼夜渐变_完整广场_封面.jpg" src="01_动态录像/广场昼夜渐变_完整广场.mp4"></video><div class="vcap">① 完整广场 · 昼夜渐变 26s（黄昏 0.48 → 夜 0.98，同机位）</div></div>
    <div class="vwrap"><video controls preload="metadata" poster="01_动态录像/完整广场街区_游戏视距_封面.jpg" src="01_动态录像/完整广场街区_游戏视距.mp4"></video><div class="vcap">② 完整广场街区 · 正常游玩视距 20s</div></div>
    <div class="vwrap"><video controls preload="metadata" poster="01_动态录像/喷泉近景_动态水效_封面.jpg" src="01_动态录像/喷泉近景_动态水效.mp4"></video><div class="vcap">③ 喷泉近景动态水效 22s（600+ 帧实机水效）</div></div>
    <div class="vwrap"><video controls preload="metadata" poster="01_动态录像/约40栋小镇街区_游戏视距_封面.jpg" src="01_动态录像/约40栋小镇街区_游戏视距.mp4"></video><div class="vcap">④ 约 40 栋成熟小镇 · 正常游玩视距 20s</div></div>
  </div>
  <figure class="wide"><img loading="lazy" src="00_广场主图/同机位_昼_黄昏_夜.jpg" alt="同一相机昼黄昏夜" onclick="lb(this.src,this.alt)"><figcaption>同一相机 · 昼 / 黄昏 / 夜：喷泉珍珠夜光、街灯暖光池、窗户灯光与整体色调</figcaption></figure>
  <div class="grid3">
    <figure><img loading="lazy" src="00_广场主图/广场主图_日.jpg" alt="广场主图 日" onclick="lb(this.src,this.alt)"><figcaption>广场主图 · 日（1920×1080 原始截图另存于 00_广场主图）</figcaption></figure>
    <figure><img loading="lazy" src="00_广场主图/广场主图_黄昏.jpg" alt="广场主图 黄昏" onclick="lb(this.src,this.alt)"><figcaption>广场主图 · 黄昏</figcaption></figure>
    <figure><img loading="lazy" src="00_广场主图/广场主图_夜.jpg" alt="广场主图 夜" onclick="lb(this.src,this.alt)"><figcaption>广场主图 · 夜</figcaption></figure>
  </div>
</section>

<section id="fountain">
  <h2>① 中心喷泉：原画继承 + 实时水效 + 预留控制参数</h2>
  <p class="note">以 02 静水底图为壳体和蓝珍珠结构母版、01/02 对比为水效与纹样参考：保留贝壳三级水盆、海波纹浮雕、水彩笔触与蓝珍珠；继续使用 8×8 占地与 <code>Decoration_02</code> 身份（海洋之心、第十日守卫、存档读取）；网格椭圆投影校正；前后分层、水面、珍珠、水流分层绘制。实时水效全部由水彩风格笔触/半透明粒子纹理与自定义 shader 完成，避免写实粒子、塑料质感、过强泛光与密集闪烁。</p>
  <div class="grid3">
    <figure><img loading="lazy" src="02_喷泉与水流/喷泉近景_日.jpg" alt="喷泉近景 日" onclick="lb(this.src,this.alt)"><figcaption>喷泉近景 · 日：壳体、三级水盆、海波纹与蓝珍珠</figcaption></figure>
    <figure><img loading="lazy" src="02_喷泉与水流/喷泉近景_黄昏.jpg" alt="喷泉近景 黄昏" onclick="lb(this.src,this.alt)"><figcaption>喷泉近景 · 黄昏</figcaption></figure>
    <figure><img loading="lazy" src="02_喷泉与水流/喷泉近景_夜.jpg" alt="喷泉近景 夜" onclick="lb(this.src,this.alt)"><figcaption>喷泉近景 · 夜：蓝珍珠克制冷光映在邻近石面/池水</figcaption></figure>
  </div>
  <figure class="wide"><img loading="lazy" src="02_喷泉与水流/水流开关对照.jpg" alt="水流开关对照" onclick="lb(this.src,this.alt)"><figcaption>预留控制参数对照：<code>flow</code> 1.0 → 0.0（停止水流，珍珠与池面保留）；正式剧情未修改</figcaption></figure>
  <figure class="wide"><img loading="lazy" src="02_喷泉与水流/珍珠控制对照.jpg" alt="珍珠控制对照" onclick="lb(this.src,this.alt)"><figcaption>预留控制参数：<code>pearlColor</code>（默认 / #FFB84D）与 <code>pearlLight</code>（默认 / 0.0），夜间截图</figcaption></figure>
  <figure class="wide"><img loading="lazy" src="02_喷泉与水流/喷泉_停止水流.jpg" alt="喷泉停止水流" onclick="lb(this.src,this.alt)"><figcaption>停止水流（flow=0）整图；对应参数与层级说明见 06_技术对照/技术统计.txt</figcaption></figure>
</section>

<section id="paving">
  <h2>② 贝壳圆形铺装：俯视圆 → 网格椭圆投影</h2>
  <p class="note">将 06 俯视贝壳圆形铺装按真实网格投影像素变换为等距椭圆（2:1），做成独立的地面视觉层：不占用喷泉 8×8 之外的任何网格、不重复占用喷泉用地、不改变道路连通与寻路；边缘做草地自然过渡与接触阴影，圆形外缘尺寸比较 16 / 20 / 24 格后采用 20 格（视觉最均衡）。与 R54 暖色石板路在广场入口自然衔接。</p>
  <figure class="wide"><img loading="lazy" src="03_铺装与道路衔接/铺装尺寸_16_20_24.jpg" alt="铺装尺寸对照" onclick="lb(this.src,this.alt)"><figcaption>铺装外径对照：16 格 / 20 格（默认采用）/ 24 格</figcaption></figure>
  <figure class="wide"><img loading="lazy" src="03_铺装与道路衔接/铺装开关对照.jpg" alt="铺装开关对照" onclick="lb(this.src,this.alt)"><figcaption>同机位有 / 无铺装：铺装关闭后喷泉仍可放置，道路连通不变</figcaption></figure>
  <div class="grid3">
    <figure><img loading="lazy" src="03_铺装与道路衔接/圆形铺装_16格.jpg" alt="铺装 16 格" onclick="lb(this.src,this.alt)"><figcaption>16 格</figcaption></figure>
    <figure><img loading="lazy" src="03_铺装与道路衔接/圆形铺装_20格_默认.jpg" alt="铺装 20 格" onclick="lb(this.src,this.alt)"><figcaption>20 格（默认）</figcaption></figure>
    <figure><img loading="lazy" src="03_铺装与道路衔接/圆形铺装_24格.jpg" alt="铺装 24 格" onclick="lb(this.src,this.alt)"><figcaption>24 格</figcaption></figure>
  </div>
</section>

<section id="assets">
  <h2>③ 花坛 / 灌木 / 长椅 / 街灯</h2>
  <p class="note">全部来自 03/04 原画清理裁切（去背景污染、去色边光晕），透明成品在 07_透明成品。三种花坛均为 2×2、0 金、同一经济函数（未修改任何经济数值）；三种灌木 1×1 自由装饰；长椅 2×1 支持 R 旋转且旋转状态写入存档 rotation；街灯 1×1 分层为灯杆、灯罩自发光（窗格蒙版，保留窗框暗线）、附加上光晕与地面暖光池，黄昏渐亮、每盏相位不同，避免整杆发光、穿墙光和机械同步闪烁。</p>
  <figure class="wide"><img loading="lazy" src="04_资产对照/花坛三种_同经济.jpg" alt="花坛三种" onclick="lb(this.src,this.alt)"><figcaption>花坛 2×2 × 3 外观：雏菊 / 绣球 / 郁金香（同 0 金 / 同功能）</figcaption></figure>
  <div class="grid3">
    <figure><img loading="lazy" src="04_资产对照/灌木_圆叶_1x1.jpg" alt="灌木 圆叶" onclick="lb(this.src,this.alt)"><figcaption>灌木·圆叶 1×1</figcaption></figure>
    <figure><img loading="lazy" src="04_资产对照/灌木_粉花_1x1.jpg" alt="灌木 粉花" onclick="lb(this.src,this.alt)"><figcaption>灌木·粉花 1×1</figcaption></figure>
    <figure><img loading="lazy" src="04_资产对照/灌木_白花_1x1.jpg" alt="灌木 白花" onclick="lb(this.src,this.alt)"><figcaption>灌木·白花 1×1</figcaption></figure>
    <figure><img loading="lazy" src="04_资产对照/长椅_正视_2x1.jpg" alt="长椅 正视" onclick="lb(this.src,this.alt)"><figcaption>长椅 2×1 · 正视（朝向 0）</figcaption></figure>
    <figure><img loading="lazy" src="04_资产对照/长椅_背视_2x1.jpg" alt="长椅 背视" onclick="lb(this.src,this.alt)"><figcaption>长椅 2×1 · 旋转 90° 背视（rot=1 进存档）</figcaption></figure>
    <figure><img loading="lazy" src="04_资产对照/海边木栈道_近景.jpg" alt="海边木栈道" onclick="lb(this.src,this.alt)"><figcaption>海边木栈道 2×2（海岸休憩区）</figcaption></figure>
  </div>
  <figure class="wide"><img loading="lazy" src="04_资产对照/街灯_昼夜对照.jpg" alt="街灯昼夜对照" onclick="lb(this.src,this.alt)"><figcaption>街灯 1×1：日 / 黄昏渐亮 / 夜（灯罩、光晕、地面光池分离）</figcaption></figure>
</section>

<section id="trees">
  <h2>④ 树木：三品种、风摆与局部遮挡淡出</h2>
  <p class="note">从 05 原画提取海岸松与橙子树，与 R54 阔叶树组成 3 品种；普通 R54 行道阔叶树整体缩小约 30%，大阔叶树保留为公园候选。2×2 / 3×3 占地，统一根部锚点、缩放、受光与接触阴影；树冠局部风摆、树干与树根固定。修复 R54「整棵半透明」问题：常态树冠完整，仅当真实鼠标指针需要查看被树冠遮挡的建筑时，对重叠的局部树冠平滑淡出，移开后平滑恢复。</p>
  <figure class="wide"><img loading="lazy" src="04_资产对照/树木三品种_四种占地.jpg" alt="树木三品种" onclick="lb(this.src,this.alt)"><figcaption>阔叶树中 2×2 / 橙子树 2×2 / 海岸松 2×2 / 阔叶树大 3×3</figcaption></figure>
  <figure class="wide"><img loading="lazy" src="06_技术对照/树木遮挡_常态_淡出_恢复.jpg" alt="树木遮挡对照" onclick="lb(this.src,this.alt)"><figcaption>真实鼠标：常态完整 → 指针落在被遮挡住宅上时局部树冠淡出 → 指针移开恢复</figcaption></figure>
  <div class="vwrap" style="max-width:960px;margin:14px auto 0"><video controls preload="metadata" poster="06_真实鼠标交互/关键帧/遮挡01_常态完整.jpg" src="06_真实鼠标交互/R55_树木遮挡恢复.mp4"></video><div class="vcap">真实鼠标遮挡淡出 / 恢复录像（14.6s，重复两组进入/离开）</div></div>
</section>

<section id="layouts">
  <h2>⑤ 场景布局：合法网格放置（无特殊截图坐标）</h2>
  <p class="note">全部通过正式自由建造系统 <code>LoadLayoutPreset</code> 载入并校验；建筑/装饰按真实网格占地合法、无重叠越界，不制作脱离游戏系统的展示场景。布局包括：喷泉广场组合、全组合（喷泉/花坛/长椅/街灯/R54 面包店与住宅）、海岸木栈道与休憩区、小花园、约 20 栋小镇、约 40 栋成熟小镇（喷泉 + 39 栋住宅 = 40 建筑）、全岛视图。格子叠加图可直接查看每个对象的合法占地。</p>
  <div class="grid3">
    <figure><img loading="lazy" src="05_场景布局/海岸木栈道与休憩区_日.jpg" alt="海岸日" onclick="lb(this.src,this.alt)"><figcaption>海岸木栈道与休憩区 · 日（木栈道/长椅/街灯/橙子树/海岸松/花坛）</figcaption></figure>
    <figure><img loading="lazy" src="05_场景布局/海岸木栈道与休憩区_夜.jpg" alt="海岸夜" onclick="lb(this.src,this.alt)"><figcaption>海岸木栈道与休憩区 · 夜（暖光池与珍珠冷光）</figcaption></figure>
    <figure><img loading="lazy" src="05_场景布局/住宅小花园_日.jpg" alt="花园日" onclick="lb(this.src,this.alt)"><figcaption>住宅小花园 · 日</figcaption></figure>
    <figure><img loading="lazy" src="05_场景布局/住宅小花园_夜.jpg" alt="花园夜" onclick="lb(this.src,this.alt)"><figcaption>住宅小花园 · 夜</figcaption></figure>
    <figure><img loading="lazy" src="05_场景布局/约20栋小镇_日.jpg" alt="20栋日" onclick="lb(this.src,this.alt)"><figcaption>约 20 栋小镇 · 日（喷泉 + 20 栋住宅/商铺，不规则路网）</figcaption></figure>
    <figure><img loading="lazy" src="05_场景布局/约20栋小镇_夜.jpg" alt="20栋夜" onclick="lb(this.src,this.alt)"><figcaption>约 20 栋小镇 · 夜</figcaption></figure>
    <figure><img loading="lazy" src="05_场景布局/约40栋成熟小镇_日.jpg" alt="40栋日" onclick="lb(this.src,this.alt)"><figcaption>约 40 栋成熟小镇 · 日（喷泉 + 39 栋，交错街区与步行留白）</figcaption></figure>
    <figure><img loading="lazy" src="05_场景布局/约40栋成熟小镇_夜.jpg" alt="40栋夜" onclick="lb(this.src,this.alt)"><figcaption>约 40 栋成熟小镇 · 夜</figcaption></figure>
    <figure><img loading="lazy" src="05_场景布局/全岛视图_日.jpg" alt="全岛日" onclick="lb(this.src,this.alt)"><figcaption>全岛视图 · 日</figcaption></figure>
    <figure><img loading="lazy" src="05_场景布局/全岛视图_夜.jpg" alt="全岛夜" onclick="lb(this.src,this.alt)"><figcaption>全岛视图 · 夜</figcaption></figure>
  </div>
  <h3>网格合法性与叠加检查</h3>
  <div class="grid3">
    <figure><img loading="lazy" src="05_场景布局/广场_网格叠加.jpg" alt="广场网格" onclick="lb(this.src,this.alt)"><figcaption>广场 · 网格叠加</figcaption></figure>
    <figure><img loading="lazy" src="05_场景布局/海岸_网格叠加.jpg" alt="海岸网格" onclick="lb(this.src,this.alt)"><figcaption>海岸 · 网格叠加</figcaption></figure>
    <figure><img loading="lazy" src="05_场景布局/花园_网格叠加.jpg" alt="花园网格" onclick="lb(this.src,this.alt)"><figcaption>花园 · 网格叠加</figcaption></figure>
    <figure><img loading="lazy" src="05_场景布局/20栋_网格叠加.jpg" alt="20栋网格" onclick="lb(this.src,this.alt)"><figcaption>20 栋 · 网格叠加</figcaption></figure>
    <figure><img loading="lazy" src="05_场景布局/40栋_网格叠加.jpg" alt="40栋网格" onclick="lb(this.src,this.alt)"><figcaption>40 栋 · 网格叠加</figcaption></figure>
  </div>
</section>

<section id="tech">
  <h2>⑥ 技术对照：UI 开关、读取布局修复、真实鼠标交互</h2>
  <p class="note">读取布局后停留在建造模式的 R54 问题已修复：面板关闭导致旧的标签监听丢失，改为在 Awake 持续订阅状态事件，并在读取布局时关闭菜单/退出所有交互模式；读取后右下大按钮回到「建造」并可正常操作。真实鼠标事件通过 Windows <code>mouse_event</code> / <code>SetCursorPos</code> 驱动本地构建（存档隔离），依次完成：装饰图鉴浏览与横滚 → 长椅 2×1 与 R 旋转 → 灌木×2 → 三种花坛（含横滚）→ 街灯 → 三类树（中/大阔叶树、橙子树、海岸松）→ 海边木栈道 → M 拖动雏菊花坛 → 保存布局 → 点选并确认拆除粉花灌木 → 读取布局恢复（13 个 R55 对象完整，粉花灌木恢复，花坛保持移动后位置）→ 退出建造模式。</p>
  <figure class="wide"><img loading="lazy" src="06_技术对照/UI开关_实机对照.jpg" alt="UI 开关对照" onclick="lb(this.src,this.alt)"><figcaption>同一布局同一机位：游戏内 UI 开启 / 关闭（构建 exe 实机截图）</figcaption></figure>
  <div class="videogrid">
    <div class="vwrap"><video controls preload="metadata" poster="06_真实鼠标交互/关键帧/01_装饰图鉴_R55长椅灌木花坛街灯.jpg" src="06_真实鼠标交互/R55_自由建造实操.mp4"></video><div class="vcap">真实鼠标 · 自由建造实操完整录像（约 141s，含真实光标与中文步骤字幕）</div></div>
    <div class="vwrap"><video controls preload="metadata" poster="06_真实鼠标交互/关键帧/遮挡01_常态完整.jpg" src="06_真实鼠标交互/R55_树木遮挡恢复.mp4"></video><div class="vcap">真实鼠标 · 树木遮挡淡出与恢复（约 14.6s）</div></div>
  </div>
  <h3>实机关键帧</h3>
  <div class="grid3">
    <figure><img loading="lazy" src="06_真实鼠标交互/关键帧/01_装饰图鉴_R55长椅灌木花坛街灯.jpg" alt="装饰图鉴" onclick="lb(this.src,this.alt)"><figcaption>① 点击「建造」打开装饰页图鉴（R55 长椅/灌木/花坛/街灯）</figcaption></figure>
    <figure><img loading="lazy" src="06_真实鼠标交互/关键帧/02_长椅绿格预览.jpg" alt="长椅预览" onclick="lb(this.src,this.alt)"><figcaption>② 长椅 2×1 绿格合法预览</figcaption></figure>
    <figure><img loading="lazy" src="06_真实鼠标交互/关键帧/03_长椅按R旋转预览.jpg" alt="长椅旋转预览" onclick="lb(this.src,this.alt)"><figcaption>③ 按 R 旋转 90° 后放置（写入 rotation=1）</figcaption></figure>
    <figure><img loading="lazy" src="06_真实鼠标交互/关键帧/06_横滚图鉴_绣球与郁金香.jpg" alt="横滚图鉴" onclick="lb(this.src,this.alt)"><figcaption>④ 横向滚动图鉴：绣球 / 郁金香 / 街灯 / 阔叶树</figcaption></figure>
    <figure><img loading="lazy" src="06_真实鼠标交互/关键帧/07_街灯预览.jpg" alt="街灯预览" onclick="lb(this.src,this.alt)"><figcaption>⑤ 街灯 1×1 预览</figcaption></figure>
    <figure><img loading="lazy" src="06_真实鼠标交互/关键帧/08_横滚到末尾_三类树.jpg" alt="树木图鉴" onclick="lb(this.src,this.alt)"><figcaption>⑥ 图鉴末尾：三类树卡片</figcaption></figure>
    <figure><img loading="lazy" src="06_真实鼠标交互/关键帧/10_全部R55资产放置完成.jpg" alt="全部放置" onclick="lb(this.src,this.alt)"><figcaption>⑦ 13 个 R55 对象全部合法放置</figcaption></figure>
    <figure><img loading="lazy" src="06_真实鼠标交互/关键帧/12_移动M_拖动花坛.jpg" alt="移动花坛" onclick="lb(this.src,this.alt)"><figcaption>⑧ M 移动模式：拖动雏菊花坛</figcaption></figure>
    <figure><img loading="lazy" src="06_真实鼠标交互/关键帧/15_拆除点选确认.jpg" alt="拆除点选" onclick="lb(this.src,this.alt)"><figcaption>⑨ 拆除：点选确认粉花灌木</figcaption></figure>
    <figure><img loading="lazy" src="06_真实鼠标交互/关键帧/16_拆除生效.jpg" alt="拆除生效" onclick="lb(this.src,this.alt)"><figcaption>⑩ 拆除生效（粒子效果）</figcaption></figure>
    <figure><img loading="lazy" src="06_真实鼠标交互/关键帧/17_读取布局恢复_退出建造模式.jpg" alt="读取布局恢复" onclick="lb(this.src,this.alt)"><figcaption>⑪ 读取布局恢复；右下按钮回到「建造」，不再停留建造模式</figcaption></figure>
    <figure><img loading="lazy" src="06_真实鼠标交互/关键帧/18_交互结束.jpg" alt="交互结束" onclick="lb(this.src,this.alt)"><figcaption>⑫ 交互结束最终状态（13 个 R55 对象）</figcaption></figure>
  </div>
  <p class="note">交互日志节选、隔离存档与 JSON 存档见 <code>06_真实鼠标交互/</code>；布局合法性与统计见 <code>06_技术对照/技术统计.txt</code>。</p>
</section>

<section id="deliver">
  <h2>⑦ 交付文件与构建</h2>
  <ul>
    <li><b>透明成品 PNG：</b><code>07_透明成品/</code>：<code>喷泉/</code>（壳体/前层/水池/珍珠，1200² 精灵契约与分层）、<code>喷泉水效与灯光贴图/</code>（水柱/水帘条带、涟漪、水花、闪光、柔光、灯光光池、灯罩窗格发光等）、<code>建筑与装饰/</code>（长椅/街灯/三花坛/三灌木）、<code>树木/</code>（阔叶树中 4 变体、大 4 变体、橙子树、海岸松）、<code>广场铺装/</code>（16/20/22/24 格椭圆铺装）、<code>道路/road_wood.png</code>。</li>
    <li><b>可编辑源文件：</b><code>08_可编辑源文件/</code>：喷泉分层母版 <code>fountain_*_sr.png</code>、去底母版 <code>fountain_clean_02.png</code>、花坛/灌木裁切母版 <code>garden_cut_*.png</code>、长椅/街灯/树裁切母版、俯视铺装 <code>plaza_topdown_clean.png</code> 与各资产 meta JSON。原画原件按相对路径引用同级 <code>../R55_喷泉与广场原画/</code>，未重复拷贝大图。</li>
    <li><b>复现工具：</b><code>09_复现工具/scripts/</code>（资产构建 <code>build_*.py</code>、布局 <code>gen_layouts.py</code>、道路可见率 <code>road_vis.py</code>、真实鼠标 <code>interact_r55.py</code> / <code>interact_occlusion.py</code> / <code>recorder.py</code> / <code>mouse_lib.py</code> 等）+ <code>layouts/</code> + <code>plans/</code> + <code>复现说明.md</code>。</li>
    <li><b>本地 Windows 构建（未上传）：</b><code>Builds/Windows_R55/启动R55广场.bat</code>（<code>第十一日.exe -freebuild -r55</code>，存档由 <code>SaveIsolationBootstrap</code> 隔离到临时目录；不带 <code>-r55</code> 时不注入 R55 资产、不影响正式存档与玩法）。</li>
    <li><b>共享代码改动：</b><code>BuildMenuUI.cs</code> / <code>BuildManager.cs</code>（读取布局后退出交互模式与按钮同步修复）、<code>BuildingFade.cs</code> / <code>BuildingInstance.cs</code> / <code>BuildingListItemUI.cs</code> / <code>R54TreeVisual.cs</code> / <code>R54RoadStyle.cs</code> / <code>DayCycleVisual.cs</code> / <code>WindowGlowOverlay.cs</code> / <code>SaveIsolationBootstrap.cs</code> / <code>BuildTool.cs</code>；新增 <code>R55*.cs</code>、<code>Assets/Resources/R55/</code>、<code>R55Pearl/WaterPool/WaterStream</code> shaders、图标与 TownIcons。未修改经济数值、经营模拟器、主菜单、序章与正式剧情，未加入经营自动化。</li>
  </ul>
</section>

<section id="open">
  <h2>⑧ 待人工美术验收 / 已知事项</h2>
  <ul>
    <li><b>美术验收：</b>请重点对照 <code>00_广场主图</code>（昼/黄昏/夜）、<code>01_动态录像</code>（水流/昼夜/完整街区）、<code>02_喷泉与水流</code>、<code>04_资产对照</code> 与 <code>05_场景布局</code>，判定水彩气质统一性、水效克制度、夜景灯光与树木/铺装衔接。</li>
    <li><b>喷泉身份：</b>保留 <code>Decoration_02</code>（8×8，unlockDay=99，不进入自由建造图鉴，维持第10日守卫/海洋之心原版规则）；本轮通过合法布局预设与存档读取路径验证其身份、prefab 替换与渲染，未改正式剧情。</li>
    <li><b>已知：</b>装饰卡片末行沿用既有系统规则显示第 10 日塔防角色文本（如「第十日：单体炮塔」），本轮未修改经营/塔防规则与数值。</li>
    <li><b>已知：</b>自由建造中建筑仍可能弹出原有互动气泡/提示；长截图镜头模式已自动隐藏气泡。真实鼠标测试全程使用 <code>-r55</code> 存档隔离，不触碰正式存档。</li>
    <li><b>未做/范围外：</b>Windows 构建仅在本地；云盘不包含构建、缓存、模型权重及重复大图。经营模拟器、交互式沙盒与其他 Agent 的工作未受影响。</li>
  </ul>
</section>

<footer>
  R55 广场评审 · 本地提交见分支 <code>experiment/plaza-fountain-r55</code> · 所有截图/录像为实机直出；如需更高分辨率原始 PNG/JPG 或复现，请使用 <code>09_复现工具</code>。
</footer>

<div id="lightbox" onclick="this.classList.remove('on')"><img id="lbimg" src="" alt=""></div>
<script>
function lb(src, alt){var b=document.getElementById('lightbox');document.getElementById('lbimg').src=src;document.getElementById('lbimg').alt=alt||'';b.classList.add('on');}
document.addEventListener('keydown',function(e){if(e.key==='Escape')document.getElementById('lightbox').classList.remove('on');});
</script>
</body></html>
'''
(REV / "index.html").write_text(html, encoding="utf-8")
print("index written", (REV / "index.html").stat().st_size)
