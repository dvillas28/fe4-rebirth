# La historia de Jugdral y la tarjeta del capítulo en el juego (DAN-183)

Una partida nueva empieza con la historia de Jugdral y la tarjeta del capítulo, y después aparece el mapa. Usa el material de [DAN-181](2026-12-29-historia-y-tarjeta-del-capitulo.md), donde está qué hace el original y cómo se midió. La narración que va entre las dos es de DAN-143.

## Decisiones del autor

Aprobó una muestra dentro del juego, en inglés y en japonés, en 16:9, 21:9 y una ventana pequeña:

1. La historia usa la letra original, con su tono que cambia. La actual se lee mejor, pero no combina con el papel.
2. A los lados del papel sigue el negro, como en el título. Agrandarlo hasta llenar el ancho corta a los jinetes.
3. Las líneas de la tarjeta parten a la distancia del original, hasta 70 píxeles de su lugar, y no desde los bordes de la ventana. El color liso llena la ventana.
4. La tarjeta se puede saltar. **Es distinto del original**, que obliga a verla completa.
5. Se saltan como los diálogos: M o F, Start o Back, o el botón *Skip* con el mouse.

## Qué hace el original y qué se hizo

| Original | Aquí |
| --- | --- |
| La historia sigue a la pantalla de guardar, que tiene el mismo papel | Viene del título, así que aparece desde negro en los 16 cuadros en que el papel espera |
| La canción se pide al elegir, y el papel empieza a subir 23 cuadros después, porque la consola carga | Se pide con el primer cuadro, y el papel sube después de los 16 de espera |
| El papel sube 863 píxeles en 1728 cuadros, queda quieto 128 y se oscurece | Igual, cuadro a cuadro. Las nubes parten del origen de su imagen: en el original, su lugar depende de cuánto estuvo abierto el menú |
| Start salta la historia. Si todavía sube, la música baja; al final, sigue hasta que la reemplaza otra | Igual, con los botones de la decisión 5 |
| Queda negro mientras carga la narración, y otros 21 antes de la tarjeta con la japonesa, o 26 con la inglesa | Solo 21, porque la narración no está |
| La tarjeta entra en 142 cuadros, se queda 200 y se va en 105, con `chapter-intro` desde el primero | Igual |
| No se puede saltar la tarjeta | Al saltarla, se oscurece un nivel por cuadro, como la historia, y la canción sigue |
| `wave` se suma a lo que la memoria tenía, y corre ocho líneas de la textura | Se usa lo que dice la ROM. La textura parte del origen de su imagen: en el original depende de cuánto lleva encendida la consola |
| En la inglesa, las líneas que entran por la derecha se cortan en el borde | Se ven enteras, porque hay más pantalla. Pasa en los primeros cuadros, casi negros |
| El mapa carga en negro durante 57 cuadros con la japonesa, o 45 con la inglesa | Aparece enseguida: ya está cargado |

Los tiempos en negro se midieron en Mesen por el brillo de la consola, con las dos ROMs, viendo la narración completa y saltándola.

`chapter-intro` sigue durante la primera escena del mapa, como antes.

Cargar una partida va directo al mapa. Ver las pantallas o saltarlas deja la misma partida, con los mismos números aleatorios: la batalla está lista desde antes, y no empieza hasta que terminan.

## Enfoques

1. **Pintar cada cuadro en C# con las cuentas de la consola, y mostrarlo como una imagen (elegido).** Da exactamente los colores del original y se prueba sin abrir Godot. Son unos 60 000 píxeles por cuadro.
2. **Un *shader*.** Gasta menos procesador, pero solo se puede comprobar con una ventana, y redondea según la tarjeta gráfica.
3. **Una secuencia de imágenes o un video.** Ocupa mucho más y no se adapta a la ventana.

## Diseño

Todo está en `game/Opening`.

- `ChapterOpening` muestra las pantallas una tras otra, por encima del mapa. Cada una va de negro a negro y pide su canción al empezar, así que no depende de la anterior.
- `OpeningScreen` es lo común: el tiempo, la imagen y su lugar en la cuadrícula de `PixelGrid`. `HistoryScreen` y `CardScreen` son las dos que hay.
- `HistoryTimeline` y `CardTimeline` dicen dónde está cada cosa en cada cuadro. `HistoryPainter` y `CardPainter` la pintan. No usan Godot.
- **La narración (DAN-143)** es otra `OpeningScreen`. Se agrega en `ChapterOpening.Open`, entre la historia y la tarjeta, donde lo dice un comentario. El paso a negro de la historia y la espera antes de la tarjeta ya están.
- **Otros capítulos (M5).** `Open` recibe el número del capítulo y si va la historia, que el original solo muestra en una partida nueva. Falta extraer sus tarjetas y sus canciones. Una canción desconocida da un error antes de empezar.
- **Pulsar de más.** Cada pantalla, y también el mapa, ignora los botones hasta la primera pausa de 0,35 s, como el menú del título. Quien salta la historia con prisa no salta la tarjeta ni la primera conversación.
- **Alto de la ventana.** Si caben más de 224 líneas, se ve por más tiempo lo que ya subió, y nada aparece antes de tiempo. Si caben menos, se corta arriba y abajo.
- **Errores.** Los archivos se abren también al empezar el juego, para avisar de uno dañado antes de jugar. Al elegir *New game* se abren otra vez, también las dos canciones: si alguno falla, el título sigue y lo dice.
- Las pruebas que solo quieren llegar al mapa usan `ChapterOpening.End`.

## Versión de los datos

`FormatVersion` sube a 11. Quien ya jugaba ve la pantalla que pide las ROMs, y sus partidas y ajustes no se tocan.
