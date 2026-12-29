# Plan de DAN-184

Spec: [estilo del castillo y la ciudad](../specs/2026-12-29-castillo-y-ciudad.md).

| Tarea | Archivos | Cómo se verifica |
| --- | --- | --- |
| Agrandar un dibujo sin deformarlo, y la letra blanca en fondos oscuros | `game/Style/ScreenBackdrop.cs`, `PixelGrid.cs`, `WindowStyle.cs` | Parte `castle-style`: la escala es entera en ocho tamaños, y lo que se ve es igual al centro del dibujo |
| Muestra del patio, la ciudad y cada servicio | Ninguno: se borra después | El autor elige la variante |
| Dar el estilo al patio | `game/Play/CastleScreen.cs` | Parte `castle-style`: con los 24 lugares ocupados, en siete tamaños, en inglés y japonés, ningún texto se corta ni tapa a otro, y nadie queda sobre la alfombra. Parte `castle`: mouse, teclado y control, en las dos formas de mostrar el castillo |
| Dar el estilo a la ciudad | `game/Play/TownScreen.cs`, `BattleControl.cs` | Parte `castle-style`: en cada pestaña, también mientras pregunta, cada texto queda dentro de su marco. Parte `castle`: lo que hace la ciudad no cambia, y con el mouse se sale con *Leave* o con el clic derecho |
| Quitar el aspecto anterior de las ventanas, después de DAN-185 | `game/Play/GameWindow.cs` | Compila sin advertencias, y pasan todas las partes |
| Explicarlo | `docs/guide/development.md`, `docs/PRUEBAS.md` | Revisión |
