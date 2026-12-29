# Plan de DAN-138

Spec: [estilo de las ventanas](../specs/2026-12-28-estilo-de-ventanas.md).

| Tarea | Archivos | Cómo se verifica |
| --- | --- | --- |
| Muestra de un menú y un diálogo, con variantes | Ninguno: se borra después | El autor la aprueba. |
| Dibujar los marcos y la mano sin deformarlos | `game/Style/PixelGrid.cs`, `PixelPanel.cs`, `FrameBox.cs`, `MarkBox.cs` | Parte `style`: en siete tamaños de ventana, cada píxel ocupa un número entero y empieza en uno de la pantalla. A mano: los bordes de las capturas, comparados con los PNG extraídos. |
| Definir el estilo en un solo lugar | `game/Style/WindowStyle.cs`, `game/Play/GameWindow.cs`, `game/Menus/GameScreens.cs` | Parte `saves`: si falta un gráfico, el juego lo dice al abrir. |
| Aplicarlo a los menús, las opciones y los datos del arma | `game/Play/ChoiceMenu.cs`, `WeaponWindow.cs`, `game/Menus/EndingMenu.cs`, `TitleScreen.cs`, `game/Play/BattleControl.cs` | Parte `style`: en los siete tamaños y con los nombres en inglés y japonés, ninguna ventana sale de la pantalla y ningún texto se corta. Tampoco al cambiar de tamaño con ellas abiertas, y la fila elegida de una lista larga siempre se ve. Las demás partes comprueban que mouse, teclado y control siguen igual. |
| Aplicarlo a la información de la unidad | `game/Map/UnitPanel.cs`, `Map.tscn`, `MapScreen.cs` | Parte `style`: lleva el color de su bando. Parte `map`: no le quita el mouse al mapa. |
| Pedir las ROMs otra vez a quien ya tenía datos | `src/Fe4.Extraction/DataInstallation.cs` | `DataInstallationTests`, y a mano con el juego exportado. |
