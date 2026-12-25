# Eventos del prólogo

[DAN-68](https://linear.app/daniel-villasenor/issue/DAN-68) · 25 de diciembre de 2026.

## Objetivo

Que en el prólogo ocurra lo que tiene que ocurrir, en el mismo turno y con la misma condición que en el original: refuerzos, conversaciones, el rapto de Edain, castillos tomados y el fin del capítulo. Alcanza con lo que usa el prólogo. Un comando desconocido detiene la extracción.

## Cómo es el original

Cada capítulo tiene una escena de apertura y una lista de reglas: *cuando* pasa algo, *si* se cumplen unas condiciones, *entonces* se ejecuta un guion. El guion mezcla cambios de la batalla, como traer una unidad, con cosas que solo se ven, como un diálogo o la cámara.

| Cuándo | Qué ocurre |
| --- | --- |
| Turno 1, fase de Evans | Gandolf rapta a Edain y vence a Midir. Ambos salen, sube el puente de (12, 15) y Evans queda con Yngvi, que cuida DiMaggio |
| Turno 2, fase del jugador | Llegan Azel y Lex |
| Turno 3, fase del jugador | Llegan Quan, Finn y Ethlyn |
| El jugador toma Yngvi | Midir se une |
| Siguiente fase de Evans | Salen 15 unidades de Evans y baja el puente |
| Siguiente fase de Arvis | Llega Arvis, que busca a Sigurd |
| Sigurd habla con Arvis, o al revés | Sigurd recibe la Silver Sword y Arvis se va. El diálogo depende de si Azel sigue vivo |
| Sigurd habla con Azel, Lex, Quan o Ethlyn | Solo un diálogo. Lo empiezan ellos |
| Se visita una aldea | Un diálogo, y en una de ellas el Speed Ring |
| Sigurd vuelve a Chalphy | Un diálogo |
| Cae Quan o Ethlyn | Se van los dos. Si cae Finn, se va solo |
| El jugador toma Evans | Cada unidad recibe oro por los castillos y termina el capítulo |

Detalles que se conservan:

- Ante una misma acción solo cuenta la primera regla que calza. Las reglas del comienzo de una fase no se excluyen entre sí.
- Una fase comienza, y sus reglas se revisan, aunque el ejército no tenga unidades.
- Si la casilla de llegada está ocupada, la unidad que llega caminando va a una libre cercana, buscada en el mismo orden.
- La pelea del rapto cuenta como una derrota de Midir, pero no como su muerte.
- Quan y Ethlyn son pareja desde que están los dos.
- Al comenzar se marca un evento que vale para toda la partida, y otro si caen Quan, Ethlyn o Finn.
- La muerte de Sigurd termina la partida.

## Alternativas

| Opción | A favor | En contra |
| --- | --- | --- |
| **A. Extraer reglas y guiones a JSON con tipos, y ejecutarlos en `Fe4.Core` (elegida)** | Los valores salen de la ROM y se comparan uno por uno. Lo desconocido falla al extraer. Otro capítulo solo agrega los pasos que le falten. | Hay que dar un tipo a cada comando. |
| B. Interpretar los bytes de la ROM al jugar | Casi no hay que traducir. | Lleva a las reglas los detalles de la consola, y un comando desconocido fallaría a mitad de una partida. |
| C. Escribir los eventos a mano en C# | Es lo más corto para un capítulo. | Los valores no saldrían de la ROM, y habría que repetirlo en cada capítulo. |

## Diseño

**Datos.** `ChapterEvents` guarda la apertura, las reglas, los cambios del mapa y quiénes pueden hablar, en `extracted/chapters/prologue-events.json`. `Occurrence` es lo que una regla espera y `EventStep`, cada paso de un guion. Los que heredan de `StageStep` solo se muestran. Los diálogos quedan como su dirección en la ROM: el texto es de DAN-63.

**Extractor.** `EventExtractor` lee las reglas y `EventScriptReader`, los guiones. Se omiten los comandos que solo hacen esperar a la consola, cargan gráficos o redibujan.

**Reglas.** `BattleRunner` avisa a `EventRunner` lo que va pasando: comienza una fase, dos personajes pelean, alguien cae. `EventRunner` cambia el estado y devuelve, en orden, lo que hay que mostrar. `BattleState` recuerda además lo que vale para los capítulos siguientes y si la partida se ganó o se perdió. Al terminar, no acepta más órdenes.

**Hablar.** `TalkOrder` ya tiene reglas: la unidad se mueve junto a la otra, habla y gasta su turno.

**Juego.** Muestra quién llega, quién se va, el puente, los castillos tomados y un aviso final, que se queda en pantalla. Los pasos de las escenas llegan como `SceneShown` y por ahora no se ven.

## Lo que depende de DAN-69

El capítulo termina cuando el jugador toma Evans, y tomar castillos es de DAN-69. Se reparte así:

- **DAN-68:** todo lo que ocurre *después* de tomar un castillo, visitar una aldea o volver a Chalphy. Se prueba con `EventRunner.Tell`, que recibe el aviso.
- **DAN-69:** las órdenes del jugador para hacerlo, que solo tienen que dar ese aviso, y liberar a los cautivos.

Hasta entonces el capítulo se puede perder, pero no ganar jugando.

## Cómo se comprueba

1. Pruebas del intérprete con guiones hechos a mano, sin ROM.
2. Pruebas con la ROM: el rapto, los refuerzos, la toma de Yngvi, Arvis y el fin del capítulo.
3. `tools/compare_events_with_disassembly.py` compara cada regla, paso, cambio del mapa y conversación con el desensamblado.
4. En Mesen, tres partidas sin mover a nadie se repiten con los eventos extraídos y se comparan las unidades, las órdenes, los eventos y el azar.
5. `tools/check.sh` sin errores.

## Fuera de alcance

- Mostrar las escenas y la opción de hablar en el menú (DAN-74), y extraer los diálogos (DAN-63).
- La escena del mapa del mundo antes del capítulo.
- Dos escenas en la misma fase. El original solo ejecuta una y deja la otra para después. Haría falta tomar Yngvi en el turno 1, y ninguna unidad del jugador alcanza a llegar.
- Dos unidades en una misma casilla. El original lo permite si una aparece sin caminar donde ya hay otra. Aquí falla con un error. En el prólogo no ocurre: la única que aparece así llega junto al puente de (12, 15), y nadie puede cruzar el río mientras está arriba. Lo comprueba una prueba.
