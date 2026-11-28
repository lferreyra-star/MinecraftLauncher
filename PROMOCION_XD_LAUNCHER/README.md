# PROMOCION_XD_LAUNCHER

Material promocional de XD Launcher. **Tráiler conceptual honesto**: usa capturas y grabaciones reales del launcher, de la web y de GitHub, más CGI original; **no contiene gameplay de Minecraft** porque no se pudo iniciar el juego en el entorno de generación (ver `docs/QA_REPORTE.md`).

## Entregables

| Archivo | Descripción |
|---|---|
| `XD_Launcher_Trailer_Official.mp4` | Vídeo principal 16:9 · 1920×1080 · 80 s · H.264/AAC |
| `XD_Launcher_Shorts.mp4` | Vertical 9:16 · 1080×1920 · 64 s · H.264/AAC |
| `thumbnail_youtube.png` | Miniatura 1280×720 |
| `source/` | Proyecto de edición reproducible (generación de audio, CGI, segmentos y composición) |
| `audio/` | Música original, efectos, voz sintetizada y másteres WAV |
| `frames/` · `assets/` · `video/` | Fotogramas, capturas reales y segmentos intermedios |
| `docs/GUION_NARRACION.md` | Guion con timecodes |
| `docs/LICENCIAS_AUDIO.md` | Origen y licencias de audio, fuentes e imágenes |
| `docs/QA_REPORTE.md` | Verificaciones y limitaciones declaradas |

## Estructura del vídeo principal

0–10 s intro con partículas y logo XD · 9,4–18,8 s launcher real (inicio/Java/mods/Bedrock/ajustes/descargas, sin escritorio ni navegador) · 18,8–32,2 s vistas reales del launcher · 32,2–44,2 s CGI voxel original con portal · 43,6–53,6 s web + URL · 53–61 s GitHub + Releases · 60,4–80 s outro con logo y texto final. Todas las uniones son crossfades de 0,6 s (sin fundidos a negro).

## Enlaces mostrados

- Web: `xdluncher.gt.tc` (la escena se grabó desde el despliegue local porque el hosting no respondió durante la generación).
- Repositorio: `https://github.com/lferreyra-star/MinecraftLauncher` (verificado, HTTP 200).
- Releases: `https://github.com/lferreyra-star/MinecraftLauncher/releases/latest` (verificado, v1.3.9).

## Regeneración

Ver `docs/QA_REPORTE.md`. Las capturas limpias del launcher se generan con `source/clean_captures.py` (oculta escritorio y otras ventanas); las rutas del servidor local y del navegador están centralizadas en `source/generate_segments.py`.

> No afiliado a Mojang Studios ni a Microsoft. Minecraft es una marca de Mojang Synergies AB.
