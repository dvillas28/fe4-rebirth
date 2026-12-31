# Elegir entre la letra actual y la original (DAN-200)

Plan: [letra original](../plans/2026-12-31-letra-original.md).

## Qué hace el original

Leído en el desensamblado y comprobado con `tools/compare_letters_with_disassembly.py` y, en Mesen, con `tools/compare_world_map_with_game.py`.

| Letra | ROM | Dónde se usa | Qué tiene |
| --- | --- | --- | --- |
| Diálogos | Japonesa | Conversaciones, narración, historia, tarjeta y guardado | 1218 dibujos de 16 × 16: kana, números, mayúsculas y unos 960 kanji. Cada letra tiene su ancho, y algunas se acercan un píxel a la siguiente. No tiene minúsculas ni `％`, `＋`, `／` y `－` |
| Menús | Japonesa | Mapa, ficha, pronóstico, castillo, ciudad, opciones y nombres en un combate | Kana de 8 × 8, números y mayúsculas de 8 × 16, y 15 kanji |
| Naga | Inglesa | Todo | 151 letras, con tildes, en el lugar de la primera página de la de los diálogos. Los nombres y las descripciones de los menús son imágenes hechas con estas mismas letras |

Todas tienen tres tonos: trazo, suavizado y borde. Cada ventana pone sus colores.

En inglés hay una sola letra para todo. En japonés son dos, y la de los diálogos tiene casi todo lo que tiene la de los menús.

## Decisiones del autor

Tomadas el 31 de diciembre de 2026, sobre un prototipo en el juego.

| Tema | Decisión |
| --- | --- |
| Alcance | Una sola opción para todo el juego. Viene con la letra actual. La historia de Jugdral y la tarjeta usan siempre la original |
| Tamaño | Cada píxel mide 3 unidades en los diálogos y la narración, como los de las ventanas, y 2 en los menús. Con 3 en los menús, la ficha y *Options* no caben |
| Colores | Los de cada ventana. *Text color: Black* funciona igual: negra y sin borde |
| Signos que faltan | `→ ‹ › ▲ ▼ × …` y otros los dibuja el proyecto en el mismo estilo |
| Solo la ROM japonesa | No tiene minúsculas: los textos en inglés quedan con la letra actual. Los nombres, los números y los diálogos usan la original |
| Narración | Sigue la opción |
| Nombre | *Font*, con *Modern* y *Original*, encima de *Text color* |

## Qué se eligió además

- **Una sola letra en japonés, la de los diálogos.** La de los menús es más angosta y casi no tiene kanji. De ella salen solo los cuatro signos que le faltan a la otra. **Se aparta del original**, que en los menús japoneses usa la chica.
- **Un texto nunca mezcla dos letras.** Si falta una, el texto entero queda con la actual.
- **Píxeles enteros.** Cada píxel ocupa un número entero de los de la pantalla, sin suavizar. Se redondea al más cercano, y hacia abajo si eso la agranda más de un 15 %, porque no cabría. Por eso en una ventana de 1024 × 768 la letra de los menús se ve más chica que la actual. En las ventanas cuya escala no es exacta, como 1366 × 768, el espacio entre dos letras puede variar en un píxel de la pantalla.
- **Líneas de un diálogo.** Van a 45 unidades. Si el redondeo agranda los píxeles, se acercan lo justo para que ninguna letra se corte, y nunca tanto como para que un trazo tape a otro.
- **Ventanas donde la letra queda más grande.** En tamaños como 1120 × 630 cada píxel mide un 14 % más. Ahí la ficha junta las líneas de habilidades y armas, y el pronóstico de abajo, sus columnas.
- **Números japoneses.** Son más anchos que los actuales. Donde no caben, la ficha junta los valores del arma, y el castillo muestra `35/35` sin `HP`.
- **Espacios de ajuste.** Los textos del original piden a veces un espacio de 1 o 4 píxeles entre dos letras: 30 en los diálogos del prólogo y 2 en la narración. Con la letra original se respetan. Con la actual no se ven, como antes.
- **Última columna de una línea.** Si cae al comienzo de una baldosa, el original no la envía y se pierde el borde de la última letra: 27 píxeles en 9 líneas de la narración en inglés. El juego dibuja la letra completa. **Se aparta del original.**
- **Borde.** Como el de la ROM. En la letra inglesa rellena también los huecos, y con letra blanca el 3 se parece al 8. Se probó uno más fino, que no se lee mejor.
- **Pronóstico.** Con la letra original sus ventanas son un poco más anchas, para que quepan los nombres en japonés sin que nada se mueva al cambiar de arma.
- **Cuatro kanji sin leer.** Su dibujo no alcanza para distinguirlos de otros y ningún texto del desensamblado los usa. Se tratan como letras que faltan.

## Los datos

- `letters/letters.json` dice qué letras hay, en qué orden, cuánto mide cada una y cuáles se acercan. `japanese.png` y `english.png` tienen los dibujos en tres tonos. Con solo la ROM japonesa no hay letra inglesa.
- La lectura de los kanji se hizo mirando los dibujos y se comparó con la del desensamblado. En las 24 que no coincidían se miró el dibujo ampliado, y en tres, además, los textos.
- `FormatVersion` pasa de 13 a 14: quien ya tenía datos elige las ROMs otra vez. Las partidas y los ajustes no cambian.

## En el juego

- `OriginalFont` convierte los dibujos en una fuente de Godot. Los menús, las medidas y los saltos de línea la usan como cualquier otra, y el color del texto y el de su borde siguen saliendo de `WindowStyle`.
- **`LabelText` es la única forma de escribir texto.** `SetGameText` para un `Label`, y `FontFor` y `FilterFor` para lo que dibuja su propio texto. Lo que se agregue después (historial, controles en pantalla, lista de unidades) debe usarla, y así respeta la opción.
- `LabelText.Use` cambia la letra de todo lo que está en pantalla, sin reiniciar.
- En la narración, la letra original va en las mismas líneas que en el original, con los píxeles de su caja, aunque los de la letra tengan otro tamaño.
- `LetterGaps` pone los espacios de ajuste en el texto como caracteres propios. Quien dibuja o mide una línea de un diálogo o de la narración la pasa antes por `LabelText.LineFor`, que los quita para la letra actual.
- La ventana que pide las ROMs usa siempre la letra actual, porque todavía no hay datos.

## Enfoques

1. **Una fuente de Godot hecha con los dibujos (elegido).** Todas las pantallas la usan sin cambiar cómo se arman.
2. **Dibujar cada línea como imagen, como la narración de DAN-143.** Es exacto, pero habría que rehacer cada ventana, sus medidas y sus saltos de línea.
3. **Convertir los dibujos en una fuente de vectores.** Podría tener cualquier tamaño, pero en los que no son múltiplos exactos los píxeles saldrían desiguales.
