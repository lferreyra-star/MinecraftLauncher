# Reporte de control de calidad · Tráiler XD Launcher

## Verificaciones realizadas

| Comprobación | Resultado |
|---|---|
| Ejecución del launcher real desde `dist/MinecraftLauncher/MinecraftLauncher.exe` | OK (v1.3.9.0, ventana detectada y navegada) |
| Navegación real a las vistas Inicio/Java/mods/Bedrock/ajustes/descargas | OK (`assets/clean_*.png` y `video/02_launcher_live.mp4`, sin escritorio ni navegador) |
| Pulsación de **JUGAR** tras seleccionar versión instalada | No dio lugar a proceso `javaw`/Minecraft en 54 s |
| Detección de Java desde el launcher | "Java aún no detectado" tras pulsar **Detectar Java** |
| Grabación de capturas limpias del launcher | OK (`assets/clean_*.png`, 6 vistas; ventanas, iconos y barra de tareas ocultos) |
| Grabación de la web | OK sobre `http://127.0.0.1:8765/` (mismo código que el despliegue) |
| `https://xdluncher.gt.tc/` desde este entorno | **No accesible** (`curl` HTTP 000; DNS resuelve 185.27.134.127, sin respuesta HTTP/HTTPS) |
| `https://github.com/lferreyra-star/MinecraftLauncher` | OK (HTTP 200) |
| `https://github.com/lferreyra-star/MinecraftLauncher/releases/latest` | OK (HTTP 200, release v1.3.9) |
| Render MP4 principal | OK · 1920×1080 · H.264 High · AAC 44,1 kHz · 80,0 s · 30 fps · ~11,2 MB |
| Render Shorts | OK · 1080×1920 · H.264 High · AAC · 64,0 s · 30 fps · ~7,8 MB |
| Miniatura | OK · 1280×720 PNG (captura limpia del launcher) |
| Transiciones entre 7 secuencias | OK · crossfade de 0,6 s sin fundidos a negro; revisadas en 12 puntos de corte |
| Revisión visual de 16 puntos del vídeo principal y del Shorts | OK (sin elementos de escritorio, textos legibles) |

## Limitaciones declaradas (importante)

1. **No hay gameplay real de Minecraft.** Se intentó el flujo completo (abrir launcher → Java → seleccionar versión → JUGAR). El launcher no detectó un runtime Java y no se generó ningún proceso del juego. Por honestidad, **no se ha simulado** la apertura del juego ni se ha insertado metraje ajeno. La sección 32–44 s es CGI voxel **original**, claramente documentada como tal; no debe presentarse como capturas del juego.
2. **La web pública no respondió** desde el entorno de generación. La escena web muestra el despliegue local exacto (`website/`), con la URL real superpuesta. Si el hosting vuelve a estar disponible, se puede regrabar sustituyendo `http://127.0.0.1:8765/` por `https://xdluncher.gt.tc/` en `source/generate_segments.py`.
3. **30 fps en lugar de 60 fps.** El material de partida (capturas, CGI y grabación de navegador) se generó a 24–30 fps; duplicar a 60 fps no añadiría movimiento real y penalizaría el archivo. Si se consiguen capturas a 60 fps, cambia `-r 30` por `-r 60` en `source/compose.py`.
4. **Narración online.** La voz se sintetizó con `edge-tts` + servicio de Microsoft. Revisa los términos antes de uso comercial (ver `LICENCIAS_AUDIO.md`).

## Cómo regenerar

```bash
python source/clean_captures.py       # launcher real sin escritorio -> assets/, video/
python source/generate_audio.py       # voz + música + FX -> audio/
python source/generate_visuals.py     # intro, CGI, outro -> frames/, video/
python source/generate_segments.py    # capturas, web, GitHub -> video/
python source/compose.py              # MP4 final, Shorts y miniatura
```

Requisitos: Python 3.10+, `numpy`, `Pillow`, `requests`, `edge-tts`, `imageio-ffmpeg`, `playwright` y Microsoft Edge instalado.
