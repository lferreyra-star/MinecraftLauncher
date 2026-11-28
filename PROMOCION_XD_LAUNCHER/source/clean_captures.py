"""Captura el launcher real sin navegador/escritorio: vídeo de navegación y fotogramas limpios."""
import ctypes, os, subprocess, sys, time
from ctypes import wintypes
from PIL import ImageGrab
import imageio_ffmpeg

try:
    ctypes.windll.shcore.SetProcessDpiAwareness(2)
except Exception:
    ctypes.windll.user32.SetProcessDPIAware()

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from winutil import u32, WNDENUMPROC, click_abs, activate

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ASSETS = os.path.join(ROOT, "assets")
VIDEO = os.path.join(ROOT, "video")
TMP = os.path.join(ASSETS, "tmp_clean")
FFMPEG = imageio_ffmpeg.get_ffmpeg_exe()
EXE = r"C:\Users\EVIL\Documents\xD\dist\MinecraftLauncher\MinecraftLauncher.exe"
os.makedirs(TMP, exist_ok=True)

TABS = [
    ("inicio", 146),
    ("java", 197),
    ("mods", 531),
    ("bedrock", 248),
    ("ajustes", 715),
    ("descargas", 582),
]


def find_launcher():
    res = []
    def cb(h, _):
        c = ctypes.create_unicode_buffer(256); u32.GetClassNameW(h, c, 256)
        if c.value.startswith("HwndWrapper[MinecraftLauncher"):
            r = wintypes.RECT(); u32.GetWindowRect(h, ctypes.byref(r))
            if r.right - r.left > 1200:
                res.append((h, (r.left, r.top, r.right, r.bottom)))
        return True
    u32.EnumWindows(WNDENUMPROC(cb), 0)
    return res[0] if res else None


def hide_others(hwnd):
    hidden = []
    def cb(h, _):
        if h == hwnd or not u32.IsWindowVisible(h):
            return True
        cls = ctypes.create_unicode_buffer(256); u32.GetClassNameW(h, cls, 256)
        if cls.value in ("Shell_TrayWnd", "Progman", "WorkerW"):
            u32.ShowWindow(h, 0)
            hidden.append(h)
            return True
        r = wintypes.RECT(); u32.GetWindowRect(h, ctypes.byref(r))
        if r.right - r.left < 60 or r.bottom - r.top < 60:
            return True
        u32.ShowWindow(h, 0)
        hidden.append(h)
        return True
    u32.EnumWindows(WNDENUMPROC(cb), 0)
    return hidden


def main():
    subprocess.Popen([EXE], creationflags=subprocess.DETACHED_PROCESS | subprocess.CREATE_NEW_PROCESS_GROUP, close_fds=True)
    lh = None
    for _ in range(60):
        lh = find_launcher()
        if lh:
            break
        time.sleep(0.5)
    if not lh:
        raise SystemExit("No se encontró la ventana del launcher")
    h, (l, t, r, b) = lh
    print("ventana", lh, flush=True)
    hidden = hide_others(h)
    activate(h)
    u32.ShowCursor(False)
    time.sleep(1.5)

    vw = (r - l) // 2 * 2
    vh = (b - t) // 2 * 2
    out_video = os.path.join(VIDEO, "02_launcher_live.mp4")
    rec = subprocess.Popen(
        [FFMPEG, "-y", "-f", "gdigrab", "-framerate", "24",
         "-offset_x", str(l), "-offset_y", str(t), "-video_size", f"{vw}x{vh}",
         "-i", "desktop", "-t", "57", "-c:v", "libx264", "-preset", "veryfast",
         "-pix_fmt", "yuv420p", out_video],
        stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)

    time.sleep(1)
    click_abs(l + 120, t + 146)
    time.sleep(3)
    for name, y, wait in [(n, y, 8.0) for n, y in TABS]:
        click_abs(l + 120, t + y)
        time.sleep(wait)
        ImageGrab.grab(bbox=(l, t, l + vw, t + vh)).save(os.path.join(ASSETS, f"clean_{name}.png"))
        print("captura", name, flush=True)
    time.sleep(1)
    rec.wait()
    u32.ShowCursor(True)
    for hw in hidden:
        u32.ShowWindow(hw, 5)
    print("vídeo limpio", os.path.getsize(out_video), flush=True)


if __name__ == "__main__":
    main()
