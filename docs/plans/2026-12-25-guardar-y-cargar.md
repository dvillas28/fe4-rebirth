# Plan para guardar y cargar partidas

[DAN-76](https://linear.app/daniel-villasenor/issue/DAN-76) · [Spec](../specs/2026-12-25-guardar-y-cargar.md) · 25 de diciembre de 2026.

El trabajo se hace en la rama `feat/dan-76-save-and-load`.

1. **Estado.** `ReplacedTiles` en `BattleMap.cs` y `CanSave` en `BattleState.cs`. *Verificación, sin ROM:* `SavedGameTests`.
2. **Memoria de la IA.** `AiMemory.cs`, y recibirla y entregarla en `ArmyAi.cs`. *Verificación, sin ROM:* `ArmyAiTests`.
3. **Qué se guarda.** `SavedGame.cs`, `SavedUnit.cs` y `SavedItem.cs`, en `src/Fe4.Core/Saves`. *Verificación, sin ROM:* `SavedGameTests` compara cada propiedad.
4. **Archivo.** `SaveFile.cs`: versión, suma y reemplazo seguro. *Verificación, sin ROM:* `SavedGameTests`, y un programa temporal al que se mata mientras guarda.
5. **Partida completa.** `PrologueSaveTests.cs`, con la ROM. *Verificación:* cero diferencias entre las dos partidas. Con los números al azar sin restaurar, la prueba falla.
6. **Comparar con el original.** Mesen, anotado en `docs/PRUEBAS.md`. *Verificación:* ninguna diferencia sin explicar.
7. **Cerrar.** `tools/check.sh` sin omisiones, PR, revisión e integración según `AGENTS.md`.
