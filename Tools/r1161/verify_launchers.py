# -*- coding: utf-8 -*-
"""R11.6: start each launcher bat, verify process command line / isolation dirs, close gracefully, check real save hash."""
import ctypes, ctypes.wintypes as wt, json, os, shutil, subprocess, sys, time
from pathlib import Path

ROOT = Path(r"D:/others/TapTapGameJam/11days_U6_R11")
BUILD = ROOT / "Builds/Windows_Unity6"
OUT = ROOT / "_r1161/launchers"
OUT.mkdir(parents=True, exist_ok=True)
sys.path.insert(0, str(ROOT / "Tools/r57"))
REAL = Path(os.path.expanduser(r"~\AppData\LocalLow\玉振翼工作室\第十一日"))
user32 = ctypes.windll.user32
user32.PostMessageW.argtypes = [wt.HWND, wt.UINT, wt.WPARAM, wt.LPARAM]
user32.GetWindowThreadProcessId.argtypes = [wt.HWND, ctypes.POINTER(wt.DWORD)]


def sha(p):
    import hashlib
    h = hashlib.sha256()
    with open(p, 'rb') as f:
        for b in iter(lambda: f.read(1 << 20), b''):
            h.update(b)
    return h.hexdigest()


def real_hashes():
    return {p.name: (p.stat().st_size, sha(p)) for p in sorted(REAL.glob('*')) if p.is_file()}


def procs():
    r = subprocess.run(['powershell', '-NoProfile', '-Command',
                        "Get-CimInstance Win32_Process -Filter \"Name='第十一日.exe'\" | Select-Object ProcessId,CommandLine | ConvertTo-Json -Compress"],
                       capture_output=True, text=True, encoding='utf-8', errors='replace')
    t = (r.stdout or '').strip()
    if not t:
        return []
    try:
        d = json.loads(t)
        return d if isinstance(d, list) else [d]
    except Exception:
        return []


def close_pid(pid, timeout=8.0):
    found = []

    @ctypes.WINFUNCTYPE(ctypes.c_bool, wt.HWND, wt.LPARAM)
    def cb(hwnd, lp):
        p = wt.DWORD()
        user32.GetWindowThreadProcessId(hwnd, ctypes.byref(p))
        if p.value == pid:
            found.append(hwnd)
        return True

    user32.EnumWindows(cb, 0)
    for h in found:
        user32.PostMessageW(h, 0x0010, 0, 0)
    t0 = time.time()
    while time.time() - t0 < timeout:
        if not any(p.get('ProcessId') == pid for p in procs()):
            return True
        time.sleep(0.3)
    subprocess.run(['taskkill', '/PID', str(pid), '/F'], capture_output=True)
    return False


BATS = [
    ('启动R11.6.1正式游戏.bat', None, None),
    ('试玩R11.6.1全新存档.bat', 'R11.6.1试玩存档\R11.6.1试玩_全新存档', None),
    ('试玩R11.6.1保留进度.bat', 'R11.6.1试玩存档\R11.6.1试玩_保留进度', None),
    ('试玩R11.6.1通关后.bat', 'R11.6.1试玩存档\R11.6.1试玩_通关后', 'ngplus.unlocked'),
    ('试玩R11.6.1高密度城镇.bat', 'R11.6.1试玩存档\R11.6.1试玩_高密度城镇', 'savegame.json'),
    ('试玩R11.6.1新建筑展示.bat', 'R11.6.1试玩存档\R11.6.1试玩_新建筑展示', 'savegame.json'),
    ('建筑占地检查R11.6.1.bat', 'R11.6.1试玩存档\R11.6.1试玩_建筑占地检查', None),
    ('试玩R11.6.1自然经营第3日.bat', 'R11.6.1试玩存档\R11.6.1试玩_自然进度_第3天', 'savegame.json'),
    ('试玩R11.6.1自然经营第6日.bat', 'R11.6.1试玩存档\R11.6.1试玩_自然进度_第6天', 'savegame.json'),
    ('试玩R11.6.1自然经营第9日.bat', 'R11.6.1试玩存档\R11.6.1试玩_自然进度_第9天', 'savegame.json'),
]


def find_hwnd(pid):
    found = []

    @ctypes.WINFUNCTYPE(ctypes.c_bool, wt.HWND, wt.LPARAM)
    def cb(hwnd, lp):
        p = wt.DWORD()
        user32.GetWindowThreadProcessId(hwnd, ctypes.byref(p))
        if p.value == pid:
            r = wt.RECT()
            user32.GetClientRect(hwnd, ctypes.byref(r))
            if r.right - r.left > 200 and r.bottom - r.top > 200:
                found.append(hwnd)
        return True

    user32.EnumWindows(cb, 0)
    return found[0] if found else None


def grab(pid, path):
    hwnd = find_hwnd(pid)
    if not hwnd:
        return False, 'no window'
    try:
        from win_cap import capture_client
        im = capture_client(hwnd)
        if im is None:
            return False, 'PrintWindow failed'
        im.save(path)
        px = im.resize((64, 36)).convert('L')
        vals = list(px.getdata())
        std = (sum((v - sum(vals) / len(vals)) ** 2 for v in vals) / len(vals)) ** 0.5
        return True, 'std=%.1f mean=%.1f' % (std, sum(vals) / len(vals))
    except Exception as e:
        return False, str(e)


def main():
    for p in procs():
        close_pid(p['ProcessId'])
    before = real_hashes()
    rows = []
    for bat, prof, must in BATS:
        pre = {p['ProcessId'] for p in procs()}
        t0 = time.time()
        subprocess.Popen(['cmd', '/c', str(BUILD / bat)], cwd=str(BUILD), stdin=subprocess.DEVNULL,
                         stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        pid = None; cmd = ''
        for _ in range(40):
            time.sleep(0.5)
            for p in procs():
                if p['ProcessId'] not in pre:
                    pid = p['ProcessId']; cmd = p.get('CommandLine') or ''; break
            if pid:
                break
        time.sleep(8.0)
        alive = pid is not None and any(p['ProcessId'] == pid for p in procs())
        shot_path = OUT / (bat[:-4] + '.png')
        shot_ok, shot_info = (grab(pid, str(shot_path)) if alive else (False, 'not alive'))
        save_day = None
        if alive and prof and '自然进度_第' in prof:
            try:
                sp = BUILD / prof / 'savegame.json'
                save_day = json.load(open(sp, encoding='utf-8-sig')).get('day')
            except Exception:
                pass
        closed = close_pid(pid) if pid else False
        time.sleep(0.8)
        prof_dir = BUILD / prof if prof else None
        prof_ok = True if prof_dir is None else prof_dir.exists()
        must_ok = True if (prof_dir is None or must is None) else (prof_dir / must).exists()
        day_ok = True if save_day is None else (save_day == int(prof.split('_第')[1].split('天')[0]))
        ok = alive and prof_ok and must_ok and day_ok and shot_ok and (prof is None or ('-savedir' in cmd and prof in cmd))
        rec = {'bat': bat, 'pid': pid, 'started': pid is not None, 'alive_after_8s': alive, 'closed_gracefully': closed,
               'command_line': cmd, 'profile_dir_ok': prof_ok, 'required_file_ok': must_ok,
               'profile': prof, 'save_day': save_day, 'shot_ok': shot_ok, 'shot_info': shot_info,
               'seconds_to_start': round(time.time() - t0 - 8.0, 1) if pid else None, 'ok': ok}
        rows.append(rec)
        print(json.dumps(rec, ensure_ascii=False), flush=True)
    after = real_hashes()
    res = {'rows': rows, 'real_before': before, 'real_after': after, 'real_unchanged': before == after}
    json.dump(res, open(OUT / 'verify.json', 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    import csv
    with open(OUT / 'launchers.csv', 'w', encoding='utf-8-sig', newline='') as f:
        wr = csv.DictWriter(f, fieldnames=list(rows[0].keys())); wr.writeheader(); wr.writerows(rows)
    print('REAL_UNCHANGED', before == after)


if __name__ == '__main__':
    main()
