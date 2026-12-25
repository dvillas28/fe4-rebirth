# Usar los servicios de la ciudad y dar oro

[DAN-103](https://linear.app/daniel-villasenor/issue/DAN-103), segunda parte de [DAN-69](https://linear.app/daniel-villasenor/issue/DAN-69) · 25 de diciembre de 2026.

## Objetivo

Que las reglas permitan comprar, vender, reparar y guardar objetos en la ciudad de un castillo, visitar castillos propios que no son la sede y dar oro a otra unidad. Cada operación es una orden validada.

## Cómo es el original

**Quién usa la ciudad.** Una unidad del jugador que está dentro de su castillo y todavía puede actuar, o que visita otro castillo propio o aliado. Nada de lo que hace ahí termina su acción.

**Visitar un castillo.** Se hace desde la puerta. Al salir, la unidad se mueve de nuevo con lo que le quedaba, aunque no tenga `Canto`. En ese segundo movimiento no puede atacar, pero puede volver a entrar.

**Precios.** Las divisiones redondean hacia abajo. Un objeto roto se calcula con los datos del objeto sano.

| Operación | Precio |
| --- | --- |
| Vender | La mitad del costo × usos que quedan / usos máximos. Roto, 0 |
| Comprar | El costo si está sin usar o no se gasta; 1000 si está roto; si no, el doble del precio de venta |
| Reparar | Costo × usos perdidos / usos máximos |

`Bargain` reduce a la mitad lo que se paga al comprar y reparar, no lo que se recibe al vender.

| Servicio | Reglas |
| --- | --- |
| Casa de empeño | Todas venden lo mismo: lo que vendió el jugador, con sus usos y sus victorias. No se compra lo que la unidad no podría usar, ni con 7 objetos encima. No se venden las armas sagradas ni lo que pase de 7 objetos |
| Reparación | Si el oro no alcanza, se reparan los usos que se puedan pagar, a costo / usos máximos cada uno. Un arma rota vuelve a ser la de antes |
| Depósito | Cada unidad tiene el suyo. No se retira con 7 objetos encima |

Al vender o guardar el arma equipada, se equipa la primera que se pueda usar.

**Dar oro.** Se da todo, a una unidad vecina o que está en el mismo castillo. Quien lo recibe llega hasta 50 000 y el resto se devuelve. Solo se da a la pareja, salvo que la unidad tenga la habilidad `Steal`: entonces sirve cualquier unidad del jugador, y gana 10 de experiencia. Termina la acción de quien da.

## Alternativas

| Opción | A favor | En contra |
| --- | --- | --- |
| **A. Una orden por operación, con las reglas en `Town` y los precios en `Prices` (elegida)** | Cada orden lleva solo lo que necesita. El menú puede mostrar el precio antes de confirmar. | Son varias órdenes nuevas. |
| B. Una sola orden de ciudad con un tipo de operación | Hay menos clases. | Tendría campos que solo sirven en algunos casos. |
| C. Una sesión de compras que se confirma al salir | Se podría deshacer. | El original aplica cada operación al momento. |

## Diseño

- **Órdenes:** `VisitCastleOrder`, `BuyItemOrder`, `SellItemOrder`, `RepairItemOrder`, `StoreItemOrder`, `TakeStoredItemOrder` y `GiveGoldOrder`. Cada una tiene su suceso.
- **Estado:** `BattleState.SecondhandStock` es lo que hay a la venta. `BattleUnit.StoredItems` es el depósito y `VisitedCastle`, el castillo que visita; se borra al moverse.
- **Datos:** el extractor agrega a cada castillo sus servicios. Si faltan, porque los datos son anteriores, usar la ciudad pide volver a extraer. Un servicio desconocido, o una lista de objetos en venta, detiene la extracción.
- **Juego:** avisa cuando se entrega oro. Lo demás se mostrará en el menú, que es de DAN-75.

**Orden de las listas.** La casa de empeño y el depósito muestran los objetos según su número en la tabla de objetos únicos de la ROM, no según cuándo llegaron. Por eso el extractor guarda ese número en los objetos de los personajes y en los que dan los eventos, y `InventoryItem.Number` lo conserva.

## Cómo se comprueba

1. `TownTests`, sin ROM: precios, condiciones y rechazos de cada operación.
2. `PrologueEventsTests` y `ChapterExtractorTests`, con la ROM: servicios de cada castillo, movimiento que queda al visitar Yngvi y oro que Ethlyn da a Quan.
3. `tools/compare_chapters_with_disassembly.py` compara los servicios. `compare_with_disassembly.py` y `compare_events_with_disassembly.py`, los números de los objetos.
4. En Mesen, usando los menús: precios de un arma nueva, usada y rota, reparación completa y parcial, depósito, visita a Yngvi y dar oro.
5. `tools/check.sh` sin errores.

## Fuera de alcance

- La tienda de objetos, que aparece desde el capítulo 1 (DAN-106).
- La arena, y el evento al entrar a la ciudad que usa el capítulo 2 (DAN-104).
- La adivina, que muestra conversaciones (DAN-74).
- El menú (DAN-75).
- Visitar un castillo directamente desde el puesto de guardia: por ahora hay que salir primero a la puerta.
