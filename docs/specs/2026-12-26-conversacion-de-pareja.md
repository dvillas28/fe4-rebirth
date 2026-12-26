# Conversación de pareja en el castillo propio

[DAN-123](https://linear.app/daniel-villasenor/issue/DAN-123) · 26 de diciembre de 2026.

## Objetivo

Que una pareja converse una vez cuando uno llega al castillo propio y el otro lo espera adentro, como en el original, y que el agua de la fuente que se ve detrás se mueva.

## Cómo es el original

- **No se elige.** Cuando una unidad entra al castillo desde el mapa, corren los eventos del capítulo. Si ninguno muestra una escena, el juego busca a su pareja y la conversación empieza sola.
- **Condiciones.** La pareja está viva, es del jugador y está dentro de su castillo. Si lo vigila, está en el mapa y no cuenta. Quien deja de vigilar y entra tampoco llega desde afuera.
- **Una vez por pareja.** Cada mujer tiene un número de evento que dura todo el juego. Si ya ocurrió, no pasa nada.
- **Efecto.** Solo se anota ese número. No da afecto, objetos ni experiencia.
- **Texto.** Una línea de quien llega, a la izquierda, y la respuesta de quien espera, a la derecha. Cada personaje tiene una de cada una, así que la conversación cambia según quién llegue.
- **Escena.** El fondo de la fuente. Los dos retratos y los dos cuadros están desde el comienzo.
- **Agua.** Tres colores que se turnan cada 5 cuadros, en 96 píxeles.

En el prólogo la única pareja posible es la de Quan y Ethlyn. El afecto que forma otras parejas todavía no existe en el remake.

Fuente: `engine/map/map_step.asm`, `engine/castle/lover_conversation.asm`, `engine/castle/conversation.asm` y `engine/units/unit_state.asm` del desensamblado.

## Alternativas

| Opción | A favor | En contra |
| --- | --- | --- |
| **A. `EventRunner` la agrega después de los eventos del capítulo (elegida)** | Está donde se sabe si un evento ya mostró algo. Se ve, se salta y se guarda como los demás eventos | `EventRunner` conoce una regla que no es de un capítulo |
| B. Una regla más en la lista de eventos del prólogo | Sin código nuevo en las reglas | Habría que inventar condiciones que la ROM no tiene, y repetirlas en cada capítulo |
| C. Una orden que el jugador elige | Más control | El original no pregunta |

Se extraen las líneas de las parejas que pueden darse en el capítulo, y no las 126 de la tabla. Las demás llevan nombres que se completan al mostrarlas, y nada las puede usar todavía.

## Diseño

- **`Fe4.Extractor`**: `HomeLinesExtractor` lee las líneas y el número de evento de cada personaje. `DialogueExtractor` agrega esas conversaciones. `BackdropExtractor` lee el movimiento del agua igual que el de las antorchas.
- **`Fe4.Core`**: `ChapterEvents.HomeLines` guarda los datos. `EventRunner` decide si hay conversación, anota el evento con `RememberForever` y entrega un paso nuevo, `SpeakAtHome`. La partida guardada no cambia de formato: ya incluye esos eventos.
- **`game`**: `ScenePlayer` muestra las dos líneas como una sola conversación. `DialogueScript` puede empezar con ambos presentes.

Hay que volver a extraer los datos.

## Cómo se comprueba

1. `CastlesTests`, sin ROM: quién llega, cada condición, que ocurra una vez, y que un evento del capítulo la posponga.
2. `PrologueEventsTests`: Quan y Ethlyn, en los dos órdenes, con los datos de la ROM.
3. Las comparaciones de eventos, diálogos y fondos con el desensamblado, sin diferencias.
4. `compare_backdrops_with_game.py`: el agua, píxel a píxel y con su ritmo, contra el original en Mesen.
5. `InputCheck`: la conversación con mouse, teclado y control, y que saltarla deje la misma partida que verla.
6. `tools/check.sh` sin errores.

## Fuera de alcance

- Comparar la regla con el original en el emulador (DAN-66).
- Las líneas de las demás parejas (DAN-125).
