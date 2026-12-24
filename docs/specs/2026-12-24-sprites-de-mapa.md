# Extraer los sprites de mapa

Ticket: [DAN-58](https://linear.app/daniel-villasenor/issue/DAN-58). Estado: aprobado el 2026-12-24.

## Objetivo

Sacar de la ROM los sprites con que las unidades esperan y caminan en el mapa, los colores de cada bando y el cursor. DAN-65 los usará para mostrar las unidades.

## Cómo es el original

- Hay 95 sprites en uso: 64 bajos (a pie) y 31 altos (montados y voladores). Otros dos están vacíos y ninguna clase los usa.
- Cada sprite tiene 3 imágenes en espera y 16 caminando: 4 por dirección. En espera se muestran en el orden 1, 2, 3, 2, y cada una dura 16 cuadros.
- El sprite depende de la clase y a veces del género. Solo tres personajes tienen uno propio: Sigurd, Seliph y Oifey de niño, que además solo tiene imágenes caminando a la derecha.
- Las cuatro balistas no se mueven, así que solo tienen imágenes en espera y hacia la izquierda.
- El bando solo cambia los colores: jugador, enemigo, aliado y neutral. Hay un quinto juego, gris, para las unidades dormidas y las del jugador que ya actuaron.
- Los sprites altos se corren unos píxeles en algunas imágenes al caminar.
- El cursor del mapa son cuatro esquinas que se abren y se cierran. Se vuelve naranjo al elegir una unidad.

## Resultado

En `extracted/map-sprites/`:

| Archivo | Contenido |
| --- | --- |
| `short-NN.png`, `tall-NN.png` | Un sprite por archivo, con los colores del jugador. La primera fila son las imágenes en espera; las otras cuatro, caminando a la izquierda, a la derecha, arriba y abajo. |
| `cursor.png` | El cursor normal y el de unidad elegida. |
| `map-sprites.json` | Tamaño de cada sprite, duración y orden de sus imágenes, corrimientos al caminar, los cinco juegos de colores, y qué sprite usa cada clase según género y personaje. |

Se extraen los 95, no solo los del prólogo: cuesta lo mismo y sirve para todo el juego.

## Alternativas

| Opción | A favor | En contra |
| --- | --- | --- |
| **A. Una imagen por sprite, con los colores del jugador (elegida)** | Se ve y se edita directo. El juego cambia cada color por el del bando. | Al editar hay que usar solo los colores de la paleta. |
| B. Imágenes en gris, donde el tono es el número de color | El cambio de color es más simple de programar. | Nadie reconoce los colores al abrirla, así que es difícil de editar. |
| C. Una imagen por sprite y por bando | El juego no cambia colores. | Son 475 imágenes, y un cambio se repite cinco veces. |

A funciona porque ningún color del jugador se repite dentro de los sprites. La extracción se detiene si eso dejara de cumplirse.

## Diseño

- `Fe4.Core/Data`: el formato de `map-sprites.json`, y la elección del sprite según clase, género y personaje.
- `Fe4.Extractor`: un extractor de sprites que reutiliza `Decompressor`, `TileGraphics` y `PngWriter`.
- `game`: `MapCursor` usa el cursor original en vez del marco provisorio.

## Cómo se comprueba

1. Pruebas sin ROM del formato y de la elección del sprite.
2. Comparación con el desensamblado: cada píxel de los 95 sprites y del cursor, los colores, los corrimientos y la asignación de las 72 clases.
3. Comparación con el juego en Mesen: las unidades en espera del prólogo, el cursor y una unidad caminando. De ahí se confirman también las duraciones.
4. `tools/check.sh` sin errores.

## Fuera de alcance

- Mostrar las unidades en el mapa (DAN-65) y su posición inicial (DAN-53).
- Sonidos al caminar y sprites de las escenas de batalla.
