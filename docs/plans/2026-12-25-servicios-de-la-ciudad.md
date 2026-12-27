# Plan para usar los servicios de la ciudad y dar oro

[DAN-103](https://linear.app/daniel-villasenor/issue/DAN-103) · [Spec](../specs/2026-12-25-servicios-de-la-ciudad.md) · 25 de diciembre de 2026.

El trabajo se hace en `../FE4-dan-103`, en la rama `feat/dan-103-town-services`.

1. **Datos.** Crear `TownService.cs`, agregar `Services` a `LocationData` y leerlo en `ChapterExtractor.cs`. Guardar el número de cada objeto único en `TableExtractor.cs` y `EventScriptReader.cs`. *Verificación:* `ChapterExtractorTests` y ninguna diferencia en los comparadores de capítulos, tablas y eventos.
2. **Precios.** Crear `Prices.cs`. *Verificación, sin ROM:* `TownTests`, con objetos nuevos, usados, rotos y que no se gastan.
3. **Ciudad.** Crear `Town.cs`, agregar las órdenes, los sucesos y el estado, y completar `Equipment.cs`. *Verificación, sin ROM:* `TownTests`.
4. **Visitar y dar oro.** Agregarlo a `BattleRunner.cs`. *Verificación:* `TownTests` y `PrologueEventsTests`.
5. **Comparar con el original.** Repetir las operaciones en Mesen y anotarlas en `docs/PRUEBAS.md`. *Verificación:* ninguna diferencia sin explicar.
6. **Juego.** Mostrar el oro entregado en `BattlePlayback.cs`. *Verificación:* `InputCheck`.
7. **Cerrar.** `tools/check.sh` sin omisiones, PR, revisión e integración según `AGENTS.md`.
