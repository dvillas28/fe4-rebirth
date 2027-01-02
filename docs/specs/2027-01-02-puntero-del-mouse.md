# Puntero del mouse (DAN-207)

El original se maneja con control. El cursor de casillas muestra la selección del mapa. En PC hay además una flecha que indica dónde cae el clic, incluso fuera del mapa.

El autor eligió **A1 · Plata** en [DAN-207](https://linear.app/daniel-villasenor/issue/DAN-207#comment-464c2ea9-3ca2-485c-a139-6e7a04b7b4c3). La punta queda en (1, 1) dentro de un PNG transparente de 36 × 36 píxeles. Cada celda del dibujo ocupa 2 × 2 píxeles. El borde azul oscuro se distingue sobre el pergamino y el centro marfil sobre el bosque.

Al abrir la escena principal en PC, Godot asigna la imagen a la flecha de la ventana. Así el sistema gestiona la entrada y salida de la ventana. Con la ruta en `project.godot`, la primera importación intenta leer una textura que todavía no existe y falla la comprobación del juego. Dibujarla sobre la escena exigiría ocultar el puntero del sistema, seguir el movimiento y compensar la escala de la interfaz.

La flecha mantiene el mismo aspecto sobre los botones. No hay opciones nuevas ni cambios en las zonas de clic, el cursor de casillas o la detección del dispositivo.
