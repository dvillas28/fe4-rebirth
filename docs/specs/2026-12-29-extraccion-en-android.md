# DAN-71 · Extraer los datos en Android

En el original, el cartucho lee sus propios datos. Aquí cada jugador aporta su ROM. Linux y Windows ya extraen los datos desde el juego (DAN-94); en Android había que copiarlos a mano.

## Cómo funciona

1. *Browse…* abre el selector de archivos de Android. No se pide ningún permiso: elegir un archivo ya autoriza a leerlo.
2. El juego lee el archivo a memoria en ese momento y dice si es la ROM que espera. Si no, muestra el SHA-1 esperado y el obtenido.
3. *Extract data* extrae en segundo plano, con el mismo código que en el computador, y abre el título.

## Qué se eligió

**Cómo leer la ROM.** Android entrega una dirección `content://`, que `File` y `ZipFile` no abren.

| Enfoque | Por qué |
| --- | --- |
| **Leerla a memoria con `FileAccess` de Godot** (elegido) | Son 3 a 6 MB. No deja una copia de la ROM en el teléfono ni hay que borrarla |
| Copiarla a la carpeta de la app y usar su ruta | Deja un archivo temporal si Android cierra el juego |
| Pedir acceso a todos los archivos y seguir con rutas | Un permiso que Android reserva para otros usos, para leer dos archivos |

La dirección no siempre trae el nombre del archivo. Por eso un ZIP se reconoce por su contenido, y la pantalla dice *Ready* en vez del nombre. El selector no filtra por tipo: Android no conoce `.smc` ni `.sfc` y no dejaría elegirlos.

**Cómo abrir el selector.** Con `DisplayServer.FileDialogShow`, que Godot ya trae. Un complemento propio en Java exigiría exportar con Gradle.

**Si Android cierra el juego a medias.** `DataInstallation` ya publicaba los datos solo al terminar. Faltaba borrar lo que queda: al abrir, en Android se elimina todo lo que la instalación actual no usa, también los datos de versiones anteriores. En el computador no se hace, porque puede haber otra copia del juego abierta con esos datos.

**Si falta espacio.** Se borra lo escrito y se dice que hay que liberar espacio. No se calcula antes cuánto hace falta, porque esa cifra cambia con cada dato nuevo.

**La biblioteca de audio.** Se compila con el NDK 27.1 en `native/spc/build.sh`, alineada a 16 KB. `char` no tiene signo en ARM, así que se pide con signo, como en x64. Cada exportación lleva solo la suya: Godot dice para qué plataforma compila, y `tools/release.py` rechaza un paquete con la de otra.

**Qué significa que los datos sean iguales.** Los JSON y el audio salen idénticos byte por byte. En las imágenes, los píxeles son idénticos, pero más de la mitad de los PNG se comprimen de otra forma en el teléfono: el compresor de .NET no garantiza los mismos bytes en procesadores distintos. No se cambió, porque el juego solo usa los píxeles. Por eso, la comparación descomprime los PNG que difieren.

**Si la app pasa a segundo plano.** Android puede pausar la extracción o dejarla terminar, según el sistema. En el Galaxy S23 se pausó y siguió donde estaba al volver. En los dos casos los datos se publican solo si están completos. No hace falta un servicio en segundo plano para un trabajo de segundos.

## Límites

- Cambia solo lo que necesita esta pantalla. Los controles, *Atrás* y el tamaño de los textos son de DAN-77. *Atrás* durante la extracción cierra el juego, y al volver se empieza de nuevo.
- Para quitar la ROM inglesa después de elegirla hay que elegir otro archivo o reabrir el juego.
- Si el teléfono se apaga de golpe justo al terminar, Android podría perder archivos que ya se dieron por escritos. Lo mismo pasa en el computador.
- `FormatVersion` no cambia: los datos son los mismos.
