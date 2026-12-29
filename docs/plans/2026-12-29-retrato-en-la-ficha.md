# Plan de DAN-134

Spec: [retrato en la ficha](../specs/2026-12-29-retrato-en-la-ficha.md).

| Tarea | Archivos | Cómo se verifica |
| --- | --- | --- |
| Muestra | Ninguno: se borra después | La confirma el autor antes de integrar. |
| Extraer los retratos de las unidades | `src/Fe4.Extractor/UnitPortraitExtractor.cs`, `PortraitExtractor.cs`, `src/Fe4.Extraction/Extraction.cs` | `UnitPortraitExtractorTests`. `tools/compare_unit_portraits_with_disassembly.py` y `tools/compare_unit_portraits_with_game.py`: los 20, píxel a píxel. |
| Que las conversaciones y la narración no cambien | `tools/compare_dialogue_with_disassembly.py` | Sus comparaciones con el desensamblado. |
| Mostrarlos en la ficha | `game/Play/UnitPortrait.cs`, `UnitFigure.cs`, `UnitSheetScreen.cs`, `game/Style/PixelGrid.cs`, `PixelOrnament.cs` | Parte `sheet-style`: el retrato entero, sin deformar y dentro del marco en ocho tamaños, y nada se mueve de una unidad a otra. Ningún texto se corta ni tapa a otro. Parte `units`: mismos datos y mismos controles. |
| Conocer un retrato dañado al abrir | `game/Map/MapScreen.cs` | Parte `saves`. |
| Pedir las ROMs otra vez a quien ya tenía datos | `src/Fe4.Extraction/DataInstallation.cs`, `tools/check.sh` | `DataInstallationTests`, y a mano con el juego exportado y una carpeta de datos propia. |
