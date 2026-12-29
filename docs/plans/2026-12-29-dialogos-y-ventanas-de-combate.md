# Plan de DAN-169

Spec: [diálogos y ventanas de combate](../specs/2026-12-29-dialogos-y-ventanas-de-combate.md).

| Tarea | Archivos | Cómo se verifica |
| --- | --- | --- |
| Muestra con variantes | Ninguno: se borra después | El autor la aprueba. |
| Marcos de alto fijo, sombras, barra, emblema y etiquetas | `game/Style/WindowStyle.cs`, `FrameBox.cs`, `LetterPalette.cs`, `Gauge.cs`, `PixelPicture.cs`, `PixelGrid.cs`, `game/Map/PictureFile.cs` | Parte `fight-style`: alto, contraste y barra. A mano: capturas comparadas píxel a píxel con los PNG extraídos y sus sombras. |
| Diálogos y botones para saltar | `game/Play/DialogueSide.cs`, `DialogueView.cs`, `SkipButtons.cs` | Parte `fight-style`: en siete tamaños, el texto queda en su cuadro y ni la cara ni los botones lo tapan. Parte `events`: saltar, avanzar y la velocidad siguen igual. |
| Pronóstico y datos del arma | `game/Play/ForecastWindow.cs`, `WeaponWindow.cs` | Parte `forecast-style`: en siete tamaños, dos lugares, dos idiomas y con o sin resultado, los nombres más largos caben y los valores no se mueven. Parte `map`: teclas, control y clics. |
| HP, experiencia, nivel, avisos y fase | `game/Play/FightWindows.cs`, `GameWindow.cs`, `BattlePlayback.cs`, `ScenePlayer.cs` | Parte `fight-style`: con los nombres más largos, en siete tamaños. Partes `notices`, `fight-notices` y `units`: las duraciones y los botones no cambian. |
