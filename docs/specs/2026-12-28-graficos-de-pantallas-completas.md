# Gráficos de las pantallas completas (DAN-176)

Saca de la ROM los fondos, degradados y adornos de las pantallas que ocupan todo el cuadro y que se ven en el prólogo. Es el material de DAN-170. **No cambia el juego.** Sigue a los [gráficos de las ventanas](2026-12-28-graficos-de-ventanas.md) (DAN-137), que tienen el inventario del que sale esta lista.

Los datos quedan en `extracted/screens`: los PNG y `screens.json`. El formato está en [ScreenData](../../src/Fe4.Core/Data/ScreenData.cs).

## Qué pantallas

### Se extraen

| Pantalla | En `screens.json` | ¿Cómo se sabe que el prólogo la usa? |
| --- | --- | --- |
| Ficha de la unidad | `sheet` | se abrió en Mesen |
| Sangre sagrada | `blood` | se abrió |
| Lista de unidades | `units` | se abrió |
| Objetos, y elegir el orden | `items`, `items-order` | se abrió |
| Habilidades | `skills` | se abrió |
| Ejércitos, y el detalle de uno | `armies`, `army` | se abrió |
| Patio del castillo, y las órdenes de una unidad | `courtyard`, `courtyard-commands` | se abrió |
| Ciudad | `town` | se abrió |
| Segunda mano, reparación, depósito y adivino | `secondhand`, `repair`, `depot`, `augury` | se abrieron en Chalphy |
| Cambio de clase | `class-change` | se abrió con Sigurd: el original revisa el nivel después de abrirla |
| Guardar y cargar | `save` | se abrió al guardar; al cargar usa la misma |
| Fin de la partida | `game-over` | se forzó, sin perder la partida |

**Tiendas.** Los servicios de cada castillo están en sus datos. Chalphy e Yngvi tienen adivino, depósito, reparación y segunda mano; Evans, ninguno. En el prólogo no hay tienda de objetos ni arena. En Mesen, la ciudad de Chalphy muestra esos cuatro botones; Yngvi y Evans se comprobaron en los datos.

Las opciones ya las extrajo DAN-137.

### Quedan para M5

| Pantalla | Por qué |
| --- | --- |
| Tienda de objetos (`g4bppcCastleArmoryBGTiles`, `$D22430`) y arena | ningún castillo del prólogo las tiene |
| La marca «OK!» de quien puede cambiar de clase, y el cambio en sí | piden nivel 20 |
| Revivir a un caído | pide el bastón Valkyrie |
| Sangre sagrada con toda la de Loptous (`$DE1E80`, degradado en `$89/9289`) | nadie del prólogo la tiene |

### Quedan en DAN-181

La tarjeta con el nombre del capítulo y la historia de Jugdral que pasa al empezar una partida. Se ven en el prólogo, pero no estaban en el inventario de DAN-137. La tarjeta es casi toda texto dibujado.

## Qué se eligió

- **Una imagen por pantalla, ya con su degradado.** Es lo más fácil de mostrar, pero el degradado queda fijo a 224 líneas y no se puede ensanchar.
- **Solo las baldosas sueltas.** Da libertad total, pero obliga a DAN-170 a rehacer el trabajo del original.
- **Capas sin degradado, más números (elegida).** Cada capa es un PNG; `screens.json` dice en qué orden van, dónde, cuánto oscurece el original cada línea y por dónde se puede agrandar.

Todo va en archivos propios (`ScreenData.cs`, `ScreenExtractor.cs`) y no cambia ningún formato anterior.

## Cómo arma el original cada pantalla

La consola muestra 256 × 224 píxeles. Cada pantalla tiene una o dos capas de fondo, letras en otra, y sprites encima. Detrás de todo hay negro.

| Pantalla | Capas, de atrás hacia adelante | Degradado |
| --- | --- | --- |
| `sheet` | `sheet-body` desde la línea 80 y `sheet-header`. Al bajar, el cuerpo sube hasta 135 líneas, de a 7 por cuadro, y la cabecera no se mueve | `$89/923F` |
| `blood` | `blood-frame` (88), `blood-wheel` (84) y la cabecera, sin su última línea | `$89/9265` |
| `units` | `units`, armada con las filas de `$80/CA25` | el código, y `$8B/BA80` desde la primera unidad |
| `items`, `skills` | `menu-paper` y la propia | `$80/D09B` |
| `items-order` | la de objetos, con `items-order` sobre las primeras 88 líneas | igual |
| `armies` | `armies` | `$80/DE57` |
| `army` | la anterior, con `army` desde la línea 72 | igual |
| `courtyard` | `courtyard`. Las órdenes, `courtyard-commands`, van delante desde la línea 160 | no tiene |
| `town` | `town` | `$8A/9CFE` |
| tiendas | `<tienda>-back` y `<tienda>-front` | parejo, solo atrás y desde la línea 72 |
| `augury`, `class-change` | `<nombre>-back` y `<nombre>-front` | no tiene |
| `save` | `save` | no tiene |
| `game-over` | `game-over-shadow` y `game-over-letters` | no tiene |

### Degradados

No son gráficos. La consola le resta un valor de 0 a 31 al rojo, al verde y al azul, por franjas de líneas. `shade` tiene las franjas, y `isShaded`, a qué capas afectan. Letras y sprites no se oscurecen. Los de las tiendas son el único caso con un valor distinto por color:

| Tienda | Rojo | Verde | Azul |
| --- | --- | --- | --- |
| Segunda mano | 2 | 2 | 2 |
| Reparación | 6 | 3 | 2 |
| Depósito | 3 | 3 | 3 |

En una pantalla más alta, las franjas se pueden estirar en proporción: es una decisión de DAN-170.

### Fila elegida

En la lista de unidades, una luz recorre la fila del cursor: suma hasta 3 de rojo y verde, y luego resta hasta 4 de azul. Reemplaza al degradado en esas 16 líneas. Son 22 pasos de 6 cuadros (`rowGlow`, de `$8B/B9FC`).

### Transparencias

No hay mezclas en estas pantallas, solo restas. La única excepción es de las letras: al guardar, el original les resta una textura que se mueve en diagonal (`$9C/BB20`). No se extrae, porque la letra queda fuera.

### Colores

- **Ejército o página.** Los fondos no cambian. En la ficha, solo cambian de color los sprites de la unidad, que ya tiene `map-sprites`. En la lista, las seis páginas comparten el fondo, y solo cambian las letras.
- **Órdenes del patio.** Las que una unidad no puede usar llevan la primera paleta. Por eso hay dos imágenes: `courtyard-commands`, con todas disponibles, y `courtyard-commands-off`, con las cinco que se pueden apagar. *Ciudad* nunca se apaga.
- **Guardado automático.** Su fila usa otra paleta: `save-row-auto`.

## Adornos

| Imagen | Qué es |
| --- | --- |
| `blood-crests` | los doce emblemas, de 16 × 16, en el orden de `HolyBloodline` y sin Loptous |
| `blood-glint`, `blood-glint-major`, `blood-glint-loptous` | brillos de quien tiene la sangre: uno si es menor, y los dos primeros si es mayor. Cuatro cuadros, en orden |
| `banners` | los emblemas de los ejércitos en 16 × 16, por su número. Son otro dibujo que los `emblem` de DAN-137, no una reducción |
| `save-title`, `save-row`, `save-row-auto`, `save-confirm` | marcos del guardado |
| `save-sword` | la espada que apunta. Cuatro cuadros de 6, 6, 6 y 46 |
| `mark-advantage` | qué arma vence a cuál. Volteada, es la desventaja |
| `mark-more-left`, `mark-more-down` | hay más hacia ese lado. Volteadas, hacia el contrario. Se ven 24 de cada 32 cuadros |
| `mark-star` | mando de quien dirige, y bajas de un arma en *Objetos* |
| `mark-drop` | la bolsa junto al objeto que alguien deja al caer |
| `mark-order` | orden ascendente. Volteada, descendente |
| `mark-hand`, `mark-hand-shop` | la mano de `icons` con los colores que tiene en la ficha y las listas, y en las tiendas. En el patio y la ciudad es la de `icons` |
| `mark-next-shop` | la flecha que pide un botón, con los colores de las tiendas. Dos cuadros, como `next` |
| `mark-target` | el cursor del patio al elegir a quién dar oro o usar un bastón. Sus esquinas van como las de `map-sprites/cursor.png` |
| `items-in-sheet` | los iconos de `items`, en los mismos lugares, con los colores que tienen en la ficha y la lista de unidades. En las demás pantallas son los de `icons` |

`bloodlines` dice dónde va cada emblema y cada brillo, y cuánto dura. La sombra de *Game Over* se separa de las letras cuadro por cuadro hasta (4, 8): son los 22 lugares de `gameOverShadow`, y empieza 132 cuadros después de abrir la pantalla.

### Qué no se repite

El retrato, los sprites de las unidades, los asientos del patio, los iconos de habilidades y tipos de arma, y los marcos de los menús ya están en `portraits`, `map-sprites`, `castle-seats.json`, `icons` y `windows`. La mano, la flecha y los iconos de objetos se repiten solo donde el original cambia sus colores. La ficha no tiene barras: los HP y la experiencia son números. El cuadro donde hablan los tenderos es el de `dialogue`, pero viene dibujado en su capa.

Los retratos de los tenderos no se extraen: son retratos, no fondos. Van en el hueco de 48 × 64 que empieza en (8, 8).

## Qué se puede agrandar

Cada imagen trae en `columns` y `rows` las partes que se pueden repetir sin costura: los `size` píxeles que empiezan en `first`, en `last` o en cualquier baldosa entre ambas. El extractor las encuentra comparando los píxeles, y las pruebas verifican que calcen.

| Pantallas | Ancho | Alto |
| --- | --- | --- |
| Ficha, sangre (marco), listas, objetos, habilidades, ejércitos | sí | sí |
| Tiendas | sí, en cualquiera de sus dos cuadros | sí |
| Filas y título del guardado | sí | no |
| Patio, ciudad, adivino, cambio de clase, guardado, rueda de la sangre | no: son dibujos | no |

En los dibujos, `columns` o `rows` pueden traer algo, como un borde vacío o los botones de la ciudad, pero agrandarlos por ahí no sirve.

## Texto dibujado y traducción

Project Naga trae los mismos gráficos, salvo dos:

- **Rueda de la sangre.** El título y los nombres están dibujados en `blood-wheel`: el título en japonés y los nombres con otra ortografía (*Holsety*, *Narga*). El parche los redibuja, pero deja restos de letras sueltos en las esquinas. Se extrae la japonesa. El disco está entre las columnas 80 y 176 de la imagen, casi sin restos de los nombres, así que DAN-170 puede recortarlo y escribir los suyos.
- **Objetos.** El parche quita el cuadro de abajo a la derecha, donde va la cuenta de objetos. Se conserva, como en la japonesa.

*Game Over* también es texto dibujado, igual en las dos. Todo sale de la ROM japonesa.

## Versión de los datos

`FormatVersion` no cambia, porque nada usa todavía esta carpeta. Lo sube DAN-170. Mientras tanto, para tenerla hay que volver a extraer.

## Qué se comparó

Con el **desensamblado**: todas las imágenes salvo `class-change-front`, todos los degradados, la luz de la fila, los lugares y tiempos de la sangre, la espada, la sombra de *Game Over* y que las partes repetidas calcen.

Con el **juego en Mesen**, píxel a píxel: las 18 pantallas enteras, sin letras ni sprites, con la ficha en sus dos extremos. En *Game Over*, 50 capturas seguidas mientras la sombra se mueve: pasa por todos sus lugares y en orden. De los adornos: los doce emblemas, los brillos de Baldr, los emblemas de Sigurd, Evans e Yngvi, los marcos y la espada del guardado, los iconos de la espada de acero y la lanza de hierro, y las marcas, salvo `mark-drop`.

- ROM japonesa: 80 pantallas y adornos, 1 586 470 píxeles, sin diferencias.
- ROM inglesa: 27 comparaciones de pantallas, 1 537 888 píxeles, sin diferencias. Se dejan fuera las baldosas de los nombres de la rueda y el cuadro de la cuenta de objetos, que el parche redibuja. Los adornos no se comparan con ella, porque el parche mueve algunos.

**Sin comparar con el juego**, solo con el desensamblado:

- `blood-glint-loptous`, `mark-drop`, los demás iconos de `items-in-sheet` y los once `banners` de otros ejércitos;
- los tiempos de los brillos y de la espada, y cuántos cuadros dura cada lugar de la sombra, porque a la captura se le escapa alguno;
- los pasos de la luz de la fila que no salen en la captura, que tiene uno;
- las partes repetidas, que el original no usa así;
- el borde de `save-row-auto` y `save-confirm` que tapa la espada, de 8 píxeles.

`class-change-front` es al revés: el desensamblado solo trae su dibujo comprimido, así que se compara entera, pero solo con el juego.

La comparación escribe tres veces en la memoria del juego: para que Sigurd pueda actuar después de entrar al castillo, para mostrar el cursor de `mark-target`, porque está solo y no tiene a quién dar, y para abrir el fin de la partida.
