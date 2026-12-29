# Plan de DAN-178

[Spec](../specs/2026-12-28-partes-de-las-comprobaciones.md).

| Tarea | Archivos | Cómo se verifica |
| --- | --- | --- |
| Medir cada comprobación | ninguno | Tiempo y cantidad de cada una en la ejecución única. |
| Repartirlas en partes | `game/Tests/CheckParts.cs`, `game/Tests/InputCheck.cs` | La cantidad de cada comprobación es la misma que antes, y suman 4657. |
| Exigir que toda comprobación tenga parte | `game/Tests/.editorconfig`, `game/Fe4.Game.csproj` | Quitar una de su parte: no compila. |
| Correr las partes | `tools/check_game.py`, `tools/check.sh` | `tools/test_check_game.py`, con un Godot simulado, y con el real: una falla, un cierre a la mitad, una parte vacía, una comprobación vacía y una parte colgada. |
| Correr esas pruebas en cada PR | `.github/workflows/ci.yml` | CI del PR. |
| Explicarlo | `docs/guide/development.md` | Correr una parte sola con el comando de la guía. |

Además, se corren las partes más largas con todos los núcleos ocupados, para ver cuánto queda hasta el límite.
