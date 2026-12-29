# Plan: gráficos de las pantallas completas (DAN-176)

Spec: [Gráficos de las pantallas completas](../specs/2026-12-28-graficos-de-pantallas-completas.md).

1. **Qué usa el prólogo.** Abrir cada pantalla en Mesen, y leer los servicios de cada castillo en los datos.
2. **Formato.** `ScreenData.cs` en `Fe4.Core/Data`: capas, degradados, partes que se repiten, marcas de la sangre y animaciones.
   Se verifica con `ScreenDataTests`: guardar y cargar da lo mismo, y un archivo dañado se explica.
3. **Extractor.** `ScreenExtractor.cs`, llamado desde `Extraction.cs`. Usa `TileSheet`, sin cambiarlo.
   Se verifica con `ScreenExtractorTests`, que también cambia bytes de la ROM y espera un error.
4. **Comparación con el desensamblado.** `tools/compare_screens_with_disassembly.py` arma otra vez todas las imágenes, sin código del extractor.
5. **Comparación con el juego.** `tools/mesen/capture_screens.lua` abre las pantallas, y `tools/compare_screens_with_game.py` arma las mismas y compara todos los píxeles. Se corre con la ROM japonesa y con la inglesa.
6. **Documentación.** Comandos en `docs/guide/comparisons.md` y en la skill `extract-rom-data`.
7. **Cierre.** `tools/check.sh` sin pruebas omitidas.
