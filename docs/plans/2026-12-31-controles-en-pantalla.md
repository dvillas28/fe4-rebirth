# Plan de DAN-174

Spec: [controles en pantalla](../specs/2026-12-31-controles-en-pantalla.md).

| Tarea | Archivos | Cómo se verifica |
| --- | --- | --- |
| Muestra con tres lugares y dos aspectos | Ninguno: se borra después | La elige el autor. |
| Último dispositivo usado | `game/LastDevice.cs`, `game/Menus/GameScreens.cs` | Parte `hints-mouse`: un temblor del mouse o de la palanca no lo cambia; usarlo de verdad, sí. |
| Qué hace cada botón ahora | `game/Play/ControlHint.cs`, `BattleHints.cs`, y `Hints` en cada pantalla | Partes `hints-mouse`, `hints-keyboard` y `hints-gamepad`: en cada momento del juego se aprieta cada botón. Si dice que está disponible, algo cambia; si no, nada. |
| Nombres cortos | `game/Menus/ControlsScreen.cs` | `hints-mouse` y `settings`: son los de `project.godot`. |
| La franja, y el lugar que le deja el resto | `game/Map/ControlStrip.cs`, `MapCamera.cs`, `MapFrame.cs`, `game/Play/GameWindow.cs` y las pantallas completas | Partes `strip-*`: las pruebas de tamaño que ya existían, repetidas con la franja, en todas las ventanas y con las dos letras. |
| Que no parpadee, ni frene, ni reciba clics | `game/Map/ControlStrip.cs` | Parte `strip`: el turno enemigo entero, los bordes del mapa, los eventos y los clics. |
| La opción | `game/GameSettings.cs`, `game/Menus/OptionsMenu.cs` | Partes `settings` y `strip`: se guarda, viene apagada, y apagada la franja no ocupa nada. |
| Guía y pruebas a mano | `docs/guide/playing.md`, `docs/PRUEBAS.md` | Se leen contra el juego. |
