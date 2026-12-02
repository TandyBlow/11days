# 主菜单标题（logo）交接

## 当前状态
**竖排版已定型并接进场景**（用户方向：竖着写 第 / 十一 / 日）。

- 资产：`Library/_logo20_asset.png` → `Assets/Sprites/UI/ui_logo_title.png`（340×729）
- 生成脚本：`ArtSource/tools/gen_logo_vertical.py`（底层函数在 `gen_logo18.py`，未归档）
- 字体：站酷庆科黄油体（Google Fonts, OFL）`ArtSource/fonts/ZCOOLQingKeHuangYou.ttf`
- 无标题底图：`Library/_cg_clean.png`（原 `open_cg_2.png` 标题已擦除，备份在 `ArtSource/Backup/`）

## 中间走过的弯路（别再重复）
- 默认毛笔体（马善政）：缩到游戏尺寸笔画糊成硬折线
- 霞鹜文楷：气质对，但太细、没分量
- 每字随机旋转/抖动：“像把字体拆散重排”，不是设计
- 倒影：在天空里不成立，粗字时像浮空的镜子
- 重影/刻痕等细节隐喻：686 宽下读不出来（3px 的东西全糊）
- 横排粗字：像贴纸，与 CG 无关

## 设计意图
- **竖排是核心决定**：像画上的题字，而不是贴在画面上的 logo，天然解决“不融入”
- 三行错落（第 / 十一 / 日）：`十一` 并排时「一」成为一道横画，形成十字结构
- 粗字保证在手机尺寸可辨识（用户反馈“不够粗”）
- 墨色 `(12,45,62)` 深青，对比度 3.94:1

## 尺寸逻辑
`MainMenuDirector.SetupTitleLogo()`：sprite 高>宽 时按 `titleHeightRatio`（0.5）定高，否则按 `titleWidthRatio`（0.33）定宽。竖排不要用宽度定尺寸。

## 设计意图（用户已确认方向）
- 字形：霞鹜文楷（楷书底 + 手写调性），不用马善政那种锋利毛笔——后者缩小后笔画糊成一团、棱角太硬
- 柔化：alpha 先胀 1px 再模糊 1.3px，最后把 alpha 乘 1.6 拉回来 → 有肉但没硬边
- 字面克制：统一基线、统一字重、字距 +14，不用随机错位假装手写感
- 墨色 `(12,45,62)` 深青，对比度 3.94:1（原来 2.63:1 太接近天空蓝，像水印）
- 叙事藏在倒影：倒影比本体散得更快（高斯模糊 3 + 正弦波纹 + 幂次淡出 0.58）
- 倒影最右那个「日」渗一点锈红 `(150,62,46)`，只在贴水线处可见，第二次看才发现
- 一条很淡的水线高光分隔本体与倒影

## 待办（已完成）
1. ✔ `_cg_clean.png` 已覆盖 `Assets/Sprites/open_cg_2.png`
2. ✔ 标题图进 `Assets/Sprites/UI/ui_logo_title.png`（无压缩、alphaIsTransparency）
3. ✔ `MainMenu` 场景 `Canvas/MenuTitle` + `MainMenuDirector.titleLogo`，宽 0.33、上 7.5%、右 5.5%，淡入 1.2s 带 26px 上浮 + 5px 悬浮
4. ✔ Play 实测 Console 无 error/warn

## 可调参数
- `gen_logo_vertical.py`：`vertical()` 的 size/gap/offsets/track
- `MainMenuDirector`：`titleHeightRatio`（竖排主控）、`titleWidthRatio`、`titleFadeSeconds`、`titleRise`、`titleFloatAmplitude`


## 水迹（背景色斑）—— 2026-10 迭代记录
用户要求：不要规则底板；画几摊不规则水潭，从 logo 左到右 金 → 蓝 → 紫 渐变。

失败过的做法（别再试）：
- 尖刺/拖尾的溅点 → 用户评价"像单细胞生物"
- 每摊一个纯色 → 用户指出"根本没做渐变"
- 正片叠底烤进 CG → 金色被蓝天乘成橄榄绿
- 高斯模糊软边 → 像雾，不像水彩

现在的做法（`ArtSource/tools/gen_logo_puddle.py`）：
1. 整层先做一张**连续横向渐变**（金 240,186,92 → 蓝 56,128,172 → 紫 124,84,158，带倾斜和低频噪声），水迹只是从这片渐变里裁形状
2. 形状 = 几陀椭圆取并集 → 小半径模糊 → 用低频噪声把边界推歪 → 硬一点的阈值（水彩边界不是高斯模糊）
3. 湿边：形状内侧宽波段压深 26%，模拟颜料沉积
4. 内部用低频噪声做浓淡，alpha 作用在整层

尺寸：标题图从 445×805 变成 886×814（水迹横向铺开），`titleWidthRatio` 相应改成 0.27。
水迹和标题**烤在同一张 PNG** 里（`ui_logo_title.png`），先前的独立 MenuPuddles 图层已删除。

待调：几摊尺寸现在太接近（缺大小层次）、内部浓淡不够、饱和度偏淡。
