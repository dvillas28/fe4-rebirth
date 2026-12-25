# Plan para los menús de la ciudad

[DAN-108](https://linear.app/daniel-villasenor/issue/DAN-108) · [Spec](../specs/2026-12-25-menus-de-la-ciudad.md) · 25 de diciembre de 2026.

El trabajo se hace en `../FE4-dan-75`, en la rama `feat/dan-108-town-menus`.

1. **Reglas.** Crear `TownOffers.cs` y `Gifts.cs`, y usarlos en `Town.cs` y `BattleRunner.cs`. Agregar entrar a otro castillo y dar oro a `UnitChoices.cs`. *Verificación, sin ROM:* `TownTests` y `CastlesTests`.
2. **Ciudad.** Crear `TownScreen.cs` y abrirla desde `BattleControl.cs`. *Verificación:* `CheckTown`, `CheckVisit` y `CheckTownKeys` en `InputCheck`, y capturas.
3. **Dar oro**, en el mapa y en las dos vistas del castillo. *Verificación:* `CheckGifts` en `InputCheck` y capturas.
4. **Cerrar.** `docs/PRUEBAS.md`, README, `tools/check.sh` sin omisiones, PR, revisión e integración según `AGENTS.md`.
