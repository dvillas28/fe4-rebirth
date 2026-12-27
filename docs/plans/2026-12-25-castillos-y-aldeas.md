# Plan para tomar castillos, visitar aldeas y entrar a los castillos

[DAN-102](https://linear.app/daniel-villasenor/issue/DAN-102) · [Spec](../specs/2026-12-25-castillos-y-aldeas.md) · 25 de diciembre de 2026.

El trabajo se hace en `../FE4-dan-102`, en la rama `feat/dan-102-castles-and-villages`.

1. **Estado.** Agregar `InsideCastle` y `MustLeaveGate` a `BattleUnit.cs`, y `UnitsInside`, `AllUnits` y `ClosedVillages` a `BattleState.cs`. Usar `AllUnits` en `TurnStart.cs`, `EventRunner.cs` y `Places.cs`. *Verificación:* las pruebas que ya había siguen pasando.
2. **Reglas.** Crear `Castles.cs`, agregar las órdenes a `Orders.cs`, los sucesos a `BattleEvents.cs` y las reglas a `BattleRunner.cs`. Marcar a los prisioneros en `Fight.cs`. *Verificación, sin ROM:* `CastlesTests`.
3. **Aldea cerrada.** Leer su cambio de mapa en `DamageExtractor.cs` y guardarlo en `LocationData`. *Verificación:* ninguna diferencia en `tools/compare_chapters_with_disassembly.py`.
4. **Prólogo.** Cambiar `PrologueEventsTests` para que dé las órdenes en vez de avisar a los eventos. *Verificación:* las pruebas pasan.
5. **Comparar con el original.** En Mesen, tomar Yngvi, visitar, entrar, hablar con Arvis y tomar Evans. Anotarlo en `docs/PRUEBAS.md`. *Verificación:* ninguna diferencia sin explicar.
6. **Juego.** Mostrar los sucesos nuevos en `BattlePlayback.cs`. *Verificación:* `InputCheck`.
7. **Cerrar.** `tools/check.sh` sin omisiones, PR, revisión e integración según `AGENTS.md`.
