# Plan para mostrar conversaciones y eventos

[DAN-74](https://linear.app/daniel-villasenor/issue/DAN-74) · [Spec](../specs/2026-12-25-conversaciones-y-eventos.md) · 25 de diciembre de 2026.

El trabajo se hace en la rama `feat/dan-74-conversations-and-events`.

1. **Lo que falta de la ROM.** Las esperas en `EventScriptReader.cs`, los nombres de los castillos en `DialogueExtractor.cs` y los fondos en `BackdropExtractor.cs`. *Verificación:* las comparaciones de eventos, diálogos y fondos, sin diferencias sin explicar.
2. **Límites de un evento y caminos.** `EventRunner.cs`, `BattleEvents.cs` y `SceneRoute.cs`. *Verificación, sin ROM:* `EventRunnerTests` y `SceneRouteTests`.
3. **Con quién se conversa.** `UnitChoices.cs`. *Verificación, sin ROM:* `EventRunnerTests` compara cada casilla con lo que acepta `BattleRunner`.
4. **Texto y caminatas.** `DialogueScript.cs` y `SceneWalk.cs`. *Verificación, sin ROM:* sus pruebas en `Fe4.Game.Tests`.
5. **Dibujarlos.** `DialogueView.cs`, `DialogueSide.cs`, `ScenePlayer.cs`, `SkipButtons.cs` y `BattlePlayback.cs`. *Verificación:* `SceneChecks.cs`, y capturas.
6. **Menú y opciones.** *Talk*, la velocidad del texto y los botones de saltar, en `BattleControl.cs`, `GameSettings.cs` y `project.godot`. *Verificación:* `InputCheck`, con mouse, teclado y control.
7. **Cerrar.** README, `docs/PRUEBAS.md`, `tools/check.sh` sin omisiones, PR, revisión e integración según `AGENTS.md`.
