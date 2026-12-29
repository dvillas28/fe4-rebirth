# Plan: historia de Jugdral y tarjeta del capítulo (DAN-181)

Spec: [Historia de Jugdral y tarjeta del capítulo](../specs/2026-12-29-historia-y-tarjeta-del-capitulo.md).

1. **Qué hace el original.** Leer el desensamblado, comparar las dos ROMs byte a byte y grabar en Mesen una partida nueva sin pulsar nada, otra con Start, y una partida cargada.
2. **Formato.** `OpeningData.cs` en `Fe4.Core/Data`.
   Se verifica con `OpeningDataTests`: guardar y cargar da lo mismo, y un archivo dañado se explica.
3. **Extractor.** `HistoryExtractor.cs` y `CardExtractor.cs`, que junta `OpeningExtractor.cs`. `DialogueLetters.cs` dibuja las líneas japonesas, e `Instructions.cs` lee los números que están en el código.
   Se verifica con `OpeningExtractorTests`, que también cambia bytes de las dos ROMs y espera un error.
4. **Código compartido.** Recortar una imagen pasa de `TitleExtractor` a `Image`, y las partes que se repiten, de `ScreenExtractor` a una función para los dos. `MenuLabelReader` lee también dibujos ordenados de a pares.
   Se verifica extrayendo antes y después: todos los archivos que ya existían salen idénticos.
5. **Música.** La canción 4, en `AudioExtractor.cs`, sin cambiar `native/spc`.
   Se verifica con `AudioExtractorTests` y `tools/compare_audio_with_disassembly.py --mesen`.
6. **Comparación con el desensamblado.** `tools/compare_opening_with_disassembly.py`, sin código del extractor. Los textos ingleses, con `tools/compare_english_names.py`.
7. **Comparación con el juego.** `tools/mesen/capture_opening.lua` y `tools/compare_opening_with_game.py`, con las dos ROMs.
8. **Documentación.** Comandos en `docs/guide/comparisons.md` y en la skill `extract-rom-data`.
9. **Cierre.** `tools/check.sh` sin pruebas omitidas.
