"""Genera segmentos reales: capturas del launcher, web local y repositorio GitHub."""
import os, shutil, subprocess, sys
from PIL import Image, ImageDraw, ImageFont
import imageio_ffmpeg
from playwright.sync_api import sync_playwright

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ASSETS = os.path.join(ROOT, "assets")
VIDEO = os.path.join(ROOT, "video")
TMP = os.path.join(ROOT, "assets", "tmp")
FFMPEG = imageio_ffmpeg.get_ffmpeg_exe()
EDGE = r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"
CAP = r"C:\Users\EVIL\Documents\xD\captures"
WEB = r"C:\Users\EVIL\Documents\xD\website"

os.makedirs(ASSETS, exist_ok=True)
os.makedirs(VIDEO, exist_ok=True)
os.makedirs(TMP, exist_ok=True)

COPY = {
    "home.png": "launcher_home.png",
    "mods-center.png": "launcher_mods.png",
    "modpacks.png": "launcher_modpacks.png",
    "settings-ultimate.png": "launcher_settings.png",
    os.path.join(CAP, "rebirth", "control-center.png"): "launcher_control.png",
    os.path.join(CAP, "rebirth", "entrega-java.png"): "launcher_java_capture.png",
    os.path.join(CAP, "rebirth", "entrega-movil.png"): "launcher_mobile_capture.png",
    os.path.join(CAP, "rebirth", "entrega-bedrock.png"): "launcher_bedrock_capture.png",
    os.path.join(CAP, "rebirth", "entrega-descargas.png"): "launcher_downloads_capture.png",
}
for src, dst in COPY.items():
    s = src if os.path.isabs(src) else os.path.join(CAP, src)
    if os.path.exists(s):
        shutil.copy2(s, os.path.join(ASSETS, dst))

# Captura real de la vista Java obtenida durante la automatización del launcher
java_live = r"C:\Users\EVIL\AppData\Local\Temp\opencode\java-real2.png"
if os.path.exists(java_live):
    shutil.copy2(java_live, os.path.join(ASSETS, "launcher_java_live.png"))


def ken_burns(src, out, dur, pan=55):
    cmd = [FFMPEG, "-y", "-loop", "1", "-framerate", "30", "-i", src,
           "-t", str(dur),
           "-vf", (f"scale=2200:1238:force_original_aspect_ratio=increase,"
                    f"crop=1920:1080:x='(in_w-out_w)/2+{pan}*sin(t/2.2)':y='(in_h-out_h)/2+{pan//2}*cos(t/2.6)',"
                    f"format=yuv420p"),

           "-c:v", "libx264", "-preset", "veryfast", "-crf", "21", out]
    subprocess.run(cmd, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, check=True)
    print("segmento", os.path.basename(out), os.path.getsize(out), flush=True)


def concat(name, files):
    listfile = os.path.join(TMP, name + ".txt")
    with open(listfile, "w", encoding="utf-8") as f:
        for x in files:
            f.write(f"file '{x.replace(chr(92), '/')}'\n")
    out = os.path.join(VIDEO, name)
    subprocess.run([FFMPEG, "-y", "-f", "concat", "-safe", "0", "-i", listfile,
                    "-c", "copy", out], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, check=True)
    print("concat", name, os.path.getsize(out), flush=True)


def overlay_png(name, lines, color=(200, 255, 77)):
    W, H = 1920, 1080
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    try:
        f1 = ImageFont.truetype(r"C:\Windows\Fonts\segoeuib.ttf", 54)
        f2 = ImageFont.truetype(r"C:\Windows\Fonts\segoeui.ttf", 34)
    except Exception:
        f1 = f2 = ImageFont.load_default()
    y = 790
    d.rectangle([110, y - 26, 1180, y + 28 + len(lines) * 62], fill=(6, 8, 14, 190))
    d.rectangle([110, y - 26, 116, y + 28 + len(lines) * 62], fill=color + (255,))
    for i, (txt, fnt, col) in enumerate(lines):
        d.text((145, y + i * 62), txt, font=fnt, fill=col + (255,))
    p = os.path.join(ASSETS, name)
    img.save(p)
    return p


def record_web():
    webm = os.path.join(TMP, "web.webm")
    out = os.path.join(VIDEO, "05_web.mp4")
    with sync_playwright() as p:
        browser = p.chromium.launch(headless=True, executable_path=EDGE)
        ctx = browser.new_context(viewport={"width": 1920, "height": 1080},
                                  record_video_dir=TMP,
                                  record_video_size={"width": 1920, "height": 1080})
        page = ctx.new_page()
        page.goto("http://127.0.0.1:8765/", wait_until="domcontentloaded")
        page.wait_for_timeout(2200)
        for sel, dy in [("hero", 0), ("features", 700), ("ediciones", 900), ("mobile", 900), ("download", 1400)]:
            page.evaluate(f"window.scrollTo({{top: document.getElementById('{sel}').offsetTop-90, behavior:'instant'}})")
            page.wait_for_timeout(1500)
        page.evaluate("window.scrollTo({top:0, behavior:'instant'})")
        page.wait_for_timeout(1000)
        video = page.video
        ctx.close()
        tmp_path = video.path()
        shutil.move(tmp_path, webm)
        browser.close()
    subprocess.run([FFMPEG, "-y", "-i", webm, "-vf", "fps=30,scale=1920:1080,format=yuv420p",
                    "-c:v", "libx264", "-preset", "veryfast", "-crf", "21", out],
                   stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, check=True)
    print("web grabada", os.path.getsize(out), flush=True)


def add_overlay(src, overlay, out):
    subprocess.run([FFMPEG, "-y", "-i", src, "-i", overlay,
                    "-filter_complex", "[0:v][1:v]overlay=0:0,format=yuv420p",
                    "-c:v", "libx264", "-preset", "veryfast", "-crf", "21", out],
                   stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, check=True)


def record_github():
    webm = os.path.join(TMP, "github.webm")
    raw = os.path.join(TMP, "github_raw.mp4")
    out = os.path.join(VIDEO, "06_github.mp4")
    with sync_playwright() as p:
        browser = p.chromium.launch(headless=True, executable_path=EDGE)
        ctx = browser.new_context(viewport={"width": 1920, "height": 1080},
                                  record_video_dir=TMP,
                                  record_video_size={"width": 1920, "height": 1080})
        page = ctx.new_page()
        page.goto("https://github.com/lferreyra-star/MinecraftLauncher/tree/master", wait_until="domcontentloaded", timeout=60000)
        page.wait_for_timeout(3000)
        page.mouse.move(960, 620)
        page.mouse.wheel(0, 420)
        page.wait_for_timeout(1600)
        page.goto("https://github.com/lferreyra-star/MinecraftLauncher/releases/tag/v1.3.9", wait_until="domcontentloaded", timeout=60000)
        page.wait_for_timeout(3200)
        page.mouse.wheel(0, 260)
        page.wait_for_timeout(1600)
        video = page.video
        ctx.close()
        shutil.move(video.path(), webm)
        browser.close()
    subprocess.run([FFMPEG, "-y", "-i", webm, "-vf", "fps=30,scale=1920:1080,format=yuv420p",
                    "-c:v", "libx264", "-preset", "veryfast", "-crf", "21", raw],
                   stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, check=True)
    ov = overlay_png("github_overlay.png", [
        ("PROYECTO OPEN SOURCE", ImageFont.truetype(r"C:\Windows\Fonts\segoeuib.ttf", 54), (200, 255, 77)),
        ("github.com/lferreyra-star/MinecraftLauncher", ImageFont.truetype(r"C:\Windows\Fonts\segoeui.ttf", 32), (245, 245, 238)),
    ])
    add_overlay(raw, ov, out)
    print("github grabado", os.path.getsize(out), flush=True)


if __name__ == "__main__":
    # segmentos de capturas reales
    for name, src, dur in [
        ("s02a.mp4", "launcher_home.png", 5),
        ("s02b.mp4", "launcher_control.png", 5),
        ("s03a.mp4", "clean_java.png", 4),
        ("s03b.mp4", "clean_mods.png", 4),
        ("s03c.mp4", "clean_bedrock.png", 3),
        ("s03d.mp4", "clean_ajustes.png", 3),
    ]:
        path = os.path.join(ASSETS, src)
        if os.path.exists(path):
            ken_burns(path, os.path.join(TMP, name), dur)
    concat("02_launcher.mp4", [os.path.join(TMP, "s02a.mp4"), os.path.join(TMP, "s02b.mp4")])
    concat("03_features.mp4", [os.path.join(TMP, "s03a.mp4"), os.path.join(TMP, "s03b.mp4"),
                               os.path.join(TMP, "s03c.mp4"), os.path.join(TMP, "s03d.mp4")])
    record_web()
    record_github()
    ov = overlay_png("web_overlay.png", [
        ("VISITA NUESTRA WEB", ImageFont.truetype(r"C:\Windows\Fonts\segoeuib.ttf", 54), (200, 255, 77)),
        ("xdluncher.gt.tc", ImageFont.truetype(r"C:\Windows\Fonts\segoeui.ttf", 36), (245, 245, 238)),
        ("DESCARGA XD LAUNCHER", ImageFont.truetype(r"C:\Windows\Fonts\segoeuib.ttf", 40), (200, 255, 77)),
    ])
    raw = os.path.join(TMP, "web_raw.mp4")
    shutil.move(os.path.join(VIDEO, "05_web.mp4"), raw)
    add_overlay(raw, ov, os.path.join(VIDEO, "05_web.mp4"))
    print("overlays listos", flush=True)
