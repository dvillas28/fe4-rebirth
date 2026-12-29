# El título del original en el juego (DAN-167)

El juego abre con la pantalla de título de [DAN-171](2026-12-29-pantalla-de-titulo.md), con el emblema de FE4 Rebirth y su música. Es la última pantalla que pasa al [estilo del original](2026-12-28-estilo-de-ventanas.md), junto con el castillo y la ciudad (DAN-184).

## Decisiones del autor

Aprobó una muestra dentro del juego:

1. El emblema del proyecto reemplaza todo el logo original: las letras, la espada y el emblema azul, porque ya trae los suyos. Quedan los jinetes, el © y la sombra, con la forma de nuestro emblema.
2. El menú aparece al pulsar un botón. Lo dice un aviso, *Press any button*. El emblema sube y el menú va abajo. Al volver de una batalla, el menú está desde el principio.
3. Los costados quedan en negro.
4. La animación empieza desde negro, donde el original muestra el nombre.

Se descartó dejar la espada y el emblema azul detrás del nuestro, porque se repiten, y poner los dos títulos juntos, porque compiten. También agrandar el fondo en pantallas anchas, porque corta a los jinetes y deja píxeles de otro tamaño.

## Qué hace el original y qué se hizo

Los cuadros se cuentan desde que empieza la presentación, como en `title.json`.

| Original | Aquí |
| --- | --- |
| El nombre aparece sobre el mar de la última escena, en el cuadro 5913 | El emblema aparece sobre negro, en el 5993 |
| Se pone blanco, con un sonido, y toma sus colores. Después baja 32 píxeles | Lo mismo, con los mismos tiempos, 80 cuadros más tarde |
| Aparecen el subtítulo, la espada y el emblema azul, y una luz cruza las letras | No hay: son del logo, o tienen la forma de sus letras |
| El fondo entra por los dos lados en el cuadro 6240 | Igual, en el mismo cuadro. El emblema termina de bajar justo entonces |
| La sombra aparece en el 6291 y se separa 4 píxeles | Igual, con la forma del emblema |
| Start salta al título armado, con el sonido `accept`. La pantalla queda negra 1,4 s mientras carga | Cualquier botón, y sin la espera ni el fundido desde negro. La sombra aparece 15 cuadros después, como al armarse solo, y no a los 90, que cuentan el fundido |
| Del cuadro 6253 al 6275, Start no hace nada | Salta igual que antes de ellos. Son 0,4 s, y parecería que el botón falló |
| Desde el cuadro 6276, Start abre el menú de partidas, con `title-fade`: el logo se apaga en 49 cuadros | Cualquier botón, con el mismo sonido: el emblema sube en 24 cuadros y se va el © |
| Si nadie pulsa nada, a los 14 s se oscurece y empieza la demostración | Se queda ahí. La demostración está fuera del ticket |
| Tras la demostración, el título aparece completo desde negro | Así se ve al volver de una batalla, con `fadeIn` |

Los 80 cuadros son los que el original ocupa en el subtítulo. Sin ellos, el emblema esperaría solo en medio de la pantalla negra.

### La música

El título original no empieza una canción: sigue `title-intro-end`, que viene de la presentación. Se midió en Mesen, con la ROM japonesa, en el controlador de sonido: la canción empieza en el cuadro 4422, que es 56 después de su orden, y pasa a su última parte en el 6286, cuando el título queda armado. Esa última parte es con la que empieza `title`.

Por eso el juego abre `title-intro-end` en el segundo 26,2 y la sube en medio segundo. Así cambia de parte en el mismo cuadro que en el original. Al saltar, empieza `title`, también como en el original.

La canción sigue con las opciones, los controles y las partidas abiertas. Termina cuando empieza una batalla, y al volver empieza otra vez.

## Enfoques

1. **Un control que dibuja cada cuadro con los tiempos de `title.json` (elegido).** Sigue los datos extraídos y se puede comprobar cuadro a cuadro.
2. **Un `AnimationPlayer` o un `Tween` por parte.** Copia los tiempos a mano, y saltar obliga a terminar cada uno.
3. **Un video o una secuencia de imágenes.** No se adapta al tamaño de la ventana.

## Diseño

- `TitleStage` es la pantalla: el fondo, el ©, el aviso y el lugar del emblema. Abre solo las dos imágenes que muestra. Su tiempo cuenta desde el comienzo de la presentación.
- `TitleEmblem` dibuja el emblema con sus efectos: luz, blanco y sombra.
- `TitleScreen` tiene el menú y las ventanas, y decide qué hace cada botón.
- **Las ocho escenas** (DAN-186 y DAN-187) entran en `TitleScreen.Open`, antes de `TitleStage.Begin`, que empieza donde termina la última.
- **Botones:** sirve cualquiera de teclado, mouse o control. No cuentan la rueda, las palancas ni Shift, Ctrl, Alt y Meta. Quien pulsa muchas veces seguidas para llegar al menú no elige nada en él: se ignora cada botón, también las flechas y la cruceta, que llega a menos de 0,35 s del anterior, hasta la primera pausa. El menú tarda 0,4 s en aparecer, así que quien lo espera puede elegir enseguida.
- **Tamaños:** el fondo usa la cuadrícula de `PixelGrid`. En ventanas bajas se corta por arriba y por abajo, como en el guardado, pero el emblema se achica y baja desde menos altura si no caben los 32 píxeles, y el © sube si el aviso del proyecto lo taparía.
- **Letras:** los avisos van en blanco con borde, porque el fondo es oscuro. El menú sigue la opción.
- **Sin la ROM inglesa** no cambia nada: el © sale de la japonesa.
- **Errores:** lo que falla al empezar o cargar se dice en un marco sobre el emblema.

`emblem.png` ahora se importa con *mipmaps*, para que no se vea dentado en ventanas pequeñas.

Como el título ya no muestra el mapa, `MapScreen.CheckFiles` abre sus dos imágenes: un archivo dañado se sigue conociendo al abrir el juego. Se quitó `alwaysFills` de la cámara, que solo usaba el título.

## Versión de los datos

`FormatVersion` sube a 9. Quien ya jugaba ve la pantalla que pide las ROMs, y sus partidas y ajustes no se tocan.
