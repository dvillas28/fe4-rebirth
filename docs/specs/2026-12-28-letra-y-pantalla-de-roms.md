# Letra negra y pantalla de las ROMs (DAN-180)

Completa el [estilo de las ventanas](2026-12-28-estilo-de-ventanas.md) con dos pedidos del autor: elegir la letra negra, y dar el estilo del juego a la pantalla que pide las ROMs.

## Letra negra

*Options* tiene una fila nueva, *Text color*, con *White* o *Black*. Viene la blanca con borde, que es la aprobada y la del original. Se guarda con los demás ajustes. Un archivo sin esa opción, o con un valor desconocido, usa la blanca.

El cambio se ve al momento, también en lo que ya está abierto: se modifica el `Theme` que comparten las ventanas, no cada ventana.

**Qué ventanas la siguen:** las de fondo claro y neutro, que hoy son los menús, los datos del arma y la pantalla de las ROMs. Las demás conservan la letra que el original usa sobre su color:

- la de la unidad ya es oscura, y no cambia;
- los diálogos (DAN-169) tienen fondo oscuro, y su letra queda blanca;
- las de un color de bando o de ejército, como el terreno (DAN-179), usan la del original para ese color. En las de HP del combate, el autor prefirió después la blanca (DAN-169).

Con cualquiera de las dos, el contraste es de 4,5 o más, lo que pide la WCAG para un texto normal. La letra blanca se mide contra su borde, y la negra, contra cada tono del fondo, también el más oscuro del patrón. Las filas atenuadas, con algo que no se puede hacer o que sirve para menos, quedan en 3 o más: se leen, y se siguen distinguiendo de las demás.

`LetterPalette` junta la letra con su borde, los textos secundarios, los motivos y la franja de la fila elegida, porque tienen que cambiar juntos.

## Pantalla de las ROMs

Aparece antes de extraer, y ni el repositorio ni los ZIP pueden llevar gráficos del original.

1. **Dibujar el marco y el fondo por código (elegido).** `SetupStyle` los calcula con fórmulas propias: líneas doradas y oscuras con las esquinas cortadas, un papel con trazos cortos y rombos detrás. Después usa el mismo `FrameBox` que las demás ventanas, así que también se ve nítido.
2. **Un PNG propio en el repositorio.** Da lo mismo, pero es un archivo más, y desde un binario cuesta ver que no sale del original.
3. **Solo colores lisos.** Es lo más simple, pero no se parece al resto.

No usa baldosas ni colores del original, aunque sigue la misma idea.

La ventana queda al centro de la pantalla, con cualquier forma. Los campos, los botones, la barra y los mensajes toman sus colores de `SetupStyle`. Un mensaje largo, como el de una ruta que no existe, se desplaza dentro de su espacio, con mouse, teclado o control, para que la ventana siempre quepa.

**Selector de archivos.** El que abre *Browse…* es el de Godot, y sigue con sus colores oscuros. Se podría cambiar de dos formas: usar el del sistema, que cada jugador ya conoce pero que en Linux depende del escritorio, o darle los colores del juego, que obliga a definir unos quince controles más. Por ahora solo se evita que herede los de esta ventana, que lo dejarían ilegible.

`tools/rom_screen.png` es la captura nueva, y `tools/test_open_package.py` borra las mismas partes en su lugar nuevo.
