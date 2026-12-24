# Extraer las unidades del prólogo

Ticket: [DAN-53](https://linear.app/daniel-villasenor/issue/DAN-53). Estado: aprobado el 2026-12-24.

## Objetivo

Sacar de la ROM qué unidades hay en el prólogo, en qué casilla parte cada una y a qué ejército pertenece, junto con los castillos y las aldeas. DAN-65 lo usará para mostrar a los personajes en el mapa.

## Cómo es el original

- El primer turno empieza con 37 unidades. 34 vienen en una lista de la ROM: 32 de Evans, más Arden y Midir.
- Sigurd, Naoise y Alec no están en esa lista. Sus casillas están escritas en el evento que abre el capítulo.
- Hay una segunda lista con 15 unidades de Evans, que entran más adelante.
- Hay cuatro ejércitos: el del jugador, Evans, Yngvi y el de Arvis. La relación se define entre cada par de ejércitos: aliados, enemigos o neutrales. De ahí sale el color de cada unidad.
- Hay tres castillos y cinco aldeas.

## Resultado

`extracted/chapters/prologue.json`:

| Parte | Contenido |
| --- | --- |
| Ejércitos | Nombre, castillo de origen y relación con cada uno de los otros. |
| Lugares | Los castillos y las aldeas, con su casilla. |
| Unidades del inicio | Las 37, con personaje, casilla, ejército, si es líder, IA y formación. |
| Unidades que llegan después | La segunda lista de Evans, con los mismos datos. |

La IA y la formación se guardan como el número que usa la ROM. Su significado se verá al hacer la IA.

## Alternativas

La duda es de dónde sacar las casillas de Sigurd, Naoise y Alec.

| Opción | A favor | En contra |
| --- | --- | --- |
| **A. Leer solo las órdenes necesarias del evento (elegida)** | Los tres salen de la ROM y el prólogo queda completo. | Hay que indicar en qué parte del evento están. La extracción se detiene si ahí no hay lo esperado. |
| B. Leer el evento completo | Servirá para todos los eventos del juego. | Es un trabajo mucho más grande, que corresponde al ticket de eventos. |
| C. Dejar fuera a los tres | Es lo más simple. | El mapa se vería sin Sigurd. |

## Diseño

- `Fe4.Core/Data`: el formato del capítulo. Al cargar, rechaza casillas fuera del mapa, dos unidades en la misma casilla al inicio y ejércitos que no existen.
- `Fe4.Extractor`: un extractor de capítulos. Lee los ejércitos y sus relaciones del comienzo del capítulo, los lugares, las dos listas y las tres casillas del evento.
- El juego no cambia en este ticket.

## Cómo se comprueba

1. Pruebas sin ROM del formato y de sus errores.
2. Comparación de cada valor con el desensamblado.
3. Comparación con el juego en Mesen, en el primer turno: las 37 casillas y el bando de cada unidad.
4. Cada personaje existe en `characters.json`.
5. `tools/check.sh` sin errores.

Un adelanto con un script de prueba ya encontró las mismas 37 casillas en la ROM y en el juego.

## Fuera de alcance

- Mostrar las unidades (DAN-65).
- Cuándo llega la segunda lista, y las unidades que entran una por una con los eventos: Quan, Ethlyn, Finn, Lex, Azel y Arvis.
- Las tiendas de los castillos y lo que regalan las aldeas.
