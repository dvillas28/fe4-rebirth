# Plan de DAN-143

Spec: [la narración en el juego](../specs/2026-12-29-narracion-en-el-juego.md).

| Tarea | Archivos | Cómo se verifica |
| --- | --- | --- |
| Muestra | Ninguno: se borra después | La aprueba el autor. |
| La letra | `src/Fe4.Core/Data/NarrationLetterData.cs`, `src/Fe4.Extractor/NarrationLetterExtractor.cs`, `DialogueLetters.cs` | `NarrationLetterDataTests` y `NarrationLetterExtractorTests`. `compare_world_map_with_disassembly.py`: letras, anchos y parejas. `compare_world_map_with_game.py`, con las dos ROMs: cada texto completo es el de Mesen. |
| Dónde está cada cosa en cada cuadro | `game/Opening/NarrationTimeline.cs`, `NarrationText.cs`, `WorldMapStage.cs` | `NarrationTimelineTests`, `NarrationTextTests` y `WorldMapStageTests`, sin ROM. Una vez, contra la captura de Mesen: los cuadros en que sale cada letra. |
| Cómo se pinta | `game/Opening/NarrationPainter.cs`, `NarrationLetters.cs`, `NarrationScreen.cs` | `NarrationPainterTests`. `check_opening_view.py`: el juego dibuja lo que se arma con los datos extraídos, en dos idiomas y cinco tamaños. Una vez, contra la captura de Mesen: cada cuadro del mapa. |
| El orden, los botones y la música | `game/Opening/ChapterOpening.cs`, `game/GameAudio.cs`, `game/Menus/GameScreens.cs` | Partes `opening` y `narration`: seguir con nueve botones, completar el texto, saltar con cinco, pulsar de más, la canción de cada pantalla, la misma partida al ver y al saltar, nueve tamaños o más y solo japonés. |
| Datos | `src/Fe4.Extraction`, `tools/check.sh` | Parte `saves`: sin un archivo, no abre, y si falta al elegir *New game*, el título lo dice. `DataInstallationTests`. Juego exportado con los datos de la versión 11: pide las ROMs, y las partidas y los ajustes quedan iguales. |
| Guías | `docs/guide`, `SPEC.md` | Lectura. |
