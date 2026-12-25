# Plan de los eventos del prólogo

[DAN-68](https://linear.app/daniel-villasenor/issue/DAN-68) · [Spec](../specs/2026-12-25-eventos-del-prologo.md) · 25 de diciembre de 2026.

El trabajo se hace en `../FE4-dan-68`, en la rama `feat/dan-68-prologue-events`.

1. **Formato.** Crear `ChapterEvents.cs`, `Occurrence.cs` y `EventStep.cs` en `src/Fe4.Core/Data`. *Verificación, sin ROM:* `ChapterEventsTests`.
2. **Extractor.** Crear `EventExtractor.cs`, `EventScriptReader.cs`, `LoverExtractor.cs` y `PlayerItems.cs`. *Verificación:* `EventExtractorTests`, y ninguna diferencia en `tools/compare_events_with_disassembly.py` y `tools/compare_with_disassembly.py`.
3. **Reglas.** Crear `EventRunner.cs`, `ArrivalTile.cs` y `Places.cs`. Agregar a `BattleState.cs` lo que vale para otros capítulos y el resultado de la partida, y a `BattleRunner.cs` los avisos, la orden de hablar y la derrota. *Verificación, sin ROM:* `EventRunnerTests` y `BattleRunnerTests`.
4. **Prólogo completo.** Probar en `PrologueEventsTests` cada evento, y cambiar `PrologueAiTests` para que use los eventos en vez de aplicarlos a mano. *Verificación:* las mismas órdenes, HP y azar que anotó Mesen.
5. **Comparar con el original.** En Mesen, una partida normal, una con Yngvi tomado y una con las casillas de llegada ocupadas. Anotarlo en `docs/PRUEBAS.md`. *Verificación:* ninguna diferencia sin explicar.
6. **Juego.** Cargar los eventos en `BattleSession.cs` y mostrar los sucesos nuevos en `BattlePlayback.cs`, `BattleControl.cs` y `MapUnits.cs`. *Verificación:* `InputCheck`, `tools/check_map_view.py` y capturas de tres turnos.
7. **Cerrar.** `tools/check.sh` sin omisiones, PR, revisión e integración según `AGENTS.md`.
