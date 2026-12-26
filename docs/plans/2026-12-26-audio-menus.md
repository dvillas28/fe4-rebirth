# DAN-129 · Efectos de interfaz

El contrato se amplía en [Audio del prólogo](../specs/2026-12-26-audio-prologo.md).
Se eligió usar la carga SPC de DAN-122. Grabar la salida del juego mezclaría
la música y los efectos. Duplicar archivos por acción ocultaría qué mandos
comparten orden.

1. Inventariar las llamadas a rlPlaySoundEffect y rlPlaySoundEffect2 de los puertos 0 y 2 en el desensamblado
   2bf7b75. Separar cursor, aceptación, rechazo, escritura y órdenes de control.
   Contrastar las ramas de guardado y carga con las pantallas de DAN-114.
2. Añadir los mandos a AudioExtractor y comprobar en AudioExtractorTests
   el conjunto de WAV, su formato, señal y bucles al volver a leerlos.
3. Regenerar desde las ROM locales y ejecutar compare_audio_with_disassembly.py
   con --mesen. Comparar muestras y colas con la carga independiente y registros
   de los temas con Mesen. Contrastar la envolvente del minimapa con otra vuelta. Ambos caminos PCM comparten el núcleo SPC.
4. Ejecutar tools/check.sh sin omisiones. No cambia Godot.
