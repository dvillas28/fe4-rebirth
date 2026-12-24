# Turnos, fases y órdenes

[DAN-62](https://linear.app/daniel-villasenor/issue/DAN-62) · 24 de diciembre de 2026.

## Objetivo

Definir en `Fe4.Core` cómo avanza una partida y la única forma de cambiar su estado. El jugador, la IA y las pruebas dan las mismas órdenes.

## Cómo es el original

**Orden.** Cada turno, los ejércitos actúan en el orden de sus números. El jugador es el 0. El contador de turnos se detiene en 999.

**Al comenzar un turno,** a todas las unidades se les descuenta un turno de su estado, del último ejército al primero. El que llega a cero termina.

**Al comenzar la fase de un ejército,** se revisan sus unidades, en el orden en que se unieron:

| Estado | Efecto |
| --- | --- |
| Sano, silencio, sueño o furia | Se cura con la primera fuente que le corresponda |
| Curado (*Cured*) | Descuenta otro turno. Si termina aquí, recupera todo el HP |
| Mercenario (*Freelancer*) | Descuenta otro turno. Si termina aquí, gana 3000 de oro, con un tope de 50 000 |
| Cautivo | Nada |

Los estados sin duración no terminan solos.

| Fuente, en orden | Cuánto cura | Cuánto cuesta |
| --- | --- | --- |
| Iglesia | Todo | 5 de oro por HP |
| `Recover` | Todo | Nada |
| Defender un castillo | 20 % del HP máximo | 5 de oro por HP |
| `Renewal` | De 5 a 10, al azar | Nada |

Solo paga el jugador. Si no le alcanza, se cura lo que pueda pagar. Con menos de 5 de oro pasa a la fuente siguiente. Paga el 20 % completo aunque le falte menos HP. Ninguna curación supera los 80 HP.

`Recover` y `Renewal` pueden venir del personaje o de lo que lleva. Otras habilidades también vienen de la clase. Un arma solo cuenta si está equipada.

**Defender un castillo** es estar en la casilla del castillo, dos más arriba de su puerta. Cuenta si el castillo es del ejército de la unidad o de un aliado. Al comenzar el capítulo, cada castillo es del ejército que lo tiene como propio. Después puede cambiar de dueño.

**Actuar.** Cada unidad actúa una vez por fase, y no puede hacerlo dormida. Vuelve a estar disponible cuando termina la fase de su ejército. Una unidad no puede esperar en la puerta del castillo propio de su ejército: tiene que entrar o defender.

**Oro inicial.** El valor de la ROM vale 1000 de oro en los personajes con ficha propia y 100 en los demás, donde viene de la clase.

## Alternativas

| Opción | A favor | En contra |
| --- | --- | --- |
| **A. Una orden incluye el destino y la acción (elegida)** | Cada orden es completa. Deshacer un movimiento es cosa de la pantalla, y no ocupa lugar en el estado ni en la lista. | El juego debe recordar el destino mientras se elige la acción. |
| B. Mover y actuar por separado | Sigue los pasos del jugador. | Agrega un estado intermedio, una orden para deshacer y más casos inválidos. |

El original se comporta como A: el movimiento no es definitivo hasta que se elige la acción.

## Diseño

**Estado.** El campo de batalla guarda además el turno, el ejército activo, los castillos y de quién es cada uno. Cada unidad guarda si ya actuó, su oro, su estado y cuántos turnos le quedan de él.

**Órdenes.** Por ahora, dos: esperar en una casilla y terminar la fase. Las demás se agregan con la regla que las necesita.

**Ejecución.** Recibe un estado y una orden, y devuelve el estado nuevo y los sucesos en orden: turno y fase que comienzan, unidad que se mueve con su ruta, acción terminada, curación y fin de un estado. `game` los muestra. Una orden inválida da un error con el motivo, sin gastar números al azar.

**Comienzo.** Empezar la partida es una operación aparte, que abre el primer turno y la fase del jugador.

**Fases.** Todo ejército tiene una, aunque no le queden unidades, porque los eventos la usan. El suceso indica si se anuncia: siempre la del jugador, y las demás si tienen nombre y unidades.

**Azar.** Se recibe como dependencia. DAN-55 dará el generador del original.

## Cómo se comprueba

1. Pruebas sin ROM: orden de las fases, cada estado, cada fuente y su prioridad, costos, topes, cada orden inválida y la repetición de una lista de órdenes.
2. En Mesen, con la ROM japonesa: el oro inicial, quién empieza defendiendo un castillo y el resultado de los efectos de inicio de fase, con HP, oro, estado y terreno alterados para cubrir los casos.
3. `tools/check.sh` sin errores.

## Fuera de alcance

- Atacar y `Canto` (DAN-61).
- Tomar castillos, entrar y salir, y curarse dentro (DAN-69). Hasta entonces, ninguna unidad puede terminar en la puerta de su castillo propio, tampoco las de la IA.
- Eventos de turno, y ejércitos cuya fase depende de un evento (DAN-68).
- Puntos de amor al comenzar el turno (DAN-89).
- Cómo se adquiere cada estado, y lo que hace una unidad con furia.
