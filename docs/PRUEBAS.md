# Pruebas a mano

Una sección por prueba, con la más reciente arriba. Las capturas no se suben al repositorio.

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
