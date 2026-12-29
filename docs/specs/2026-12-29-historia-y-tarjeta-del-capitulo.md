# Historia de Jugdral y tarjeta del capítulo (DAN-181)

Saca de la ROM las dos pantallas que el original muestra alrededor de la narración, al empezar una partida nueva. Es el material de DAN-183. **No cambia el juego.**

Los datos quedan en `extracted/opening` (los PNG y `opening.json`) y la canción, en `extracted/audio/jugdral-history.wav`. El formato está en [OpeningData](../../src/Fe4.Core/Data/OpeningData.cs).

## Qué hace el original

```
Partida nueva ─► historia ─► negro ─► narración sobre el mapa ─► negro ─► tarjeta ─► negro ─► mapa del capítulo
                    │ Start             ▲        │ Start                    ▲
                    └───────────────────┘        └──────────────────────────┘
```

Los tiempos son en cuadros, a 60 por segundo. Se midieron en Mesen con las dos ROMs, y son iguales, salvo lo que cada una tarda en cargar con la pantalla en negro.

| Momento | Qué se ve | Cuánto dura | Qué suena |
| --- | --- | --- | --- |
| Se elige partida nueva | desaparece el menú. El fondo no cambia | 24. De ellos, 16 son la espera del original (`startTicks`), y el resto, lo que tarda en cargar | se pide `jugdral-history` |
| Historia | el papel sube con el texto | 1727 o 1728 (29 s), según si empieza en un cuadro par | `jugdral-history`, que no se repite: dura 31,6 s |
| Final de la historia | quieto | 128 (`holdTicks`) | termina la canción |
| Paso a la narración | sigue quieto 13 cuadros, se oscurece en 15 y queda negro 75, o 76 con la inglesa | 103 o 104 | se pide `world-map` |
| Narración | es de DAN-142 y ya está en `prologue-narration.json` | la del jugador | `world-map` |
| Paso a la tarjeta | el mapa se oscurece en 31 cuadros. Queda negro 21 con la japonesa y 26 con la inglesa, se salte o no la narración | 52 o 57 | sigue `world-map` |
| Aparece la tarjeta | las líneas de las letras entran por los dos lados y se juntan. Su color aparece al final | 142 (`fadeIn`) | se pide `chapter-intro` en el primer cuadro |
| Tarjeta | quieta, salvo la textura de las letras | 200 (`holdTicks`) | `chapter-intro` |
| Se va | se oscurece | 105 (`fadeOut`) | `chapter-intro` |
| Mapa del capítulo | negro mientras carga, y aparece | 57 en negro con la japonesa y 45 con la inglesa. Lo midió DAN-183: antes decía 27 | la del turno |

El paso a la narración es la frontera con DAN-142: hasta que la pantalla queda negra se ve la historia, y desde ahí es suyo.

### Botones

| Dónde | Qué hace |
| --- | --- |
| Historia, mientras sube | **Start** la salta entera: la música baja de volumen y empieza el paso a la narración |
| Historia, en el final | **Start** corta la espera. La música no baja: la reemplaza la siguiente |
| Los primeros 24 cuadros | ninguno |
| Narración | **Start**, sin otro botón a la vez, la salta entera y pasa a la tarjeta |
| Tarjeta | **ninguno**. No se puede apurar ni saltar |

En la historia, ningún otro botón hace algo, y nada la acelera. El original tiene una rutina para saltar la tarjeta (`$91/D6E3`), pero nada la usa.

En Mesen se probó Start mientras sube la historia, en los primeros cuadros y en la narración, los otros once botones en la historia, y los doce en la tarjeta. Cortar la espera del final con Start, que la narración pida Start sin otro botón y lo que pasa con la música al saltar salen del desensamblado. L, R, Select y Start a la vez reinician la consola, como en todo el juego.

### ¿Se ven otra vez?

| Caso | Historia | Narración y tarjeta | Cómo se sabe |
| --- | --- | --- | --- |
| Partida nueva | sí | sí | Mesen |
| Cargar una partida guardada en el mapa | no | no | Mesen |
| Pasar al capítulo siguiente | no | sí, las de ese capítulo | desensamblado |
| Cargar una partida guardada entre dos capítulos | no | sí, las del capítulo que empieza | desensamblado |

## Cómo están hechas

### Historia

De atrás hacia adelante:

| Imagen | Qué es |
| --- | --- |
| `history-paper` | el papel completo, de 256 × 1088. Sus primeras 224 líneas son la pantalla de guardar (`screens/save`), con los jinetes |
| `history-text`, `history-text-english` | las letras y los años, del mismo tamaño que el papel. Van encima, en el mismo lugar |
| `history-clouds` | no se ve como imagen: se **resta** de las letras, según en qué parte de la pantalla están. Les da un tono que cambia mientras suben |

- El papel y el texto suben 1 píxel cada 2 cuadros, hasta 863. La última línea del papel no llega a verse.
- Las nubes suben 1 píxel por cuadro, y solo mientras se mueve el papel. Su lugar inicial depende de cuánto estuvo abierto el menú, así que cualquiera es fiel. Al oscurecerse, vuelven de golpe al origen de la imagen.
- Las letras llegan ya dibujadas desde abajo. No se escriben de a poco.

`lines` tiene además cada línea como texto, con su año y su lugar, por si DAN-183 usa otra letra.

### Tarjeta

Solo se ven las letras, sobre un color liso casi negro (1, 0, 0 de 31). A sus colores se les **suma** `card-texture`, una textura café que sube 1 píxel cada 2 cuadros. No hay ningún fondo ondulante: la textura solo se ve dentro de las letras y en su contorno.

Para armar el cuadro `n` de `fadeIn`:

1. Quitar `shade[n]` a cada canal de las letras.
2. Mover cada línea de la pantalla según `slide`: empieza a esa distancia y se acerca 1 píxel por cuadro. En el primer cuadro, todavía negro, ya se acercó 2.
3. Sumar la textura, que no se mueve con las letras. En cada línea está corrida `wave` píxeles a la izquierda.
4. Oscurecer todo según `brightness[n]`, de 0 a 15.

En la inglesa, el nombre ocupa dos líneas de texto, y casi toda la primera queda fuera de la zona que se desliza: «Prologue» aparece en su lugar y el título entra por los lados.

**La memoria de la consola cambia ocho líneas.** El original no escribe `wave`: lo suma a lo que esa memoria tenía de antes. Por eso, en 8 de las 224 líneas, la textura está corrida entre 4 y 33 píxeles más. Es un descuido del original, sale igual en las dos ROMs, saltando o no la narración, y casi no se nota. Se extrae lo que dice la ROM, y la comparación usa y muestra lo que había en la memoria. En otros capítulos podría ser distinto.

El [desensamblado](https://github.com/oliverwstein/FireEmblem4Disassembly) dice que `wave` mueve la textura hacia arriba o abajo. No es así: la tabla se escribe en el registro `$210F`, que la mueve a los lados. Mesen lo confirma.

## Qué cambia el parche en inglés

| | Japonesa | Inglesa |
| --- | --- | --- |
| Texto de la historia | texto, con la letra de los diálogos | **dibujos**, hechos con la letra inglesa. El extractor los lee y los guarda también como texto |
| Título de la historia | «JUGDRAL CHRONOLOGY» y «ユグドラル大陸史» | «THE JUGDRAL CHRONOLOGY» |
| Letra del título y de los años | la de los menús | otra, propia |
| Reparto de las líneas | — | varias cambian de fila. El largo total es el mismo |
| Nombre del capítulo | dibujo de una línea, «序章 聖騎士誕生» | dibujo de dos, «Prologue / Birth of a Crusader» |
| Papel, nubes, textura, colores, tiempos y música | — | iguales |

La fuente inglesa dibuja igual la «I» y la «l». En la historia solo importa en «Isaach», y se resuelve con una regla: en inglés, una «l» al empezar una palabra siempre va seguida de una vocal.

## Pantallas anchas

| | Ancho | Alto |
| --- | --- | --- |
| `history-paper` | no se repite, pero sus bordes son casi negros (hasta 2 de 31), así que basta con seguir en negro | desde la línea 224 hasta la 983 se repite cada 64 (`rows`). Los jinetes y el borde de abajo, no |
| `history-clouds` | se repite cada 256 | igual |
| Tarjeta | el color liso llena cualquier tamaño. Las letras van centradas en 256 × 224 | igual |
| `card-texture` | se repite cada 256, aunque solo hace falta donde hay letras. En la tarjeta inglesa, las líneas que entran por la derecha se pasan hasta 7 píxeles del borde en los primeros cuadros, casi negros: el original las corta en 256 | se repite cada 256 |

En una pantalla más alta que 224 se vería más papel a la vez: el recorrido de 863 está calculado para 224.

## Las tarjetas de los demás capítulos

**Salen sin trabajo nuevo.** Las doce usan las mismas tablas, y `CardExtractor` recibe los números de capítulo: agregar uno es agregar su número en `OpeningExtractor`. Una prueba lee las doce con las dos ROMs. Se miraron, pero no se compararon con el juego.

Cada capítulo cambia el nombre, cuánto se queda (de 180 a 210 cuadros) y la canción. El último no pide ninguna canción. La única que ya se extrae es la del prólogo, que también usa el capítulo 7. Las demás son de M5.

## Qué se eligió

- **Una imagen por pantalla.** No sirve: el texto cambia de color mientras sube, y las letras de la tarjeta entran por partes.
- **Capas y los registros de la consola.** Fiel, pero DAN-183 tendría que rehacer el trabajo de la consola.
- **Partes sueltas con su lugar, y los efectos como números (elegida).** Es lo mismo que en el título. Los fundidos van cuadro a cuadro, para no repetir en el juego la división con la que el original cambia los colores.

El texto va como dibujo y como texto, porque la letra de la historia la decide el autor en DAN-183.

## De dónde sale cada valor

| Qué | Dónde |
| --- | --- |
| Papel | `$9C/8000`, `$9C/BBB7` y `$9C/BFA1`, que son de la pantalla de guardar, y las filas de `$91/B546` |
| Nubes | `$9C/BB20`, con los colores de `$91/BA7C` |
| Filas de la historia | `$91/B34C`: qué fila del papel, qué año y qué texto |
| Textos | japoneses desde `$8D/9CB8`. Ingleses, un registro cada uno desde `$91/FB00`, y sus dibujos desde `$46/0000` |
| Letra japonesa | dibujos en `$92/8000`, anchos en `$91/9971` y qué pares se acercan, en `$91/9E71` y `$91/A1A5` |
| Título y años | `$C0/0A2B` y `$91/B2D3`. En la inglesa, `$44/F000` y `$91/FAE0` |
| Nombres de los capítulos | `$DD/3FA6` y `$DD/629E`. En la inglesa, `$43/14F0` y `$42/5A10`, que se leen de las instrucciones que los cargan |
| Textura | `$DD/20A0` y `$DD/2D90` |
| Colores de la tarjeta | `$DD/7EB0` |
| `wave` y `slide` | `$91/F9AD` y `$91/FA27` |
| Canción y tiempo de cada capítulo | `$91/F7B7` y `$91/F872` |
| Canción de la historia | guion 4 (`$F7/988A`), con la lista `$F7/A68C`. Empieza con el comando `$C8`, como decía la nota de DAN-171 |
| Los demás tiempos | en las instrucciones de `$91/E6D8`, `$91/B164`, `$91/F75F` y `$91/F89F` |

Un valor distinto del esperado detiene la extracción, sea un dato o una instrucción. Tres números están escritos en el extractor, porque salen de cómo suma el código: 1 píxel por cuadro de las nubes y de las letras de la tarjeta, y 2 cuadros por píxel de la textura. El código que los produce también se comprueba.

`DialogueFont` tenía solo las letras del prólogo. Se agregaron las 43 que usa la historia, mirando su dibujo.

## Versión de los datos

`FormatVersion` no cambia, porque nada usa todavía estos datos. Lo sube DAN-183. Mientras tanto, para tenerlos hay que volver a extraer.

## Qué se comparó

Con el **juego en Mesen**, píxel a píxel, armando cada cuadro con lo extraído:

| | ROM japonesa | ROM inglesa |
| --- | --- | --- |
| Historia: uno de cada 7 cuadros, y todos los del principio y del final, hasta que queda negra | 418 cuadros | 418 cuadros |
| Tarjeta del prólogo: todos los cuadros | 453 | 453 |
| Píxeles comparados | 49 946 624 | 49 946 624 |
| Diferencias | ninguna | ninguna |

- **Todos los cuadros**, también los que no se capturan: dónde van el papel, el texto y las nubes, y cuánto dura cada parte.
- **Botones.** Durante la tarjeta se pulsan los doce, uno por uno, y también Start con A, B, X e Y a la vez. Durante la historia, todos menos Start, uno por uno. No cambia nada. En la otra pasada, Start salta la historia y la narración.
- **Cargar una partida** guardada en el primer turno: pasa del menú al mapa, sin historia, narración ni tarjeta. Se probó una vez, con la ROM japonesa.

Con el **desensamblado**: las 5 imágenes japonesas, 691 200 píxeles, y otros 396 valores, incluidos los 32 niveles de color de cada cuadro de los fundidos. También la canción, muestra por muestra, convertida con la misma biblioteca, y 17 registros de sonido de la consola con el juego.

Con la **ROM inglesa**, sin código del extractor: cada línea de la historia se dibuja otra vez con su letra, es igual a su dibujo y está en su lugar. Del título se comparan las letras y el lugar.

Los archivos que ya se extraían salen idénticos, byte a byte.

**Sin comparar:**

- las tarjetas de los otros once capítulos con el juego;
- las seis de cada siete capturas de la historia que se omiten, porque guardarlas todas tarda varios minutos. Sus posiciones sí se comparan;
- el paso entre capítulos y una partida guardada entre dos, que salen del desensamblado;
- el sonido con una grabación del juego. Tampoco se midió cuándo calla exactamente cada canción al pasar de una pantalla a otra.
