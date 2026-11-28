# Licencias y origen de audio

## Banda sonora y efectos (ORIGINALES)

- `audio/XD_Launcher_Trailer_Audio.wav` – mezcla final (música + efectos + voz).
- `audio/XD_Launcher_Shorts_Audio.wav` – mezcla recortada para el Shorts.
- Música, pads, pulsos, arpegios, impactos, whooshes y destellos energéticos: **generados originalmente** por `source/generate_audio.py` con NumPy (síntesis sinusoidal y ruido). No se usaron muestras de terceros.

**Licencia:** los archivos sintetizados por este proyecto se entregan para uso libre en la promoción de XD Launcher. Puedes redistribuirlos y modificarlos sin atribución.

## Narración

- Texto: propio, redactado para este proyecto (`docs/GUION_NARRACION.md`).
- Voz: `es-MX-JorgeNeural`, sintetizada con `edge-tts` (paquete Python licencia MIT) mediante el servicio de voz en línea de Microsoft Edge.

**Importante antes de publicar/monetizar:** `edge-tts` es un cliente no oficial del servicio de síntesis de Microsoft. Revisa los términos de uso de Microsoft para contenido comercial o sustituye la pista por una grabación con licencia explícita. El proyecto no incluye ni afirma poseer derechos sobre la voz de Microsoft.

## Fuentes tipográficas

- `C:\Windows\Fonts\segoeuib.ttf` y `segoeui.ttf` (Segoe UI), usadas en los textos incrustados en los fotogramas generados y en la miniatura.
- Son fuentes del sistema Windows; su uso en imagen renderizada es habitual, pero si vas a explotar comercialmente el material, sustitúyelas por una fuente con licencia explícita (por ejemplo, una de Google Fonts).

## Material visual

- Capturas del launcher: generadas por el propio proyecto (`assets/clean_*.png` y `video/02_launcher_live.mp4`) mediante `source/clean_captures.py`; muestran únicamente la ventana del launcher, sin escritorio ni otras aplicaciones. Sin licencias de terceros.
- Web y GitHub: grabaciones realizadas para este tráiler desde el despliegue local y el repositorio público.
- CGI de islas voxel y portal: dibujado originalmente por `source/generate_visuals.py`.
- No se ha usado material de Minecraft, Mojang, Microsoft ni de otros launchers.

> XD Launcher es un proyecto no oficial, no afiliado a Mojang Studios ni a Microsoft.
