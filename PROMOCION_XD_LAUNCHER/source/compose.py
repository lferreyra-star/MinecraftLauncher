"""Compone el tráiler horizontal, el Shorts vertical y la miniatura."""
import os, re, subprocess, wave
import numpy as np
from PIL import Image, ImageDraw, ImageFont
import imageio_ffmpeg

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
VIDEO = os.path.join(ROOT, "video")
AUDIO = os.path.join(ROOT, "audio")
ASSETS = os.path.join(ROOT, "assets")
FFMPEG = imageio_ffmpeg.get_ffmpeg_exe()

SEGMENTS = [
    ("01_intro.mp4", 10),
    ("02_launcher_live.mp4", 10),
    ("03_features.mp4", 14),
    ("04_cgi.mp4", 12),
    ("05_web.mp4", 10),
    ("06_github.mp4", 8),
    ("07_outro.mp4", 16),
]
TOTAL = sum(d for _, d in SEGMENTS)
XFADE = 0.6
STARTS = {"02_launcher_live.mp4": 10.5}


def run(cmd):
    subprocess.run(cmd, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, check=True)


def standardize():
    out_files = []
    for i, (name, dur) in enumerate(SEGMENTS):
        src = os.path.join(VIDEO, name)
        dst = os.path.join(VIDEO, f"n_{i:02d}.mp4")
        start = STARTS.get(name, 0)
        vf = (f"fps=30,scale=1920:1080:force_original_aspect_ratio=increase,crop=1920:1080,"
              f"tpad=stop_mode=clone:stop_duration={dur + start},"
              f"trim=start={start}:duration={dur},setpts=PTS-STARTPTS,format=yuv420p")
        cmd = [FFMPEG, "-y", "-i", src, "-vf", vf, "-an",
             "-c:v", "libx264", "-preset", "veryfast", "-crf", "20", "-r", "30", dst]
        run(cmd)
        out_files.append(dst)
        print("normalizado", name, dur, flush=True)
    return out_files


def concat_video(files, out):
    cmd = [FFMPEG, "-y"]
    for p in files:
        cmd += ["-i", p]
    dur = [d for _, d in SEGMENTS]
    parts = []
    for i in range(len(files)):
        parts.append(f"[{i}:v]fps=30,settb=AVTB,setpts=PTS-STARTPTS[v{i}]")
    prev = "v0"
    cum = dur[0]
    for i in range(1, len(files)):
        offset = cum - XFADE
        parts.append(f"[{prev}][v{i}]xfade=transition=fade:duration={XFADE}:offset={offset:.3f}[x{i}]")
        prev = f"x{i}"
        cum += dur[i] - XFADE
    pad = TOTAL - cum
    parts.append(f"[{prev}]tpad=stop_mode=clone:stop_duration={pad:.3f},"
                 f"trim=duration={TOTAL},fade=t=in:st=0:d=0.5,"
                 f"fade=t=out:st={TOTAL-0.8}:d=0.8,setpts=PTS-STARTPTS,format=yuv420p[v]")
    cmd += ["-filter_complex", ";".join(parts), "-map", "[v]", "-an",
            "-c:v", "libx264", "-preset", "veryfast", "-crf", "20", "-r", "30", out]
    run(cmd)
    print("video silencioso", os.path.getsize(out), flush=True)


def mux_audio(video, audio, out, duration=None):
    cmd = [FFMPEG, "-y", "-i", video, "-i", audio, "-c:v", "copy", "-c:a", "aac", "-b:a", "192k",
           "-shortest", out]
    if duration:
        cmd.insert(-1, "-t")
        cmd.insert(-1, str(duration))
    run(cmd)
    print("mp4 final", os.path.basename(out), os.path.getsize(out), flush=True)


def read_wav(path):
    with wave.open(path, "rb") as w:
        sr, n, ch = w.getframerate(), w.getnframes(), w.getnchannels()
        arr = np.frombuffer(w.readframes(n), dtype="<i2").astype(np.float32) / 32768.0
    if ch == 2:
        arr = arr.reshape(-1, 2).mean(axis=1)
    return sr, arr


def write_wav(path, sr, arr):
    pcm = (np.clip(arr, -1, 1) * 32767).astype("<i2")
    with wave.open(path, "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(sr); w.writeframes(pcm.tobytes())


def make_shorts(main_video, audio_path):
    ranges = [(0, 8), (10, 18), (20, 28), (30, 40), (40, 50), (48, 54), (58, 72)]
    parts = []
    vf = ("fps=30,split=2[a][b];"
          "[a]scale=1080:608:flags=lanczos,setsar=1[fg];"
          "[b]scale=1080:1920:flags=lanczos,boxblur=18:3,eq=brightness=-0.10,format=yuv420p[bg];"
          "[bg][fg]overlay=0:656:format=auto,format=yuv420p[v]")
    for i, (start, end) in enumerate(ranges):
        out = os.path.join(VIDEO, f"short_{i:02d}.mp4")
        run([FFMPEG, "-y", "-ss", str(start), "-i", main_video, "-t", str(end-start),
             "-filter_complex", vf, "-map", "[v]", "-an",
             "-c:v", "libx264", "-preset", "veryfast", "-crf", "21", "-r", "30", out])
        parts.append(out)
    lst = os.path.join(VIDEO, "shorts_concat.txt")
    with open(lst, "w", encoding="utf-8") as f:
        for p in parts:
            f.write(f"file '{p.replace(chr(92), '/')}'\n")
    silent = os.path.join(VIDEO, "shorts_silent.mp4")
    run([FFMPEG, "-y", "-f", "concat", "-safe", "0", "-i", lst, "-c", "copy", silent])

    sr, data = read_wav(audio_path)
    chunks = []
    for start, end in ranges:
        chunks.append(data[int(start*sr):int(end*sr)])
    shorts_audio = os.path.join(AUDIO, "XD_Launcher_Shorts_Audio.wav")
    write_wav(shorts_audio, sr, np.concatenate(chunks))
    out = os.path.join(ROOT, "XD_Launcher_Shorts.mp4")
    mux_audio(silent, shorts_audio, out)
    return out


def thumbnail():
    src = os.path.join(ASSETS, "clean_inicio.png")
    img = Image.open(src).convert("RGB").resize((1280, 720))
    dark = Image.new("RGBA", img.size, (8, 8, 14, 165))
    img = Image.alpha_composite(img.convert("RGBA"), dark)
    d = ImageDraw.Draw(img)
    f1 = ImageFont.truetype(r"C:\Windows\Fonts\segoeuib.ttf", 92)
    f2 = ImageFont.truetype(r"C:\Windows\Fonts\segoeuib.ttf", 38)
    f3 = ImageFont.truetype(r"C:\Windows\Fonts\segoeui.ttf", 30)
    d.text((70, 110), "XD LAUNCHER", font=f1, fill=(200, 255, 77))
    d.text((76, 215), "TU MUNDO. TUS VERSIONES. TU UNIVERSO.", font=f2, fill=(245, 245, 238))
    d.rectangle([70, 610, 1210, 620], fill=(200, 255, 77))
    d.text((70, 640), "xdluncher.gt.tc", font=f3, fill=(200, 255, 77))
    out = os.path.join(ROOT, "thumbnail_youtube.png")
    img.convert("RGB").save(out, quality=95)
    print("miniatura", os.path.getsize(out), flush=True)


if __name__ == "__main__":
    norm = standardize()
    silent = os.path.join(VIDEO, "main_silent.mp4")
    concat_video(norm, silent)
    audio = os.path.join(AUDIO, "XD_Launcher_Trailer_Audio.wav")
    main = os.path.join(ROOT, "XD_Launcher_Trailer_Official.mp4")
    mux_audio(silent, audio, main, TOTAL)
    make_shorts(silent, audio)
    thumbnail()
