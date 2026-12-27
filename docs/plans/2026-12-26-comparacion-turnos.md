# Verificación por órdenes

1. En tools/mesen/state.py comparar registros por orden, unidad y campo.
   Probar cambios deliberados, ausencias, duplicados y registros vacíos
   con python3 tools/test_state.py.
2. En tools/mesen registrar desde Mesen la partida aislada. Verificar inicio
   y retorno al control del jugador en los turnos 2 y 3.
3. Ejecutar en Core las órdenes con el azar inicial observado. Comprobar
   posiciones, HP, experiencia, usos, turno y azar después de cada orden.
4. Repetir desde cero, investigar cada diferencia y ejecutar tools/check.sh.
