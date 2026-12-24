# Plan: extraer las unidades del prólogo

Spec: [2026-12-24-unidades-del-prologo.md](../specs/2026-12-24-unidades-del-prologo.md). Ticket: DAN-53. Estado: aprobado el 2026-12-24.

Rama `feat/dan-53-prologue-units`, en su propio worktree. Cada tarea termina con sus pruebas en verde y un commit.

## 1. Formato del capítulo

- Archivos: `src/Fe4.Core/Data/ChapterData.cs`, `tests/Fe4.Core.Tests/ChapterDataTests.cs`.
- Guarda los ejércitos y sus relaciones, los lugares, las unidades del inicio y las que llegan después. Entrega la relación entre dos ejércitos.
- Los nombres de ejércitos y castillos van en japonés. El ejército de Arvis no tiene nombre en la ROM, y las aldeas tampoco: quedan sin él.
- Verificación, sin ROM: guardar y volver a cargar entrega lo mismo. Da un error claro si una casilla está fuera del mapa, si dos unidades parten en la misma, si un ejército no existe o si una relación no es igual en ambos sentidos.

## 2. Extractor de capítulos

- Archivos: `src/Fe4.Extractor/ChapterExtractor.cs`, `src/Fe4.Extractor/Program.cs`, `tests/Fe4.Extractor.Tests/ChapterExtractorTests.cs`, `ExtractedDataFixture.cs`.
- Lee las dos listas de unidades, los lugares y las órdenes que abren el capítulo: qué ejércitos carga y cómo se relacionan.
- Lee las casillas de Sigurd, Naoise y Alec en el evento de apertura. Se detiene si ahí no están las tres órdenes esperadas.
- También se detiene con una orden desconocida o con un personaje que no existe.
- Verificación con la ROM: 37 unidades al inicio y 15 después, las casillas de Sigurd y Gerrard, los bandos de Arden, Midir y Evans, y los 8 lugares. Sin ROM, estas pruebas se saltan.

## 3. Comparación con el desensamblado

- Archivos: `tools/compare_chapters_with_disassembly.py`, y su mención en `README.md` y en la skill `extract-rom-data`.
- Compara cada valor de `prologue.json`. No comparte código con el extractor.
- Verificación: cero diferencias, y falla si se altera a propósito una casilla, un ejército o una relación.

## 4. Comparación con el juego

- Archivo: `docs/PRUEBAS.md`.
- Con Mesen, en el primer turno: casilla, bando y sprite de las 37 unidades. El sprite se elige con las reglas de DAN-58, así que también las pone a prueba.

## 5. Cierre

- `tools/check.sh` sin errores ni pruebas saltadas. `tools/check.sh` no cambia, porque el juego todavía no usa este archivo.
- Con tu autorización: push, PR a `dev` y squash. Después, evidencia en el ticket.

## Riesgos

- **Direcciones dentro del evento.** Las tres órdenes están en un lugar fijo, que solo vale para esta ROM. `SupportedRoms` ya rechaza cualquier otra.
- **Otros capítulos.** El formato queda listo para ellos, pero este ticket solo extrae y comprueba el prólogo.
