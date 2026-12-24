# Nombres en inglés de enemigos, clases e ítems

[DAN-56](https://linear.app/daniel-villasenor/issue/DAN-56) · Opción A aprobada el 24 de diciembre de 2026.

## Objetivo

Completar los nombres en inglés para que la interfaz pueda mostrarlos cuando se entregue la ROM de Project Naga. Con solo la ROM japonesa se mantienen los nombres actuales y la extracción sigue funcionando.

## Qué sabemos

El extractor lee 63 nombres de personajes jugables en la tabla de texto de `0x505C00`. Los datos locales contienen 569 personajes, 72 clases y 138 ítems. Varios personajes comparten un nombre. En personajes e ítems, el identificador del nombre puede diferir del identificador del registro.

FE4Builder describe nombres de menú almacenados como gráficos para los jugables. La sección sobre el origen de los nombres detalla qué representación usa cada grupo y cómo la selecciona el juego. Una coincidencia de texto en un diálogo no demuestra que sea el nombre de menú.

## Alternativas

| Opción | Ventaja | Costo |
| --- | --- | --- |
| **A. Leer el texto disponible y reconocer las letras de los rótulos gráficos de la ROM (elegida)** | La ortografía sale de la versión que aporta el jugador. | Hay que comprobar el formato, el espaciado y las letras que se superponen. |
| B. Transcribir los rótulos en una tabla propia por identificador | Es más sencillo si las letras no se pueden separar. | Duplica texto en el repositorio y exige revisar cada transcripción. Requiere una decisión del autor antes de adoptarla. |

## Resultado

- Conservar `japaneseName` y los nombres ingleses ya leídos. Agregar `englishName` opcional a clases e ítems y completar el campo existente de personajes para enemigos y jefes.
- Resolver cada nombre según la referencia que usa el juego. Documentar por grupo el origen, la relación entre identificadores y la codificación. Si un registro carece de rótulo, demostrarlo y consultar el caso antes de dar por completa la cobertura.
- Con la ROM inglesa, una referencia, letra o imagen sin identificar detiene la extracción con el grupo, identificador y ubicación. Sin ella, se omite el campo inglés. No se incorporan diccionarios de terceros ni imágenes al repositorio.

Quedan fuera los diálogos, los retratos y los cambios de interfaz de DAN-65.

## Origen de cada nombre

Comprobado en la ROM de Project Naga. Las posiciones son del archivo sin header.

| Grupo | Fuente | Qué entrada usa | Registros | Nombres distintos |
| --- | --- | --- | --- | --- |
| Personajes 1 a 63 | Texto en `0x505C00`, 16 bytes por nombre, termina en `01` | ID del personaje − 1 | 63 | 62 (Finn está dos veces) |
| Personajes 64 a 569 | Rótulo, tabla en `0x500000` | ID del nombre en el registro del personaje | 506 | 223 |
| Clases | Rótulo, tabla en `0x502400` | ID de la clase | 72 | 66 |
| Ítems | Rótulo, tabla en `0x504000` | ID del nombre en el registro del ítem | 138 | 111 |

- **Todos los registros tienen rótulo.** En esta ROM el ID del nombre siempre coincide con el del registro (contando desde 0), pero el juego lee el del registro y el extractor también.
- **Rótulo.** Cada tabla tiene entradas de 16 bytes: ancho en tiles de 8 × 8 (1 byte), posición de la imagen (3 bytes), datos que no se usan aquí y, en los últimos 8, el nombre como texto. La imagen tiene dos filas de tiles y dos bits por píxel.
- **El texto de la entrada no sirve como nombre.** Está cortado a 8 letras, falta en 215 personajes y a veces es de otra versión: el personaje 78 dice "Kinbaith" y su rótulo, "Commander"; el 368 dice "Imperial" y su rótulo, "Grannvale".
- **Lectura.** Las letras son las de la fuente en `0x128000`, con sus anchos en `0x119971`. Cada letra se dibuja sobre la última columna de la anterior, y el trazo tapa el borde. Se exige que todos los píxeles calcen y que haya una sola lectura.
- **La I y la l son idénticas en la fuente.** Se lee I al comienzo del rótulo y l en el resto. El comparador comprueba las iniciales con los registros que comparten la misma imagen. También coteja los textos disponibles para jugables, clases e ítems. En los demás personajes, una l interior se interpreta por posición. La coincidencia de píxeles por sí sola no distingue las dos letras.
- **Letras aceptadas.** Las que ya leía `Names.cs`, el espacio, á (Gáe Bolg), é (André) y ö (Mjölnir). Cualquier otra detiene la extracción.

### Diferencias entre el menú y los textos

La ROM también guarda como texto las clases (`0x506200`) y los ítems (`0x506700`). Se usa el rótulo, que es lo que muestra el menú. Los ítems coinciden todos, salvo el Circlet, que no tiene texto. En las clases hay tres diferencias, porque el menú abrevia:

| Clase | Menú (se extrae) | Texto |
| --- | --- | --- |
| 16 | Pegasus Kn. | Pegasus Knight |
| 34 | Armr. Lance | Armored Lance |
| 37 | Armr. Sword | Armored Sword |

El menú también abrevia "Lopt. Bishop", del que no se encontró un texto completo en las tablas de nombres.

## Cómo se comprueba

- Comparar por identificador todos los nombres con una lectura independiente del texto o los rótulos originales. Comprobar en el emulador ejemplos de cada formato gráfico, incluidos nombres compartidos, y registrar los totales por grupo.
- Verificar los 63 nombres existentes, el guardado y la carga con ambas ROMs y con solo la japonesa. Probar referencias y letras inválidas, y comprobar que no cambien los demás datos.
- Ejecutar la comparación de datos japoneses y `tools/check.sh`. Informar las diferencias y los casos sin verificar.
