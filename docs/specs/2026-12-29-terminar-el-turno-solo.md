# Terminar el turno automáticamente, como opción (DAN-160)

El plan va en la descripción del PR. La duración que se elige (DAN-201) está [al final](#cuánto-espera-dan-201).

## Qué hace el original

La fase del jugador termina solo al elegir *End turn* en el menú del mapa. Esto es una comodidad: viene apagada y, mientras lo esté, nada cambia.

## Qué hace la opción

*Auto end turn*, en *Options*. Cuando ya no queda nadie por actuar, sale el aviso *Ending turn…* y a los 2 segundos, o los que se elijan, el turno termina con la misma orden que da el menú.

El autor decidió lo siguiente el 29 de diciembre de 2026:

| Tema | Decisión |
| --- | --- |
| Quién lo impide | Quien todavía pueda actuar, en el mapa o dentro del castillo de origen |
| Quién no cuenta | Los que están de guardia en un castillo. Si no, habría que darles *Wait* en cada turno |
| Cancelar | Con el botón *Cancel*, un clic en el mapa o los botones de volver. Ese turno ya solo se termina desde el menú |
| Adelantar | Con el botón de aceptar del teclado o del control |

Quien venía apurando el último combate no responde al aviso sin verlo. Con una espera como la del menú del título, los botones de aceptar y de volver y los clics en el mapa se ignoran si llegan a menos de 0,35 segundos del anterior, o de que salga el aviso, hasta la primera pausa. Los demás botones no hacen nada ni cuentan.

El botón *Cancel* responde siempre, también a un clic apurado que caiga justo ahí. Si no hay pausa, el turno termina igual a su tiempo, aunque se siga pulsando el de volver.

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

## Cuánto espera (DAN-201)

El autor decidió el 31 de diciembre de 2026 que se elija entre 0, 1, 2 y 3 segundos, y que al empezar sean 2. Con 0, el turno termina de inmediato, sin aviso ni forma de cancelarlo.

**Cómo se elige.** *Auto end turn* pasa por *Off*, *At once*, *After 1 s*, *After 2 s* y *After 3 s*. El autor lo eligió sobre capturas de dos variantes. La otra era una fila aparte, *End turn after*, que alargaba la lista y quedaba a la vista sin servir con la opción apagada. A cambio, al encenderla desde *Off* lo primero que sale es *At once*.

**Cuándo termina con 0.** En el mismo punto en que saldría el aviso. Por eso valen las mismas reglas: después de la última acción y de todo lo que causó, nunca durante un `Canto`, un evento, un combate ni con algo abierto, y solo si ya se dio una orden en el turno.

**Con 1 segundo** alcanza para contestar: el aviso ignora a quien venía apurando hasta una pausa de 0,35 segundos, así que quien deja de apretar cuando aparece tiene 0,65 segundos para cancelar o adelantar. Quien sigue apretando pasados esos 0,65 segundos ya no puede, salvo con *Cancel*, que responde siempre. Se deja igual: acortar la pausa haría que un botón apurado cancelara o terminara el turno sin querer, y para tener más tiempo están 2 y 3 segundos.

**Si se cambia con el turno en curso,** vale lo que diga la opción al cerrar los menús:

| Situación | Qué pasa |
| --- | --- |
| Ya nadie puede actuar y se elige una espera | Sale el aviso con esa duración. Con 0, el turno termina ahí |
| Se pasa por otros valores y se deja apagada | Nada |
| El jugador ya canceló el aviso de este turno | El turno sigue siendo suyo hasta que lo termine desde el menú, elija lo que elija. Cambiar un ajuste no anula lo que decidió |

**En el archivo de ajustes** se agrega `auto_end_seconds` al lado de `auto_end`, que no cambia. Así, quien la tenía encendida sigue con 2 segundos, y quien la tenía apagada sigue igual. Un valor que no sea un entero de 0 a 3 cuenta como 2, y no apaga la opción.

La duración no pasa por `Fe4.Core`: cuándo no queda nadie lo sigue diciendo `TurnEnd`, y esto es solo cuánto se muestra un aviso. El turno termina con la misma orden, así que el resultado es igual con cualquier duración.
