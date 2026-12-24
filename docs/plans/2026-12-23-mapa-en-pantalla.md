# Plan: dibujar el mapa en pantalla

Spec: [2026-12-23-mapa-en-pantalla.md](../specs/2026-12-23-mapa-en-pantalla.md). Ticket: DAN-59. Estado: aprobado el 2026-12-23.

Rama `feat/dan-59-map-view`, en su propio worktree. Cada tarea termina con sus pruebas en verde y un commit.

## 1. Cuentas de cámara y cursor

- Archivos: `game/Map/MapFrame.cs` (acercamiento y límites), `game/Map/CursorMotion.cs` (avance por casillas) y un proyecto nuevo `tests/Fe4.Game.Tests`, que compila esos dos archivos sin depender de Godot.
- Verificación: las cuatro esquinas; acercar deja fija la casilla bajo el mouse; ventanas en 16:9, 21:9, 4:3 y vertical; el cursor tarda 4 cuadros por casilla, o 2 con el botón rápido, y no sale del mapa; la cámara lo acompaña a 3 casillas del borde.

## 2. Dibujo del mapa

- Archivos: `game/Map/MapView.cs`, `game/Map/Map.tscn`, `game/Main.cs`, `game/Main.tscn`.
- Arma el `TileSet` al abrir, desde `map.json`, `tiles.png` y `animated-tiles.png`, sin suavizado. Comprueba que las imágenes tengan el tamaño que dice `map.json`.
- El mensaje de error reemplaza al mapa si algo falta o está dañado.
- Verificación: el juego abre sin errores, y muestra el mensaje al quitar cada archivo.

## 3. Cámara, cursor y controles

- Archivos: `game/Map/MapCamera.cs`, `game/Map/MapCursor.cs`, `game/project.godot` (acciones del *Input Map*).
- La cámara compensa el escalado de la ventana, para que cada píxel del original ocupe un número entero de píxeles de la pantalla.
- Verificación: una prueba manda eventos de mouse, teclado y control al juego, y revisa dónde quedan la cámara y el cursor.

## 4. Comparación de capturas

- Archivos: `game/Tests/CaptureMap.cs` y `tools/check_map_view.py`.
- El juego se abre unos segundos en ventana, en 16:9 y 21:9, y guarda capturas de las cuatro esquinas y el centro con distintos acercamientos, y de varios momentos del agua. El script las compara píxel a píxel con el mapa armado desde los archivos extraídos.
- No va en `tools/check.sh`, porque necesita una pantalla. Las capturas quedan fuera del repositorio.
- Verificación: cero diferencias, y falla si se altera una casilla a propósito.

## 5. Chequeos y documentación

- Archivos: `tools/check.sh`, `README.md`, `docs/PRUEBAS.md`.
- `check.sh` exige que el mapa esté extraído y que el juego lo cargue. El README explica los controles y cómo correr la comparación de capturas.
- Verificación: `tools/check.sh` sin errores ni pruebas saltadas.

## 6. Prueba a mano y cierre

- Tú pruebas mouse y teclado, y un control si tienes uno. Se anota en `docs/PRUEBAS.md`.
- Con tu autorización: push, PR a `dev` y squash. Después, evidencia en el ticket.

## Riesgos

- **Escalado de la ventana.** Godot escala la interfaz según el tamaño de la ventana, y eso podría deformar los píxeles. Lo cubre la tarea 4.
- **Control.** Sin uno físico, solo se prueba con eventos simulados, y así quedaría anotado.
