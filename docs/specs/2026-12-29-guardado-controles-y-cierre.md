# Estilo del guardado, los controles y el cierre (DAN-185)

Lleva el [estilo del original](2026-12-28-estilo-de-ventanas.md) a las últimas pantallas que no lo tenían, salvo el castillo y la ciudad (DAN-184) y el título (DAN-167). Usa la base de la [ficha](2026-12-29-ficha-de-la-unidad.md) y los gráficos de [DAN-176](2026-12-28-graficos-de-pantallas-completas.md). No cambia lo extraído, las partidas ni los ajustes.

## Decisiones del autor

Aprobó una muestra dentro del juego:

- la partida elegida se marca con la espada del original, y no con la mano de los menús;
- al perder, *Game Over* va sobre una pantalla negra, y no sobre el mapa oscurecido;
- la tabla de los controles queda así, aunque en una ventana pequeña las filas claras se lean menos.

## Qué hace el original y qué se hizo

| Original | Aquí |
| --- | --- |
| Guardar y cargar usan el mismo dibujo a pantalla completa, con el título y cuatro filas en marcos dorados encima | Lo mismo. El dibujo va al centro, a su tamaño y con negro alrededor. Las filas son más anchas, porque también llevan la fecha |
| Una espada apunta a la partida elegida: cuatro cuadros de 6, 6, 6 y 46 | Igual, y la fila se aclara |
| Pregunta en un marco de 48 × 48 junto a la fila | Abajo, donde caben la pregunta y los motivos de un error. La respuesta se elige con la mano de los menús |
| La fila del guardado automático es gris | No se usa: el guardado automático es de DAN-121 |
| Fin de la partida: negro durante 32 cuadros, las letras aparecen en 15 pasos de 6 y, desde el cuadro 132, la sombra se separa de ellas | Lo mismo, con esos tiempos. Fuente: `engine/menus/game_over.asm` |
| Se sale con Start, una vez que se ve entera, o sola después de 1020 cuadros | Una vez que se ve entera, los mismos botones de antes abren *Return to title*. No sale sola |
| No tiene pantalla de controles | La ventana de los menús. La página elegida es el botón azul |
| Después del prólogo sigue el capítulo 1 | El cierre ya usaba el estilo de los menús desde DAN-138. No cambió |

## Enfoques

**Guardar y cargar**

1. **La pantalla completa del original (elegida).** El dibujo y los marcos ya estaban extraídos para esto.
2. **La ventana de los menús sobre el mapa o el título.** Menos código, pero se pierde el dibujo.

**Controles**

1. **La ventana de los menús (elegida).** Se abre desde un menú y sigue teniendo un «afuera» donde hacer clic para cerrarla, como antes.
2. **Toda la pantalla, sobre el papel de las listas.** Se confunde con una pantalla del original, que no la tiene, y quita el clic afuera.

## Diseño

- `WindowLook.Saves` es `WindowLook.Screen` con letra siempre blanca: el dibujo y las filas son oscuros, y ahí la negra no se lee. Los controles y el cierre sí siguen la opción.
- `WindowStyle.SaveTitle`, `SaveRow` y `MarkedSaveRow` son los marcos. Miden siempre 32 píxeles del original de alto. A lo ancho crecen por la parte que el extractor marcó como repetible.
- Entre los marcos hay hasta 4 píxeles. En las ventanas más bajas se acercan, y pueden montarse hasta 2, que son de su borde negro.
- Debajo hay lugar para un mensaje de tres líneas. Los del sistema pueden traer una ruta de cualquier largo: si no cabe, se recorre con la rueda del mouse o con izquierda y derecha, que ahí no hacen otra cosa.
- `WindowStyle.Stripe` es la franja de las tablas, con el color de la opción elegida.
- `SaveSword` y `GameOverScreen` son adornos (`PixelOrnament`): sueltan sus texturas solos.

## Qué cambia al jugar

- Guardar ocupa toda la pantalla, así que ya no hay un «afuera» donde hacer clic para cerrarlo. Se cierra con el botón derecho o con *Back*, igual que la ficha.
- Después de perder ya no se puede recorrer el mapa: lo tapa *Game Over*. Después de ganar, sí.

## Código anterior

`TallButton`, `Highlight` y los demás restos del aspecto anterior en `GameWindow` los usan solo `CastleScreen` y `TownScreen`. DAN-184 es el último en usarlos y los quita en su PR, por acuerdo con el orquestador: `TallButton`, `Button`, `Dim`, `Highlight`, `ProblemColor`, `MediumText`, `LargeText` y el marco oscuro por defecto. La pantalla que pide las ROMs no los usa: tiene su propio `SetupStyle`.
