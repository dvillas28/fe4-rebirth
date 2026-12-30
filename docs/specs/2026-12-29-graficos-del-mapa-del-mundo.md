# Gráficos del mapa del mundo (DAN-142)

Saca de la ROM lo que se dibuja debajo de la narración: el mapa del continente, las regiones que se iluminan, los marcadores con sus sombras, y la caja de texto. Es el material de DAN-143. **No cambia el juego.**

Los datos quedan en `extracted/world-map` (los PNG y `world-map.json`), junto a los retratos que ya había. El formato está en [WorldMapData](../../src/Fe4.Core/Data/WorldMapData.cs), y los pasos de la narración, en [NarrationData](../../src/Fe4.Core/Data/NarrationData.cs).

## Cómo se arma la pantalla

La pantalla es de 256 × 224 píxeles, y los tiempos son en cuadros, a 60 por segundo. De atrás hacia adelante:

| Capa | Dónde | Imagen |
| --- | --- | --- |
| Mapa | x de 8 a 248, y de 2 a 167 | `map` o `map-english` |
| Región iluminada o sombra de un marcador, nunca las dos | encima del mapa | `region-*`, `shadow-*` |
| Líneas del papel | encima del mapa | `lines`, que se repite cada 16 × 256 píxeles y se mueve con el mapa |
| Marcadores | en píxeles de la pantalla | `marker-*` |
| Retratos | en píxeles de la pantalla | `portraits/*` |
| Caja, siempre visible | desde (8, 168) | `box` |
| Texto y flecha | desde (16, 176), dos líneas de 16; la flecha, en (226, 196) | `next-bright`, `next-dark` |

- **Las regiones, las sombras y las líneas no se pintan: se restan.** El color de su PNG es cuánto le quitan a cada canal del mapa. Donde hay una línea cuenta solo la línea, y la región o la sombra quedan detrás. Por eso las líneas se ven rojizas sobre una región iluminada.
- **Bordes.** Las primeras ocho líneas del mapa y las últimas seis se oscurecen hacia el negro (`topEdge`, `bottomEdge`). También oscurecen los retratos y los marcadores.
- **Orden.** Los retratos van delante de los marcadores. Entre los del mismo tipo, va delante el de espacio más alto.
- **La caja** tiene sus dos primeras filas en negro en el original (`hiddenRows`), porque ahí la consola cambia de capa. No comparte marco con los diálogos: tiene uno propio. Su letra tampoco usa los mismos colores.

## Qué hace cada paso

| Paso u orden | Qué se ve | Tiempo |
| --- | --- | --- |
| `fadeInWorldMap` | el mapa aparece desde negro | un nivel de brillo cada 8 cuadros, 15 niveles: 2 s. No se espera: el primer texto empieza a la mitad |
| `scrollWorldMap` | el mapa se mueve hasta que ese píxel queda en la esquina de la pantalla | 1 píxel por cuadro en cada eje a la vez, así que primero va en diagonal. Se detiene un cuadro después del primer píxel |
| `highlightRegion`, `highlight` | la región pasa a verde azulado: se le quita rojo | 48 pasos de 2 cuadros, de 0 a 15 (`light`) |
| `endHighlight` | vuelve a la normalidad por los mismos pasos | 96 cuadros |
| `showMarker` | los dibujos aparecen de a uno, en orden | uno cada 8 cuadros (`pieceTicks`) |
| — su sombra | cuando están todos, se enciende y se apaga sola | 1,8 s, [abajo](#la-sombra-de-un-marcador) |
| `hideMarker` | el marcador desaparece de golpe. Su sombra sigue | — |
| `fadeInMapPortrait` | el retrato aparece casi blanco y toma sus colores | 16 pasos de 4 cuadros |
| `fadeOutMapPortrait` | hace lo contrario y desaparece | 16 pasos de 2 cuadros |
| `clearNarration` | borra el texto y apaga de golpe la región o la sombra. La caja queda vacía | — |
| `fadeOutWorldMap` | se oscurece todo y sigue la tarjeta del capítulo | un nivel cada 2 cuadros: medio segundo |

Detalles que DAN-143 necesita:

- **Una sola luz.** La región y la sombra usan la misma capa. Mostrar cualquier marcador quita la región, aunque sea el 7, que no tiene sombra.
- **La sombra tiene su lugar propio**, en píxeles de la pantalla. No se cuenta desde el marcador.
- **Si el marcador se oculta antes de completarse**, su sombra no se enciende. Sale del código, y en el prólogo no pasa.
- **Los pasos dependen de un contador global**, no de cuándo empezó el efecto. El primer paso puede durar menos que los demás.
- **Los retratos** nunca bajan de un mínimo en cada canal, que baja de 20 a 0 (`portraitFade.floors`).
- **Los castillos brillan**: el PNG tiene 16 colores en fila, y cada uno dura 4 cuadros. Los puntos del camino no cambian.
- El original se demora un cuadro o dos más cuando descomprime un retrato, una región o una sombra. No está en los datos.

### La sombra de un marcador

El original cuenta 19 pasos para encender y 19 para apagar, no 16:

1. En el primero no cambia nada.
2. En los 16 siguientes el color avanza en partes iguales y sin decimales: lo que falta, dividido por los pasos que quedan.
3. En los dos últimos no cambia nada.

Cada paso dura 4 cuadros al encender y 2 al apagar. Medido en Mesen: unos 72 cuadros desde que el marcador está completo hasta que pasa a apagarse, y 37 más. La sombra se queda en su punto más alto unos 10 cuadros.

### El texto en la caja

Medido en Mesen, con las dos ROMs:

| Orden | Qué se ve | Tiempo |
| --- | --- | --- |
| letra | aparece una | 3 cuadros, sin importar la velocidad elegida en las opciones |
| `newLine` | si queda una línea libre, sigue en ella sin mover nada. Si no, el texto sube 16 píxeles y se pierde la línea de arriba | 8 cuadros en los dos casos. Sube de a 2 píxeles |
| `scroll` | el texto sube hasta que la caja queda vacía | 24 cuadros, de a 2 píxeles: son tres líneas de 8. La primera letra nueva aparece 26 cuadros después del primer movimiento |
| `pause` | nada | los cuadros que diga |
| `waitForInput` | la flecha: oscura 12 cuadros y clara 20 | hasta pulsar A o B |

En japonés, el texto siempre se borra con `scroll` antes de una tercera línea. En inglés no: hay hasta seis `newLine` seguidos.

Las órdenes del mapa dentro de un texto (marcadores, retratos y regiones) no detienen el texto: la letra siguiente sale mientras el efecto avanza. Los pasos de la narración, en cambio, esperan en cada `waitForScene` a que termine el movimiento de la cámara, la pausa o el texto. Los demás efectos no se esperan.

### Botones

| Botón | Qué hace |
| --- | --- |
| Start | salta toda la narración, en cualquier momento, también mientras aparece el mapa. La oscurece igual que al final y sigue la tarjeta del capítulo. No sirve si se pulsa otro botón en el mismo cuadro |
| A o B | pasa al texto siguiente, solo cuando está la flecha. **No acelera el texto** |
| Los demás | nada |

Start, A, B, X, Y y Select se probaron en Mesen con la ROM japonesa. Los demás, y Start junto con otro, según el código.

### Cuánto dura

Si se pulsa A apenas aparece la flecha, unos 6060 cuadros (1 min 41 s) en japonés. En inglés los textos son más largos: unos 11 090 cuadros (3 min 5 s).

## Qué parte del mapa se ve

La cámara va entre x 144 y 528, e y 368 y 576. El continente ocupa de (144, 224) a (872, 848), y el resto es papel liso del mismo color.

- **El mapa alcanza para pantallas anchas.** En el peor caso sobran 152 píxeles a la izquierda y 247 a la derecha. Una pantalla de 16:9 con la misma altura necesita unos 80 por lado.
- **Las regiones no.** Su dibujo solo cubre la pantalla del original, y está cortado en los bordes: Grannvale en los cuatro, Agustria arriba, a la derecha y abajo, y Verdane a la derecha y abajo. En una pantalla ancha se vería el corte. DAN-143 tiene que limitar el mapa al ancho original, disimular el borde o completar la región, y es decisión del autor.
- Los marcadores y retratos están en píxeles de la pantalla. Para fijarlos al mapa hay que sumarles la cámara.

## Qué cambia el parche en inglés

Solo el mapa: Project Naga vuelve a dibujar los nombres, como *Grannvale* por *Grandbell*. Son 1702 píxeles distintos. Todo lo demás es igual, también los tiempos, y se saca de la ROM japonesa. Los textos ya los extrajo DAN-119.

En el mapa inglés falta un píxel, el (519, 569), que queda transparente en el PNG. Ahí se ve el color de la región o de la sombra tal como está, sin restarlo, y si no hay ninguna, negro.

## Los demás capítulos

El mapa, las líneas, la caja, los tiempos y los dibujos de los marcadores sirven para todos. El extractor lee las regiones y los marcadores que usa la narración que recibe. Hoy es la del prólogo: 3 de 11 regiones y 11 de 48 marcadores. Una prueba comprueba que puede leer los demás, pero no se compararon.

Para M5 faltaría extraer las narraciones de los otros capítulos y la del epílogo, y la orden que mueve un retrato (`$85`), que el prólogo no usa.

## Qué se eligió

- **El mapa con todo encima, una imagen por paso.** Fácil de mostrar, pero no permite mover la cámara ni animar nada.
- **Las líneas ya restadas del mapa.** Un archivo menos, pero sobre las regiones se verían mal.
- **Capas sueltas, y los efectos como números (elegida).** Como en la pantalla de título. Cada imagen se usa tal como está, y lo que se resta se guarda como lo que se resta.

## De dónde sale cada valor

| Qué | Dónde |
| --- | --- |
| Mapa | lo dicen las instrucciones que lo cargan: `$80/B61E`, `$80/B4C6` y `$80/B4E2`. Son `$D05673`, `$D10E19` y `$D1173E`, y en la inglesa, `$410010`, `$414EC0` y `$413800` |
| Regiones, sombras y caja | gráficos en `$D13D09`; las rutinas de cada región, en `$8B/8903`; la caja, en `$D97940` |
| Líneas | gráficos en `$D1432E` y mapa en `$D96C00` |
| Marcadores y flecha | gráficos en `$D14375`; las listas de dibujos, en `$8B/8740` |
| Sombras de los marcadores | colores según `$8B/8538`; lugares en `$8B/85FF` y `$8B/865F` |
| Paletas | `$8C/DC00` a `$8C/DE3F` |
| Niveles de la región y mínimos de los retratos | `$8B/9057` y `$8B/8FBD` |
| Tiempos, bordes y lugares | en las instrucciones de cada rutina, y se comprueba que sean las esperadas |

Un valor desconocido detiene la extracción. Un número está escrito en el extractor, porque sale de cómo el código espera a la consola: los bordes empiezan dos líneas después de lo que dice su lista.

## Versión de los datos

`FormatVersion` sigue en 10, porque el juego aún no lee estos datos. La sube DAN-143. Los archivos que ya se extraían salen idénticos: se compararon los 433.

## Qué se comparó

Con el **juego en Mesen**, la narración completa, cuadro a cuadro, armada con lo extraído:

| | ROM japonesa | ROM inglesa |
| --- | --- | --- |
| Cuadros, todos los de la narración | 6386 | 11 444 |
| Píxeles | 366,2 millones | 656,2 millones |
| Diferencias | ninguna | ninguna |

- De la captura se toma en qué cuadro corre cada orden y avanza cada efecto, dónde está la cámara (se comprueba que los dos ejes avancen a la vez y cuánto tarda), y cuándo se ve la flecha. Lo demás sale de los datos.
- **Las letras no se comparan**, porque la letra pixelada quedó fuera por decisión del autor. Se comprueba que tengan los tres colores extraídos.
- **La línea bajo el mapa** (y = 168) muestra un resto de la sombra en dos marcadores. Es un defecto del original: la comparación lo reproduce, y no está en los datos.

Con el **desensamblado**: las 15 imágenes y todos los valores de `world-map.json`. El mapa inglés no está ahí, porque ese proyecto dibuja el suyo, y se arma otra vez desde la ROM.

**Sin comparar:** la música, que no es de este ticket. El «sonido 225» del guion no es un sonido, sino la orden de bajarla: lo explica [el spec de DAN-143](2026-12-29-narracion-en-el-juego.md), que también extrae la letra y la compara.
