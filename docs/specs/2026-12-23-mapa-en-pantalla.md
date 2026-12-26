# Dibujar el mapa en pantalla

Ticket: [DAN-59](https://linear.app/daniel-villasenor/issue/DAN-59). Estado: aprobado el 2026-12-23. Las franjas al alejarse son de [DAN-136](https://linear.app/daniel-villasenor/issue/DAN-136), del 2026-12-26.

## Objetivo

Abrir el juego y ver el mapa del prólogo en widescreen, con el agua en movimiento, y recorrerlo con mouse, teclado o control.

## Qué se ve

- El mapa ocupa toda la ventana, en cualquier proporción. Solo puede dejar franjas negras con el máximo alejamiento.
- Al empezar se ven unas 13 casillas de alto, como en el original, y las que quepan de ancho: 24 en 16:9, contra 15 del original.
- El acercamiento va en múltiplos enteros: cada píxel del original ocupa 3 × 3, 4 × 4 o 5 × 5 píxeles de la pantalla, y así. Es lo que evita píxeles deformados y líneas entre casillas.
- El límite para alejarse es el múltiplo más chico con que el mapa llena la ventana, o deja a cada lado una franja de una casilla o menos. El límite para acercarse es de 8 casillas de alto.
- Donde el mapa no alcanza a llenar la ventana, queda centrado entre dos franjas negras. Tapan lo que sobresale del mapa, como lo cortaba el borde de la ventana: la cabeza de una unidad de la primera fila o las esquinas del cursor. El mapa del título llena siempre la ventana, porque es solo un fondo.
- Un marco señala la casilla apuntada. Es un dibujo propio y provisorio: el cursor del original se extraerá con los sprites.
- Si faltan los datos extraídos o están dañados, un mensaje dice qué falta y cómo generarlos.

## Controles

| Acción | Mouse | Teclado | Control |
| --- | --- | --- | --- |
| Mover el cursor | Apuntar | Flechas | Cruceta o palanca izquierda |
| Mover el cursor más rápido | | Shift | Y de SNES (X en Xbox) |
| Mover la cámara | Arrastrar con el botón izquierdo o central, o llevar el mouse al borde | WASD | Palanca derecha |
| Acercar y alejar | Rueda, hacia donde apunta el mouse | + y - | Gatillos |

- Con flechas o cruceta se juega como en el original: un toque avanza una casilla; si se mantiene apretado sigue avanzando después de 10 cuadros, o de inmediato con el botón rápido; y la cámara lo acompaña cuando queda a menos de 3 casillas del borde. La velocidad es la del original: 4 píxeles por cuadro, u 8 con el botón rápido.
- El último dispositivo usado manda: mover el mouse toma el cursor, y apretar una flecha lo devuelve al teclado.
- El borde de la pantalla mueve la cámara solo si la ventana tiene el foco y el mouse está dentro.
- Con el mouse sobre una franja, el cursor queda en la casilla más cercana, pero un clic ahí no la elige. Si hay un menú o una ventana, o se mira el alcance de otra unidad, vuelve atrás, como cualquier clic fuera. Si se está eligiendo a dónde va una unidad, no hace nada ni suena.
- Un clic izquierdo sin arrastrar no hace nada todavía. Queda libre para elegir unidades.
- Todo pasa por acciones del *Input Map*.

## Alternativas para alejarse más

En 1920 × 1080, el mapa del prólogo a 2× mide 1024 píxeles de alto. Llena una ventana maximizada, de unos 1020, pero no la pantalla completa: antes el límite subía a 3×. El original no sirve de referencia, porque su acercamiento es fijo.

| Opción | A favor | En contra |
| --- | --- | --- |
| **A. Franjas de hasta una casilla por lado (elegida)** | Los píxeles siguen iguales, y 1920 × 1080 y 3840 × 2160 llegan a la misma vista. | Se ven franjas: 28 píxeles arriba y 28 abajo en 1920 × 1080. |
| B. Acercamiento fraccionario, de unos 2,11× | Sin franjas. | Píxeles de tamaños distintos. El autor la descartó. |
| C. Franjas sin límite | El mapa entero cabe en cualquier pantalla. | En 2560 × 1080 las franjas ocuparían un quinto del ancho. |

El límite se mide en casillas, y no en píxeles de la pantalla, para que una pantalla con el doble de resolución llegue a la misma vista. Entre otras resoluciones la vista puede cambiar, porque el múltiplo es entero: 2560 × 1440 se queda en 3×, sin franjas.

## Alternativas para dibujar

| Opción | A favor | En contra |
| --- | --- | --- |
| **A. `TileMapLayer` de Godot (elegida)** | Ya resuelve animación y cambios de casillas, y admite luces 2D. | El relieve 3D necesitará otro paso. |
| B. Un shader propio que arma el mapa | Un solo dibujo, fácil de llevar a 3D. | Hay que programar y mantener lo que Godot ya hace. |
| C. Una malla 3D desde ahora | Adelanta el relieve. | Decide el estilo visual antes del prototipo de DAN-70. |

Con A, el prototipo 3D puede usar el mapa ya dibujado como textura del terreno, así que no se cierra esa puerta.

## Diseño

- `Main` carga los datos y muestra el mapa o el mensaje de error.
- `MapView` dibuja las casillas a partir de `MapData` y las imágenes. No conoce la cámara ni los controles.
- `MapCamera` y `MapCursor` leen las acciones y se mueven.
- Las cuentas de acercamiento, límites y cursor van en una clase sin Godot, con pruebas propias. No son reglas del juego, así que no van en `Fe4.Core`.
- Las imágenes se leen de `extracted/` al abrir el juego. No se importan al proyecto.

## Cómo se comprueba

1. Pruebas de las cuentas: límites en las cuatro esquinas, franjas, acercar hacia el mouse, avance del cursor, y ventanas en 16:9, 21:9, 4:3 y vertical.
2. El juego guarda una captura de sí mismo en 16:9 y 21:9, y también con franjas, y se compara píxel a píxel con el mapa armado desde los archivos. Así se detectan líneas y deformaciones.
3. Prueba a mano de mouse y teclado, anotada en `docs/PRUEBAS.md`.
4. `tools/check.sh` sin errores, y el mensaje al faltar datos.

## Fuera de alcance

- Unidades, menús, minimapa y selección.
- Pantalla táctil (DAN-77), luces y relieve (DAN-70).
- Pantalla para cambiar los controles.
