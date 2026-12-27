# -*- coding: utf-8 -*-
"""Curate R12.1.3 portfolio stills from staged evidence (no debug UI)."""
import shutil
from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
NAME = (ROOT / "_r1213/delivery_final/_current.txt").read_text(encoding="utf-8-sig").strip()
D = ROOT / "_r1213/delivery_final" / NAME
P = D / "19_第十日作品集精选"


def load(rel):
    return Image.open(D / rel).convert("RGB")


def grid(paths, labels, cols, cell_w, out, q=88):
    ims = []
    for p in paths:
        im = load(p)
        h = round(im.size[1] * cell_w / im.size[0])
        ims.append(im.resize((cell_w, h), Image.LANCZOS))
    ch = ims[0].size[1]
    rows = (len(ims) + cols - 1) // cols
    sheet = Image.new("RGB", (cols * cell_w, rows * (ch + 26)), (244, 240, 228))
    dr = ImageDraw.Draw(sheet)
    for i, (im, lb) in enumerate(zip(ims, labels)):
        x, y = (i % cols) * cell_w, (i // cols) * (ch + 26)
        sheet.paste(im, (x, y))
        dr.text((x + 6, y + ch + 4), lb, fill=(40, 30, 20))
    sheet.save(out, quality=q)


def main():
    P.mkdir(parents=True, exist_ok=True)
    copy_map = {
        "16_高密度战斗视觉/dense_webp/town_wide_normal.webp": "01_城镇远景_正常_实机.webp",
        "16_高密度战斗视觉/dense_webp/town_wide_houses_open.webp": "02_城镇远景_八种住宅开门_实机.webp",
        "16_高密度战斗视觉/dense_webp/pair_r59_color_terrace_SE_SW.webp": "03_彩陶露台_SE_SW_实机.webp",
        "16_高密度战斗视觉/dense_webp/pair_r59_flower_vine_cabin_SE_SW.webp": "04_花藤小屋_SE_SW_实机.webp",
        "16_高密度战斗视觉/dense_webp/pair_r59_white_stone_cottage_SE_SW.webp": "05_白石小屋_SE_SW_实机.webp",
        "15_陶艺店倒塌连续性/pottery_keyframes_0001_0174.jpg": "09_陶艺店倒塌关键帧_离线逐帧.jpg",
    }
    for src, dst in copy_map.items():
        shutil.copy2(D / src, P / dst)
    grid(["13_受损与废墟实机对照/runtime_webp/R02_bakery_SE_normal.webp",
          "13_受损与废墟实机对照/runtime_webp/R02_bakery_SE_damaged.webp",
          "13_受损与废墟实机对照/runtime_webp/R02_bakery_SE_critical.webp",
          "13_受损与废墟实机对照/runtime_webp/R03_bakery_SE_ruin.webp"],
         ["正常", "受损", "重创", "废墟"], 4, 480, P / "06_面包店_正常到废墟_实机.jpg")
    grid(["14_住宅开门与出生/runtime_webp/base_r53_warp04_SE_d0_00_open.webp",
          "14_住宅开门与出生/runtime_webp/base_r53_warp04_SE_d0_01_first.webp",
          "14_住宅开门与出生/runtime_webp/base_r53_warp04_SE_d0_02_leaving.webp",
          "14_住宅开门与出生/runtime_webp/base_r53_warp04_SE_d0_03_road.webp",
          "14_住宅开门与出生/runtime_webp/base_r53_warp04_SE_d0_04_empty.webp"],
         ["开门", "首帧", "离开门口", "进入道路", "屋空"], 5, 384, P / "07_院落住宅warp04_开门五阶段_实机.jpg")
    grid(["14_住宅开门与出生/runtime_webp/r59_color_terrace_SE_d0_01_first.webp",
          "14_住宅开门与出生/runtime_webp/r59_color_terrace_SE_d1_01_first.webp",
          "14_住宅开门与出生/runtime_webp/r59_color_terrace_SE_d2_01_first.webp"],
         ["三扇门-门0首帧", "三扇门-门1首帧", "三扇门-门2首帧"], 3, 640, P / "08_彩陶露台三扇门_首帧实机.jpg")
    (P / "README.md").write_text("""# 第十日作品集精选（R12.1.3）

本目录图片均为 Release 构建真实渲染，无调试文字/FPS/按钮/鼠标轨迹；来源与采集方式：
- 01–05：`-r7Town test_r1213_town` 清洁视角（`R1213CleanView` 关闭 HUD/调试/导演相机）ScreenCapture 实机截图，1600×900；01 为正常经营远景，02 为全部住宅开门状态，03–05 为同建筑 SE/SW 并排。属于“实机渲染静帧”，非连续录像。
- 06：`r1213_shots` 单栋状态切换实机截图（正常/受损/重创/废墟），清洁 UI；非战斗过程截取。
- 07–08：`r1213_houses` 事件驱动验证中门状态切换时的实机静帧（真实 R7BattleWorld/R73HouseLayer/居民位置；onset/spawn 事件由场景驱动投递，不是自然完整战斗录像）。
- 09：`-r1212capture` 离线固定步进 1/30s 捕获的陶艺店 33 帧关键帧拼图（0001/0011/…/0174），非实时录像；原始静帧与 MP4 见 `../15_陶艺店倒塌连续性/`。
- 未制作“自然第九日→第十日连续录像”“逐屋连续开门录像”“多建筑同倒连续录像”的干净版本；已有原始离线/事件证据见 14–16 节，未用拼图冒充录像。
""", encoding="utf-8")
    print("portfolio written")


if __name__ == "__main__":
    main()
