# Mostrar las unidades en el mapa

Ticket: [DAN-65](https://linear.app/daniel-villasenor/issue/DAN-65). Estado: aprobado el 2026-12-24, con la opción A.

## Objetivo

Ver las unidades del prólogo en su posición del primer turno, animadas y con el color de su bando, y ver los datos de la que se apunta. Con esto se cierra la parte visible de M1.

## Qué se verá

- Las 37 unidades del primer turno: 4 del jugador, 1 aliada y 32 enemigas, en su animación de espera. No se mueven ni se pueden elegir: eso es DAN-73.
- Un panel con nombre, clase, nivel y HP al poner el cursor sobre una unidad, con mouse, teclado o control. Si no hay unidad, no hay panel. Se ubica en una esquina y cambia de lado para no tapar el cursor.
- Los jugables tienen nombre en inglés. **Los enemigos y todas las clases saldrán en japonés**, porque sus nombres en inglés aún no se extraen (DAN-56).

## Cómo es el original

- El color del bando reemplaza los colores del jugador en el mismo sprite.
- Las unidades cambian de imagen cada 16 cuadros. El original reparte el cambio de cada sprite en unos cuadros, porque la consola no alcanza a copiarlos todos juntos. El remake los cambia a la vez.
- La mitad superior de los sprites altos queda delante de todas las unidades. En lo demás, queda delante la unidad que entró antes al mapa. El cursor va encima de todo.
- El HP máximo de un personaje viene en sus datos, con tope de 80. El de un enemigo genérico se calcula: HP base de su clase + crecimiento de HP de la clase × nivel / 100, sin decimales. Un Axe Fighter de nivel 10 tiene 45.

## Alternativas para dibujar

| Opción | A favor | En contra |
| --- | --- | --- |
| **A. Un nodo por unidad y un shader que cambia los colores (elegida)** | Cada unidad podrá moverse, ponerse gris o recibir luz por separado. Usa las imágenes ya extraídas. | Los sprites altos se dibujan en dos partes para respetar el orden. |
| B. Un solo nodo que dibuja todas las unidades | Menos nodos, y el orden se controla en un solo lugar. | Mover o iluminar una unidad obliga a rehacerlo. |
| C. Crear al cargar una imagen por bando | No necesita shader. | Hasta cinco copias de cada imagen, y se aparta de lo que pide el ticket. |

## Diseño

- `Fe4.Core`: la regla del HP máximo, con pruebas. Es la primera estadística; DAN-54 agrega las demás. El juego solo muestra el resultado.
- `game/Map`: un nodo para la unidad, otro que crea y ordena a todas, el shader y el panel.
- `MapScreen` carga también personajes, clases y el capítulo. Si falta un archivo, se ve el mismo aviso de hoy.
- El HP actual es el máximo, porque aún no hay combate ni eventos.

## Cómo se comprueba

1. Pruebas sin ROM: HP de un personaje y de un enemigo, tope de 80, orden de dibujo y lado del panel.
2. HP de las 37 unidades comparado con la memoria del juego en Mesen.
3. Capturas de la ventana comparadas por píxel con el juego en Mesen, en las zonas con unidades.
4. El chequeo de controles apunta a una unidad y a una casilla vacía, con mouse y teclado, y revisa el panel.
5. `tools/check.sh` sin errores, y prueba a mano en `docs/PRUEBAS.md`.

## Fuera de alcance

- Mover y elegir unidades (DAN-73), y las que llegan después (DAN-68).
- Nombres en inglés de enemigos y clases (DAN-56).
- Retratos, inventario y el resto de las estadísticas.
