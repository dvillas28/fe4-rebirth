# Plan: mostrar las unidades en el mapa

Spec: [2026-12-24-unidades-en-el-mapa.md](../specs/2026-12-24-unidades-en-el-mapa.md). Ticket: DAN-65. Estado: aprobado el 2026-12-24.

Rama `feat/dan-65-map-units`, en su propio worktree. Cada tarea termina con sus pruebas en verde y un commit.

## 1. HP máximo

- Archivos: `src/Fe4.Core/Rules/UnitStats.cs`, `tests/Fe4.Core.Tests/UnitStatsTests.cs`.
- Usa el HP propio del personaje, con tope de 80. Si no tiene, lo calcula con su clase y su nivel.
- Verificación, sin ROM: un personaje con HP propio, uno sobre el tope, un enemigo, y un cálculo que se redondea hacia abajo.

## 2. Unidades en el mapa

- Archivos: `game/Map/MapUnit.cs`, `MapUnits.cs`, `side_colors.gdshader`, `Map.tscn`, `MapScreen.cs`.
- `MapUnits` crea una unidad por cada una de las que empiezan en el capítulo, lleva el ritmo de la animación para todas y dice cuál hay en una casilla.
- `MapUnit` dibuja su sprite en dos partes, para que la mitad superior de los altos quede delante de las demás unidades. El shader cambia los colores del jugador por los de su bando.
- `MapScreen` carga personajes, clases y capítulo. Si el mapa y el capítulo no miden lo mismo, o una unidad usa un personaje que no existe, se ve el aviso de datos dañados.
- Verificación: `tools/check_map_view.py` arma el mapa con unidades a partir de los archivos extraídos y lo compara por píxel con la ventana, con y sin cursor.

## 3. Panel

- Archivos: `game/Map/UnitPanel.cs`, `PanelPlace.cs`, `Map.tscn`, `tests/Fe4.Game.Tests/PanelPlaceTests.cs`.
- Muestra nombre, clase, nivel y HP actual y máximo. Aparece abajo a la izquierda, o a la derecha si el cursor está en la mitad izquierda de la pantalla.
- No recibe el mouse, para no volver a bloquear el mapa como pasó con `Main`.
- Verificación: pruebas del lado que ocupa. `game/Tests/InputCheck.cs` apunta a Sigurd y a una casilla vacía con mouse y teclado, revisa los textos, y comprueba que el mouse mueve el cursor y arrastra el mapa también sobre el panel.

## 4. Comparación con el juego

- Archivos: `docs/PRUEBAS.md` y, si hace falta, `README.md`.
- Con Mesen, en el primer turno: el HP máximo de las 37 unidades contra la memoria del juego, el orden de la lista de unidades, y los píxeles de las zonas con unidades contra la ventana del remake.
- Las capturas no se suben al repositorio.

## 5. Cierre

- `tools/check.sh` sin errores ni pruebas saltadas, y los chequeos de ventana.
- Te muestro capturas y lo pruebas a mano **antes** de integrar.
- Con tu autorización: push, PR a `dev` y squash. Después, evidencia en el ticket.

## Riesgos

- **Letras japonesas.** La fuente de Godot no las trae y usa las del sistema. Acá funcionan si está instalada Noto CJK, como en este equipo, pero en otros podrían salir cuadros. Si DAN-56 no lo resuelve, habrá que incluir una fuente: lo anoto en un ticket.
- **Superposición.** En el primer turno pueden faltar casos de sprites encimados para comparar. Lo que no aparezca queda comprobado solo con el desensamblado, y se dirá así en la evidencia.
