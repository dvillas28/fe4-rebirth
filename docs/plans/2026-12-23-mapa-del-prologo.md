# Plan: extraer el mapa del prólogo

Spec: [2026-12-23-mapa-del-prologo.md](../specs/2026-12-23-mapa-del-prologo.md). Ticket: DAN-51. Estado: aprobado el 2026-12-23.

Rama `feat/dan-51-prologue-map`, en su propio worktree. Cada tarea termina con sus pruebas en verde y un commit.

## 1. Descompresor

- Archivos: `src/Fe4.Extractor/Decompressor.cs`, `tests/Fe4.Extractor.Tests/DecompressorTests.cs`.
- Lee un flujo desde una dirección de la ROM y entrega los bytes. Sigue al banco siguiente cuando el flujo cruza el límite y tiene un tope de salida.
- Verificación, con ROMs armadas en la prueba: cada método de compresión, el cruce de banco, la relectura del propio flujo que termina a mitad de un método, y los errores (copia anterior al inicio, flujo sin fin).

## 2. Gráficos y PNG

- Archivos: `src/Fe4.Extractor/TileGraphics.cs` (piezas de 8 × 8 y paletas), `src/Fe4.Extractor/PngWriter.cs` y sus pruebas.
- Los colores de 5 bits pasan a 8 bits con una sola fórmula, documentada en el código.
- Verificación: una pieza y una paleta hechas a mano. El PNG se vuelve a leer en la prueba y se comparan sus píxeles.

## 3. Formato del mapa

- Archivos: `src/Fe4.Core/Data/MapData.cs`, un proyecto nuevo `tests/Fe4.Core.Tests` con `MapDataTests.cs`, y `FE4.slnx`.
- Guarda medidas, casillas, áreas, casillas animadas y duración de cada imagen. Al cargar, rechaza medidas que no calzan y casillas fuera de rango.
- Verificación: guardar y volver a cargar entrega lo mismo; un archivo inválido da un error claro.

## 4. Extractor de mapas

- Archivos: `src/Fe4.Extractor/MapExtractor.cs`, `src/Fe4.Extractor/Program.cs`, `tests/Fe4.Extractor.Tests/MapExtractorTests.cs`.
- Lee la descripción del capítulo, arma las 1024 casillas y las animadas, y escribe los tres archivos en `extracted/maps/prologue/`.
- Verificación con la ROM: medidas de 64 × 32, algunas posiciones conocidas y las 32 imágenes de la animación. Sin ROM, estas pruebas se saltan.

## 5. Comparación con el desensamblado

- Archivos: `tools/compare_maps_with_disassembly.py`, y su mención en `README.md` y en la skill `extract-rom-data`.
- Compara todas las posiciones del mapa, y cada píxel de las 1024 casillas y de las 32 imágenes animadas. Usa los gráficos y paletas del desensamblado, no la ROM. Necesita Pillow, que ya está instalado.
- Va en un archivo aparte del comparador actual, para que ese siga funcionando sin Pillow.
- Con `--render <archivo>` arma el mapa completo desde lo extraído, para la tarea 6.
- Verificación: cero diferencias, y falla si se altera a propósito una casilla o un píxel.

## 6. Comparación con el juego

- Archivo: `docs/PRUEBAS.md`.
- Con el emulador, se recorre el mapa del prólogo y se compara a la vista con el mapa armado: esquinas, castillos, puentes y agua en movimiento.
- Las capturas no se suben al repositorio.

## 7. Cierre

- `tools/check.sh` sin errores ni pruebas saltadas.
- Con tu autorización: push, PR a `dev` y squash. Después, evidencia en el ticket.

## Riesgos

- **Relectura del flujo comprimido.** Es la parte más delicada del formato. La cubren las pruebas de la tarea 1 y la comparación completa de la tarea 5.
- **Emulador.** Sin él, la tarea 6 no se puede hacer y el ticket no se cierra. Las tareas 1 a 5 no dependen de él.
