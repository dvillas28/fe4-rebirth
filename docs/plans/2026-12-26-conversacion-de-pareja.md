# Plan para la conversación de pareja

[DAN-123](https://linear.app/daniel-villasenor/issue/DAN-123) · [Spec](../specs/2026-12-26-conversacion-de-pareja.md) · 26 de diciembre de 2026.

El trabajo se hace en la rama `feat/dan-123-lover-conversation`.

1. **Datos.** `HomeLinesExtractor.cs`, `EventExtractor.cs`, `DialogueExtractor.cs` y `ChapterEvents.cs`. *Verificación:* `EventExtractorTests`, `DialogueExtractorTests` y las comparaciones de eventos y diálogos con el desensamblado.
2. **Agua.** `BackdropExtractor.cs`. *Verificación:* `BackdropExtractorTests` y las comparaciones de fondos con el desensamblado y con Mesen, que dejan de excluir el agua.
3. **Regla.** `EventRunner.cs` y `EventStep.cs`. *Verificación, sin ROM:* `CastlesTests`. Con ROM: `PrologueEventsTests`.
4. **Pantalla.** `DialogueScript.cs`, `DialogueSide.cs` y `ScenePlayer.cs`. *Verificación:* `DialogueScriptTests`, `SceneChecks.cs` y capturas.
5. **Cerrar.** `docs/PRUEBAS.md`, `tools/check.sh` sin omisiones, PR, revisión e integración según `AGENTS.md`.
