# Plan para la ficha de la unidad

[DAN-109](https://linear.app/daniel-villasenor/issue/DAN-109) · [Spec](../specs/2026-12-25-ficha-de-la-unidad.md) · 25 de diciembre de 2026.

El trabajo se hace en `../FE4-dan-75`, en la rama `feat/dan-109-unit-sheet`.

1. **Reglas.** Crear `UnitSheet.cs` y agregar `NumbersOf` a `BattleForecast.cs` e `IsUseful` a `Equipment.cs`. *Verificación, sin ROM:* `UnitSheetTests`, `BattleForecastTests` y `EquipmentTests`.
2. **Ventana.** Crear `UnitSheetScreen.cs` y `StarRow.cs`, y abrirla desde `BattleControl.cs`, con una acción nueva en `project.godot`. *Verificación:* `CheckSheet` y `CheckSheetKeys` en `InputCheck`, y capturas.
3. **Castillo.** Agregar *Status* en las dos vistas, también para quien ya actuó. *Verificación:* `CheckCastle`, `CheckCastleWindow` y `CheckSheet`.
4. **Comparar** cuatro fichas con el original en Mesen.
5. **Cerrar.** `docs/PRUEBAS.md`, README, `tools/check.sh` sin omisiones, PR, revisión e integración según `AGENTS.md`. El PR incluye la mejora de `CheckManyGifts` que quedó pendiente de la revisión de DAN-108.
