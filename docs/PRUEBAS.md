# Pruebas a mano

Una sección por prueba, con la más reciente arriba. Las capturas no se suben al repositorio.

## 2026-12-24: recorrer el mapa se siente bien (DAN-59)

**Caso:** el autor recorre el mapa del prólogo a mano.

**Pasos:** `dotnet build && godot --path game`. Mover el cursor y la cámara, y acercar y alejar.

**Esperado:** velocidad, bordes y acercamiento cómodos.

**Obtenido:** aprobado, sin ajustes. No quedó registrado con qué dispositivos se probó. Mouse, teclado y control están cubiertos con eventos simulados en `game/Tests/InputCheck.cs`.

## 2026-12-24: el juego dibuja el mapa sin deformarlo (DAN-59)

**Caso:** el mapa se ve igual a los archivos extraídos, sin líneas entre casillas ni píxeles deformados, en 16:9 y 21:9.

**Pasos:** `python3 tools/check_map_view.py`. Abre el juego en ventanas de 1280 × 720, 1600 × 900, 1366 × 768, 1680 × 720 y 1511 × 647. En cada una, y con cada acercamiento, captura las cuatro esquinas y un punto intermedio, y compara cada píxel.

**Esperado:** ninguna diferencia.

**Obtenido:** 115 capturas idénticas. Al cambiar una casilla a propósito, o al ignorar el escalado de la ventana, la comparación falla.

## 2026-12-23: el mapa del prólogo se ve como en el juego (DAN-51)

**Caso:** el mapa armado con los archivos de `extracted/maps/prologue/` es igual al que muestra el juego original, incluida el agua en movimiento.

**Pasos**

1. Abrir la ROM japonesa en Mesen 2.1.1 y empezar una partida nueva. Saltar la introducción con Start.
2. Ocultar los sprites y las capas 2 y 3, para ver solo el mapa.
3. Recorrer el mapa entero con la cámara y capturar la pantalla cada 8 cuadros. Se hizo con un script de Mesen.
4. Comparar cada captura, píxel a píxel, con la misma zona del mapa armado, en cada una de las 32 imágenes de la animación.

**Esperado:** ninguna diferencia.

**Obtenido:** 195 capturas.

- 181 son idénticas. En dos de ellas la cámara estaba en movimiento y hubo que correr la zona 16 píxeles para que calzaran.
- 14 difieren en 20 o 28 píxeles, siempre en el estandarte de los castillos de las casillas (6, 15) y (34, 25). El juego lo cambia según el dueño del castillo, así que no es parte del mapa inicial.
- Aparecen las 32 imágenes de la animación, y cada una dura 8 cuadros.
- El borde exterior del mapa, de 8 píxeles, no se pudo comparar: el juego nunca lo muestra. Sí coincide con el desensamblado.
