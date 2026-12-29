# Estilo del castillo y la ciudad (DAN-184)

Lleva el [estilo del original](2026-12-28-estilo-de-ventanas.md) al patio del castillo y a la ciudad, sobre la base que dejó la [ficha](2026-12-29-ficha-de-la-unidad.md). No agrega servicios ni órdenes. De los controles solo cambia una cosa, que está en [Mouse](#mouse).

**El aspecto es provisional.** El 29 de diciembre de 2026 el autor vio la muestra y decidió: «Vamos con la variante A, pero de todo modos ninguna me convence, asi que dejalas como provisionales». El rediseño va en un ticket aparte.

## Qué hace el original y qué se hizo

| Original | Aquí |
| --- | --- |
| El patio es un dibujo. Cada personaje está en su lugar del piso, a los lados de la alfombra | El mismo dibujo, con los lugares a los lados de la alfombra. Junto a cada uno siguen su nombre y sus HP |
| Las órdenes van en una franja con iconos, abajo | En un marco de los menús, abajo, con su nombre. El icono solo no dice qué hace la orden |
| La ciudad es un dibujo con seis botones, y cada servicio abre otra pantalla | Una sola pantalla con pestañas, como decidió el autor en [DAN-108](2026-12-25-menus-de-la-ciudad.md). El fondo es el del servicio de la pestaña |
| En el servicio, el tendero habla en el cuadro de arriba | Ahí va lo que la ciudad avisa y pregunta. A la izquierda, en el lugar del tendero, quien está en la ciudad |
| Una columna para elegir qué hacer, la lista a la derecha y un cuadro chico abajo | Los datos del objeto a la izquierda, la lista a la derecha y el oro en el cuadro chico |
| Un servicio que no existe tiene el botón vacío | Su pestaña se puede abrir y dice que no existe. El fondo es el dibujo de la ciudad |
| Las tiendas tienen una mano de otros colores | La de los menús, como en la ficha |

No hay adivino, porque el juego todavía no lo tiene (DAN-74).

## Enfoques para el patio

El patio es un dibujo de 256 × 224: no tiene partes que se repitan, así que no se puede ensanchar.

1. **Agrandarlo parejo tanto como se pueda (elegido, variante A).** Cada píxel ocupa un número entero de los de la pantalla, 5 en 1280 × 720, y quedan a la vista al menos 130 líneas: el trono, la alfombra y el piso. Lo que no cabe se pierde por igual arriba y abajo. En 1280 × 720 llena el ancho. En otros tamaños puede quedar negro a los lados, según la escala entera que cabe: 128 píxeles en total en 1920 × 1080, 400 en 1680 × 720 y 76 en 844 × 390. Los 24 lugares caben a los lados de la alfombra.
2. **Dejarlo a escala 3, como los marcos (variante B).** Se ve entero, pero en 16:9 la mitad de los lugares queda sobre negro.
3. **Dibujar solo a los personajes en su lugar y poner los datos aparte.** Es lo más parecido, pero los nombres y los HP dejan de verse de una vez.

La calle de la ciudad se agranda igual.

## Diseño

- `ScreenBackdrop.LeastLines`: cuántas líneas de un dibujo se tienen que ver. Con eso el dibujo ocupa todo el lugar que puede; sin eso sigue a la escala del resto.
- `WindowLook.DarkScreen`: lo mismo que `Screen`, para fondos oscuros. Siempre lleva letra blanca, y la franja de lo elegido es clara. Los marcos claros que van encima siguen la opción de letra negra.
- `WindowStyle.Plate`: una placa oscura detrás de cada lugar del patio, para que los nombres se lean también sobre las columnas.
- En los servicios, los pines ponen los marcos del fondo donde están la cabecera, la columna de la izquierda y el oro.

### Letra negra

Sobre el fondo de los tres servicios, el patio y el cuadro donde se habla, la letra negra tiene un contraste de entre 1,2 y 1,7 en la mitad de los píxeles; para leerse hacen falta 4,5. Ahí queda la blanca. En el patio, la franja de arriba y la de las órdenes sí cambian.

### Mouse

La ciudad ocupa toda la pantalla, así que un clic izquierdo afuera ya no la cierra. Se cierra con *Leave*, con el clic derecho o con los botones de siempre del teclado y el control. El autor aceptó este cambio el 29 de diciembre de 2026. En el castillo no cambia nada.

### Aspecto anterior

Eran las últimas pantallas que lo usaban, así que `GameWindow` ya no tiene el marco oscuro, sus colores ni sus botones. Cada ventana pide su aspecto con `SetLook`.

## Qué limita un rediseño

- **El dibujo.** El patio y la calle miden 256 × 224 y no tienen partes que se repitan. A escala 3 ocupan 768 de las 1280 unidades de ancho; para llenarlas hay que agrandarlos a 5, y se dejan de ver unas 80 líneas.
- **La cantidad.** Son 24 lugares fijos, en 6 filas de 4, y cada personaje tiene siempre el mismo. A los lados de la alfombra quedan 256 unidades por lugar en 16:9.
- **Los textos.** Cada lugar lleva la mano, la unidad, el nombre y los HP: unas 250 unidades con un nombre japonés de cinco letras. En el piso del dibujo a escala 3 hay unas 120 por lugar.
- **La letra.** Sobre estos fondos solo se lee la blanca con borde.
- **La ciudad.** Reúne en una pantalla lo que el original reparte en varias: cinco pestañas, la lista, los datos del objeto, el oro, los avisos y la pregunta.
