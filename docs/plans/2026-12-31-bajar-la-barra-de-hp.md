# DAN-188 · Plan

[Spec](../specs/2026-12-31-bajar-la-barra-de-hp.md)

| Tarea | Archivos | Cómo se verifica |
| --- | --- | --- |
| Medir el original | Script temporal sobre `tools/mesen/emulator.py` | Cuadro de cada sonido, orden y dibujo de la barra; y cada captura contra la barra armada con lo extraído |
| Colores al bajar | `WindowStyle.cs`, `Gauge.cs` | Captura del juego contra los gráficos extraídos |
| Bajar un punto por cuadro | `FightWindows.cs`, `BattlePlayback.cs` | `CheckDrainingHp`: cada valor, número y color, y en qué cuadro, con golpes de 1 a 60 HP, crítico, mortal, daño 0, golpes seguidos y golpe que cura |
| Apurar | `BattlePlayback.cs` | `CheckDrainingHp`: antes de bajar, a la mitad y casi al final |
| Ver el resultado | Escena temporal, fuera de Git | Capturas con las dos letras y los dos colores de texto, también en 844 × 390, en `docs/PRUEBAS.md` |

Al final, `tools/check.sh` completo.
