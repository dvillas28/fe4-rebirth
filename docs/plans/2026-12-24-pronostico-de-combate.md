# Plan del pronóstico de combate

[DAN-90](https://linear.app/daniel-villasenor/issue/DAN-90) · [Spec](../specs/2026-12-24-pronostico-de-combate.md) · 24 de diciembre de 2026.

El trabajo se hace en `../FE4-dan-90`, en la rama `feat/dan-90-battle-forecast`.

1. **Datos.** Crear `src/Fe4.Core/Data/CombatData.cs`, `src/Fe4.Extractor/CombatExtractor.cs` y `tools/compare_combat_with_disassembly.py`. *Verificación:* ninguna diferencia con el desensamblado; con un valor alterado, la comparación falla; un valor desconocido detiene la extracción.
2. **Estado.** Agregar las muertes a `InventoryItem` y el amante a `BattleUnit`.
3. **Regla.** Crear `src/Fe4.Core/Rules/BattleForecast.cs`. *Verificación, sin ROM:* un caso por regla del spec, en `BattleForecastTests`.
4. **Comparar con el original.** En Mesen, alterar las unidades, ejecutar la rutina del juego y comparar sus valores. Dejar al menos cinco combates del prólogo en `PrologueBattleTests` y anotar el caso en `docs/PRUEBAS.md`. *Verificación:* ninguna diferencia; con una regla alterada, la comparación falla.
5. **Cerrar.** `tools/check.sh` sin omisiones, PR, revisión e integración según `AGENTS.md`.
