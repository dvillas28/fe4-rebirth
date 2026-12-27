# DAN-145 · Partida completa del prólogo

El original recibe botones y resuelve las acciones durante las animaciones.
Una grabación de botones por cuadro dependería de su duración y obligaría a
traducirla por separado para Core. Dos guiones independientes podrían divergir.
Elegimos una única lista de órdenes con unidad, destino, acción y los objetivos
u objetos que necesite. Mesen debe navegar por los menús con el mando y Core
ejecutar la misma intención mediante BattleRunner. Una orden imposible debe
detener la prueba e identificar el paso.

Solo se comparte la tabla inicial de azar y su posición. Se observa el inicio,
cada devolución del control al jugador, cada inicio de turno y la victoria
al tomar Evans. Una acción con movimiento restante requiere comprobar también
el estado antes de decidir adónde continuar. Las fases de IA se comprueban en
conjunto, como en DAN-66. No se escribe memoria en la partida.

Se conservan los campos de DAN-66 y se añaden oro, identidad y orden de objetos,
equipo, nivel, estadísticas, bajas y dueño de cada castillo. Hay que distinguir
una unidad muerta de una dentro del castillo. La prueba debe demostrar que
cambió el contenido de la tabla de azar y que ambas tablas siguen coincidiendo.
Los registros temporales contienen solo valores de estado. El diagnóstico
identifica la primera orden, unidad, campo y ambos valores.
