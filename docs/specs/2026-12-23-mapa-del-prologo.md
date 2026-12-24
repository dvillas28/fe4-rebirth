# Extraer el mapa del prólogo

Ticket: [DAN-51](https://linear.app/daniel-villasenor/issue/DAN-51). Estado: aprobado el 2026-12-23.

## Objetivo

Sacar de la ROM el mapa del prólogo, con el agua animada, en archivos que Godot pueda abrir y una persona pueda editar. Debe servir sin cambios de diseño para los otros once mapas.

## Cómo es el original

- El prólogo mide 64 × 32 casillas de 16 × 16 píxeles. Los demás mapas miden 64 × 64.
- Cada casilla del mapa guarda un número de casilla gráfica (0 a 1023) y un área, que sirve para cerrar zonas al jugador. En el prólogo el área siempre es 0.
- Cada casilla gráfica se arma con cuatro piezas de 8 × 8, cada una con su paleta y sus volteos. Las casillas 0 a 255 son del capítulo; las demás son comunes a todos.
- El agua se anima cambiando las piezas 160 a 255 cada 8 cuadros. El ciclo completo tiene 32 imágenes y dura unos 4 segundos.
- El mapa, las casillas y los gráficos del capítulo están comprimidos con un formato propio del juego. Los gráficos comunes, las animaciones y las paletas no.

## Resultado

En `extracted/maps/prologue/`:

| Archivo | Contenido |
| --- | --- |
| `map.json` | Ancho, alto, y el número de casilla y el área de cada posición, y el terreno de cada casilla gráfica (DAN-85). También la duración de cada imagen de la animación y qué casillas se animan. |
| `tiles.png` | Las 1024 casillas ya coloreadas, en una grilla de 32 × 32. La casilla *n* está en la columna *n* mod 32 y la fila *n* / 32. |
| `animated-tiles.png` | Una fila por casilla animada, en el orden de `map.json`, y 32 columnas, una por imagen. |

Se extraen las 1024 casillas aunque el mapa inicial use 323, porque los eventos cambian casillas durante el capítulo.

El original no carga la paleta 0 con el mapa. Las casillas que la piden, 19 en el prólogo y ninguna en su mapa inicial, quedan transparentes. Si un mapa usa una, la extracción se detiene.

## Alternativas

| Opción | A favor | En contra |
| --- | --- | --- |
| **A. Casillas ya armadas (elegida)** | Godot las usa directo; se editan con cualquier programa de dibujo. | Se repite la parte común en cada capítulo. |
| B. Piezas de 8 × 8, paletas y tabla de armado | Es lo más parecido a la ROM y no repite nada. | El juego tendría que rearmar las casillas como una SNES; es difícil de editar. |
| C. Una sola imagen del mapa | Es lo más simple. | No sirve para el agua ni para los cambios de casillas por eventos. |

## Diseño

- `Fe4.Core/Data`: el formato de `map.json`, con lectura y escritura.
- `Fe4.Extractor`: una clase por tarea: descompresor, lector de gráficos y paletas, escritor de PNG y extractor de mapas. Sin paquetes nuevos.
- El extractor de mapas recibe el número de capítulo. Por ahora solo se llama con el prólogo.
- La extracción se detiene con un mensaje claro si un flujo comprimido está dañado, si una casilla apunta a una pieza que no existe o si las medidas no calzan.

## Cómo se comprueba

1. Pruebas del descompresor con datos hechos a mano, una por cada método de compresión, y con flujos dañados. Sin ROM.
2. Pruebas del lector de gráficos y del escritor de PNG, sin ROM.
3. `compare_with_disassembly.py` compara con el desensamblado todas las posiciones del mapa y la imagen de cada casilla, incluidas las animadas. No comparte código con el extractor.
4. Se arma el mapa completo desde los archivos extraídos y se compara a la vista con el juego en un emulador. Se anota en `docs/PRUEBAS.md`.
5. `tools/check.sh` sin errores.

## Fuera de alcance

- Terreno, unidades, eventos y los demás capítulos.
- Mostrar el mapa en Godot (DAN-59).
