# Plan de los golpes de un combate

[DAN-91](https://linear.app/daniel-villasenor/issue/DAN-91) · [Spec](../specs/2026-12-24-golpes-de-combate.md) · 24 de diciembre de 2026.

El trabajo se hace en `../FE4-dan-91`, en la rama `feat/dan-91-resolve-strikes`.

1. **Datos.** Extraer en `src/Fe4.Extractor/TableExtractor.cs` en qué se convierte un objeto roto y qué sueltan los jefes, y agregarlo a `tools/compare_with_disassembly.py`. *Verificación:* ninguna diferencia con el desensamblado.
2. **Orden y sucesos.** Agregar `AttackOrder` a `Orders.cs` y los sucesos a `BattleEvents.cs`. Guardar en `BattleUnit` las victorias, el movimiento de `Canto` y si `Miracle` está listo.
3. **Regla.** Crear `src/Fe4.Core/Rules/Fight.cs` y conectarla en `BattleRunner.cs`. *Verificación, sin ROM:* un caso por regla del spec, en `FightTests`. Cada prueba falla si el combate pide más o menos números al azar que los previstos.
4. **Corregir el asalto.** Cambiar la distancia de 0 a 1 en `BattleForecast.cs`, sus pruebas y el spec del pronóstico.
5. **Comparar con el original.** En Mesen, alterar las unidades y el azar, ejecutar la rutina del juego y comparar golpes, azar y estado final. Dejar los combates del prólogo en `PrologueBattleTests` y anotar el caso en `docs/PRUEBAS.md`. *Verificación:* ninguna diferencia; con una regla alterada, la comparación falla.
6. **Cerrar.** `tools/check.sh` sin omisiones, PR, revisión e integración según `AGENTS.md`.
