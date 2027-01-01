# Lista de unidades (DAN-168)

En el menú del mapa, *Units* abre una tabla de las unidades propias vivas y libres, incluidas las que ya actuaron y las que están dentro del castillo. Empieza por orden de incorporación. Cerrar la lista devuelve al mapa o al castillo desde donde se abrió. Consultarla no mueve unidades, termina turnos ni consume azar.

## Original y decisión del autor

Referencias en el desensamblado, en `engine/menus/unit_window/`: `open.asm` prepara la lista, `pages.asm` dibuja las columnas, `input.asm` resuelve la elección y `sorting.asm` define las claves. Las muestras de Mesen del prólogo permiten contrastar el primer turno, una unidad dentro del castillo, las seis páginas del tercer turno, la ficha y el orden por oro y conversación.

Se probaron seis páginas como en la consola y tres anchas con dos grupos por página. El autor eligió la segunda muestra el 1 de enero. Permite comparar más datos a la vez y conserva el orden de las columnas. El nombre y la figura se repiten. El autor aprobó atenuar el nombre con el estilo del menú cuando la figura está gris por haber actuado o por sueño.

1. Clase, nivel, experiencia (con aviso desde 90), PV actuales y máximos, arma equipada, poder, acierto y evasión.
2. Fuerza, magia, habilidad, velocidad, suerte, defensa, resistencia, movimiento, oro, arena y con quién puede hablar.
3. Rango por tipo de arma y habilidades con sus iconos.

Los valores se vuelven a leer de la batalla al abrir. *Can talk to* usa el interlocutor vivo de la ficha. Los globos también señalan conversaciones del capítulo, como la de Sigurd con Arvis, que aquí no salen. *Arena* vale 1 hasta DAN-104. El aviso de ascenso corresponde a DAN-111 y el intercambio manual de filas a DAN-205.

## Uso

* Desde las filas, F o Back lleva a la primera y M o Start a la última. Q y E o LB y RB suben y bajan una pantalla. Como en `navigation.asm`, el cursor conserva su posición en la pantalla hasta que se ve el extremo, donde el siguiente salto lo lleva a la primera o la última fila. El autor aprobó estos botones.
* Aceptar sobre una fila lleva el cursor a la unidad o abre su castillo con ella marcada. El botón de la ficha la abre y al cerrar vuelve a la fila de partida, incluso si se consultó otra ficha.
* Izquierda y derecha cambian de página y arriba desde la primera fila pasa a las cabeceras. Allí se elige columna. Aceptar ordena y el botón de la ficha invierte el sentido. Abajo o atrás vuelve a las filas. La rueda desplaza la lista, las flechas cambian de página, el clic derecho en una fila abre la ficha y un segundo clic en una cabecera invierte el orden.
* Los números van de mayor a menor. El nivel desempata por experiencia. Las demás claves siguen el orden del original y los empates conservan el orden anterior. La columna del nombre recupera el orden de incorporación. Se recuerdan página y orden solo en la sesión.
