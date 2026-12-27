# Plan para los ajustes generales y el cierre del prólogo

[DAN-116](https://linear.app/daniel-villasenor/issue/DAN-116) · [Spec](../specs/2026-12-26-ajustes-y-cierre.md) · 26 de diciembre de 2026.

El trabajo se hace en la rama `feat/dan-116-settings-and-ending`.

1. **Ajustes.** `game/GameSettings.cs` y `game/Menus/GameScreens.cs`. *Verificación:* `SettingsChecks.cs`, con archivos dañados, y la ventana real.
2. **Menú.** `OptionsMenu.cs` y `TitleScreen.cs`, en `game/Menus`; `ChoiceMenu.cs` y `BattleControl.cs`, en `game/Play`. *Verificación:* `SettingsChecks.cs`, con los tres controles.
3. **Cierre.** `game/About.cs`, `game/Menus/EndingMenu.cs`, `BattleControl.cs` y `BattlePlayback.cs`. *Verificación:* `CheckEnding`, después de ganar el prólogo jugando.
4. **Cerrar.** `README.md`, `docs/PRUEBAS.md`, aprobación de las capturas, `tools/check.sh` sin omisiones, PR, revisión e integración según `AGENTS.md`.
