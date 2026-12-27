# DAN-153 · Plan

1. **Regla y orden** (`Equipment.cs`, `Orders.cs`, `BattleRunner.cs`). Se verifica en `EquipOrderTests`, sin ROM:
   qué armas ofrece y en qué orden, qué se rechaza, que no gasta la acción ni impide guardar, `Canto`, puerta,
   puesto de guardia, y que responde a un ataque con el arma elegida.
2. **Menú** (`BattleControl.cs`, `BattleSession.cs`). Se verifica en `game/Tests/EquipChecks.cs`: con mouse, teclado y
   control, cambiar el arma, deshacer, salir con aviso, guardar, cargar y recibir un ataque. Con teclado, los
   demás menús donde aparece.
3. **Comparación con Mesen** (`tools/compare_battle_with_game.py --equip`). Una ruta corta equipa y deshace tras moverse,
   en `Canto`, en la puerta y en el puesto de guardia, y equipa al guardar. Compara arma, usos, posición, HP
   y azar después de cada paso, con fases enemigas entre medio.
4. **Nada más cambia.** Repetir la comparación completa del prólogo y `tools/check.sh`.
5. Anotar la prueba en `docs/PRUEBAS.md` y la ruta en el README.
