# Descripciones de habilidades y objetos, y nombres de los ejércitos

[DAN-110](https://linear.app/daniel-villasenor/issue/DAN-110) · 26 de diciembre de 2026.

## Objetivo

Que la ficha diga qué hace cada habilidad y cada objeto, y a qué ejército pertenece una unidad que no es del jugador.

## Qué hace el original

- Con X, la ficha muestra los datos de un objeto y su descripción, o el nombre de una habilidad, su descripción y si es personal o de la clase.
- Describe 18 habilidades. *Holy* y *Darkness* tienen ícono, pero no descripción.
- 76 de los 138 objetos tienen descripción. Las armas comunes y las rotas no, salvo los arcos, que sirven contra unidades que vuelan. El arco sagrado roto tampoco.
- Si la unidad no es del jugador, muestra el nombre de su ejército en vez de su pareja. Si el ejército no tiene nombre, muestra "ーーーー".

## Dónde está cada texto

Las direcciones de Project Naga son posiciones del archivo sin header.

| Texto | ROM japonesa | Project Naga |
| --- | --- | --- |
| Objetos | Texto. Lista en `$83E2E8`, por el número de nombre del objeto | Imagen. Tabla en `0x507000`, con el mismo número |
| Habilidades | Texto. Punteros en `$89ABF9`, por el número que les da el menú | Imagen. Punteros en `$89AC56`, donde el original tiene los nombres |
| Ejércitos | Ya se extraía (`$83D8E8`) | Rótulo. Tabla en `0x505000`, con el mismo número |

- **Quién usa esas tablas.** En la ROM inglesa, cinco rutinas leen `$507000` con el número de nombre del objeto por 16, y la que dibuja la habilidad lee `$89AC56`.
- **Imágenes.** Usan las letras de los nombres (DAN-56). Las de objetos tienen 16 tiles por fila y dos líneas de 8 en cada una, con 2 o 6 líneas. Las de habilidades tienen cuatro líneas de 16, y la primera es el nombre.
- **Borde cortado.** En tres líneas falta el borde derecho del punto final (*Resistance +7*, *Resistance +5* y *normal status*). La lectura sigue siendo única, así que se acepta solo esa última columna.
- **I y l son idénticas.** Se lee I al comienzo de una oración y l en el resto. Se revisaron a mano los 94 textos.
- **Línea repetida.** La imagen de *Berserk* dice dos veces "spaces into a".
- **Espacios.** El original rellena con espacios para cortar las líneas.

## Decisión del autor

- Aprobó las capturas de la ficha: *Evans, enemy*; solo la relación si el ejército no tiene nombre, y la línea de *Berserk* una sola vez.

## Alternativas

**De dónde sale el inglés**

| Opción | A favor | En contra |
| --- | --- | --- |
| Leer las imágenes de Project Naga (elegida) | Es la traducción que aporta el jugador, y no se copian textos | Hay que reconocer letras |
| Usar la traducción del desensamblado | Es texto | No es Project Naga y no tiene licencia |
| Escribir descripciones propias | Podrían ser más precisas | Los valores deben salir de la ROM |

**Dónde se guarda**

| Opción | A favor | En contra |
| --- | --- | --- |
| Cada objeto con la suya en `items.json` y las habilidades en `skills.json` (elegida) | Quien tiene el objeto tiene su texto | Un archivo más |
| Un archivo de textos para todo | Separa textos y reglas | Hay que buscar cada objeto por su número |

**Dónde se ve**

| Opción | A favor | En contra |
| --- | --- | --- |
| Una línea más en los detalles (elegida) | Se lee sin hacer nada, y siempre en el mismo lugar | La ventana crece 32 píxeles |
| Junto al nombre | No crece | El nombre y el texto se confunden |

## Diseño

- `DescriptionExtractor` lee las descripciones, y `MenuLabelReader.ReadLine`, una línea de una imagen. Una letra, un tamaño o una habilidad desconocidos detienen la extracción.
- `ItemData` tiene `japaneseDescription` y `englishDescription`, y `ArmyData`, `englishName`. Faltan si no hay texto o ROM inglesa. `SkillDescriptions` se guarda en `skills.json`.
- Los datos pasan a la versión 6, así que el juego exportado vuelve a pedir las ROMs.
- La ficha muestra nombre, descripción y datos. La caja mide siempre lo mismo. Del ejército dice nombre y relación: *Evans, enemy*. Si no tiene nombre, solo la relación: *Allied*.
- Sin la ROM inglesa se ve el texto japonés.

**Diferencias con las ROMs**

- Las líneas se unen en una sola, y de varios espacios seguidos queda uno.
- La línea repetida de *Berserk* se muestra una vez.
- El original no escribe la relación con el jugador, solo la muestra con el color de la unidad. La ficha ya la mostraba, y se mantiene junto al nombre.

## Cómo se comprueba

1. `compare_with_disassembly.py`: cada descripción japonesa, de objetos y de habilidades.
2. `compare_english_names.py`: dibuja cada texto con la fuente de la ROM y compara todos los píxeles con la imagen. No comparte código con el extractor.
3. `DescriptionExtractorTests` y `SkillDescriptionsTests`: valores conocidos, errores, y guardar y cargar.
4. `InputCheck`: cada descripción se muestra, cabe y no cambia el tamaño de la ventana, en inglés y en japonés.
5. Capturas en 16:9, 21:9 y 20:9, y la exportación con datos de la versión 5.
6. `tools/check.sh` sin errores.

## Fuera de alcance

- Las descripciones en otras pantallas, como las tiendas.
- Los nombres en inglés de los castillos.
