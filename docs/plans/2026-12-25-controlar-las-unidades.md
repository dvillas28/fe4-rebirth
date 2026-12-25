# Plan: controlar las unidades

Spec: [2026-12-25-controlar-las-unidades.md](../specs/2026-12-25-controlar-las-unidades.md). Ticket: DAN-73. Rama `feat/dan-73-control-units`.

## 1. Qué puede hacer una unidad

- Archivos: `src/Fe4.Core/Rules/UnitChoices.cs`, `tests/Fe4.Core.Tests/UnitChoicesTests.cs`.
- Verificación, sin ROM: el orden de los blancos, el arma equipada primero, la casilla que gasta menos, muros, asalto, la puerta del castillo propio y Canto. Además, todas las órdenes posibles en una batalla contra las que acepta `BattleRunner`.

## 2. Números para los menús

- Archivos: `src/Fe4.Core/Rules/BattleForecast.cs`, `tests/Fe4.Core.Tests/BattleForecastTests.cs`.
- Verificación, sin ROM: la vida que queda con uno y con varios ataques, y el poder, el acierto y la evasión de un arma sin nadie más.

## 3. El mapa muestra la batalla

- Archivos: `game/Map/`: `MapUnit`, `MapUnits`, `RangeOverlay`, `MapCursor`, `MapCamera`, `UnitPanel` y `MapScreen`.
- Verificación: `tools/check_map_view.py` compara el mapa por píxel, que no debe cambiar.

## 4. Menús, órdenes y resultados

- Archivos: `game/Play/`, `game/GameSettings.cs`, `game/project.godot`, `README.md`.
- Verificación: `game/Tests/InputCheck.cs` juega un turno entero con cada dispositivo, sin usar los otros. También cancela en cada paso, cambia las opciones y las vuelve a abrir, y muestra todos los tipos de suceso.

## 5. Cierre

- `tools/check.sh` sin errores ni pruebas omitidas.
- Capturas en 16:9 y 21:9, y registro en `docs/PRUEBAS.md`.
- PR a `dev`, revisión independiente e integración.
