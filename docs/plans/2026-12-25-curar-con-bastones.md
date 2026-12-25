# Plan para curar con bastones

[DAN-113](https://linear.app/daniel-villasenor/issue/DAN-113) · [Spec](../specs/2026-12-25-curar-con-bastones.md) · 25 de diciembre de 2026.

El trabajo se hace en la rama `feat/dan-113-healing-staves`.

1. **Regla.** Crear `Healing.cs` y `Wear.cs`, y usar `Wear` en `Fight.cs`. *Verificación, sin ROM:* `HealingTests` y las pruebas de combate que ya existían.
2. **Orden.** Agregar `HealOrder` y `StaffUsed`, y ejecutarla en `BattleRunner.cs`. *Verificación, sin ROM:* `HealingTests`.
3. **Qué se puede elegir.** `HealsFrom` y `HealsOn` en `UnitChoices.cs`. *Verificación, sin ROM:* `HealingTests` compara cada casilla con lo que acepta `BattleRunner`.
4. **Comparar con el original.** Repetir los casos en Mesen, dejarlos en `PrologueEventsTests` y anotarlos en `docs/PRUEBAS.md`. *Verificación:* ninguna diferencia sin explicar.
5. **Menús y clic directo.** `BattleControl.cs`, `BattleSession.cs`, `ChoiceMenu.cs` y `GameWindow.cs`. *Verificación:* `CheckHealing` en `InputCheck`, con mouse, teclado y control.
6. **Mostrar la cura.** `BattlePlayback.cs` y `HealGlow.cs`. *Verificación:* `InputCheck` y capturas en tres proporciones de pantalla.
7. **Cerrar.** `tools/check.sh` sin omisiones, PR, revisión e integración según `AGENTS.md`.
