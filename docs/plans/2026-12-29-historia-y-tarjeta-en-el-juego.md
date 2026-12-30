# Plan de DAN-183

Spec: [la historia y la tarjeta en el juego](../specs/2026-12-29-historia-y-tarjeta-en-el-juego.md).

| Tarea | Archivos | Cómo se verifica |
| --- | --- | --- |
| Muestra | Ninguno: se borra después | La aprueba el autor. |
| Dónde está cada cosa en cada cuadro, y cómo se pinta | `game/Opening/*Timeline.cs`, `*Painter.cs`, `ConsolePicture.cs` | `OpeningTimelineTests` y `OpeningPainterTests`, sin ROM. |
| Las pantallas | `game/Opening/OpeningScreen.cs`, `HistoryScreen.cs`, `CardScreen.cs` | `tools/check_opening_view.py`: el juego dibuja lo que se arma con los datos extraídos, en dos idiomas y cinco tamaños. `compare_opening_with_game.py`, con las dos ROMs: armarlo así da lo que muestra el original en Mesen. |
| El orden, los botones y el mapa que espera | `game/Opening/ChapterOpening.cs`, `game/Menus/GameScreens.cs`, `game/Map/MapScreen.cs`, `game/Play/BattleControl.cs` | Parte `opening`: cada cuadro hasta el mapa, saltar con cinco botones, pulsar de más, la misma partida al ver y al saltar, cargar, nueve tamaños y solo japonés. |
| La música | `game/GameAudio.cs` | Partes `opening` y `title`. |
| Datos | `src/Fe4.Extraction/DataInstallation.cs` | Parte `saves`: sin una imagen o una canción, no abre, y si falta al elegir *New game*, el título lo dice. `DataInstallationTests`. Juego exportado con los datos de la versión 10: pide las ROMs, y las partidas y los ajustes quedan iguales. |
| Guías | `docs/guide` | Lectura. |
