# Estilo de la ficha de la unidad (DAN-170)

Lleva el [estilo del original](2026-12-28-estilo-de-ventanas.md) a la ficha y agrega cómo se muestran las pantallas completas de [DAN-176](2026-12-28-graficos-de-pantallas-completas.md). Incluye DAN-157: los valores del arma ya no se mueven. El castillo y la ciudad (DAN-184), y el guardado y el cierre (DAN-185), usan esta base.

## Decisiones

El orquestador aprobó una muestra dentro del juego, por delegación del autor:

- la ficha ocupa toda la pantalla, como en el original;
- la rueda de la sangre se ve solo si la pantalla es ancha;
- con letra negra, el fondo va sin degradado;
- a la izquierda queda el lugar del retrato, que hasta DAN-134 ocupa la unidad.

## Qué hace el original y qué se hizo

| Original | Aquí |
| --- | --- |
| Ocupa toda la pantalla: una cabecera fija y un cuerpo que se desplaza en dos mitades | Toda la pantalla, con los mismos marcos. Todo el cuerpo se ve a la vez, como ya pasaba |
| Cabecera con el retrato, el nombre y los datos principales | Igual, con el lugar del retrato (48 × 64 píxeles) ocupado por la unidad hasta DAN-134 |
| Los sprites de la unidad llevan el color de su ejército | También su nombre, en la etiqueta que ya usa el pronóstico |
| Una página aparte para la sangre sagrada, con la rueda, los emblemas y un brillo por linaje | El emblema va junto al nombre. La rueda y sus brillos se ven si la pantalla es ancha |
| Estrellas de mando dibujadas | Las mismas |
| La mano lleva colores propios en la ficha y las listas (`mark-hand`) | La de los menús, que es una sola en todo el juego |

No se quitó ningún dato, y teclado y control la recorren igual. Con el mouse cambia una cosa: como ocupa toda la pantalla, ya no hay un «afuera» donde hacer clic para cerrarla. Se cierra con el botón derecho o con *Back*, como antes.

## Enfoques para el fondo

1. **Componer la imagen por código cada vez que cambia el tamaño (elegido).** Repite solo las partes que el extractor marcó y resta el degradado línea por línea, igual que la consola. Es exacto, se puede comprobar píxel a píxel y no toca la letra.
2. **Un `NinePatch` por capa y un shader para el degradado.** Menos código por capa, pero `NinePatch` no permite dejar fija la línea del centro, y el shader no se puede comprobar sin una tarjeta gráfica.
3. **Una imagen fija de 256 × 224, agrandada.** Deforma los píxeles y no aprovecha las pantallas anchas.

## Diseño

- `ScreenPictures` es el único lugar que abre, oscurece y agranda las pantallas. Lo crea `WindowStyle`, así que un archivo dañado se conoce al abrir el juego.
- `ScreenBackdrop` pone una pantalla detrás de los controles, sobre la cuadrícula de `PixelGrid`.
- `ScreenLayout` dice cómo llenar el lugar. Un `ScreenPin` lleva una línea o una columna del original a otro lugar: en la ficha, dónde termina la cabecera y dónde va la línea del centro.
- `WindowLook.Screen` tiene las letras, las filas y los botones de los menús, sin marco propio.

### Partes que se repiten

Entre dos pines crece la parte más larga que se repite. Si el largo no es múltiplo de esa parte, el corte queda junto al borde del marco, donde no se nota.

### Degradado

Las franjas crecen en proporción, con los mismos niveles, así que entre una y la siguiente el salto es el del original. Las de una sola línea son la sombra de la cabecera y siguen midiendo una línea. Los pines también lo mueven: la cabecera y el cuerpo tienen cada uno su parte.

### Letra negra

Sobre el final del degradado no se lee: el fondo es casi tan oscuro como la letra. Con esa opción el fondo va sin degradado. Con la blanca no hace falta, porque lleva borde.

### Que nada se mueva (DAN-157)

En la descripción de un objeto, cada dato tiene un ancho fijo: el del valor más ancho posible. La línea de la descripción también se guarda siempre. Si un objeto no tiene un dato, su lugar queda vacío, así que los usos de un bastón están donde los de una espada. El pronóstico y la comparación de armas ya quedaron fijos en DAN-169.

### Espacio

La cabecera deja libre un lugar de 144 × 192 unidades para el retrato: sus 48 × 64 píxeles a escala 3, como en 1280 × 720. En otras ventanas cada píxel ocupa un poco más o un poco menos, así que en una de 844 × 390 ahí caben unos 39 × 52. DAN-134 tiene que decidir si lo achica o agranda la cabecera. Las ocho filas de objetos miden lo que queda, 40 unidades como máximo. La rueda se muestra solo si no le quita lugar a nada; en 16:9 no cabe.

La rueda se recorta como un disco. Alrededor, el original tiene nombres en otra ortografía.

## Versión de los datos

`FormatVersion` sube a 8. Quien ya jugaba ve la pantalla que pide las ROMs, y sus partidas y ajustes no se tocan.

## Para usarlo en otra pantalla

1. `SetLook(WindowLook.Screen)` y ocupar toda la pantalla.
2. Al entrar en el árbol, agregar un `ScreenBackdrop` y moverlo al primer lugar, con `this.Style().Screens["town"]`.
3. Elegir cómo llenarla: `ScreenLayout.Drawing` para un dibujo, que va al centro a su tamaño y con negro alrededor; `ScreenLayout.Whole` para un solo marco; o uno propio, con pines.
4. Para mover una capa u omitirla, cambiar `Layers` con `with`. Para un adorno, `Screens.TextureOf`, y soltarlo en `_ExitTree`.
