# Plan de turnos, fases y órdenes

[DAN-62](https://linear.app/daniel-villasenor/issue/DAN-62) · [Spec](../specs/2026-12-24-turnos-y-ordenes.md) · 24 de diciembre de 2026.

El trabajo se hace en `../FE4-dan-62`, en la rama `feat/dan-62-turns-and-orders`.

1. **Estado.** Ampliar `BattleUnit`, `BattleState` y `BattleSetup` con lo que pide el spec. *Verificación:* reemplazar una unidad conserva lo demás; con ROM, el oro inicial de Sigurd y de un enemigo.
2. **Efectos de inicio.** Crear `src/Fe4.Core/Rules/TurnStart.cs` para estados y curación, `UnitSkills.cs` para saber si una unidad tiene una habilidad, y `src/Fe4.Core/IRandomNumbers.cs`. *Verificación, sin ROM:* un caso por fila de las tablas del spec, la prioridad entre fuentes, y el oro que alcanza justo, en parte o nada.
3. **Órdenes.** Crear `src/Fe4.Core/Battle/Orders.cs`, `BattleEvents.cs` y `src/Fe4.Core/Rules/BattleRunner.cs`. *Verificación, sin ROM:* un caso por cada rechazo; una vuelta completa de fases; la misma lista de órdenes da los mismos sucesos y el mismo estado.
4. **Comparar con el original.** En Mesen, alterar unidades justo antes de los efectos de una fase, leerlas después y comparar con `TurnStart`. Anotar el caso en `docs/PRUEBAS.md`. *Verificación:* ninguna diferencia; con un costo alterado, la comparación falla.
5. **Cerrar.** `tools/check.sh` sin omisiones, PR, revisión e integración según `AGENTS.md`.
