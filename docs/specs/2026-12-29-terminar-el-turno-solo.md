# Terminar el turno automáticamente, como opción (DAN-160)

El plan va en la descripción del PR.

## Qué hace el original

La fase del jugador termina solo al elegir *End turn* en el menú del mapa. Esto es una comodidad: viene apagada y, mientras lo esté, nada cambia.

## Qué hace la opción

*Auto end turn*, en *Options*. Cuando ya no queda nadie por actuar, sale el aviso *Ending turn…* y a los 2 segundos el turno termina con la misma orden que da el menú.

El autor decidió lo siguiente el 29 de diciembre de 2026:

| Tema | Decisión |
| --- | --- |
| Quién lo impide | Quien todavía pueda actuar, en el mapa o dentro del castillo de origen |
| Quién no cuenta | Los que están de guardia en un castillo. Si no, habría que darles *Wait* en cada turno |
| Cancelar | Con el botón *Cancel*, un clic en el mapa o los botones de volver. Ese turno ya solo se termina desde el menú |
| Adelantar | Con el botón de aceptar del teclado o del control |

Quien venía apurando el último combate no responde al aviso sin verlo. Con una espera como la del menú del título, los botones de aceptar y de volver y los clics en el mapa se ignoran si llegan a menos de 0,35 segundos del anterior, o de que salga el aviso, hasta la primera pausa. Los demás botones no hacen nada ni cuentan.

El botón *Cancel* responde siempre, también a un clic apurado que caiga justo ahí. Si no hay pausa, el turno termina igual a los 2 segundos, aunque se siga pulsando el de volver.

Tampoco cuentan quienes no pueden recibir órdenes: los que duermen y los prisioneros. Un guardia que atacó y tiene pendiente su segundo movimiento sí cuenta.

**La ciudad.** Solo la usa quien todavía puede actuar, igual que en el original ([menús del castillo](2026-12-25-menus-del-castillo.md)). Terminar el turno no quita ninguna compra.

## Cuándo se revisa

Cada vez que el jugador recuperaría el cursor sin nadie elegido. A ese punto se llega después de mostrar todo lo que causó una orden y de cerrar los menús y las ventanas. Por eso el aviso no aparece durante un `Canto`, un evento, un combate ni con algo abierto.

- **Hace falta haber dado una orden en el turno.** Si todos duermen al empezar, o al cargar una partida, el turno no pasa sin que el jugador lo vea. El original solo deja guardar antes de que alguien actúe, así que una partida cargada siempre está en ese caso.
- **Al activar la opción cuando ya nadie puede actuar,** el aviso sale al cerrar los menús, si ya se dio una orden en el turno. En una partida recién cargada no sale.

## Enfoques

1. **Revisar al devolver el cursor (elegido).** Es un solo lugar, por el que ya pasan todos los caminos.
2. **Revisar después de cada orden.** Habría que repetir ahí las excepciones de `Canto`, la ciudad y el castillo, que sigue abierto después de curar.
3. **Que las reglas terminen la fase solas.** Cambiaría el resultado de una orden, y las comparaciones con el original dependerían de una opción.

`TurnEnd`, en `Fe4.Core`, dice si queda alguien. No es lo mismo que `ReadyStops`, el botón que busca a quien puede actuar: ese sigue pasando por los que están de guardia, como en el original.

## Dónde van las próximas comodidades

*Options* queda en este orden: primero lo que cambia la batalla, y después los textos, el sonido y la pantalla. La zona de peligro (DAN-158) y quién puede hablar con quién (DAN-161) van justo debajo de *Auto end turn*. Con ellas son 11 filas, y caben 13 sin desplazar la lista.

En la pantalla de título, la novena fila tapaba el aviso del proyecto. Ahora el emblema le deja lugar: mientras *Options* está abierta se achica lo necesario, y vuelve a su tamaño al cerrarla. El menú principal no cambia. En 1280 × 720, el emblema pasa de 291 a 258 píxeles, y con 11 filas quedaría en unos 180. **Reemplazado en DAN-158:** la lista [se desplaza](2026-12-29-zona-de-peligro.md#options-en-el-título) y el emblema no se achica.
