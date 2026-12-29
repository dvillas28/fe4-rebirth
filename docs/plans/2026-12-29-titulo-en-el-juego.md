# Plan de DAN-167

Spec: [el título en el juego](../specs/2026-12-29-titulo-en-el-juego.md).

| Tarea | Archivos | Cómo se verifica |
| --- | --- | --- |
| Muestra | Ninguno: se borra después | La aprueba el autor. |
| Cuándo suena la canción en el original | Ninguno | Mesen, con la ROM japonesa: en qué cuadro empieza `title-intro-end` y en cuál cambia de parte. |
| La pantalla y el emblema | `game/Menus/TitleStage.cs`, `TitleEmblem.cs`, `emblem.png.import` | Parte `title`: luz, blanco, lugar, fondo y sombra en cada cuadro. Todo cabe y nada se tapa en nueve tamaños. |
| El menú y los botones | `game/Menus/TitleScreen.cs` | Parte `title-buttons`: mouse, teclado y control saltan y abren el menú, y pulsar de más no elige nada. Partes `saves`, `settings` y `style`: lo demás sigue igual. |
| La música | `game/GameAudio.cs`, `game/Menus/GameScreens.cs` | Parte `title`: sigue con cada ventana, termina al jugar y empieza de nuevo al volver. |
| Datos | `src/Fe4.Extraction/DataInstallation.cs`, `tools/check.sh`, `game/Map/MapScreen.cs`, `MapView.cs` | Parte `saves`: sin una imagen o una canción del título, o sin las del mapa, no abre. Juego exportado con los datos de la versión 8: pide las ROMs, y las partidas y los ajustes quedan iguales. |
| Lo que nadie usa ya | `game/Map/MapFrame.cs`, `MapCamera.cs` | Compila y pasan sus pruebas. |
