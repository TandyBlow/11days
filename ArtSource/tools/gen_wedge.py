import os, cairosvg
OUT_PNG = r"D:/others/TapTapGameJam/11days_2/Assets/Sprites/UI"
OUT_SVG = r"D:/others/TapTapGameJam/11days_2/ArtSource/UI"
W, H = 380, 331
R = 288
CX, CY = W, H
X0, Y0 = CX - R, CY - R

def wedge(body, shade, rim, light, gid):
    arc = f"M {X0} {CY} A {R} {R} 0 0 1 {CX} {Y0}"
    shape = f"{arc} L {CX} {CY} Z"
    b = [f'<defs><linearGradient id="{gid}" x1="0" y1="0" x2="0.4" y2="1">'
         f'<stop offset="0" stop-color="{light}" stop-opacity="0.30"/>'
         f'<stop offset="0.55" stop-color="{body}"/>'
         f'<stop offset="1" stop-color="{shade}" stop-opacity="0.94"/></linearGradient></defs>']
    b.append(f'<path d="{shape}" fill="#000" opacity="0.22" transform="translate(4,8)"/>')
    b.append(f'<path d="{shape}" fill="{body}"/>')
    b.append(f'<path d="{shape}" fill="url(#{gid})"/>')
    r2 = R * 0.46
    b.append(f'<path d="M {CX-r2} {CY} A {r2} {r2} 0 0 1 {CX} {CY-r2}" fill="none" stroke="{shade}" stroke-width="4" opacity="0.25"/>')
    b.append(f'<path d="M {CX-r2} {CY} A {r2} {r2} 0 0 1 {CX} {CY-r2}" fill="none" stroke="{rim}" stroke-width="3" opacity="0.45"/>')
    b.append(f'<path d="{shape}" fill="none" stroke="{rim}" stroke-width="9" stroke-linejoin="round"/>')
    return "".join(b)

def emit(name, body):
    svg = f'<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}" viewBox="0 0 {W} {H}">{body}</svg>'
    open(os.path.join(OUT_SVG, name + ".svg"), "w", encoding="utf-8").write(svg)
    cairosvg.svg2png(url=os.path.join(OUT_SVG, name + ".svg"), write_to=os.path.join(OUT_PNG, name + ".png"), output_width=W, output_height=H)

emit("ui_wedge_build", wedge("#2FB3A8", "#12706B", "#F6EBD2", "#A8EBE2", "gb"))
emit("ui_wedge_demolish", wedge("#BE4A3E", "#7E221A", "#F6EBD2", "#F0A092", "gd"))
print("ok")
