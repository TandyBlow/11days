import os, cairosvg

OUT_PNG = r"D:/others/TapTapGameJam/11days_2/Assets/Sprites/UI"
OUT_SVG = r"D:/others/TapTapGameJam/11days_2/ArtSource/UI"
os.makedirs(OUT_PNG, exist_ok=True)
os.makedirs(OUT_SVG, exist_ok=True)

CR = "#F7EFDF"; CR_D = "#E4D2B0"; RIM = "#C3A87F"
TEAL = "#2FB3A8"; TEAL_D = "#1E8C84"; GOLD = "#F0C36A"; GOLD_D = "#B4801C"


def emit(name, body, w, h):
    svg = f'<svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="{h}" viewBox="0 0 {w} {h}">{body}</svg>'
    open(os.path.join(OUT_SVG, name + ".svg"), "w", encoding="utf-8").write(svg)
    cairosvg.svg2png(url=os.path.join(OUT_SVG, name + ".svg"),
                     write_to=os.path.join(OUT_PNG, name + ".png"),
                     output_width=w, output_height=h)


# 天数牌：左上角缎带牌（1:1 对应 320x306 的 Rect）
# 右侧那根青色条单独出一张（ui_day_bar），运行时用 Image.Filled 当当天剩余时间的进度条
BADGE_BAR_PATH = ('M232 8 h48 a26 26 0 0 1 26 26 v62 a26 26 0 0 1 -26 26 h-48 z')
BADGE_BAR_INNER = ('M232 8 h40 a20 20 0 0 1 20 20 v74 a20 20 0 0 1 -20 20 h-40')


def day_badge(w=320, h=306):
    b = []
    b.append(f'<rect x="8" y="10" width="286" height="118" rx="26" fill="#000" opacity="0.22"/>')
    b.append(f'<rect x="6" y="6" width="286" height="118" rx="26" fill="{CR}" stroke="{RIM}" stroke-width="5"/>')
    b.append(f'<rect x="14" y="12" width="270" height="34" rx="16" fill="#FFFFFF" opacity="0.35"/>')
    b.append(f'<circle cx="38" cy="34" r="11" fill="{GOLD}" stroke="{GOLD_D}" stroke-width="4"/>')
    b.append(f'<path d="M6 96 h284" stroke="{RIM}" stroke-width="4" opacity="0.55"/>')
    return "".join(b)


# 天数条：卡片分隔线下面那条空白带（x18..284, y102..118）
# 画成白色基底，运行时按时间染成青/琥珥/红
def day_bar(w=268, h=18):
    b = []
    b.append(f'<rect x="1" y="2" width="{w-2}" height="{h-3}" rx="8" fill="#000" opacity="0.18"/>')
    b.append(f'<rect x="1" y="1" width="{w-2}" height="{h-3}" rx="8" fill="#FFFFFF"/>')
    b.append(f'<path d="M9 {h*0.34:.1f} h{w-18}" stroke="#FFFFFF" stroke-width="2.5" opacity="0.9" stroke-linecap="round"/>')
    return "".join(b)


# 底右角扇形按钮（白色基底，运行时染色）
def wedge_button(w=380, h=331):
    b = []
    b.append(f'<path d="M0 {h} A {w} {h} 0 0 1 {w} 0 L {w} {h} Z" fill="#000" opacity="0.20"/>')
    b.append(f'<path d="M0 {h-2} A {w-8} {h-8} 0 0 1 {w-2} 0 L {w} {h} Z" fill="#FFFFFF"/>')
    b.append(f'<path d="M10 {h-16} A {w-28} {h-28} 0 0 1 {w-16} 10" fill="none" stroke="#FFFFFF" stroke-width="9" opacity="0.55"/>')
    b.append(f'<path d="M6 {h} A {w-10} {h-10} 0 0 1 {w-10} 6" fill="none" stroke="#000" stroke-width="10" opacity="0.18"/>')
    b.append(f'<path d="M{w*0.52} {h} A {w*0.52} {h*0.52} 0 0 1 {w} {h*0.52} L {w} {h} Z" fill="#000" opacity="0.10"/>')
    return "".join(b)


# 建造面板（九宫格，边框 48）
def panel(w=900, h=290):
    b = []
    b.append(f'<rect x="8" y="12" width="{w-16}" height="{h-16}" rx="34" fill="#000" opacity="0.20"/>')
    b.append(f'<rect x="6" y="6" width="{w-12}" height="{h-12}" rx="34" fill="{CR}" stroke="{RIM}" stroke-width="6"/>')
    b.append(f'<rect x="24" y="20" width="{w-48}" height="{h-48}" rx="22" fill="#FFFDF6" opacity="0.55"/>')
    b.append(f'<path d="M40 12 h{w-80}" stroke="#FFFFFF" stroke-width="7" opacity="0.45" stroke-linecap="round"/>')
    return "".join(b)


# 页签（150x56，边框 20）
def tab(w=150, h=56):
    b = []
    b.append(f'<rect x="4" y="8" width="{w-8}" height="{h-10}" rx="20" fill="#000" opacity="0.16"/>')
    b.append(f'<rect x="4" y="4" width="{w-8}" height="{h-10}" rx="20" fill="#FFFFFF"/>')
    b.append(f'<rect x="4" y="4" width="{w-8}" height="{h-10}" rx="20" fill="none" stroke="#000" stroke-width="4" opacity="0.18"/>')
    b.append(f'<path d="M20 12 h{w-40}" stroke="#FFFFFF" stroke-width="6" opacity="0.8" stroke-linecap="round"/>')
    return "".join(b)


# 建筑卡（170x190）
def item_card(w=170, h=190):
    b = []
    b.append(f'<rect x="4" y="8" width="{w-8}" height="{h-10}" rx="18" fill="#000" opacity="0.16"/>')
    b.append(f'<rect x="4" y="4" width="{w-8}" height="{h-10}" rx="18" fill="#FFFDF6" stroke="{RIM}" stroke-width="4"/>')
    b.append(f'<path d="M18 12 h{w-36}" stroke="#FFFFFF" stroke-width="6" opacity="0.8" stroke-linecap="round"/>')
    return "".join(b)


# 金币图标
def icon_coin(w=100, h=100):
    b = []
    b.append('<circle cx="50.0" cy="54.0" r="43" fill="#000" opacity="0.20"/>')
    b.append('<circle cx="50.0" cy="50.0" r="43" fill="#C08A22"/>')
    b.append('<circle cx="50.0" cy="50.0" r="38" fill="#F0C36A"/>')
    b.append('<circle cx="50.0" cy="50.0" r="28" fill="none" stroke="#C08A22" stroke-width="5" opacity="0.7"/>')
    b.append('<path d="M50.0 30.0 l6 13 14 2 -10 10 3 14 -13 -7 -13 7 3 -14 -10 -10 14 -2z" fill="#B4761C" opacity="0.55"/>')
    b.append('<path d="M28.0 34.0 a27 27 0 0 1 15 9" fill="none" stroke="#FFF6D2" stroke-width="6" stroke-linecap="round" opacity="0.9"/>')
    return "".join(b)


# 货物图标
def icon_goods(w=100, h=100):
    b = []
    b.append('<defs><clipPath id="c"><rect x="17" y="30" width="66" height="56" rx="8"/></clipPath></defs>')
    b.append('<rect x="17" y="34" width="66" height="56" rx="8" fill="#000" opacity="0.20"/>')
    b.append('<rect x="17" y="30" width="66" height="56" rx="8" fill="#A9713A" stroke="#6B4A2A" stroke-width="5"/>')
    b.append('<g clip-path="url(#c)"><rect x="17" y="40" width="66" height="8" fill="#C0813F"/>')
    b.append('<rect x="17" y="56" width="66" height="8" fill="#C0813F"/>')
    b.append('<rect x="17" y="72" width="66" height="8" fill="#C0813F"/></g>')
    b.append('<rect x="12" y="22" width="76" height="12" rx="5" fill="#C0813F" stroke="#6B4A2A" stroke-width="5"/>')
    b.append('<rect x="42" y="22" width="16" height="12" rx="4" fill="#B9C4CE" stroke="#5C6670" stroke-width="4"/>')
    return "".join(b)


emit("ui_day_badge", day_badge(), 320, 306)
emit("ui_day_bar", day_bar(), 268, 18)
emit("ui_wedge_button", wedge_button(), 380, 331)
emit("ui_panel", panel(), 900, 290)
emit("ui_tab", tab(), 150, 56)
emit("ui_item_card", item_card(), 170, 190)
emit("ui_icon_coin", icon_coin(), 100, 100)
emit("ui_icon_goods", icon_goods(), 100, 100)
print("regenerated")
