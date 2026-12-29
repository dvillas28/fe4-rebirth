# Estilo de las ventanas (DAN-138)

Las ventanas del juego dejan de ser cuadros lisos y usan los marcos, fondos y colores del original, que extrae [DAN-137](2026-12-28-graficos-de-ventanas.md). Este ticket define el estilo y lo aplica a los menús, las opciones, la información de la unidad y los datos del arma.

## Decisiones del autor

- Mismo estilo, adaptado: marcos y colores del original, con la letra actual y espacio para pantallas anchas.
- Aprobó una muestra dentro del juego, con un menú y un diálogo:
  - marcos a escala 3;
  - letra blanca con borde, con los colores del original;
  - la opción elegida se marca con la mano del original y una franja suave.
- Los datos del arma pasan al estilo ahora, porque quedan pegados al menú. El resto del combate y los diálogos siguen en DAN-169.
- La ventana de terreno, que el juego todavía no tiene, va en DAN-179.

## Qué hace el original

Está en el spec de DAN-137: cómo arma cada marco, qué color usa y qué letras lleva. De ahí se toma:

- el marco `menu` para los menús, las opciones y los datos del arma;
- el marco `unit`, con el color del bando, para la unidad bajo el cursor;
- los colores `menu` y `unit` de las letras, y la mano.

En qué se aparta, además de la letra y el tamaño:

- **El patrón se repite sin la primera columna más corta.** Esa columna existe porque el original cuenta el borde, y en una ventana ancha solo deja una costura.
- **Hay más colores de letra.** El original usa uno por ventana. Aquí los valores y los motivos de por qué algo no se puede hacer llevan otro, como ya pasaba.
- **La unidad no tiene cola**, porque su ventana sigue en una esquina y no junto al cursor.

## Enfoques

1. **Un `Theme` de Godot por tipo de ventana, armado en una sola clase (elegido).** La ventana pide su tipo y todo lo que tiene dentro hereda colores, bordes y márgenes. Una ventana nueva no define nada.
2. **Pasar el estilo por el constructor de cada ventana.** Es explícito, pero obliga a llevarlo por `BattleControl`, el título y cada pantalla, y cada texto tendría que pedir su color.
3. **Un `Theme` único en el proyecto.** Es lo más simple en Godot, pero cambiaría todas las ventanas a la vez, incluida la que pide las ROMs, que no puede usar estos gráficos.

## Diseño

- `game/Style/WindowStyle.cs` es el único lugar con marcos, colores, márgenes y tamaños de letra. Lo crea `GameScreens` al abrir los datos.
- Una ventana llama a `SetLook(WindowLook.Menu)` y lo recibe al entrar en pantalla. Lo encuentra subiendo por el árbol, igual que el sonido.
- Dentro, un texto secundario o un motivo pone `WindowStyle.Dim` o `WindowStyle.Problem` en `ThemeTypeVariation`, y una fila usa `WindowStyle.Row` o `WindowStyle.MarkedRow`.
- Las ventanas que no piden un estilo siguen como hoy. La que pide las ROMs es una de ellas, y no cambia ni un píxel.

### Nitidez

`PixelGrid` dibuja cada píxel del original con un número entero de píxeles de la pantalla, alineado con ella. A 1280 × 720 son 3, como el mapa al empezar. En otra ventana es el entero más cercano, y nunca menos de 1. Si la ventana se mueve o cambia de tamaño, se vuelve a dibujar.

Las letras no siguen esa cuadrícula: se dibujan a la resolución de la pantalla.

### Espacio

- La letra de los menús sube de 18 a 24, y la de los motivos y datos a 22, para que se lean en una ventana del tamaño de un teléfono.
- Una lista larga muestra 13 filas en vez de 14, que es lo que cabe con la fila más alta.
- Si la pantalla cambia de tamaño con una ventana abierta sobre el mapa, la ventana se vuelve a ubicar. Antes solo lo hacían las opciones.
- En el título, el emblema baja de 310 a 250 para que el menú quepa. DAN-167 rehace esa pantalla.

### Datos que faltan

Los gráficos se cargan al abrir el juego. Si falta uno, el error se conoce ahí y no en medio de una batalla.

`FormatVersion` sube a 7. Quien ya jugaba ve la pantalla que pide las ROMs, y sus partidas y ajustes no se tocan.

## Para usarlo en una ventana nueva

1. En el constructor, `SetLook(WindowLook.Menu)`.
2. Los textos, con `WindowStyle.LargeText` o `SmallText`, y sin color propio.
3. Si necesita un marco que aún no está, como `dialogue`, se agrega a `WindowLook` y al constructor de `WindowStyle`.
