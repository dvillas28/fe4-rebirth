# Tomar castillos, visitar aldeas y entrar a los castillos

[DAN-102](https://linear.app/daniel-villasenor/issue/DAN-102), primera parte de [DAN-69](https://linear.app/daniel-villasenor/issue/DAN-69) · 25 de diciembre de 2026.

## Objetivo

Que las reglas permitan ganar el prólogo: el jugador toma castillos, visita aldeas, y sus unidades entran a su castillo, salen y lo defienden. Cada acción es una orden validada, igual que mover o atacar.

## Cómo es el original

| Acción | Quién puede | Qué pasa |
| --- | --- | --- |
| Tomar | Una unidad del jugador de clase Knight Lord o Junior Lord, en la puerta de un castillo enemigo que nadie defiende. En los demás ejércitos, cualquiera | El castillo cambia de dueño y termina la acción. Si lo tomó el jugador, sus prisioneros quedan libres. Si era la sede de un ejército, ese ejército se va. Después corren los eventos |
| Visitar | Cualquier unidad del jugador, en una aldea que no esté cerrada ni destruida | La unidad recibe el oro que le queda a la aldea, hasta 50 000 en total. La aldea se cierra: nadie más la visita ni la saquea |
| Entrar | Una unidad en la puerta del castillo de su ejército, o que lo está defendiendo | Queda dentro y termina la acción. Los eventos de volver al castillo no corren si lo estaba defendiendo |
| Defender | Una unidad en la puerta de un castillo propio o aliado sin defensor, o dentro del suyo | Pasa a la casilla del castillo y termina la acción |
| Salir | Una unidad que está dentro o que defiende, si la puerta está libre | Aparece en la puerta y desde ahí tiene todo su movimiento. Si defendía, ese turno no puede defender otro castillo |

Detalles que se conservan:

- **La puerta del castillo propio.** Nadie se queda ahí. No se puede esperar, y si una unidad del jugador ataca o habla desde ella, lo único que puede hacer después es entrar o defender, aunque se haya dormido en el combate. Las de otros ejércitos entran solas, sin avisar a los eventos.
- **Canto.** En el segundo movimiento se puede todo menos atacar. Quien defiende y ataca sin salir se queda en su puesto.
- **Prisioneros.** Van al último castillo de la lista del capítulo. Al liberarlos aparecen dentro de la sede de su ejército, sanos, con todos sus HP y sin haber actuado. Capturar a alguien no cuenta como perderlo. Si el arma que lo venció le cambió el estado, el original no lo encuentra entre los prisioneros y no lo libera. Pasa lo mismo si ya tenía un estado con duración: los turnos siguen corriendo y, al acabarse, deja de contar como prisionero. Cada liberación también se avisa a los eventos, antes que la toma del castillo; el capítulo 1 lo usa.
- **Curación dentro.** Va después de `Recover` y antes de `Renewal`. El jugador recupera un 20 % de sus HP máximos y paga 5 de oro por HP. Los demás se recuperan gratis y por completo. A un prisionero no se le cura.
- **El inicio del turno** también alcanza a quienes están dentro: sus estados avanzan y pueden volver a actuar. Los eventos los encuentran, y reciben el pago por los castillos.

## Alternativas

| Opción | A favor | En contra |
| --- | --- | --- |
| **A. Una lista aparte de unidades dentro de castillos, `UnitsInside` (elegida)** | `Units` sigue siendo lo que hay en el mapa, una por casilla. La IA, el alcance, los combates y el dibujo no cambian. | Lo que alcanza a todos tiene que usar `AllUnits`. |
| B. Todas en `Units`, con una marca | Hay una sola lista. | Cada recorrido tendría que saltarse a las de adentro. Olvidarlo en uno haría pelear o dibujar a quien no está. |
| C. Guardarlas en cada castillo | Se parece a cómo se ve en el juego. | Una unidad cambiaría de forma al entrar, y buscarla por número sería más difícil. |

## Diseño

**Órdenes.** `SeizeOrder` ya sirve para el jugador. Son nuevas `VisitVillageOrder`, `EnterCastleOrder` y `GuardCastleOrder`. No hay una orden para salir: cualquier orden con otro destino saca primero a la unidad por la puerta. `Castles.GoOut` da el estado con la unidad afuera, para que el juego calcule su alcance.

**Estado.** `BattleUnit.InsideCastle` dice en qué castillo está; su posición es la puerta. `MustLeaveGate` marca a la que tiene que entrar o defender. `BattleState.ClosedVillages` guarda las aldeas cerradas.

**Datos.** El extractor agrega a cada aldea el cambio de mapa que la muestra cerrada.

**Juego.** Muestra los sucesos nuevos. No ofrece todavía las acciones: el menú es de DAN-75. Por eso `UnitChoices` no propone atacar desde la puerta del castillo propio, aunque las reglas lo acepten: la unidad quedaría esperando una respuesta que el jugador no puede dar.

## Cómo se comprueba

1. `CastlesTests`, sin ROM: cada acción, sus condiciones y los detalles de arriba.
2. `PrologueEventsTests`, con la ROM: tomar Yngvi y Evans, visitar la aldea del Speed Ring y volver a Chalphy, dando las órdenes.
3. `tools/compare_chapters_with_disassembly.py` compara el cambio de mapa de las aldeas cerradas.
4. En Mesen, con las unidades puestas en su lugar y usando el menú: en qué casilla queda Midir al tomar Yngvi, la visita, la curación dentro de Chalphy, la conversación con Arvis y el oro al tomar Evans.
5. `tools/check.sh` sin errores.

## Fuera de alcance

- La ciudad: comprar, vender, reparar, el depósito, dar dinero y entrar a un castillo que no es la sede (DAN-103). La arena (DAN-104).
- El menú para elegir estas acciones (DAN-75) y el estandarte del dueño (DAN-83).
- La conversación de una pareja al volver al castillo, como la de Quan y Ethlyn (DAN-74).
- Que la IA saque a sus unidades de un castillo. En el prólogo ninguna entra. Si pasara, `ArmyAi` falla con un error que lo dice.
- Deirdre no puede salir del castillo desde el capítulo 3.
