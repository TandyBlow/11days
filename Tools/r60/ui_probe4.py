# -*- coding: utf-8 -*-
import sys, time, shutil, subprocess, ctypes, ctypes.wintypes as wt
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
sys.path.insert(0, str(Path(__file__).resolve().parent))
sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "r57"))
import mouse_r60 as m, win_cap as wc, real_input as ri

OUT = Path(r"D:/others/TapTapGameJam/11days_r60/_simshots/r60/eval/ui_probe4")
OUT.mkdir(parents=True, exist_ok=True)
save = OUT / "save"
shutil.rmtree(save, ignore_errors=True); save.mkdir(parents=True)
m.close_r60()
cmd = [m.exe_path(), "-freebuild", "-r60", "-savedir", str(save), "-screen-width", "1536", "-screen-height", "864", "-screen-fullscreen", "0", "-logFile", str(OUT / "player.log")]
proc = subprocess.Popen(cmd, cwd=str(m.BUILD))
hwnd = None; t0 = time.time()
while time.time() - t0 < 45:
    wins = m.find_windows()
    if wins:
        hwnd = wins[0][0]
        if m.client_size(hwnd) == (1536, 864): break
    time.sleep(0.3)
time.sleep(11)
u = m.user32; k = m.k32
fg = u.GetForegroundWindow()
if fg != hwnd:
    fg_tid = u.GetWindowThreadProcessId(fg, ctypes.byref(wt.DWORD()))
    cur_tid = k.GetCurrentThreadId()
    u.AttachThreadInput(cur_tid, fg_tid, True)
    u.ShowWindow(hwnd, 9); u.BringWindowToTop(hwnd); u.SetForegroundWindow(hwnd); u.SetFocus(hwnd)
    u.AttachThreadInput(cur_tid, fg_tid, False)
    time.sleep(0.6)
d = ri.RealDriver(hwnd); d.ensure_fg()
names=[]
def snap(name):
    im = wc.capture_window_rect(hwnd)
    if im is not None:
        im.save(OUT / (name + ".jpg"), quality=88); names.append(name)
d.click(1192, 820); time.sleep(1.2)
d.click(543, 519); time.sleep(1.0); snap("c00")
for i in range(1, 11):
    d.drag(1100, 600, 380, 600, dur=0.7); time.sleep(0.6); snap(f"c{i:02d}")
d.click(638, 519); time.sleep(0.9); snap("d00")
for i in range(1, 11):
    d.drag(1100, 600, 380, 600, dur=0.7); time.sleep(0.6); snap(f"d{i:02d}")
m.close_r60(); time.sleep(1)
# contact sheet
font = ImageFont.truetype("C:/Windows/Fonts/msyhbd.ttc", 20)
cols=4; tw,th=768,432
rows=(len(names)+cols-1)//cols
sheet=Image.new("RGB",(cols*tw, rows*th),(0,0,0))
dr=ImageDraw.Draw(sheet)
for i,n in enumerate(names):
    im=Image.open(OUT/(n+".jpg")).convert("RGB").resize((tw,th))
    x=(i%cols)*tw; y=(i//cols)*th
    sheet.paste(im,(x,y)); dr.rectangle([x,y,x+70,y+26],fill=(0,0,0)); dr.text((x+4,y+2),n,font=font,fill=(255,255,0))
sheet.save(OUT/"sheet.jpg",quality=85)
print("frames",len(names))
