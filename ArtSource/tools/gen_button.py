import os, cairosvg
OUT_PNG = r"D:/others/TapTapGameJam/11days_2/Assets/Sprites/UI"
OUT_SVG = r"D:/others/TapTapGameJam/11days_2/ArtSource/UI"
W, H = 420, 110
CR, RIM, GOLD = "#FBF3E2", "#C3A87F", "#F0C36A"

def button():
    b = []
    b.append(f'<rect x="6" y="10" width="{W-12}" height="{H-16}" rx="30" fill="#000" opacity="0.20"/>')
    b.append(f'<rect x="4" y="4" width="{W-12}" height="{H-16}" rx="30" fill="{CR}" stroke="{RIM}" stroke-width="5"/>')
    b.append(f'<path d="M34 18 h{W-72}" stroke="#FFFFFF" stroke-width="8" opacity="0.55" stroke-linecap="round"/>')
    b.append(f'<path d="M34 {H-30} h{W-72}" stroke="{RIM}" stroke-width="4" opacity="0.35" stroke-linecap="round"/>')
    b.append(f'<circle cx="34" cy="{H/2-6}" r="7" fill="{GOLD}" stroke="#B4801C" stroke-width="3"/>')
    b.append(f'<circle cx="{W-40}" cy="{H/2-6}" r="7" fill="{GOLD}" stroke="#B4801C" stroke-width="3"/>')
    return "".join(b)

svg = f'<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}" viewBox="0 0 {W} {H}">{button()}</svg>'
open(os.path.join(OUT_SVG, "ui_button.svg"), "w", encoding="utf-8").write(svg)
cairosvg.svg2png(url=os.path.join(OUT_SVG, "ui_button.svg"), write_to=os.path.join(OUT_PNG, "ui_button.png"), output_width=W, output_height=H)
print("button ok")
