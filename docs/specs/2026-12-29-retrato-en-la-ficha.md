# Retrato en la ficha de la unidad (DAN-134)

Pone el retrato en el lugar que dejó libre la [ficha de DAN-170](2026-12-29-ficha-de-la-unidad.md).

## Qué hace el original

Según el desensamblado, y comprobado en Mesen:

- Todas las unidades del prólogo tienen retrato en su ficha. Los personajes con nombre, también los jefes, muestran el suyo. Los genéricos, una carta con el dibujo de su clase.
- `PortraitDataIDs` dice qué retrato tiene cada personaje. El valor `$F3` significa «la carta de su clase», que sale de `ClassPortraitDataIDs`.
- La ficha cambia un color de la paleta de los retratos, el mismo que cambia la narración. A las cartas no se lo cambia. Por eso no sirven los retratos de las conversaciones.
- El sprite del mapa va junto al nombre de la clase.
- Julia tiene otro retrato cuando es enemiga. No sale en el prólogo: queda anotado en el extractor.

## Qué se eligió

Se comparó dentro del juego, con capturas de cada variante. Son cuestión de gusto, así que el autor las confirma antes de integrar.

| Pregunta | Elegido | Descartado |
| --- | --- | --- |
| El sprite del mapa | Junto a la clase, como el original | Quitarlo |
| Los genéricos | La carta de su clase, como el original | Solo el sprite, como antes |
| La ventana de 844 × 390 | Cabecera más alta y retrato entero | Retrato a la mitad, o recortado |

Si faltara un retrato, el sprite del mapa ocupa su lugar, que mide lo mismo: nada se mueve al pasar de una unidad a otra.

## Enfoques para los datos

1. **Una carpeta nueva con un archivo por personaje, `unit-portraits/` (elegido).** El juego no necesita saber de cartas ni de colores, y los retratos de las conversaciones no cambian. Repite algunas cartas, que pesan poco.
2. **Usar `portraits/` y cambiar el color en el juego.** Pasa una regla de la ROM al juego.
3. **Un archivo por retrato y una tabla que los une.** No repite cartas, pero agrega un formato para ahorrar unos pocos KB.

Se extraen los 20 personajes que son unidades en el prólogo, también los que llegan en sus eventos. Una clase sin carta detiene la extracción.

## Diseño

- `UnitPortrait` dibuja el retrato sobre la cuadrícula de `PixelGrid`, así que cada píxel ocupa un número entero de los de la pantalla.
- `UnitFigure` hace lo mismo con el sprite del mapa.
- `MapScreen.CheckFiles` abre los retratos, así que uno dañado se conoce al abrir el juego.

### Ventanas pequeñas

La cabecera crece con el retrato, hasta 240 unidades de alto. En 844 × 390 mide 236. Para que quepa el resto, la descripción y los bordes se acercan un poco, solo en ese caso. En ventanas más bajas, como 640 × 360, el retrato pediría 256 y ya no cabría: ahí baja a la mitad.

Un teléfono de 2532 × 1170 tiene la misma forma que 844 × 390, pero más píxeles: por cálculo, el retrato ocupa casi lo mismo que en 1280 × 720, y nada de esto hace falta.

## Versión de los datos

`FormatVersion` sube a 10. Quien ya jugaba ve la pantalla que pide las ROMs, y sus partidas y ajustes no se tocan.
