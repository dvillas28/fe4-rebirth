# Plan de DAN-180

Spec: [letra negra y pantalla de las ROMs](../specs/2026-12-28-letra-y-pantalla-de-roms.md).

| Tarea | Archivos | Cómo se verifica |
| --- | --- | --- |
| Elegir la letra y guardarla | `game/GameSettings.cs`, `game/Menus/OptionsMenu.cs` | Parte `settings`: con mouse, teclado y control, cambia, se guarda y se ve al momento. Un archivo dañado usa la blanca. |
| Aplicarla a las ventanas de fondo claro | `game/Style/LetterPalette.cs`, `WindowStyle.cs`, `game/Menus/GameScreens.cs` | Parte `style`: contraste de 4,5 o más con las dos, y las ventanas con color de bando no cambian. |
| Dar estilo a la pantalla de las ROMs y centrarla | `game/Style/SetupStyle.cs`, `game/RomSetup.cs`, `game/Main.cs` | Parte `style`: al centro y sin textos cortados, con un mensaje de error, en siete tamaños. El autor aprueba una captura. |
| Que *Release* la reconozca | `tools/rom_screen.png`, `tools/test_open_package.py` | Las pruebas de paquetes, también con un paquete roto de tres formas. *Release* en Linux y Windows. |
