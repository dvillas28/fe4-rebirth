# Publicación automática de versiones (DAN-96)

El original no tiene nada equivalente: es parte de cómo se distribuye el remake.

Al integrar en `main`, GitHub arma los dos ZIP, los abre en Linux y en Windows y, solo si en ambos aparece la pantalla que pide las ROMs, crea el tag y la release. Si el número ya tiene tag, lo dice y no hace nada más.

## Cómo se comprueba que el ZIP abre

- **Buscar el proceso o una línea en el registro.** Es lo más simple, pero una ventana en negro también pasa.
- **Leer el texto de una captura con OCR.** Sirve aunque cambie el diseño, pero hay que instalar un programa en cada sistema y puede leer mal.
- **Comparar la pantalla con una imagen de referencia (elegida).** Godot sabe grabar sus propios cuadros con `--write-movie`, también en el ejecutable que se publica, así que no hay código de prueba en el juego. La pantalla no tiene animaciones ni datos de la ROM.

La grabación usa un audio simulado y toma la imagen que dibuja el juego, no el escritorio. Por eso no prueba el sonido ni una partida. Los servidores no tienen tarjeta gráfica: Linux dibuja con OpenGL y Windows con Direct3D 12, los dos por software. Vulkan, que es lo primero que intenta el juego, no se prueba ahí.

La ventana mide 1280 × 720, y el escritorio del servidor de Windows, menos. Se agranda antes de abrir el juego, porque si no Godot la reduce y la imagen sale borrosa.

Se toleran hasta 40 píxeles distintos, porque cada controlador gráfico suaviza las letras a su modo. Borrar solo el «0%» de la barra ya pasa ese límite. Si la pantalla cambia a propósito, hay que actualizar la referencia, y el PR que la cambia lo avisa.

A los servidores se les quita .NET antes de abrir el ZIP. Además se abre el mismo paquete sin su .NET, sin el código del juego y con datos dañados, y los tres se tienen que rechazar.

## Cómo se publica sin dejar nada a medias

Las reglas del repositorio no dejan mover ni borrar un tag `v*`. Crear primero el tag, como a mano, dejaría el número perdido si algo falla después.

Se crea un borrador, que no tiene tag. Se sube todo, se comparan los SHA-256 con los archivos probados y se publica el borrador. GitHub crea el tag en ese paso, el único que se ve desde fuera. Si no responde, se busca la release durante cerca de un minuto antes de dar un error, y repetir el trabajo no publica dos veces. Un intento nuevo borra el borrador que dejó el anterior, pero nunca uno escrito por una persona. El borrador se maneja por su número, porque la lista de releases tarda en mostrar uno recién creado. El tag queda sin mensaje propio, a diferencia de los anteriores.

Dos integraciones seguidas esperan su turno, y la segunda encuentra el tag de la primera. Si hay tres, GitHub solo conserva la última en espera, que incluye los cambios de la que se descarta.

## De dónde sale cada dato

- **Resumen:** `docs/releases/vX.Y.Z.md`, decidido por el autor. Se revisa en el PR que sube el número, y si falta, ese PR falla.
- ***Pre-release*:** la línea `<!-- pre-release -->` de ese archivo. Sin ella, la versión es normal.
- **.NET de Windows:** el SDK de la compilación tiene versión fija y se instala aparte del que trae GitHub. `tools/release.py` sigue comprobando `WINDOWS_RUNTIME`.

## Permisos

El workflow solo lee. Escribir en el repositorio queda para el último trabajo, que corre únicamente con un push a `main`. Las acciones van fijadas por commit, y Godot, sus plantillas y el SDK, por versión y suma de verificación.
