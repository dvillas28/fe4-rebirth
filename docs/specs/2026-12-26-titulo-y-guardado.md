# Título, menú principal y pantallas de guardar y cargar

[DAN-114](https://linear.app/daniel-villasenor/issue/DAN-114) · 26 de diciembre de 2026.

## Objetivo

Que el juego empiece en un título con su nombre, FE4 Rebirth, y que desde ahí y desde el mapa se pueda guardar y cargar la partida.

## Cómo es el original

- **Espacios.** Son cuatro. Cada uno muestra el capítulo, su título y el turno.
- **Menú de partidas.** Cargar y borrar aparecen solo si hay algo guardado; también está empezar de nuevo. Al cargar, el cursor parte en la última guardada. Al guardar, en el espacio que se cargó o guardó por última vez en esa partida; en una nueva, en el primero.
- **Confirmación.** Guardar siempre pregunta, y parte en "sí". Cargar no.
- **Cuándo se guarda.** Desde el menú del mapa, solo antes de que alguna unidad actúe. Después, la opción no aparece. Al terminar se vuelve al mapa.
- **Orden del menú del mapa.** Unidades, objetos, datos, habilidades, opciones, guardar y terminar el turno. No hay forma de volver al título.

Fuente: `engine/save/save_menu.asm`, `engine/menus/main_map_menu.asm` y `docs/reference/save.md` del desensamblado.

## Decisiones del autor

- El juego se llama FE4 Rebirth. El título muestra el emblema del proyecto sobre el mapa del prólogo oscurecido, con el menú debajo y un aviso de que es un proyecto de fans. El título original no se extrae.
- El emblema del título es el que dice "Rebirth", sin repetir el nombre debajo. El otro se conserva en `docs/assets/fe4.png`.
- Las pantallas de guardar y cargar se aprobaron con capturas.

## Alternativas

| Opción | A favor | En contra |
| --- | --- | --- |
| **A. Un nodo `GameScreens` que cambia entre el título y la batalla (elegida)** | `Main` casi no cambia, así que calza con la extracción desde el juego (DAN-94). Un error al cargar deja el título abierto | Un nodo más |
| B. Cambiar de escena con `ChangeSceneToFile` | Es lo habitual en Godot | La partida y la carpeta de datos tendrían que pasar por un estado global |
| C. El título como ventana sobre la batalla | Sin cambio de pantalla | Habría que empezar una batalla antes de saber cuál |

**Carpeta del usuario.** Godot la nombra según `config/name`, así que cambiar el nombre dejaría atrás las opciones. Se fija la que ya se usaba (`app_userdata/FE4`) en vez de copiar los archivos: no hay migración que pueda fallar.

**Fecha.** Es la del archivo, en UTC para que el cambio de hora no altere cuál es la última. Así el formato de la partida no cambia de versión, pero copiar un archivo puede cambiar su fecha y cuál es la última.

## Diseño

- **`SaveSlots`**, sin Godot: lee y escribe los cuatro archivos `slot-N.json`. Uno que no se puede leer no impide usar los demás: su espacio dice por qué. Si otra ventana del juego guardó en un espacio mientras se elegía, no se reemplaza: comprobar y escribir ocurre de a una ventana a la vez (`saving.lock`).
- **`SaveScreen`**: la misma ventana para guardar y para cargar.
- **`TitleScreen`**: *New game*, *Continue*, *Load game*, *Options* y *Quit*. *Continue* usa la última partida que se puede leer.
- **`OptionsMenu`**: las opciones que ya tenía el mapa, ahora también en el título.
- **`BattleSession`** retoma el estado, la suerte y lo que recuerda la IA. Al retomar no se repite el comienzo del capítulo.
- **`BattleControl`** agrega *Save* y *Return to title* al menú del mapa. Al terminar el capítulo, el menú solo ofrece volver al título.

## Diferencias con el original

- *Save* aparece desactivado y dice por qué, en vez de desaparecer.
- Solo se pregunta al reemplazar una partida. En un espacio vacío no se pierde nada. Parte en *Cancel*, para no perder una partida por apurarse.
- Las opciones son del juego y no de cada partida. El original las guarda con la partida y las restaura al cargar.
- *Return to title* es nuevo. Pregunta si se perdería algo.
- El capítulo aparece como "Prologue", porque el título original todavía no se extrae.
- Al cargar, el cursor parte en el señor del ejército.

## Cómo se comprueba

1. `SaveSlotsTests`, sin ROM: escribir, leer, la última partida, archivos dañados y espacios que otro cambió.
2. `InputCheck`: guardar, reemplazar, cargar y volver al título con mouse, teclado y control; partidas que no se pueden usar; un mapa que ya cambió; y el menú al terminar.
   `SavedGameTests`, también sin ROM: partidas que no calzan con los datos.
3. Capturas del título y de cada ventana en varias resoluciones.
4. La ruta de la carpeta del usuario con el nombre nuevo.
5. `tools/check.sh` sin errores.

## Fuera de alcance

- Borrar una partida: DAN-128.
- Guardado automático y guardar entre capítulos: DAN-121.
- Volumen, pantalla completa y el final del prólogo: DAN-116.
- Cambiar el nombre del repositorio y del proyecto de Linear: DAN-126.
