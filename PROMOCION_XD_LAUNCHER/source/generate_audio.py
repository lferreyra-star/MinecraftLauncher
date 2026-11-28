"""Genera narración, banda sonora original y efectos para el tráiler de XD Launcher."""
import asyncio, os, subprocess, wave
import numpy as np
import edge_tts
import imageio_ffmpeg

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
AUDIO = os.path.join(ROOT, "audio")
FFMPEG = imageio_ffmpeg.get_ffmpeg_exe()
SR = 44100
DURATION = 80.0
VOICE = "es-MX-JorgeNeural"

LINES = [
    (0.9, "El universo de Minecraft merece algo más."),
    (5.0, "Una nueva forma de explorar. Una nueva forma de jugar."),
    (10.6, "Todo en un solo lugar."),
    (13.5, "Esto es XD Launcher. Un centro de control para moverte entre mundos sin fricción."),
    (21.5, "Java Edition. Bedrock. Mods con Fabric. Complementos. Mobile Connect."),
    (31.6, "Instala versiones oficiales, gestiona perfiles y lleva tu partida más lejos."),
    (38.3, "Cada función vive en su propio territorio, con una interfaz que acompaña tu ritmo."),
    (44.8, "Un portal. Tres mundos. Infinitas posibilidades."),
    (52.0, "Visita nuestra página oficial y descarga XD Launcher."),
    (57.0, "El proyecto es abierto. Encuéntranos en GitHub."),
    (62.5, "Tu mundo. Tus versiones. Tu universo."),
    (68.5, "XD Launcher. Tu próxima aventura comienza aquí."),
]


def write_wav(path, data):
    data = np.clip(data, -1.0, 1.0)
    pcm = (data * 32767).astype("<i2")
    with wave.open(path, "wb") as w:
        w.setnchannels(1 if pcm.ndim == 1 else 2)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(pcm.tobytes())


def read_wav(path):
    with wave.open(path, "rb") as w:
        n, ch, sw, sr = w.getnframes(), w.getnchannels(), w.getsampwidth(), w.getframerate()
        raw = w.readframes(n)
    dtype = "<i2"
    arr = np.frombuffer(raw, dtype=dtype).astype(np.float32) / 32768.0
    if ch == 2:
        arr = arr.reshape(-1, 2).mean(axis=1)
    if sr != SR:
        x = np.arange(len(arr)) * (SR / sr)
        arr = np.interp(x, np.arange(len(arr)), arr).astype(np.float32)
    return arr


async def synth_tts():
    os.makedirs(os.path.join(AUDIO, "narration"), exist_ok=True)
    for i, (_, text) in enumerate(LINES):
        mp3 = os.path.join(AUDIO, "narration", f"line_{i+1:02d}.mp3")
        wav = os.path.join(AUDIO, "narration", f"line_{i+1:02d}.wav")
        if not os.path.exists(wav):
            comm = edge_tts.Communicate(text, VOICE, rate="-8%", pitch="-6Hz")
            await comm.save(mp3)
            subprocess.run([FFMPEG, "-y", "-i", mp3, "-ar", str(SR), "-ac", "1", wav],
                           stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, check=True)
    print("narración sintetizada", flush=True)


def make_music():
    n = int(DURATION * SR)
    t = np.arange(n) / SR
    # pad armónico original (Si menor / acordes abiertos)
    pad = np.zeros(n, dtype=np.float32)
    for f, amp in [(55.0, 0.34), (82.41, 0.22), (110.0, 0.18), (146.83, 0.10)]:
        pad += amp * np.sin(2 * np.pi * f * t + 0.3 * np.sin(2 * np.pi * 0.07 * t))
    pad *= 0.32 + 0.22 * (0.5 + 0.5 * np.sin(2 * np.pi * t / 18.0))
    # suavizado simple para textura de pad
    kernel = np.ones(220) / 220
    pad = np.convolve(pad, kernel, mode="same").astype(np.float32)

    # pulso rítmico grave
    pulse = np.zeros(n, dtype=np.float32)
    beat = 0.72
    for k in np.arange(0, DURATION, beat):
        i0 = int(k * SR)
        i1 = min(n, i0 + int(0.30 * SR))
        x = np.arange(i1 - i0) / SR
        env = np.exp(-9 * x)
        pulse[i0:i1] += 0.36 * env * np.sin(2 * np.pi * (72 - 35 * x) * x)

    # arpegio tecnológico a partir del segundo 20
    arp = np.zeros(n, dtype=np.float32)
    notes = [220.0, 277.18, 329.63, 415.30, 329.63, 277.18]
    for k, start in enumerate(np.arange(20.0, 67.0, 0.36)):
        i0 = int(start * SR)
        i1 = min(n, i0 + int(0.42 * SR))
        x = np.arange(i1 - i0) / SR
        env = np.exp(-7 * x)
        arp[i0:i1] += 0.075 * env * (np.sin(2 * np.pi * notes[k % len(notes)] * x)
                                    + 0.4 * np.sin(4 * np.pi * notes[k % len(notes)] * x))

    # crescendo final
    swell = np.interp(t, [0, 50, 68, 78, 80], [0.55, 0.7, 1.0, 1.15, 0.6])
    music = (pad + pulse * (t > 9) + arp) * swell
    return music.astype(np.float32)


def sfx_impact(dur=1.4):
    x = np.arange(int(dur * SR)) / SR
    env = np.exp(-5 * x)
    body = np.sin(2 * np.pi * (70 - 38 * x) * x) * 0.85
    noise = np.random.default_rng(7).normal(0, 0.22, len(x)) * np.exp(-14 * x)
    return (env * (body + noise)).astype(np.float32)


def sfx_whoosh(dur=1.1):
    x = np.arange(int(dur * SR)) / SR
    rng = np.random.default_rng(11)
    noise = rng.normal(0, 1, len(x))
    env = np.sin(np.pi * x / dur) ** 2
    return (0.28 * env * noise).astype(np.float32)


def sfx_energy(dur=1.0):
    x = np.arange(int(dur * SR)) / SR
    a = np.sin(2 * np.pi * 523.25 * x) + np.sin(2 * np.pi * 783.99 * x)
    return (0.16 * a * np.exp(-3.5 * x)).astype(np.float32)


def mix():
    n = int(DURATION * SR)
    out = make_music()

    # efectos originales en puntos de transición
    fx = sfx_impact()
    wh = sfx_whoosh()
    en = sfx_energy()
    for start in [0.0, 9.4, 18.6, 27.4, 36.2, 45.2, 54.0, 62.6, 69.0, 76.8]:
        i0 = int(start * SR); i1 = min(n, i0 + len(fx))
        out[i0:i1] += fx[:i1-i0] * 0.9
    for start in [2.6, 12.0, 24.0, 33.0, 42.0, 51.0, 59.0, 67.0]:
        i0 = int(start * SR); i1 = min(n, i0 + len(wh))
        out[i0:i1] += wh[:i1-i0] * 0.7
    for start in [6.8, 16.0, 31.0, 48.0, 70.5]:
        i0 = int(start * SR); i1 = min(n, i0 + len(en))
        out[i0:i1] += en[:i1-i0] * 0.8

    # narración
    for i, (start, _) in enumerate(LINES):
        path = os.path.join(AUDIO, "narration", f"line_{i+1:02d}.wav")
        voice = read_wav(path)
        i0 = int(start * SR); i1 = min(n, i0 + len(voice))
        out[i0:i1] += voice[:i1-i0] * 1.15
        print(f"voz {i+1:02d} en {start}s dur={len(voice)/SR:.1f}s", flush=True)

    # fade y normalización
    fade = int(1.5 * SR)
    out[:fade] *= np.linspace(0, 1, fade)
    out[-fade:] *= np.linspace(1, 0, fade)
    out /= max(0.001, np.max(np.abs(out)) / 0.94)
    write_wav(os.path.join(AUDIO, "XD_Launcher_Trailer_Audio.wav"), out)
    print("audio final escrito", len(out)/SR, "s", flush=True)


if __name__ == "__main__":
    asyncio.run(synth_tts())
    mix()
