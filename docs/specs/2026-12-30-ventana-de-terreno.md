# Mostrar la ventana de terreno del original (DAN-179)

También cubre los nombres de los castillos en inglés (DAN-140). Plan: [ventana de terreno](../plans/2026-12-30-ventana-de-terreno.md).

## Qué hace el original

`tools/compare_terrain_with_game.py` lo comprueba en Mesen con las dos ROMs, salvo cuatro cosas. Que se esconde durante un evento, que una aldea dice su terreno y de qué lado aparece se midieron aparte, en la revisión y solo con la ROM japonesa. Que se puede apagar se leyó en el desensamblado.

- **Lugar:** 9 × 5 casillas de 8 píxeles, en la fila 1 y en la columna 2 o 21, del lado contrario al cursor.
- **Contenido:** el nombre del terreno, y un escudo con la evasión de una unidad de tierra, también si es 0 %. Los picos, los acantilados y las murallas no la dicen. Un corazón marca la casilla central de un castillo y las capillas, donde se recupera HP.
- **Castillos:** en toda su superficie (una casilla a cada lado, una arriba y dos abajo) dice el nombre del castillo, con el color de su dueño: azul propio, rojo enemigo, verde aliado y ocre neutral. Las aldeas dicen su terreno.
- **Se ve** con el cursor libre, también al moverlo, sobre una unidad o tras cerrar un menú.
- **Se esconde** al mantener Y, en los menús, el minimapa, la fase enemiga y los eventos. También con una unidad elegida, al elegir adónde moverla y al mirar el alcance de un enemigo.
- **Se puede apagar** en sus opciones, y viene encendida.

## Decisiones del autor

Tomadas el 30 de diciembre de 2026, sobre un prototipo en el juego.

| Tema | Decisión |
| --- | --- |
| Lugar | El del original. Cambia de lado junto con la ventana de la unidad, que va abajo |
| Cuándo se ve | Como el original y, además, al elegir adónde mover y al mirar el alcance de un enemigo, igual que la ventana de la unidad. **Se aparta del original** |
| Opción | *Terrain window*, en *Options*, debajo de *Talk markers*. Encendida |
| Evasión | Siempre la de tierra, como el original. A quien vuela le corresponde otra |
| Nombres en inglés | Los de la traducción, sin cambios. Los más raros son *T. of Bragi*, *Stream* y *Bog* |

**Otra diferencia:** mantener Y no la esconde. En el remake ese botón abre la ficha de la unidad, y para esconder la ventana está la opción.

Se descartaron un lugar fijo arriba a la derecha, uno abajo junto a la unidad, y la evasión real de quien vuela.

## Los datos

- Los nombres en japonés de los terrenos ya se extraían. En la ROM en inglés son imágenes, igual que los de los castillos, y se leen con `MenuLabelReader`, que se detiene ante una letra desconocida.
- `terrain.json` y los castillos de cada capítulo ganan `englishName`. Con solo la ROM japonesa queda vacío, y el juego muestra el nombre en japonés.
- La extracción comprueba que la superficie de un castillo sea la que usan las reglas.
- `FormatVersion` pasa de 12 a 13: quien ya tenía datos elige las ROMs otra vez. Las partidas y los ajustes no cambian.

## En el juego

- `TileSummary.Of` decide en `Fe4.Core` qué se dice de una casilla. `TerrainPanel` solo lo escribe, y solo cuando cambia la casilla o la batalla, para que no parpadee.
- El ancho es siempre el mismo y alcanza para todos los nombres, también los de los castillos de otros capítulos. El alto depende del idioma de los datos: el japonés ocupa 2 unidades más.
- Con la letra negra, los castillos siguen con letra blanca, porque la negra se lee mal sobre el rojo.

## Enfoques

1. **Decidir en `Fe4.Core` y leer los nombres de la ROM (elegido).**
2. **Escribir los nombres en inglés a mano.** Es más corto, pero los valores salen de la ROM y habría que mantener una lista aparte.
3. **Agregar el terreno a la ventana de la unidad.** Ahorra una ventana, pero no se parece al original y no dice nada donde no hay nadie.
