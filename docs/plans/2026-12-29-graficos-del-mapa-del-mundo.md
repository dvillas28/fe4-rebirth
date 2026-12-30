# Plan: gráficos del mapa del mundo (DAN-142)

Spec: [Gráficos del mapa del mundo](../specs/2026-12-29-graficos-del-mapa-del-mundo.md).

1. **Qué hace el original.** Leer el desensamblado y grabar en Mesen la narración completa y qué hace cada botón.
2. **Formato.** `WorldMapData.cs` en `Fe4.Core/Data`: imágenes, vista, regiones, marcadores, retratos, caja y tiempos.
   Se verifica con `WorldMapDataTests`: guardar y cargar da lo mismo, y un archivo dañado se explica.
3. **Extractor.** `WorldMapExtractor.cs`, llamado desde `Extraction.cs` con la narración ya leída.
   Se verifica con `WorldMapExtractorTests`, que también cambia bytes de la ROM y espera un error. Los archivos que ya se extraían no cambian: se comparan sus huellas de antes y después.
4. **Comparación con el desensamblado.** `tools/compare_world_map_with_disassembly.py` arma otra vez las imágenes y compara todos los valores, sin código del extractor.
5. **Comparación con el juego.** `tools/mesen/capture_world_map.lua` graba la narración cuadro a cuadro, y `tools/compare_world_map_with_game.py` arma cada cuadro con lo extraído y compara los píxeles, con las dos ROMs.
6. **Documentación.** Comandos en `docs/guide/comparisons.md` y en la skill `extract-rom-data`.
7. **Cierre.** `tools/check.sh` sin pruebas omitidas.
