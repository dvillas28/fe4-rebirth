# Plan para el título y las pantallas de guardar y cargar

[DAN-114](https://linear.app/daniel-villasenor/issue/DAN-114) · [Spec](../specs/2026-12-26-titulo-y-guardado.md) · 26 de diciembre de 2026.

El trabajo se hace en la rama `feat/dan-114-title-and-save-screens`.

1. **Espacios.** `game/Menus/SaveSlots.cs`. *Verificación, sin ROM:* `SaveSlotsTests`.
2. **Retomar.** `BattleSession.cs`, `MapScreen.cs`, `MapView.cs` y `ScenePlayer.cs`. *Verificación:* `SaveChecks.cs`, que compara la partida cargada con la guardada y las casillas que ya cambiaron.
3. **Pantallas.** `TitleScreen.cs`, `SaveScreen.cs`, `OptionsMenu.cs` y `GameScreens.cs`, en `game/Menus`; `Main.cs`, `BattleControl.cs`, `ChoiceMenu.cs` y `Names.cs`. *Verificación:* `SaveChecks.cs` con los tres controles, y capturas.
4. **Nombre.** `project.godot`, `SPEC.md` y `README.md`. *Verificación:* la carpeta del usuario es la misma y conserva las opciones.
5. **Cerrar.** `docs/PRUEBAS.md`, aprobación de las capturas, `tools/check.sh` sin omisiones, PR, revisión e integración según `AGENTS.md`.
