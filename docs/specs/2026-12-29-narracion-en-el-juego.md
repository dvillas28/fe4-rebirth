# La narración del mapa del mundo en el juego (DAN-143)

Una partida nueva muestra la historia de Jugdral, la narración sobre el mapa del continente y la tarjeta del capítulo, y después el mapa. Usa el guion de [DAN-119](2026-12-26-narracion-mapa-mundo.md) y los gráficos de [DAN-142](2026-12-29-graficos-del-mapa-del-mundo.md), donde está qué hace el original, con sus tiempos.

## Decisiones del autor

Aprobó una muestra dentro del juego, en inglés y en japonés, en 16:9, 21:9 y una ventana pequeña:

1. El mapa llena el ancho de la ventana y conserva la altura del original. Las regiones se ven como las trae el original.
2. La caja es la del original. La letra es la del juego, la de los diálogos ([DAN-196](https://linear.app/daniel-villasenor/issue/DAN-196)). Al principio era la original, y el autor la cambió al verla en el juego. La historia y la tarjeta siguen con la original. Desde [DAN-200](2026-12-31-letra-original.md), también puede ser la original, si el jugador la elige en *Options*.
3. Se ve toda la pantalla del original, con píxeles del mismo tamaño que en el resto del juego. Si no cabe, se achican.
4. Pulsar mientras se escribe completa el texto, como en los diálogos del juego. **Es distinto del original**, donde A y B no hacen nada hasta que aparece la flecha. Ver abajo qué pasa si no cabe.
5. La velocidad del texto de *Options* no se aplica, como en el original: siempre son 3 cuadros por letra.
6. Se salta como la historia y la tarjeta: *Skip*, M, F, Start o Back.

**Por qué las regiones no se completan.** DAN-142 advertía que su dibujo está cortado en los bordes de la pantalla. A la altura original, solo importan los cortes de los lados, y ahí a Agustria, a Grannvale y a Verdane les faltan unos pocos píxeles del borde derecho. El corte grande está arriba y abajo, y no se ve.

**Si lo que falta no cabe en la caja.** En inglés, dos veces hay más de dos líneas antes de la flecha. Completarlas de una vez borraría una línea que nadie alcanzó a leer. Por eso se completa solo lo que cabe, y lo demás sigue cuando habría llegado sin pulsar, o al pulsar otra vez.

## El sonido 225

El ticket pedía extraerlo, pero no es un sonido. Es la orden `$E1` del controlador, que baja la música en 64 cuadros. El guion la manda con `$12`, que llega a `rlSendSoundCommand` (`engine/events/commands/presentation.asm`), y [DAN-115](2026-12-26-reproduccion.md) ya la había medido. El juego hace el mismo fundido, y no hay nada que extraer. Otro valor es un error al abrir.

## El sonido de cada letra

El narrador no suena como los diálogos. `rlInitWorldMapDialogueSlot` (`$8B91F6`) pide el segundo sonido de los textos, y `rsDialoguePlayTextSound` (`$9189B4`) lo toca con la orden 2. Los diálogos usan la 1. Se extrae como `narration-text.wav`, con los instrumentos que carga la canción de la narración, porque con los de otra canción suena distinto. Si la ROM pide otro, la extracción se detiene.

## Qué hace el original y qué se hizo

| Original | Aquí |
| --- | --- |
| Pide la canción cuando la historia empieza a irse, 103 cuadros antes del mapa. La consola tarda en cargarla, y la primera nota suena unos 10 cuadros después de que empieza a aparecer el mapa | Empieza con el primer cuadro de la narración, como las otras. El archivo trae 9 cuadros de silencio, así que la primera nota coincide |
| Queda en negro 75 cuadros antes del mapa, o 76 con la inglesa | 75. Antes de la tarjeta siguen siendo 21 |
| Al final, la música baja en 64 cuadros mientras la pantalla se oscurece, y la tarjeta la corta | Igual |
| Start salta todo. La música no baja: sigue hasta la tarjeta | Igual |
| El mapa se detiene un cuadro después del primer píxel de cada movimiento | Igual |
| Al cargar un retrato, un marcador o una región se demora uno o dos cuadros | No se demora |
| Si se avanza muy rápido, la sombra de un marcador puede heredar los pasos de la anterior | Cada sombra empieza de cero |
| Fuera de la pantalla no hay nada | A los lados sigue el mapa. Donde termina, sigue el papel liso con sus líneas |

Ver la narración o saltarla deja la misma partida, con los mismos números aleatorios. Cargar una partida no la muestra.

## La letra

- **Color.** Blanca con borde, con los colores que el original usa en esta caja. No cambia con la letra negra de *Options*, que es para fondos claros: esta caja es oscura, como las de los diálogos.
- **Nitidez.** Se escribe a la resolución de la pantalla, sobre el dibujo ya ampliado.
- **Tamaño.** El de los diálogos, 10 píxeles del original, si caben todas las líneas de la narración. Si no, el mayor con el que caben, el mismo para todos los textos. A 1280 × 720 es 30 en japonés y 27 en inglés, porque la línea más larga en inglés mediría 247 píxeles y la caja tiene lugar para 224.
- **Líneas.** Son las de la ROM. Los dos textos en inglés que no caben de una vez siguen igual: tienen más de dos líneas antes de la flecha, con cualquier letra.
- **Espacios de ajuste.** El guion en japonés tiene dos espacios, de uno y de cuatro píxeles, que acomodan la letra original. Con la letra actual no se ven, como en los diálogos, y con la [original](2026-12-31-letra-original.md) sí. Con las dos tardan y suenan como una letra.

**Alternativas descartadas:** usar siempre 30 y cortar las líneas en otros lugares, que cambia el ritmo y agrega pausas. Achicar solo las líneas largas, que hace saltar el tamaño entre un texto y otro.

La letra original no se extrajo entre DAN-196 y [DAN-200](2026-12-31-letra-original.md), que la usa en todo el juego si el jugador la elige.

## Enfoques

1. **Pintar cada cuadro en C#, como la historia y la tarjeta (elegido).** Da los colores exactos de la consola y se prueba sin Godot. Tarda cerca de 1 ms por cuadro en la versión publicada, en el equipo de desarrollo.
2. **Nodos de Godot, uno por imagen, con un *shader* para lo que se resta.** Gasta menos procesador, pero reparte el estado en muchos nodos y redondea según la tarjeta gráfica.
3. **Usar `DialogueScript` y `DialogueView` para el texto.** Esa caja tiene tres líneas y dos personas. Las órdenes del mapa tendrían que pasar por ahí. Solo se copia cómo responde a los botones.

## Diseño

Todo está en `game/Opening`, y solo `NarrationScreen` y `NarrationLines` usan Godot:

- `NarrationTimeline` sigue los pasos del guion, cuadro a cuadro. Revisa al abrir que el guion no pida algo que falta o que el juego no conoce.
- `NarrationText` es un texto: las dos líneas, cuándo suben y cuándo esperan.
- `WorldMapStage` es lo que hay en el mapa: la cámara, la luz, los marcadores y los retratos.
- `NarrationPainter` pinta todo menos las letras. El mapa se junta una vez con sus líneas al abrir.
- `NarrationLines` escribe el texto encima, con `TextLetters`, que también usan los diálogos.
- `NarrationScreen` es la `OpeningScreen`. `ChapterOpening` la pone entre las otras dos y dice cuánto dura el negro antes de cada una.

**Otros capítulos (M5).** `ChapterOpening.Open` recibe el nombre del capítulo y abre `chapters/<nombre>-narration.json`. Falta extraer las otras narraciones, y la orden que mueve un retrato.

**Idioma.** Si hay ROM inglesa, el mapa y los textos son los suyos. Si no, todo es japonés.

**Errores.** Un archivo que falta o está dañado se dice al abrir el juego, y también al elegir *New game*, sin salir del título.

## Versión de los datos

`FormatVersion` sube a 12. Quien ya jugaba ve la pantalla que pide las ROMs, y sus partidas y ajustes no se tocan.
