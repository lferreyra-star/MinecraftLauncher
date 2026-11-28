"""Genera secuencias originales de logo y CGI voxel para el tráiler."""
import math, os, random
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter
import imageio_ffmpeg

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
FRAMES = os.path.join(ROOT, "frames")
VIDEO = os.path.join(ROOT, "video")
FFMPEG = imageio_ffmpeg.get_ffmpeg_exe()
FPS = 24
GREEN = (200, 255, 77)
DARK = (10, 9, 18)
CYAN = (67, 230, 255)
VIOLET = (167, 123, 255)

FONT_BOLD = r"C:\Windows\Fonts\segoeuib.ttf"
FONT_REG = r"C:\Windows\Fonts\segoeui.ttf"


def font(size, bold=True):
    try:
        return ImageFont.truetype(FONT_BOLD if bold else FONT_REG, size)
    except Exception:
        return ImageFont.load_default()


def glow_layer(img, draw_fn, blur=18, alpha=140):
    layer = Image.new("RGBA", img.size, (0, 0, 0, 0))
    draw_fn(ImageDraw.Draw(layer))
    layer = layer.filter(ImageFilter.GaussianBlur(blur))
    a = layer.getchannel("A").point(lambda p: int(p * alpha / 255))
    layer.putalpha(a)
    img.alpha_composite(layer)


def draw_sigil(draw, cx, cy, s, color, width=10):
    alpha = color[3] if len(color) > 3 else 255
    f = font(int(s * 2.1), True)
    bx = draw.textbbox((0, 0), "X", font=f)
    bd = draw.textbbox((0, 0), "D", font=f)
    gap = int(s * 0.06)
    tw = (bx[2] - bx[0]) + gap + (bd[2] - bd[0])
    x0 = cx - tw / 2 - bx[0]
    y0 = cy - (bx[3] - bx[1]) / 2 - bx[1]
    draw.text((x0, y0), "X", font=f, fill=GREEN + (alpha,))
    draw.text((x0 + (bx[2] - bx[0]) + gap - bd[0], y0), "D", font=f, fill=VIOLET + (alpha,))
    yy = cy + s * 1.05
    draw.line([cx - s * 1.1, yy, cx + s * 1.1, yy], fill=CYAN + (int(alpha * 0.8),),
              width=max(2, width // 4))


def intro_frames():
    rng = random.Random(3)
    parts = [(rng.random(), rng.random(), rng.uniform(-0.6, 0.6), rng.uniform(-0.6, 0.6),
              rng.uniform(1, 3)) for _ in range(150)]
    W, H = 1920, 1080
    for i in range(FPS * 10):
        t = i / FPS
        img = Image.new("RGBA", (W, H), (0, 0, 0, 255))
        cx, cy = W // 2, H // 2 - 30
        # resplandor ambiental
        glow = np.zeros((H, W), dtype=np.float32)
        yy, xx = np.mgrid[0:H:8, 0:W:8]
        d = np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2)
        glow = np.exp(-d / 420) * min(1, t / 3)
        gimg = Image.fromarray((glow * 70).astype(np.uint8), "L").resize((W, H))
        img.paste(Image.new("RGBA", (W, H), GREEN + (0,)), (0, 0), gimg)
        # partículas convergiendo
        pd = ImageDraw.Draw(img)
        for px, py, vx, vy, r in parts:
            q = max(0, 1 - t / 6)
            x = cx + (px - 0.5) * W * q + vx * t * 60
            y = cy + (py - 0.5) * H * q + vy * t * 60
            a = int(90 + 120 * math.sin(t * 3 + px * 9) ** 2)
            pd.rectangle([x, y, x + r, y + r], fill=GREEN + (a,))
        # logo
        if t > 2.2:
            p = min(1, (t - 2.2) / 1.6)
            e = 1 - (1 - p) ** 3
            s = int(30 + 150 * e)
            def layer_fn(d):
                draw_sigil(d, cx, cy, s, GREEN + (255,), 12)
            glow_layer(img, layer_fn, blur=26, alpha=int(150 * e))
            d2 = ImageDraw.Draw(img)
            draw_sigil(d2, cx, cy, s, GREEN + (255,))
            # líneas de energía
            for k in range(8):
                ang = k * math.pi / 4 + t * 0.5
                r0 = s * 1.35
                r1 = r0 + 40 + 30 * math.sin(t * 4 + k)
                x0, y0 = cx + math.cos(ang) * r0, cy + math.sin(ang) * r0
                x1, y1 = cx + math.cos(ang) * r1, cy + math.sin(ang) * r1
                d2.line([x0, y0, x1, y1], fill=CYAN + (int(160 * e),), width=3)
        if t > 4.8:
            a = min(1, (t - 4.8) / 1.0)
            d3 = ImageDraw.Draw(img)
            f1 = font(52)
            f2 = font(52)
            for txt, yy, fnt in [("EL UNIVERSO DE MINECRAFT", cy + 205, f1),
                                 ("ESTÁ A PUNTO DE CAMBIAR", cy + 268, f2)]:
                bb = d3.textbbox((0, 0), txt, font=fnt)
                tw = bb[2] - bb[0]
                d3.text((cx - tw / 2, yy), txt, font=fnt, fill=(245, 245, 238, int(255 * a)))
        if t > 9.0:
            f = (t - 9.0) / 1.0
            img = Image.blend(img, Image.new("RGBA", (W, H), DARK + (255,)), f)
        img.convert("RGB").save(os.path.join(FRAMES, f"intro_{i:04d}.png"))
    print("intro frames", FPS * 10, flush=True)


def voxel(draw, cx, cy, w, h, top, left, right):
    # diamante isométrico
    top_pts = [(cx, cy - h / 2), (cx + w / 2, cy), (cx, cy + h / 2), (cx - w / 2, cy)]
    draw.polygon(top_pts, fill=top)
    draw.polygon([(cx - w / 2, cy), (cx, cy + h / 2), (cx, cy + h / 2 + 26), (cx - w / 2, cy + 26)], fill=left)
    draw.polygon([(cx, cy + h / 2), (cx + w / 2, cy), (cx + w / 2, cy + 26), (cx, cy + h / 2 + 26)], fill=right)


def cgi_frames():
    rng = random.Random(19)
    stars = [(rng.random(), rng.random(), rng.random() * 2 + 0.5) for _ in range(110)]
    motes = [(rng.random(), rng.random(), rng.uniform(0.3, 1.2)) for _ in range(70)]
    W, H = 1280, 720
    for i in range(FPS * 12):
        t = i / FPS
        img = Image.new("RGBA", (W, H), (8, 12, 18, 255))
        d = ImageDraw.Draw(img)
        # cielo con degradado original
        for y in range(H):
            f = y / H
            col = (int(8 + 14 * f), int(14 + 30 * f), int(24 + 22 * f), 255)
            d.line([(0, y), (W, y)], fill=col)
        # estrellas/parpadeo
        for sx, sy, sr in stars:
            a = int(80 + 120 * (0.5 + 0.5 * math.sin(t * 2 + sx * 30)))
            x = (sx * W + t * 6) % W
            d.ellipse([x, sy * H, x + sr, sy * H + sr], fill=(210, 255, 220, a))
        # cámara
        cam = math.sin(t * 0.35) * 55
        # islas lejanas
        for bx, by, size in [(220, 300, 120), (1020, 250, 100), (760, 420, 80)]:
            x = bx + cam * 0.3
            voxel(d, x, by + math.sin(t + bx) * 7, size, size * 0.5,
                  (100, 170, 70, 255), (38, 70, 45, 255), (28, 52, 38, 255))
        # portal
        pcx, pcy = W // 2 + int(cam * 0.5), H // 2 - 20
        for k in range(5):
            rr = 90 + k * 22
            a = int(150 - k * 22)
            d.ellipse([pcx - rr, pcy - rr, pcx + rr, pcy + rr],
                      outline=GREEN + (a,), width=3 if k % 2 else 5)
        for k in range(12):
            ang = k * math.pi / 6 + t * 0.8
            rr = 175 + 14 * math.sin(t * 2 + k)
            x, y = pcx + math.cos(ang) * rr, pcy + math.sin(ang) * rr
            d.rectangle([x - 4, y - 4, x + 4, y + 4], fill=CYAN + (200,))
        d.ellipse([pcx - 70, pcy - 70, pcx + 70, pcy + 70],
                  fill=(120, 255, 130, 45), outline=GREEN + (180,), width=4)
        # islas cercanas
        for bx, by, size in [(420, 500, 210), (930, 540, 180)]:
            x = bx + cam
            voxel(d, x, by + math.sin(t * 1.2 + bx) * 9, size, size * 0.5,
                  GREEN + (255,), (44, 92, 52, 255), (30, 64, 44, 255))
            # cubos decorativos
            for k in range(3):
                voxel(d, x - size // 3 + k * size // 3, by - 32 - k * 8, 34, 18,
                      (150, 230, 80, 255), (45, 85, 48, 255), (32, 60, 40, 255))
        # motas de energía
        for mx, my, sp in motes:
            x = (mx * W + t * sp * 30) % W
            y = (my * H - t * sp * 18) % H
            a = int(100 + 120 * math.sin(t * 4 + mx * 20) ** 2)
            d.rectangle([x, y, x + 3, y + 3], fill=(190, 255, 120, a))
        img.convert("RGB").save(os.path.join(FRAMES, f"cgi_{i:04d}.png"))
    print("cgi frames", FPS * 12, flush=True)


def outro_frames():
    W, H = 1920, 1080
    cx, cy = W // 2, H // 2 - 120
    for i in range(FPS * 10):
        t = i / FPS
        img = Image.new("RGBA", (W, H), DARK + (255,))
        d = ImageDraw.Draw(img)
        pulse = 0.5 + 0.5 * math.sin(t * 3)
        for k in range(4):
            rr = 150 + k * 46 + pulse * 18
            d.ellipse([cx - rr, cy - rr, cx + rr, cy + rr], outline=GREEN + (int(110 - k * 20),), width=2)
        glow_layer(img, lambda dd: draw_sigil(dd, cx, cy, 105 + int(pulse * 6), GREEN + (255,)), blur=24, alpha=160)
        draw_sigil(d, cx, cy, 105 + int(pulse * 6), GREEN + (255,))
        texts = [
            (2.0, "TU MUNDO. TUS VERSIONES. TU UNIVERSO.", 46, cy + 185),
            (4.0, "XD LAUNCHER", 92, cy + 255),
            (6.0, "ENTRA A UNA NUEVA EXPERIENCIA DE MINECRAFT", 34, cy + 350),
            (7.4, "xdluncher.gt.tc", 38, cy + 420),
        ]
        for start, txt, size, y in texts:
            if t >= start:
                a = min(1, (t - start) / 0.8)
                f = font(size)
                bb = d.textbbox((0, 0), txt, font=f)
                tw = bb[2] - bb[0]
                col = GREEN if "xdluncher" in txt else (245, 245, 238)
                d.text((cx - tw / 2, y), txt, font=f, fill=col + (int(255 * a),))
        if t > 9.2:
            img = Image.blend(img, Image.new("RGBA", (W, H), DARK + (255,)), (t - 9.2) / 0.8)
        img.convert("RGB").save(os.path.join(FRAMES, f"outro_{i:04d}.png"))
    print("outro frames", FPS * 10, flush=True)


def encode(name, pattern, dur):
    out = os.path.join(VIDEO, name)
    subprocess = __import__("subprocess")
    subprocess.run([FFMPEG, "-y", "-framerate", str(FPS), "-i", os.path.join(FRAMES, pattern),
                    "-t", str(dur), "-vf", "scale=1920:1080:flags=lanczos,format=yuv420p",
                    "-c:v", "libx264", "-preset", "veryfast", "-crf", "20", out],
                   stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, check=True)
    print("encoded", name, os.path.getsize(out), flush=True)


if __name__ == "__main__":
    os.makedirs(FRAMES, exist_ok=True)
    os.makedirs(VIDEO, exist_ok=True)
    intro_frames()
    cgi_frames()
    outro_frames()
    encode("01_intro.mp4", "intro_%04d.png", 10)
    encode("04_cgi.mp4", "cgi_%04d.png", 12)
    encode("07_outro.mp4", "outro_%04d.png", 10)
