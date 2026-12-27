# DAN-155 · Plan

[Spec](../specs/2026-12-27-animar-experiencia.md)

| Tarea | Archivos | Cómo se verifica |
| --- | --- | --- |
| Medir el original | Script temporal sobre `tools/mesen/capture_battle.lua` | Cuadro de cada sonido, punto de la barra y aumento |
| Llenar la barra y mostrar los aumentos | `FightWindows.cs`, `BattlePlayback.cs`, `BattleSession.cs` | `CheckExperience`: cada valor de la barra, también al pasar de 100, qué se veía al empezar cada sonido y cuántos cuadros pasan entre ellos |
| Apurar | `BattlePlayback.cs` | `CheckExperience`: antes de contar, a la mitad y después de 100; la ventana de nivel sigue abierta con todo |
| HP al curar con bastón o con un golpe | `BattlePlayback.cs` | `CheckExperience`: un punto por cuadro y los HP que se ven en cada sonido; `CheckFightSounds` y `CheckHealing` |
| Muestra para el autor | Escena temporal, fuera de Git | Video y prueba en el juego, en `docs/PRUEBAS.md` |

Al final, `tools/check.sh` completo.
