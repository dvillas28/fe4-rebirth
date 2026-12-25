# Plan para los menús del castillo

[DAN-107](https://linear.app/daniel-villasenor/issue/DAN-107) · [Spec](../specs/2026-12-25-menus-del-castillo.md) · 25 de diciembre de 2026.

El trabajo se hace en `../FE4-dan-75`, en la rama `feat/dan-107-castle-menus`.

1. **Reglas.** Mover a `Castles.cs` y `Places.cs` las condiciones de tomar, defender y visitar que están en `BattleRunner.cs`. Agregar `PlaceActionsAt`, `CanWaitAt` y `goesOut` a `UnitChoices.cs`, y `CanActInside` a `Castles.cs`. *Verificación, sin ROM:* `UnitChoicesTests` y `CastlesTests`.
2. **Lugares.** Crear `CastleSeatData.cs` y `CastleSeatExtractor.cs`, y guardarlos en `castle-seats.json`. *Verificación:* `CastleSeatExtractorTests` y ninguna diferencia en `tools/compare_castle_seats_with_disassembly.py`.
3. **Menús.** Mostrar el motivo en `ChoiceMenu.cs`, agregar las acciones a `BattleControl.cs` y dejar que `BattlePlayback.cs` reciba a quien ya se dibujó afuera. *Verificación:* `InputCheck`.
4. **Castillo.** Crear `CastleScreen.cs`, la ventana sobre el mapa y la opción en `GameSettings.cs`. *Verificación:* `InputCheck` y capturas.
5. **Ganar el prólogo** en el juego, con `CheckVictory` en `InputCheck`, y anotarlo en `docs/PRUEBAS.md`.
6. **Cerrar.** `tools/check.sh` sin omisiones, PR, revisión e integración según `AGENTS.md`.
