# Plan de DAN-185

Spec: [guardado, controles y cierre](../specs/2026-12-29-guardado-controles-y-cierre.md).

| Tarea | Archivos | Cómo se verifica |
| --- | --- | --- |
| Marcos del guardado y franja de las tablas | `game/Style/WindowStyle.cs`, `FrameBox.cs`, `ScreenPictures.cs` | Parte `full-screens`: cada marco mide lo que debe en ocho tamaños, y la letra llega al contraste. |
| Guardar, cargar y borrar | `game/Menus/SaveScreen.cs`, `game/Style/SaveSword.cs` | Parte `full-screens`: ningún texto se corta, se sale de su marco ni tapa a otro, con partidas dañadas y con el motivo más largo. Parte `saves`: mismos archivos, y mouse, teclado y control siguen igual. |
| Controles | `game/Menus/ControlsScreen.cs` | Parte `settings`: todo cabe y nada se corta en ocho tamaños, y se abre y cierra igual que antes. |
| Fin de la partida | `game/Style/GameOverScreen.cs`, `game/Play/BattlePlayback.cs`, `BattleControl.cs` | Parte `full-screens`: tiempos y lugares de la sombra. Parte `ending`: perder y volver al título. |
| Muestra | Ninguno: se borra después | La aprueba el autor. |
| Buscar ventanas con el aspecto anterior | Ninguno | `grep` de `GameWindow` sin `SetLook`, `StyleBoxFlat`, `TallButton` y `Highlight`: solo quedan el castillo y la ciudad, que quitan ese código en DAN-184. |
