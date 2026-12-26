# Ajustes generales y cierre del prólogo

[DAN-116](https://linear.app/daniel-villasenor/issue/DAN-116) · 26 de diciembre de 2026.

## Objetivo

Que quien prueba el juego ajuste el volumen y la pantalla a su equipo y, al terminar el prólogo, sepa que llegó al final y cómo enviar su opinión.

## Cómo es el original

Después del prólogo sigue el capítulo 1, así que este cierre no existe. Tampoco hay niveles de volumen ni pantalla completa: dependían del televisor. Su menú de opciones sí permite elegir estéreo, mono o apagar la música sin apagar los efectos (`rlApplySoundOption`, en `engine/core/options.asm`). *Music* en 0 % equivale a apagarla; mono no está. Nada de esto cambia las reglas.

## Decisiones del autor

- Las opiniones se reciben en los issues de GitHub del repositorio, con su nombre nuevo, `fe4-rebirth`.
- Los ajustes y el cierre se aprobaron con capturas, con su texto.

## Alternativas

| Opción | A favor | En contra |
| --- | --- | --- |
| **A. Agregar los ajustes al menú de opciones que ya existe (elegida)** | Ya se abre desde el título y desde el mapa, con los tres controles | Hay que poder bajar un valor, no solo pasar al siguiente |
| B. Una pantalla de ajustes con barras | Más cómoda con el mouse | Otra pantalla, y dos lugares para las opciones |

Para el cierre se eligió un menú sobre el mapa, y no una pantalla aparte: *Chapter complete* y la música del final siguen ahí, y se puede volver a mirar el mapa.

## Diseño

- **`GameSettings`** guarda volumen de música y de efectos (0 a 100, de 10 en 10) y pantalla completa. `Apply` los pone en los buses *Music* y *Effects* y en la ventana. La ventana solo cambia al abrir el juego y con *Display*, para no deshacer lo que se haga con ella por otra vía. Los fundidos no tocan los buses. Parte como hasta ahora: 100 % y en ventana.
- **Archivo dañado.** Un valor que no es un número entero de 0 a 100 cuenta como 100. Tomado como 0, el juego quedaría mudo sin explicación. *Damage and HP left* y *Display* solo aceptan verdadero o falso; con otro valor quedan apagados.
- **`GameScreens.Open`** aplica los ajustes al abrir el juego. `Main` no cambia.
- **`OptionsMenu`**: izquierda y derecha van al valor anterior y al siguiente, y con el mouse, las flechas ‹ y ›. Aceptar avanza y da la vuelta, como antes. El volumen solo da la vuelta al aceptar. En el mapa, el menú se ubica de nuevo cuando la ventana cambia de tamaño.
- **`EndingMenu`**: aparece solo, dos segundos después de *Chapter complete*. Esa espera no se puede acortar, porque quien viene apurando el último evento lo cerraría sin leerlo. Parte en *Return to title*. Volver un paso deja mirar el mapa.
- **`About`**: la dirección de las opiniones y la versión, que sale de `project.godot`. La versión se ve en el título y en el cierre.

## Cómo se comprueba

1. `InputCheck`: los ajustes, los archivos dañados y el cierre, con mouse, teclado y control.
2. La pantalla completa, con el juego abierto en una pantalla: sin ventana, Godot no la cambia.
3. Capturas en tres resoluciones y aprobación del autor.
4. `tools/check.sh` sin errores.

## Fuera de alcance

- El enlace no funciona hasta que el repositorio cambie de nombre (DAN-126) y sea público (DAN-127).
