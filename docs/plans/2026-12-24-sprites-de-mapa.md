# Plan: extraer los sprites de mapa

Spec: [2026-12-24-sprites-de-mapa.md](../specs/2026-12-24-sprites-de-mapa.md). Ticket: DAN-58. Estado: aprobado el 2026-12-24.

Rama `feat/dan-58-map-sprites`, en su propio worktree. Cada tarea termina con sus pruebas en verde y un commit.

## 1. Formato de los sprites

- Archivos: `src/Fe4.Core/Data/MapSpriteData.cs`, `tests/Fe4.Core.Tests/MapSpriteDataTests.cs`.
- Guarda el tamaño y la posición de cada tipo de sprite, la duración y el orden de sus imágenes, los corrimientos al caminar, los cinco juegos de colores, el cursor y las reglas de cada clase.
- Entrega el sprite que corresponde a una clase, un género y un personaje. Gana la primera regla que calza, como en el original.
- Verificación, sin ROM: guardar y volver a cargar entrega lo mismo; la elección respeta género, personaje y orden; un archivo inválido da un error claro.

## 2. Extractor de sprites

- Archivos: `src/Fe4.Extractor/MapSpriteExtractor.cs`, `src/Fe4.Extractor/Program.cs`, `tests/Fe4.Extractor.Tests/MapSpriteExtractorTests.cs`, `ExtractedDataFixture.cs`.
- Escribe los 95 sprites y `map-sprites.json` en `extracted/map-sprites/`.
- Se detiene si una clase usa un sprite vacío, si un sprite usa dos colores iguales de la paleta del jugador o si una regla tiene un valor desconocido.
- Verificación con la ROM: la cantidad y las medidas de las imágenes, los sprites de Sigurd, Seliph y Oifey de niño, y una clase que cambia según el género. Sin ROM, estas pruebas se saltan.

## 3. Extractor del cursor

- Archivos: `src/Fe4.Extractor/MapCursorExtractor.cs` y sus pruebas.
- Escribe `cursor.png` con las esquinas del cursor normal y las del de unidad elegida.
- Verificación con la ROM: medidas y colores de las esquinas.

## 4. Comparación con el desensamblado

- Archivos: `tools/compare_sprites_with_disassembly.py`, y su mención en `README.md` y en la skill `extract-rom-data`.
- Compara cada píxel de los sprites y del cursor, los cinco juegos de colores, los corrimientos y las reglas de las 72 clases. No comparte código con el extractor.
- Verificación: cero diferencias, y falla si se altera a propósito un píxel, un color o una regla.

## 5. Cursor original en el juego

- Archivos: `game/Map/MapCursor.cs`, `game/Map/MapScreen.cs`, `game/Tests/InputCheck.cs` y `tools/check.sh`.
- Reemplaza el marco provisorio por las cuatro esquinas del original, que se abren y se cierran con su mismo ritmo. El movimiento no cambia. El cursor naranjo queda extraído, pero sin uso hasta que se puedan elegir unidades.
- Si faltan los sprites, el mensaje dice que hay que correr el extractor.
- Verificación: el juego abre, los 26 chequeos de controles siguen pasando y la ventana muestra el cursor igual a la imagen extraída.

## 6. Comparación con el juego

- Archivo: `docs/PRUEBAS.md`.
- Con Mesen, en el prólogo: las unidades en espera, el cursor en sus dos posiciones y una unidad caminando. Se comparan los píxeles y se mide cuántos cuadros dura cada imagen.
- Las capturas no se suben al repositorio.

## 7. Cierre

- `tools/check.sh` sin errores ni pruebas saltadas.
- Pruebas el cursor a mano.
- Con tu autorización: push, PR a `dev` y squash. Después, evidencia en el ticket.

## Riesgos

- **Unidad caminando en Mesen.** Hay que llegar con el emulador a un momento en que una unidad se mueva. Si no se logra, los corrimientos quedan comprobados solo con el desensamblado, y se dirá así en la evidencia.
- **Archivos compartidos.** `Program.cs`, `README.md` y `tools/check.sh` también los tocan otros tickets de extracción. Los cambios ahí serán mínimos.
