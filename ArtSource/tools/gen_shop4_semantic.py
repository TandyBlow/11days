"""生成 Shop_4 的分层语义 SVG（屋顶/底座/木架/货物/鱼/篮子）。
结构：左侧大开山墙 + 桁架，右侧茅草斜面，檐下前梁挂鱼，前柜台。
这是可编辑的矢量底稿，不是像素级复刻。"""
from pathlib import Path

W, H = 561, 521
out = Path(__file__).resolve().parents[2] / "ArtSource" / "Buildings" / "Shop_4_semantic.svg"

fish_blue = '''
  <g id="fish-blue">
    <path d="M0,-19 C7,-15 9,-4 6,8 L3,18 L0,12 L-3,18 L-6,8 C-9,-4 -7,-15 0,-19 Z"
          fill="#7fa9c9" stroke="#2e4a5e" stroke-width="1.1"/>
    <path d="M-5,-8 C-2,-4 2,-4 5,-8 L4,-3 C1,0 -1,0 -4,-3 Z" fill="#d9e6ee" opacity=".8"/>
    <circle cx="0" cy="-11" r="1.6" fill="#1e2a33"/>
    <path d="M0,-6 L0,9" stroke="#4f7d9e" stroke-width="1" opacity=".5"/>
  </g>'''
fish_silver = '''
  <g id="fish-silver">
    <path d="M0,-19 C7,-15 9,-4 6,8 L3,18 L0,12 L-3,18 L-6,8 C-9,-4 -7,-15 0,-19 Z"
          fill="#b9cfda" stroke="#3f5a69" stroke-width="1.1"/>
    <path d="M-5,-8 C-2,-4 2,-4 5,-8 L4,-3 C1,0 -1,0 -4,-3 Z" fill="#eef5f8" opacity=".9"/>
    <circle cx="0" cy="-11" r="1.6" fill="#1e2a33"/>
    <path d="M0,-6 L0,9" stroke="#7f9aa9" stroke-width="1" opacity=".5"/>
  </g>'''
basket = '''
  <g id="basket-shape">
    <ellipse cx="0" cy="0" rx="34" ry="28" fill="#a97443" stroke="#4e2d14" stroke-width="2"/>
    <ellipse cx="0" cy="-7" rx="30" ry="18" fill="#7c4c26" stroke="#4e2d14" stroke-width="1.4"/>
    <path d="M-30,-6 Q0,8 30,-6" fill="none" stroke="#5e3517" stroke-width="2" opacity=".7"/>
    <path d="M-26,2 Q0,16 26,2" fill="none" stroke="#5e3517" stroke-width="1.6" opacity=".6"/>
    <path d="M-20,-12 L-18,18 M-7,-16 L-6,23 M7,-16 L6,23 M20,-12 L18,18"
          stroke="#5e3517" stroke-width="1.4" opacity=".55"/>
  </g>'''

s = []
s.append(f'<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}" viewBox="0 0 {W} {H}">')
s.append('''<defs>
  <linearGradient id="thatch" x1="0" y1="0" x2="0" y2="1">
    <stop offset="0" stop-color="#f2cf86"/><stop offset=".55" stop-color="#d9a24c"/><stop offset="1" stop-color="#b47a2f"/>
  </linearGradient>
  <linearGradient id="thatchLeft" x1="0" y1="0" x2="1" y2="1">
    <stop offset="0" stop-color="#c78f3f"/><stop offset="1" stop-color="#9a6427"/>
  </linearGradient>
  <linearGradient id="wood" x1="0" y1="0" x2="0" y2="1">
    <stop offset="0" stop-color="#8d5a2c"/><stop offset="1" stop-color="#4a2d17"/>
  </linearGradient>
  <linearGradient id="rim" x1="0" y1="0" x2="0" y2="1">
    <stop offset="0" stop-color="#6f3f1c"/><stop offset="1" stop-color="#38200e"/>
  </linearGradient>
  <linearGradient id="post" x1="0" y1="0" x2="1" y2="0">
    <stop offset="0" stop-color="#4e2a12"/><stop offset=".5" stop-color="#8a5528"/><stop offset="1" stop-color="#4e2a12"/>
  </linearGradient>
  <style>
    .floor { fill: url(#wood); }
    .rim { fill: url(#rim); }
    .post { fill: url(#post); }
    .beam { fill: #6b3d1c; }
    .beam-light { fill: #9a6430; }
    .roof-fill { fill: url(#thatch); }
    .roof-left { fill: url(#thatchLeft); }
    .thatch-line { stroke: #a66e2a; stroke-width: 2; fill: none; opacity: .45; }
    .thatch-fringe { stroke: #b47a2f; stroke-width: 2.2; fill: none; opacity: .7; }
    .wood-line { stroke: #3d2310; stroke-width: 1.2; fill: none; opacity: .55; }
  </style>
  <clipPath id="roofClip">
    <polygon points="350,-5 560,170 556,205 400,270 300,290 250,315"/>
    <path clip-rule="evenodd" d="M350,-5 L35,155 L35,195 L250,315 Z M35,195 L250,180 L250,315 Z"/>
  </clipPath>
''')
s.append(fish_blue)
s.append(fish_silver)
s.append(basket)
s.append('</defs>')

# ---------------- base ----------------
s.append('''<g id="base">
  <polygon class="floor" points="0,390 268,505 550,360 280,245"/>
  <polygon class="rim" points="0,390 268,505 268,531 0,416"/>
  <polygon class="rim" points="268,505 550,360 550,386 268,531"/>
  <g class="wood-line">
    <path d="M40,378 L300,478"/><path d="M90,363 L350,463"/><path d="M140,348 L400,448"/>
    <path d="M190,333 L450,433"/><path d="M240,318 L500,418"/>
    <path d="M20,398 L260,495"/><path d="M320,490 L540,375"/>
  </g>
</g>''')

# ---------------- frame ----------------
s.append('''<g id="frame">
  <!-- 大开山墙的内部暗面 -->
  <polygon id="gable-opening" points="35,195 250,180 250,315" fill="#1b1008" opacity=".94"/>
  <polygon id="interior" points="35,195 250,315 500,200 500,265 250,375 35,255" fill="#24150c" opacity=".55"/>
  <g id="posts">
    <polygon class="post" points="31,195 46,199 46,340 31,336"/>
    <polygon class="post" points="243,178 258,182 258,322 243,318"/>
    <polygon class="post" points="489,156 504,160 504,348 489,344"/>
    <polygon class="post" points="355,252 370,256 370,412 355,408"/>
    <polygon class="post" points="173,220 186,224 186,330 173,326"/>
  </g>
  <g id="beams">
    <polygon class="beam" points="38,195 350,-2 350,10 42,207"/>
    <polygon class="beam" points="38,195 250,315 244,321 34,201"/>
    <polygon class="beam" points="250,180 350,-2 350,8 254,190"/>
    <polygon class="beam" points="40,258 250,184 252,194 44,268"/>
    <polygon class="beam" points="40,238 500,198 502,208 42,248"/>
    <polygon class="beam" points="246,258 500,205 502,214 248,268"/>
    <polygon class="beam-light" points="44,240 500,201 501,204 45,243"/>
    <polygon class="beam" points="255,318 490,164 497,170 262,324"/>
    <polygon class="beam" points="360,256 490,170 496,176 366,262"/>
  </g>
  <g class="wood-line">
    <path d="M50,205 L345,4"/><path d="M50,243 L500,204"/><path d="M50,215 L248,182"/>
    <path d="M255,185 L488,163"/><path d="M45,262 L248,188"/>
  </g>
</g>''')

# ---------------- baskets ----------------
s.append('''<g id="baskets">
  <use href="#basket-shape" transform="translate(32,386) scale(1.12)"/>
  <use href="#basket-shape" transform="translate(488,390) scale(1.15)"/>
  <use href="#basket-shape" transform="translate(375,464) scale(1.08)"/>
  <use href="#basket-shape" transform="translate(315,468) scale(.85)"/>
  <g transform="translate(226,460) scale(1.08)">
    <polygon points="-22,-8 22,4 22,40 -22,28" fill="#9a6430" stroke="#3d2310" stroke-width="1.6"/>
    <polygon points="-22,-8 0,-16 22,4 0,14" fill="#b98240" stroke="#3d2310" stroke-width="1.6"/>
    <path d="M-18,10 L18,22 M-18,22 L18,34" stroke="#5a3217" stroke-width="1.4"/>
  </g>
</g>''')

# ---------------- goods ----------------
s.append('''<g id="goods" transform="translate(0,12)">
  <g id="counter">
    <polygon points="55,368 310,442 335,427 80,353" fill="#b07b45" stroke="#3d2310" stroke-width="1.8"/>
    <polygon points="55,368 310,442 310,470 55,398" fill="#7a4a24" stroke="#3d2310" stroke-width="1.8"/>
    <polygon points="310,442 335,427 335,455 310,470" fill="#5a3217" stroke="#3d2310" stroke-width="1.8"/>
    <path d="M72,365 L318,436 M62,382 L308,454" class="wood-line"/>
  </g>
  <g id="wares">
    <ellipse cx="118" cy="396" rx="20" ry="11" fill="#c94f3d" stroke="#4e1d15" stroke-width="1.5"/>
    <path d="M100,392 L92,386 M100,399 L90,403 M136,392 L144,386 M136,399 L146,403" stroke="#c94f3d" stroke-width="3"/>
    <ellipse cx="180" cy="408" rx="22" ry="9" fill="#d9a23c" stroke="#5a3a11" stroke-width="1.4"/>
    <ellipse cx="180" cy="404" rx="18" ry="6" fill="#e8c26a"/>
    <circle cx="150" cy="402" r="6" fill="#6fa84a"/><circle cx="160" cy="406" r="5" fill="#8fc25a"/>
    <circle cx="138" cy="408" r="5" fill="#d9a23c"/>
    <path d="M220,404 q22,-12 44,0 q-22,12 -44,0" fill="#e3a0a0" stroke="#6b3a3a" stroke-width="1.2"/>
    <ellipse cx="288" cy="406" rx="18" ry="12" fill="#b06a3a" stroke="#4e2d14" stroke-width="1.4"/>
    <ellipse cx="288" cy="401" rx="14" ry="5" fill="#d9a05a"/>
    <ellipse cx="88" cy="386" rx="12" ry="9" fill="#8a5528" stroke="#3d2310" stroke-width="1.3"/>
  </g>
</g>''')

# ---------------- roof ----------------
s.append('''<g id="roof">
  <polygon class="roof-fill" points="350,-5 560,170 556,205 400,270 300,290 250,315"/>
  <path class="roof-left" fill-rule="evenodd" d="M350,-5 L35,155 L35,195 L250,315 Z M35,195 L250,180 L250,315 Z"/>
  <g clip-path="url(#roofClip)">
    <g class="thatch-line">
      <path d="M55,160 Q190,105 335,35"/><path d="M70,178 Q215,125 360,55"/>
      <path d="M88,196 Q240,145 395,82"/><path d="M110,215 Q265,170 430,112"/>
      <path d="M135,236 Q295,196 460,145"/><path d="M165,260 Q325,225 490,180"/>
      <path d="M200,286 Q350,255 515,215"/><path d="M240,308 Q360,285 545,240"/>
    </g>
    <g class="thatch-fringe">
      <path d="M38,196 l4,15 M53,201 l3,16 M68,206 l4,15 M83,211 l3,16 M98,216 l4,15 M113,221 l3,16 M128,226 l4,15 M143,231 l3,16 M158,236 l4,15 M173,241 l3,16 M188,246 l4,15 M203,251 l3,16 M218,256 l4,15 M233,261 l3,16 M248,266 l4,14"/>
      <path d="M255,312 l4,15 M270,310 l4,14 M285,303 l4,14 M300,296 l4,13 M315,288 l4,13 M330,280 l4,13 M345,273 l4,12 M360,267 l4,12 M375,261 l4,12 M390,255 l4,11 M405,249 l4,11 M420,243 l4,11 M435,237 l4,10 M450,231 l4,10 M465,225 l4,10 M480,219 l4,9 M495,213 l4,9 M510,207 l4,8 M525,201 l4,8"/>
    </g>
  </g>
  <polygon class="beam" points="350,-5 250,315 244,321 344,1"/>
  <path d="M350,-5 L250,315" stroke="#d9a24c" stroke-width="2" fill="none" opacity=".5"/>
</g>''')

# ---------------- front beam + fish (in front of roof) ----------------
s.append('''<g id="front-fish-beam">
  <polygon class="beam" points="40,252 500,232 501,243 41,263"/>
  <polygon class="beam-light" points="44,254 500,234 500,237 44,257"/>
</g>''')
s.append('<g id="fish">')
for i, x in enumerate([52, 80, 108, 136, 164, 192, 220]):
    y = 300 + (i % 2) * 3
    ref = '#fish-blue' if i % 2 == 0 else '#fish-silver'
    s.append(f'<use href="{ref}" transform="translate({x},{y}) rotate({-4 + i*1.2}) scale(1.6)"/>')
for i, x in enumerate([300, 330, 360, 390, 420, 450, 480]):
    y = 298 + (i % 2) * 3
    ref = '#fish-blue' if i % 2 == 0 else '#fish-silver'
    s.append(f'<use href="{ref}" transform="translate({x},{y}) rotate({3 - i*0.8}) scale(1.6)"/>')
for i, (x, y) in enumerate([(488, 344), (500, 352), (476, 354), (512, 356)]):
    ref = '#fish-blue' if i % 2 == 0 else '#fish-silver'
    s.append(f'<use href="{ref}" transform="translate({x},{y}) rotate(100) scale(.42)"/>')
s.append('</g>')
s.append('</svg>')

out.write_text('\n'.join(s), encoding='utf-8')
print(out, out.stat().st_size, 'bytes')
