# DAN-146 · Verificación

1. En ArmyAiTests reproducir sin ROM la diferencia entre el puesto 31 y el
   ordinario. Ejecutar antes y después de cambiar ArmyAi.SetDestinations.
2. En BattleSetup distinguir el puesto de una unidad de grupo de una llegada
   individual. Comprobar las dos unidades iniciales afectadas en la ROM y los
   bytes de desplazamiento en PrologueAiTests.
3. Repetir desde el inicio las 30 órdenes de DAN-145 en 8df2e51 con el Core
   corregido. Exigir igualdad completa hasta el turno 11, incluido Arvis,
   los 9 HP de Midir y las 29 órdenes anteriores. Ejecutar tools/check.sh
   con datos de Godot aislados.

4. En SavedGameTests reanudar una partida anterior con el puesto implícito y comprobar que no se altera el de las llegadas ni un puesto explícito.
5. Comprobar filas envueltas y guardia en ArmyAiTests, guardado y carga de
   253 a 255 en SavedGameTests y entradas de grupo en EventRunnerTests.
