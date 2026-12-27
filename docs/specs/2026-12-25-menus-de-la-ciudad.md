# Usar la ciudad, visitar castillos y dar oro desde los menús

[DAN-108](https://linear.app/daniel-villasenor/issue/DAN-108), segunda parte de [DAN-75](https://linear.app/daniel-villasenor/issue/DAN-75) · 25 de diciembre de 2026.

## Objetivo

Que el jugador pueda usar los servicios de la ciudad y dar oro. Las reglas ya existen: están en el [spec de DAN-103](2026-12-25-servicios-de-la-ciudad.md).

## Cómo es el original

- **Desde el patio.** La fila de acciones empieza con la ciudad y termina con dar oro. La ciudad siempre se puede elegir; dar, solo si la unidad tiene oro y adentro hay quien pueda recibirlo.
- **Desde el mapa.** En la puerta de otro castillo propio o aliado, el menú de la unidad ofrece entrar, con el mismo nombre que en la sede. Se abre su ciudad. Al salir, la unidad queda en la puerta y se mueve de nuevo.
- **La ciudad.** Un botón por servicio, vacío si no existe. Cada uno abre otra pantalla, con sus acciones y su lista. Pregunta antes de comprar, vender o reparar, pero no al guardar o retirar.
- **Dar.** Va después de esperar. El cursor salta entre quienes pueden recibir, en el sentido del reloj, y A da el oro sin preguntar.

Fuente: capítulos 10 y 15 de la guía del desensamblado, y `engine/castle/unit_commands.asm`.

## Decisiones del autor

- La ciudad es una sola ventana con pestañas. El precio y el oro que queda se ven antes de aceptar, y se confirma antes de comprar, vender o reparar.

## Alternativas

**Quién sabe el precio y si se puede**

| Opción | A favor | En contra |
| --- | --- | --- |
| La ventana prueba cada orden y descarta el resultado | Sin código nuevo en las reglas | El motivo sería el texto de un error, y el precio saldría de los sucesos |
| Las reglas devuelven una oferta por objeto, y las órdenes usan la misma (elegida) | Precio, oro final, usos y motivo salen de un solo lugar | Hay que reordenar `Town` |

**Cómo se elige a quién dar oro**

| Opción | A favor | En contra |
| --- | --- | --- |
| El cursor salta entre los objetivos | Igual que el original | No dice cuánto recibe cada uno. Otro modo de elegir en el mapa y en el patio |
| Una lista con el nombre y el oro que recibe, y el cursor sobre el marcado (elegida) | Se ve el resultado antes de aceptar. Funciona igual en las dos vistas del castillo | Una ventana más |

## Diseño

**`Fe4.Core`**

- `TownOffers`: para cada pestaña, qué pasaría con cada objeto. `Town` ejecuta esa misma oferta o la rechaza.
- `Gifts`: a quién se le puede dar oro y cuánto. Lo usan `BattleRunner`, `UnitChoices.GiftTargetsFrom` y el patio.
- `PlaceAction.VisitCastle`: entrar a otro castillo.

**`game`**

- `TownScreen`: las pestañas *Repair*, *Buy*, *Sell*, *Store* y *Take out*; la lista, y al lado los datos del objeto, el oro que queda y la pregunta. Las flechas a los lados, Q y E, o los botones superiores del control, cambian de pestaña.
- `BattleControl`: abre la ciudad desde el patio o al visitar, y al salir vuelve a donde corresponde.

**Diferencias con el original**

- Lo que no se puede hacer dice por qué, también una pestaña sin servicio.
- Si el oro no alcanza para reparar todo, lo dice antes de aceptar.

## Cómo se comprueba

1. `TownTests`: cada oferta es lo que hace la orden, y las que tienen un problema se rechazan. En cada casilla, a quién se puede dar oro es lo que acepta `BattleRunner`. `CastlesTests`: lo mismo con entrar a otro castillo.
2. `InputCheck`: cada acción con mouse, teclado y control. Una ciudad sin servicios, una lista de 20 objetos, y que todo quepa en 16:9, 21:9, 20:9 y 16:10.
3. Revisar capturas en 16:9, 21:9 y 20:9.
4. `tools/check.sh` sin errores.

## Fuera de alcance

- La adivina (DAN-74), la arena (DAN-104) y la tienda de objetos (DAN-106).
- El efecto de los anillos y de los otros objetos: se verá en la ficha (DAN-109).
- Visitar un castillo desde el puesto de guardia sin salir antes a la puerta.
- La interfaz táctil definitiva (DAN-77).
