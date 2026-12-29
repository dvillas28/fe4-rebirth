# Plan: gráficos de las ventanas (DAN-137)

Spec: [Gráficos de las ventanas](../specs/2026-12-28-graficos-de-ventanas.md).

1. **Formatos.** `WindowData.cs` e `IconData.cs` en `Fe4.Core/Data`: márgenes, colores de cada imagen, sombras, letras, ejércitos, y qué icono tiene cada objeto y habilidad.
   Se verifica con `WindowDataTests` e `IconDataTests`: guardar y cargar da lo mismo, y un archivo dañado se explica.
2. **Dibujo desde un mapa de baldosas.** `TileSheet.cs` en el extractor. Una baldosa, paleta o color que falta detiene la extracción.
   Se verifica con `TileSheetTests`.
3. **Extractores.** `WindowExtractor.cs` e `IconExtractor.cs`, llamados desde `Extraction.cs`.
   Se verifica con sus pruebas, que también cambian bytes de la ROM y esperan un error.
4. **Comparación con el desensamblado.** `tools/compare_windows_with_disassembly.py` arma otra vez todas las imágenes, sin código del extractor.
5. **Comparación con el juego.** `tools/mesen/capture_windows.lua` abre las ventanas sin letras ni sprites, y `tools/compare_windows_with_game.py` arma las mismas y compara todos los píxeles. Se corre con la ROM japonesa y con la inglesa.
6. **Documentación.** Comandos en `docs/guide/comparisons.md` y en la skill `extract-rom-data`.
7. **Cierre.** `tools/check.sh` sin pruebas omitidas.
