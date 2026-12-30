# Conversión de audio

El directorio gme contiene el núcleo SPC de Game Music Emu 0.6.3 de
Shay Green, bajo LGPL-2.1 o posterior (gme/license.txt). Se obtuvo del
[archivo de Debian](https://deb.debian.org/debian/pool/main/g/game-music-emu/game-music-emu_0.6.3.orig.tar.xz).
Se distribuye como biblioteca compartida reemplazable junto con su fuente.
El código del puente render.cpp también se ofrece bajo LGPL-2.1 o posterior.

Para reconstruir las tres bibliotecas desde Linux con g++, MinGW-w64 POSIX y
el NDK 27.1.12297006 de Android, ejecutar `bash native/spc/build.sh`. Si el NDK
no está en `~/Android/Sdk/ndk`, indicar su carpeta en `ANDROID_NDK`. No se
necesita un compilador C++ para usar el extractor.

- `libfe4spc.so`: Linux x64.
- `fe4spc.dll`: Windows x64.
- `android-arm64/libfe4spc.so`: Android de 64 bits, desde la versión 7 y
  alineada para páginas de memoria de 16 KB.

El extractor copia las dos de x64 al compilar. Al exportar el juego, cada
plataforma lleva solo la suya. Con los mismos compiladores, el resultado es
idéntico byte por byte.

La biblioteca de Windows incluye código de arranque de MinGW-w64, bajo
ZPL-2.1 (mingw-w64.txt), y de GCC, cuya excepción para bibliotecas de
ejecución permite distribuirlo sin condiciones adicionales.

El 25 de diciembre de 2026 se agregó a gme/Snes_Spc.h un acceso de solo
lectura a los registros DSP para comprobar el eco tras la conversión.
