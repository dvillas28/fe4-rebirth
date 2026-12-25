# Plan de la experiencia y la subida de nivel

[DAN-92](https://linear.app/daniel-villasenor/issue/DAN-92) · [Spec](../specs/2026-12-25-experiencia.md) · 25 de diciembre de 2026.

El trabajo se hace en `../FE4-dan-92`, en la rama `feat/dan-92-experience`.

1. **Estado y sucesos.** Agregar `Experience` a `BattleUnit.cs`, y `ExperienceGained` y `LevelGained` a `BattleEvents.cs`.
2. **Regla.** Crear `src/Fe4.Core/Rules/Experience.cs` y conectarla en `Fight.cs` y `BattleRunner.cs`. *Verificación, sin ROM:* `ExperienceTests`, con un caso por regla del spec. Cada prueba falla si se piden más o menos números al azar que los previstos.
3. **Comparar con el original.** En Mesen, alterar también la experiencia, el nivel y los crecimientos, y comparar cómo queda cada unidad. Dejar las subidas del prólogo en `PrologueBattleTests` y anotar el caso en `docs/PRUEBAS.md`. *Verificación:* ninguna diferencia; con una regla alterada, la comparación falla.
4. **Cerrar.** `tools/check.sh` sin omisiones, PR, revisión e integración según `AGENTS.md`.
