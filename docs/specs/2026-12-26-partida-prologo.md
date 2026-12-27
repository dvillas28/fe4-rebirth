# DAN-145 · Partida completa del prólogo

El original recibe botones y resuelve las acciones durante las animaciones.
Una grabación de botones por cuadro dependería de su duración y obligaría a
traducirla por separado para Core. Dos guiones independientes podrían divergir.
Elegimos una única lista de órdenes con unidad, destino, acción y los objetivos
u objetos que necesite. Mesen navega por los menús con el mando y Core ejecuta
la misma intención mediante BattleRunner. Una orden imposible detiene la prueba
e identifica el paso.

Solo se comparte la tabla inicial de azar y su posición. Se observa el inicio y
el estado tras cada orden. Tras «Fin de turno», eso es cuando el jugador
recupera el control: las fases de la IA se comprueban en conjunto, como en
DAN-66. Una acción con movimiento restante se comprueba también antes de decidir
adónde continuar. No se escribe memoria en la partida.

Se conservan los campos de DAN-66 y se añaden oro, identidad y orden de objetos,
equipo, nivel, estadísticas, bajas, dueño de cada castillo y victoria. Una unidad
que solo está en uno de los dos lados es una diferencia. Se distingue una unidad
muerta de una dentro del castillo. La prueba exige que cambie el contenido de la
tabla de azar y que ambas tablas sigan coincidiendo.

## El final

El original termina el capítulo con una escena, y después borra el número de turno
y pregunta si se quiere guardar. La última observación se toma justo entre ambas
cosas, al entrar en la rutina que guarda los turnos ($81:B2AA en el desensamblado
6d88911), que solo se ejecuta al ganar. Ahí ya corrió el pago por los castillos.

La escena mete a las unidades del jugador en Chalphy. Core no cambia su posición,
porque la batalla ya terminó, y lo informa como un paso de la escena
(`GoIntoCastle`), que la pantalla usa para ocultarlas. La comparación toma el
castillo de ese aviso. No es una diferencia ignorada: un aviso con otro castillo
hace fallar la comparación, y también que falte el de una unidad que estaba fuera
(en esta partida, Sigurd y Arden). Si falta el de una que ya estaba en Chalphy, no se
nota. Aplicar ese cambio al empezar el capítulo 1 queda en DAN-151.

## La ruta

Las órdenes son las de un jugador: Core las valida y Mesen las elige en los menús.
La ruta hasta la orden 38 se escribió a mano. Desde ahí se buscó en Core, que es
rápido, probando movimientos legales de Sigurd turno a turno y conservando los que
lo dejaban más cerca de Evans, con más HP y menos enemigos. La búsqueda no forma
parte del repositorio. No se cambió la ruta para evitar una diferencia.

## Límites

- Quedan fuera proteger o visitar un castillo, comprar, vender, reparar, retirar
  del depósito y dar oro.
- Solo se comparan los valores que nombra este spec. Entre otros, quedan fuera lo que
  hay en el depósito, las victorias de cada unidad o arma, los estados alterados, el
  movimiento restante, quién ya actuó, las aldeas ya visitadas y el oro que les queda,
  los eventos ya ocurridos y las casillas del mapa que cambian.
- El pago por los castillos corre, pero da 0: al ganar, Evans había recuperado
  Yngvi. Un pago mayor que 0 no se compara.
- Es una sola partida. No prueba las reglas que en ella no ocurren.
- Core no vuelve a sincronizarse con el original: la primera diferencia detiene la
  prueba y puede ocultar otras posteriores.

Los registros temporales contienen solo valores de estado. El diagnóstico
identifica la primera orden, unidad, campo y ambos valores.
