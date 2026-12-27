# DAN-145 · Verificación por etapas

1. **Etapa 1, hecha en `0a34268`.** Un único archivo de órdenes, que genera
   `tools/compare_battle_with_game.py` y leen `tools/mesen/capture_battle.lua` y
   `tools/BattleReplay/Program.cs`. El contador de órdenes va aparte del turno.
   Cubre moverse, atacar con respuesta, subir de nivel y curar con bastón. El lector
   y los errores se prueban en `tools/test_state.py`.
2. **Etapa 2, hecha en `8df2e51` y `2ee5432`.** Visitar una aldea, entrar al
   castillo, dejar un objeto en el depósito y conversar con recompensa. En la orden
   30 apareció una diferencia: el destino de un enemigo sin puesto de formación.
   Era un error del remake, corregido en DAN-146 (PR #63). La partida se repitió
   desde el inicio con el arreglo.
3. **Etapa 3.** La ruta sigue hasta tomar Evans en el turno 21, con 56 órdenes. No
   aparecieron más diferencias. En Mesen hubo que agregar: elegir el arma y la opción
   de tomar el castillo según las listas del propio menú, moverse después de atacar,
   abrir el menú del mapa en una casilla libre y observar el final del capítulo. La
   prueba exige ganar en la última orden y no antes. El diagnóstico altera un HP que
   cambió el primer ataque, no uno que ya estaba.

La ruta completa reemplaza los dos fines de turno sin mover a nadie de DAN-66, que
el plan inicial quería conservar. Los fines de turno se siguen comparando, pero ya
no ese caso exacto.

## Cómo se verifica

| Qué | Cómo |
| --- | --- |
| La partida completa y el diagnóstico | `python3 tools/compare_battle_with_game.py --check-diagnostic`, desde una partida nueva y en el commit que se revisa |
| Lector, formato de las órdenes, victoria y mensaje de la primera diferencia | `python3 tools/test_state.py` |
| Todo lo demás | `tools/check.sh` con `XDG_DATA_HOME` propio, sin pruebas omitidas |

El comando, la cobertura y los límites están en `README.md`.
