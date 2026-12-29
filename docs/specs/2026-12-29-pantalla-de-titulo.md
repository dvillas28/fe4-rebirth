# Gráficos y música de la pantalla de título (DAN-171)

Saca de la ROM la pantalla de título del original, sus canciones y sus tiempos. Es el material de DAN-167. **No cambia el juego.**

Los datos quedan en `extracted/title` (los PNG y `title.json`) y en `extracted/audio`. El formato está en [TitleData](../../src/Fe4.Core/Data/TitleData.cs).

## Qué hace el original

Los tiempos son en cuadros, a 60 por segundo. Se midieron en Mesen con la ROM japonesa, y la inglesa hace lo mismo.

```
encender ─► logo de Nintendo ─► presentación ─► título ─► demostración ─┐
                                     ▲  │ Start     │ Start              │
                                     │  └─► título ─┴─► menú de partidas │
                                     └───────────────────────────────────┘
                                 (con Start, la demostración va directo al título)
```

| Momento | Qué se ve | Qué suena | Cuánto dura | Start |
| --- | --- | --- | --- | --- |
| Logo de Nintendo | aparece y brilla | `title-flash` | 1,6 s. La presentación empieza a los 4 s de encender | ver abajo |
| Presentación | ocho escenas ilustradas con textos | `title-intro`, y desde el cuadro 4366, `title-intro-end` | 5913 cuadros (98 s) | va al título ya armado, con el sonido `accept` |
| Se arma el título | el logo se forma sobre la última escena (abajo) | `title-name` cuando el logo se pone blanco | 378 cuadros (6 s) | hasta el cuadro 6252, igual que en la presentación. Del 6253 al 6275 no hace nada |
| Título | quieto | sigue `title-intro-end` | 870 cuadros (14 s), y se oscurece en 118 | desde el cuadro 6276, lleva al menú de partidas |
| Título, tras saltar | ya armado; aparece desde negro | `title`, desde el principio | 1054 cuadros (17,5 s), con sus fundidos | desde el cuadro 1, lleva al menú de partidas |
| Salida | el logo se desvanece y queda el fondo | `title-fade` | 49 cuadros | — |
| Demostración | créditos, batallas y conversaciones | no se revisó | no se midió | según el desensamblado, vuelve al título ya armado |

- **En el logo**, pulsar Start no hace nada. Si ya está apretado cuando el logo se prepara, va al menú de partidas. Si sigue apretado cuando termina, abre el título ya armado, sin presentación.
- **Solo sirve Start.** Ningún otro botón salta ni confirma: el código solo mira ese. Mientras se carga una canción, Start no responde.
- **No dice «Pulsa Start».** El título no tiene ese texto ni un menú.
- **Si nadie pulsa nada**, viene la demostración, y después la presentación otra vez.
- **Al saltar**, la pantalla queda negra cerca de 1,4 s mientras carga la canción.
- La demostración depende de las escenas de combate (DAN-72). Está fuera de este ticket, igual que las ocho escenas, que van en DAN-186.

### Cómo se arma, después de la presentación

| Cuadro | Qué pasa | Valores |
| --- | --- | --- |
| 5913 | el nombre aparece, sumado al mar de la última escena | sus canales suben de a 1 cada 3 cuadros |
| 5957 | se pone blanco y toma sus colores | de a 1 cada 2 cuadros |
| 6033 | baja a su lugar | 32 píxeles, 1 cada 4 cuadros |
| 6153 | aparece el subtítulo, todo de un azul oscuro, y toma sus colores. Baja junto con el nombre los últimos 2 píxeles | de a 1 cada 4 cuadros |
| 6233 | la espada entra desde la izquierda, con una estela | 19 lugares, uno por cuadro. La estela va 3 cuadros detrás, y otra, 7 u 11 |
| 6240 | el fondo entra por los dos lados y se junta al centro | 16 píxeles por lado en cada cuadro |
| 6259 | aparecen ™ y ©, y una luz cruza las letras | 32 cuadros, de a 12 píxeles |
| 6260 a 6281 | el emblema azul se dibuja en once trazos | uno cada 1 a 3 cuadros |
| 6291 | aparece la sombra de las letras, y se aclara mientras se separa | 16 cuadros: resta de 21 a 6, y se mueve 4 píxeles en diagonal |
| 7161 | se oscurece | `fadeOut` |
| 7327 | empieza la demostración | |

Tras saltar no hay nada de esto: el título aparece completo (`fadeIn`), la luz cruza en el cuadro 58 y la sombra aparece en el 90.

Cada cosa se ve dos cuadros después de lo que dice la tabla. El fundido de entrada y el ™ esperan dos más, mientras el original carga.

`title-intro-end` está anotada en el cuadro 4338, pero la lista del original la pone después de otra entrada con un cuadro mayor, y por eso empieza en el 4366. Se oye casi un segundo después, cuando termina de cargarse.

## Qué se eligió

- **Una imagen del título completo.** Lo más fácil de mostrar, pero el emblema del proyecto no podría reemplazar al logo.
- **Capas más todos los registros de la consola.** Fiel, pero DAN-167 tendría que rehacer el trabajo de la consola.
- **Partes sueltas con su lugar, y los efectos como números (elegida).** Cada parte es un PNG. `title.json` dice dónde va, cuándo entra y cómo cambia.

`title-intro-end` y `title` son la misma pieza: la segunda empieza en la tercera parte de la primera. Se guardan las dos, porque cada una empieza en un lugar distinto.

## Las partes

De atrás hacia adelante:

| Imagen | Qué es | ROM |
| --- | --- | --- |
| `background` | los jinetes. Es el mismo fondo de la pantalla de guardar (`screens/save`) | japonesa, igual en la inglesa |
| `shadow`, `shadow-trade-mark` | la sombra de las letras. Oscurece el fondo y el emblema, pero no la espada | cada una la suya |
| `emblem-1` a `emblem-11` | el emblema azul, en trazos. El primero va delante | japonesa, igual en la inglesa |
| `sword`, `sword-trail` | la espada y su estela | japonesa, igual en la inglesa |
| `name` | «Fire Emblem» | cada una la suya |
| `subtitle` | el subtítulo, con su placa | cada una la suya |
| `trade-mark`, `copyright` | ™ y © 1996 Nintendo | cada una la suya |
| `light` | la luz que cruza las letras. Se suma a sus colores | cada una la suya |

Las de la ROM inglesa terminan en `-english`. Con las dos ROMs salen ambas, y DAN-167 elige. El parche solo redibuja las letras, su sombra y su luz, y también los textos de las escenas. Las paletas y todo el sonido son iguales en las dos ROMs.

**El emblema del proyecto.** `name` y `subtitle` se pueden quitar sin tocar lo demás. Hay que quitar también `shadow` y la luz, porque tienen la forma de las letras. La sombra incluye la de ©.

**Pantallas anchas.** Ninguna parte se puede repetir ni agrandar sin costura. A los costados el fondo llega casi a negro, de 0 a 3 de 31, así que basta con seguir en negro. Arriba y abajo no: el dibujo se corta.

## De dónde sale cada valor

| Qué | Dónde |
| --- | --- |
| Letras | gráficos en `$F55B0E` y mapa en `$F57599`. En la inglesa, `$430000` y `$4224D0`, que se leen de las instrucciones que los cargan (`$95/EE77`, `$95/EEAF`) |
| Luz y sombra | gráficos en `$F57765` y mapas en `$F57B55` y `$F57C2D`. En la inglesa se leen de `$95/EF58`, `$95/EF81` y `$95/EFAA` |
| Espada y emblema | gráficos en `$F57E44`, y sus sprites en `$99/FEAC` |
| Fondo | `$9C/8000`, `$9C/BBB7` y `$9C/BFA1` |
| Paletas | `$E0/26C3` a `$E0/2769` |
| Cuándo pasa cada cosa | `$97/EC63` (tras la presentación), `$97/F12D` (al saltarla) y `$97/F15D` (salida) |
| Fundidos | `$97/F57D` y `$97/F5C7` |
| Camino de la espada | `$99/FF48` |
| Cambios de color | `$99/FDC5`, `$99/FDCD`, `$99/FDD5`, `$99/FE18` y `$99/FE20` |
| Caída, luz y sombra | en las instrucciones `$95/EE14`, `$9B/FA4B`, `$9B/F66B`, `$9B/F6B4`, `$9B/F6EC` y `$95/F426`. La luz inglesa, en `$42/2B80` |

Un valor distinto del esperado detiene la extracción, sea una instrucción, una rutina o un color. Las rutinas de las siete primeras escenas se pasan por alto a propósito, porque sus gráficos y efectos van en DAN-186. De esa parte solo se exigen la canción y el sonido `title-weapons`. Dos números están escritos en el extractor, porque salen de cómo el código copia y no de un dato: los 16 píxeles por cuadro del fondo y las tres estelas de la espada.

## Música y sonidos

| Archivo | Canción o sonido | Se repite |
| --- | --- | --- |
| `title-intro` | 1 | no: termina a los 74 s |
| `title-intro-end` | 2 | cada 45,4 s. El original vuelve al segundo 61,3, y el archivo, al 63,0 |
| `title` | 3 | cada 45,4 s. El original vuelve al segundo 30,3, y el archivo, al 31,0 |
| `title-name` | efecto `$13` del segundo canal (`$9B/FBB8`) | no |
| `title-weapons` | efecto `$05` del segundo canal (`$9B/FBB0`), cuando las armas de los cruzados se van. Es de las escenas | no |

El archivo vuelve un poco después para unir el sonido donde no se note. Como dura lo mismo, se oye igual.

`title-fade`, `title-flash` y `accept` ya se extraían. Suenan igual con los instrumentos del título.

Estas canciones no tienen orden de inicio: el controlador de sonido las empieza solo al terminar de cargarlas. La biblioteca de conversión descarta la primera décima de segundo después de cargar, y se perdería el comienzo. Por eso el extractor guarda aparte ese aviso y las inicia con una orden. El resultado es el mismo, y `native/spc` no cambia.

Los archivos suman 34 MB a `extracted/audio`, que tenía 96.

## Versión de los datos

`FormatVersion` no cambia, porque nada usa todavía estos datos. Lo sube DAN-167. Mientras tanto, para tenerlos hay que volver a extraer.

## Qué se comparó

Con el **juego en Mesen**, cada cuadro y cada píxel, armando la pantalla con lo extraído:

| | ROM japonesa | ROM inglesa |
| --- | --- | --- |
| Saltando la presentación: aparición, luz, sombra y salida | 192 cuadros | 192 cuadros |
| Después de la presentación, desde que el nombre se pone blanco | 552 cuadros | 552 cuadros |
| Píxeles comparados | 29 204 802 | 28 087 631 |
| Diferencias | ninguna | ninguna |

- **Un píxel queda fuera** en la inglesa, el (128, 124). En esa línea hay 36 baldosas de sprites, y la consola dibuja 34, así que falta un trozo de la espada. En la japonesa lo tapa una letra.
- **Hasta que el fondo cubre la pantalla**, solo se compara lo que está sobre la última escena de la presentación.
- **La canción del título** se repite en el juego cada 2723 o 2724 cuadros, y en el archivo cada 2723,4. Se midieron dos vueltas con cada ROM.
- **Start** se probó pulsándolo en varios momentos, con la ROM japonesa. Lo hizo quien revisó el cambio.

Con el **desensamblado**: las 27 imágenes de las dos ROMs y todos los valores de `title.json`. También las canciones y los sonidos, muestra por muestra, convertidos con la misma biblioteca.

**Sin comparar:**

- los 44 cuadros en que el nombre aparece sumado al mar, porque el mar es de las escenas. Sus tiempos sí están comparados con el desensamblado;
- el sonido con una grabación del juego. Se compararon los registros de la consola y cuándo cambia de parte la canción;
- dónde se repite `title-intro-end` en el juego, que nunca llega a esa parte. Usa la misma secuencia que `title`;
- si la canción sigue sonando en el menú de partidas, y cuánto dura la demostración.
