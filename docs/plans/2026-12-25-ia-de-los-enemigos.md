# Plan de la IA de los enemigos

[DAN-67](https://linear.app/daniel-villasenor/issue/DAN-67) · [Spec](../specs/2026-12-25-ia-de-los-enemigos.md) · 25 de diciembre de 2026.

El trabajo se hace en `../FE4-dan-67`, en la rama `feat/dan-67-enemy-ai`.

1. **Planes.** Crear `PlanData.cs` y `PlanExtractor.cs`, y agregar a `ChapterData.cs` el oro de las aldeas y cómo cambia el mapa, con `TileChange.cs` y `DamageExtractor.cs`. *Verificación:* `PlanDataTests`, `PlanExtractorTests`, y ninguna diferencia en `tools/compare_plans_with_disassembly.py` y `tools/compare_chapters_with_disassembly.py`.
2. **Estado y órdenes.** Agregar a `BattleState.cs`, `Orders.cs`, `BattleEvents.cs` y `BattleRunner.cs` los saqueos, los castillos y los grupos sin líder. *Verificación, sin ROM:* `BattleRunnerTests` y `FightTests`.
3. **Decisiones.** Crear `ArmyAi.cs`, `GroupPlan.cs`, `DistanceMap.cs` y `AiFighter.cs` en `src/Fe4.Core/Rules/Ai`. *Verificación, sin ROM:* `ArmyAiTests`, con pruebas propias de la elección de blanco. Al alterar cada término de la nota, falla alguna.
4. **Comparar con el original.** En Mesen, anotar cada decisión de seis turnos y de cientos de situaciones al azar. Dejar los seis turnos en `PrologueAiTests` y anotar el caso en `docs/PRUEBAS.md`. *Verificación:* ninguna diferencia sin explicar.
5. **Juego.** Conectar la IA en `BattleSession.cs` y `BattleControl.cs`, y mostrar los sucesos nuevos en `BattlePlayback.cs`. *Verificación:* `InputCheck` termina el turno y revisa que los enemigos actuaron. Revisar a la vista tres fases enemigas.
6. **Cerrar.** `tools/check.sh` sin omisiones, PR, revisión e integración según `AGENTS.md`.
