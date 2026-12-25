# IA de los enemigos

[DAN-67](https://linear.app/daniel-villasenor/issue/DAN-67) · 25 de diciembre de 2026.

## Objetivo

Que los ejércitos que no controla el jugador decidan como en el original, con las mismas órdenes que él. Alcanza con lo que usa el prólogo. Lo demás falla con un error que dice qué falta.

## Cómo es el original

**Grupos y planes.** Cada unidad enemiga está en un grupo, del 1 al 8. Los grupos actúan en ese orden y, dentro de cada uno, primero las unidades que llegaron último. En cada fase el grupo recorre su plan desde el principio y se queda con el primer paso que le dé algo que hacer. Si ninguno lo hace, no actúa.

| Paso | Qué hace |
| --- | --- |
| Atacar un castillo | Va hacia él, si es de un enemigo |
| Defender un castillo | Se queda y ataca desde su casilla, si el castillo es suyo y hay alguien cerca |
| Saquear | Cada unidad va a la aldea que le quede más cerca, si queda alguna |
| Atacar | Va hacia el enemigo más cercano |
| Atacar o esperar | Ataca si alguno del grupo puede pelear en este turno. Si no, nadie se mueve |
| Hablar | El líder va hacia un personaje |
| Condiciones | Desde un turno, o tras un evento, sigue otro plan |

Un grupo que perdió a su líder olvida el plan y ataca.

**Turno de una unidad.** En orden: toma un castillo enemigo a su alcance o ataca a quien lo cuida; saquea o habla, si es lo que busca el grupo; elige un ataque; y si no hay ninguno, avanza. Si el grupo tiene líder, todos van hacia donde él llegaría con el 70 % de su movimiento, así que no deja atrás al resto.

**A quién ataca.** Prueba cada arma, contra cada enemigo, desde cada casilla posible. La nota de cada opción es:

- más el daño que espera hacer, según la probabilidad de acertar;
- más lo que al rival le falte para llegar a 21 de HP, y 20 más si un golpe lo derrota;
- menos el daño que espera recibir;
- menos lo que a ella le falte para llegar a 21 de HP;
- menos la cantidad de enemigos que podrían atacar esa casilla, hasta 7.

Gana la nota más alta y, en un empate, la casilla más cercana. Pero por cada opción después de la primera se tira un número de 0 a 99. Si es 50 o más, la suerte decide si esa opción reemplaza a la mejor. El límite sube 10 por cada estrella de liderazgo del líder.

**Rarezas que se conservan.** Cambian decisiones o el azar que se gasta:

- Los rivales se evalúan como estaban al comenzar la fase, también su terreno.
- Al quedarse en su casilla, una unidad calcula con el terreno de la última casilla que miró.
- Para saber si un grupo puede pelear, no se usa el terreno del rival, y las armas eficaces se confunden con el movimiento.
- Quien no se mueve ni ataca no gasta su turno.

**Aldeas y castillos.** Cada saqueo quita 500 de oro. Una aldea empieza con 5000 y se destruye en 0. Un castillo sin defensa cambia de dueño. Si era del jugador y no es su castillo principal, se destruye. Al vencer a quien lo cuida, la IA entra enseguida.

Cada saqueo cambia el dibujo de la aldea. Sus seis casillas pasan a ruinas de a poco, y las que ya son ruinas dejan de dar evasión: tras cada saqueo hay 1, 1, 2, 2, 3, 3, 4, 4, 5 y 6. El número de la aldea elige uno de cuatro órdenes. Un castillo destruido también cambia sus casillas.

## Alternativas

| Opción | A favor | En contra |
| --- | --- | --- |
| **A. Reglas en `Fe4.Core` y planes extraídos de la ROM (elegida)** | Se compara decisión por decisión con el original. Un capítulo nuevo solo trae otros planes. | Hay que conservar también las rarezas. |
| B. IA propia, que solo imite el estilo | Más simple. | No cumple el ticket: los enemigos no harían lo mismo. |
| C. Planes escritos a mano en C# | Evita un formato de datos. | Los valores no saldrían de la ROM, y habría que repetirlo en cada capítulo. |

## Diseño

**Datos.** `PlanData` guarda el plan de cada grupo de cada ejército, en `extracted/chapters/prologue-plans.json`. Lo escribe `PlanExtractor`, que se detiene ante un paso desconocido. `LocationData` tiene el oro de cada aldea y cómo cambian sus casillas (`Damage`), que lee `DamageExtractor`.

**Estado.** `BattleState` recuerda el oro que queda en las aldeas, lo destruido, el mapa como va quedando, los eventos ocurridos y los grupos sin líder.

**Órdenes.** `RaidOrder`, `SeizeOrder` y `TalkOrder`. Las dos primeras tienen reglas en `BattleRunner`. Tomar un castillo con el jugador es de DAN-69, y hablar, de DAN-68: por ahora fallan con un error.

**Decisiones.** `ArmyAi`, en `Rules/Ai`, dice de quién es el turno (`NextUnit`) y qué orden da (`Decide`). Recibe el mismo azar que los combates, como en el original.

**Juego.** Al terminar la fase del jugador, `BattleControl` pide una orden tras otra a la IA y muestra cada una. Hay avisos nuevos para los saqueos, los castillos tomados y lo destruido, y el mapa muestra los derrumbes.

**Lo que falta y falla.** Bastones, armas de largo alcance, unidades en `Berserk` y las demás maneras de elegir blanco. El prólogo no las usa.

## Cómo se comprueba

1. Pruebas sin ROM de la elección de blanco, los planes, los saqueos y los castillos.
2. Una prueba con la ROM repite los primeros seis turnos del original, con el jugador quieto: cada decisión, el azar gastado y el HP.
3. En Mesen, situaciones al azar: se compara la primera unidad que actúa, su orden y el generador de azar.
4. Los planes, el oro y los derrumbes se comparan todos con el desensamblado.
5. `tools/check.sh` sin errores.

## Fuera de alcance

- Los eventos del prólogo (DAN-68). Sin ellos no llegan refuerzos, Gandolf sigue en el mapa y Midir en Yngvi. **En el juego, los enemigos todavía no repiten los turnos del original**, aunque ante la misma situación deciden lo mismo.
- El puente de (12, 15), que el original levanta en la apertura y cambia los caminos (DAN-68).
- Perder la partida (DAN-68).
- El color del estandarte de un castillo cuando cambia de dueño (DAN-69). No cambia su terreno.
- La IA más hábil que el original ofrece tras terminar el juego.
