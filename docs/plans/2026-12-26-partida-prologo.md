# DAN-145 · Verificación por etapas

1. En tools/compare_battle_with_game.py generar un único archivo de órdenes.
   Leerlo desde tools/mesen/capture_battle.lua y tools/BattleReplay/Program.cs.
   Separar el contador de órdenes del turno. Conservar la regresión de dos fines
   de turno. Comprobar movimiento, ataque con respuesta, subida de nivel y
   curación con bastón por los cambios de posición, HP, usos, EXP y estadísticas.
   Alterar un HP en una copia tras una acción del jugador y exigir el diagnóstico
   exacto. Probar el lector y los errores en tools/test_state.py.
2. Ampliar esos dos intérpretes para visitar una aldea, entrar al castillo,
   usar la ciudad y conversar con recompensa. Comprobar oro, inventario, equipo
   y presencia dentro del castillo antes y después de salir.
3. Extender la lista hasta Evans. Verificar bajas, cambios de dueño, victoria y
   al menos una regeneración de la tabla completa. Documentar en README.md el
   comando, la cobertura observada y sus límites.

En cada etapa ejecutar la comparación con Mesen desde una partida nueva,
revisar el primer desacuerdo antes de continuar y subir el commit de la etapa
verificada. Al final ejecutar tools/check.sh con XDG_DATA_HOME aislado y
repetir la partida completa en el commit que se envía a revisión.
