# DAN-115 · Plan

1. Crear GameAudio y conectarlo en GameScreens. Probar archivo ausente,
   buses, inicio y fin de bucle con los WAV de la carpeta recibida.
2. Conectar ScenePlayer y BattlePlayback a fase, escenas, movimiento y
   combate. Verificar saltos, restauración de fase y fin de movimiento.
3. Conectar las acciones de BattleControl, MapCursor y las ventanas.
   Probar guardar, cargar, borrar y volver al título con datos aislados.
4. Ejecutar tools/check.sh y pedir al autor que escuche las transiciones
   y los efectos antes de integrar.

5. Incorporar el tema de antes del combate en AudioExtractor y comprobar
   los punteros y el período en AudioExtractorTests. Comparar todas las
   muestras y los registros con tools/compare_audio_with_disassembly.py
   y la opción --mesen. Comprobar en SceneChecks la conversación previa
   a luchar y la vuelta a la fase.
