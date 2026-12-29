# Plan: gráficos y música de la pantalla de título (DAN-171)

Spec: [Gráficos y música de la pantalla de título](../specs/2026-12-29-pantalla-de-titulo.md).

1. **Qué hace el original.** Leer el desensamblado y grabar en Mesen un ciclo completo, sin pulsar nada, con las dos ROMs.
2. **Formato.** `TitleData.cs` en `Fe4.Core/Data`: partes, entrada, salida, fundidos y tiempos.
   Se verifica con `TitleDataTests`: guardar y cargar da lo mismo, y un archivo dañado se explica.
3. **Extractor.** `TitleExtractor.cs`, llamado desde `Extraction.cs`. Los sprites que ya leía `ScreenExtractor` pasan a `Sprite.cs`, para usarlos en los dos. `Rom` lee también los bancos que agrega la ROM inglesa.
   Se verifica con `TitleExtractorTests`, que también cambia bytes de la ROM y espera un error. Las pruebas de `ScreenExtractor` no cambian.
4. **Música.** Las tres canciones y dos efectos, en `AudioExtractor.cs`, sin cambiar `native/spc`.
   Se verifica con `AudioExtractorTests` y `tools/compare_audio_with_disassembly.py --mesen`.
5. **Comparación con el desensamblado.** `tools/compare_title_with_disassembly.py` arma otra vez las imágenes de las dos ROMs y compara todos los valores, sin código del extractor.
6. **Comparación con el juego.** `tools/mesen/capture_title.lua` graba el título cuadro a cuadro, y `tools/compare_title_with_game.py` arma cada cuadro con lo extraído y compara todos los píxeles, con las dos ROMs. También mide cuándo se repite la canción.
7. **Documentación.** Comandos en `docs/guide/comparisons.md` y en la skill `extract-rom-data`.
8. **Cierre.** `tools/check.sh` sin pruebas omitidas, y un ticket para las ocho escenas (DAN-186).
