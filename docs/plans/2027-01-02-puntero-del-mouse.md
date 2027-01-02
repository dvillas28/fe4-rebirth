# Puntero del mouse (DAN-207)

1. Guardar A1 · Plata en `game/Style/MousePointer.png`. Comparar los píxeles opacos con la matriz y la paleta de Linear, comprobar la transparencia restante y revisar que Godot importe sin pérdida ni mapas de bits reducidos.
2. Asignar la imagen y la punta en `game/Main.cs` al abrir el juego en PC. Verificar la primera importación sin caché. Comprobar en una ventana del juego la forma y el punto de clic que recibe el sistema. Repetir a otra resolución y en pantalla completa. Al salir de la ventana debe recuperarse el puntero anterior.
3. Probar una casilla, una fila y un botón pequeño en el juego. Revisar fondos claros y oscuros, el cursor de casillas y la alternancia de mouse y teclado. Registrar en `docs/PRUEBAS.md` lo observado y los límites de plataforma y dispositivo.
4. Ejecutar `tools/check.sh` con ambas ROMs. Comprobar que no se omitan pruebas y que pasen, entre otras, las de cambio de dispositivo y entrada en el mapa.
