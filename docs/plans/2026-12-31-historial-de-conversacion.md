# Plan de DAN-159

Spec: [historial de conversación](../specs/2026-12-31-historial-de-conversacion.md).

| Tarea | Archivos | Cómo se verifica |
| --- | --- | --- |
| Muestra con tres aspectos | Ninguno: se borra después | La elige el autor. |
| Guardar lo que se dice | `game/Play/DialogueScript.cs` | Parte `conversation-log`: todas las conversaciones del prólogo, en los dos idiomas, completas, en orden y con quien habla. En cada paso termina en la misma letra que su caja. |
| Los nombres | `game/Play/Names.cs`, `BattleSession.cs` | La misma parte: ningún retrato del prólogo queda sin nombre. |
| La lista | `game/Play/ConversationLog.cs` | La misma parte: con mouse, teclado y control se abre al final, se recorre entera y se cierra. Cabe en todos los tamaños, idiomas, letras y colores. `letters-log` la repite con la letra original. |
| El botón, sus teclas y la pausa | `game/Play/SkipButtons.cs`, `ScenePlayer.cs`, `BattleControl.cs`, `BattlePlayback.cs`, `game/Map/MapCamera.cs`, `game/GameAudio.cs`, `game/project.godot` | La misma parte: un evento es igual cuadro por cuadro si se abre muchas veces o ninguna. La música no avanza con la lista abierta. `fight-style`: los botones no tapan textos ni caras. |
| La opción y *Controls* | `game/GameSettings.cs`, `game/Menus/OptionsMenu.cs`, `ControlsScreen.cs` | Partes `settings`, `saves` y `conversation-log`: se guarda, viene apagada, y apagada no hay botón ni teclas. |
| Guía y pruebas a mano | `docs/guide/playing.md`, `docs/PRUEBAS.md` | Se leen contra el juego. |
