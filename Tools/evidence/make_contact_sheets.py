from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(r"D:\others\TapTapGameJam\11days_2\_simshots\r30_accept")
SRC = ROOT / "items"
CELL = (480, 270)
PAD = 12
CAP = 22

SHEETS = {
    "contact_01_endings.png": ["26a_ending_aftermath_1080", "26b_bad_ending_1080", "26c_true_ending_1080",
                               "27a_stats_1080", "27b_stats_bad_1080", "27c_stats_1080"],
    "contact_02_battle.png": ["24a_battle_wave3_1080", "24b_battle_late_1080", "24c_heart_battle_wave2_1080",
                              "24d_final_wave_1080", "24e_s2_final_wave_1080", "24f_s2_ruins_1080",
                              "25a_heart_built_1080"],
    "contact_03_town.png": ["02_day4_town_1080", "03_day5_town_1080", "04_day9_town_1080", "04b_day9_heart_town_1080",
                            "04c_day9_s2_town_1080", "05_dense_town_1080", "06_island_wide_1080", "07_town_close_1080"],
    "contact_04_ui.png": ["01_opening_menu_1080", "01b_menu_ngplus_1080", "09_buildmenu_720", "10_buildmenu_1080",
                          "11a_tab_residential_1080", "11c_tab_commercial_1080", "11e_tab_road_1080",
                          "13c_upgrade_tooltip_1080", "13d_upgraded_house_1080", "14_valid_preview_1080",
                          "16c_food_shortage_1080"],
}


def make_sheet(name, names):
    items = [n for n in names if (SRC / (n + ".png")).exists()]
    cols = 2 if len(items) <= 4 else 3
    rows = (len(items) + cols - 1) // cols
    w = cols * CELL[0] + (cols + 1) * PAD
    h = rows * (CELL[1] + CAP) + (rows + 1) * PAD
    sheet = Image.new("RGB", (w, h), (24, 22, 20))
    draw = ImageDraw.Draw(sheet)
    for i, n in enumerate(items):
        im = Image.open(SRC / (n + ".png")).convert("RGB")
        im.thumbnail(CELL)
        x = PAD + (i % cols) * (CELL[0] + PAD)
        y = PAD + (i // cols) * (CELL[1] + CAP + PAD)
        sheet.paste(im, (x, y))
        draw.text((x + 2, y + CELL[1] + 4), n, fill=(230, 220, 200))
    out = ROOT / name
    sheet.save(out, "PNG")
    print(f"{name}: {len(items)} shots {w}x{h}")


for name, names in SHEETS.items():
    make_sheet(name, names)
