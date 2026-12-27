# Comprobación de los finales de sonido

1. Comparar el PCM del controlador SPC durante diez segundos con los
   WAV de menú y buscar muestras posteriores distintas de cero. Revisar
   el último cuadro de cada efecto y distinguir los bucles y el contador.
2. Capturar la salida de Godot a 44,1 kHz con y sin silencio tras el PCM.
   En GameAudio.cs conservar los bucles y proteger el final de los demás.
   En AudioChecks.cs comprobar el margen de menu-open.
3. Probar Walk con los cinco movimientos, incluida la reutilización de la
   voz antes de que termine el fundido. Comparar en Godot la parada con
   y sin fundido y escuchar en especial la marcha de Arden.
4. En Mesen, partir de start_game.lua y comparar dos ejecuciones con y
   sin $95. Por cada voz leer los registros 0, 1, 2, 3, 4 y 8 del DSP
   durante 600 cuadros. Contrastar la duración con engine/map/popups.asm.
   En BattlePlayback.cs usar el aviso musical y comprobar las excepciones
   del final de capítulo y del enemigo con AudioChecks.cs.
5. Ejecutar tools/check.sh con XDG_DATA_HOME aislado fuera de extracted.
   Comparar las muestras locales con el autor antes de integrar.
