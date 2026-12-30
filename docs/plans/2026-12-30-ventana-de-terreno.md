# Plan de DAN-179

Spec: [ventana de terreno](../specs/2026-12-30-ventana-de-terreno.md).

| Tarea | Archivos | Cómo se verifica |
| --- | --- | --- |
| Muestra | Ninguno: se borra después | La aprueba el autor. |
| Extraer los nombres en inglés de terrenos y castillos | `src/Fe4.Extractor/EnglishNameExtractor.cs`, `TerrainExtractor.cs`, `ChapterExtractor.cs`, `src/Fe4.Core/Data/TerrainData.cs`, `ChapterData.cs` | `EnglishNameExtractorTests`, `TerrainExtractorTests`, `ChapterExtractorTests`. `tools/compare_english_names.py`: todos. `tools/compare_terrain_with_disassembly.py` y `tools/compare_chapters_with_disassembly.py`: nada más cambia. |
| Decidir qué se dice de cada casilla | `src/Fe4.Core/Rules/TileSummary.cs`, `Castles.cs` | `TileSummaryTests`. `tools/compare_terrain_with_game.py`, con las dos ROMs: letras, valores, superficie, colores y cuándo se esconde. |
| Mostrarla | `game/Map/TerrainPanel.cs`, `Map.tscn`, `MapScreen.cs`, `game/Play/BattleControl.cs`, `BattleSession.cs`, `Names.cs`, `game/Style/WindowStyle.cs` | Parte `terrain`: con mouse, teclado y control, cuándo se ve y qué dice; sin la ROM en inglés; sin reescribirse sobre la misma casilla. Parte `terrain-places`: en siete tamaños, no tapa el cursor ni la unidad, y mide lo mismo con cualquier nombre. |
| La opción | `game/GameSettings.cs`, `game/Menus/OptionsMenu.cs` | Partes `terrain` y `settings`: viene encendida, también con ajustes anteriores o dañados, y se guarda. |
| Pedir las ROMs otra vez a quien ya tenía datos | `src/Fe4.Extraction/DataInstallation.cs` | `DataInstallationTests`, y a mano con el juego exportado y una carpeta de usuario propia. |
