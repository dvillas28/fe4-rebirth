# DAN-115 · Plan

| Tarea | Archivos | Cómo se verifica |
| --- | --- | --- |
| Extraer el tema de Midir y Gerrard | `AudioExtractor.cs` | `AudioExtractorTests`; `tools/compare_audio_with_disassembly.py`, con y sin `--mesen` |
| Voces, buses, fundidos y avisos | `GameAudio.cs`, `default_bus_layout.tres` | `AudioChecks`: `CheckMusic` |
| Fases, combate y avisos del mapa | `BattlePlayback.cs`, `MapUnits.cs` | `AudioChecks`: `CheckFightSounds`; `CheckEveryEvent`, `CheckDefeat` y `CheckVictory` |
| Música y pasos de los eventos | `ScenePlayer.cs` | `SceneChecks`: después de cada evento queda la misma música mirándolo que saltándolo |
| Menús, cursor y ventanas | `BattleControl.cs`, `MapCursor.cs`, `ChoiceMenu.cs` y las pantallas | `AudioChecks`: `CheckMenuSounds` |
| Título, guardar, cargar y borrar | `GameScreens.cs`, `SaveScreen.cs`, `TitleScreen.cs` | `SaveChecks`, con mouse, teclado y control |
| Sonido que falta | `GameAudio.cs` | `OpeningChecks` |

Al final, `tools/check.sh` completo y la prueba de oído del autor, en
`docs/PRUEBAS.md`.
