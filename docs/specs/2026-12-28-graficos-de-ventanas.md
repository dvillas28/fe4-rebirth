# Gráficos de las ventanas (DAN-137)

Saca de la ROM los marcos, fondos, colores e iconos de las ventanas que el original pone sobre el mapa, en las conversaciones, en los combates y en las opciones. Es el material de DAN-138 y DAN-169. **No cambia el juego.** La letra pixelada queda fuera por decisión del autor, y las pantallas completas van en DAN-176.

Los datos quedan en `extracted/windows` y `extracted/icons`. Los formatos están en [WindowData](../../src/Fe4.Core/Data/WindowData.cs) e [IconData](../../src/Fe4.Core/Data/IconData.cs).

## Pantallas y ventanas del original

### Lo que extrae este ticket

| Dónde | Ventanas | Gráficos |
| --- | --- | --- |
| Mapa | terreno, unidad, menús, objetos, armas, pronóstico, HP curado al empezar el turno, avisos de los eventos (oro, objeto, castillo tomado, nombre de castillo), guardar | `menu`, `menu-side`, `terrain`, `unit`, `unit-tail`, y `experience` para el HP curado |
| Cambio de fase | franja con el emblema del ejército | `phase`, `emblem` |
| Diálogo sobre el mapa y conversaciones | los dos cuadros de texto y sus colas | `dialogue`, `dialogue-tail-up`, `dialogue-tail-down` |
| Combate en el mapa | una ventana de HP por combatiente, experiencia, y avisos de lo que deja (objeto, oro ganado o robado, arma rota) | `fight`, `experience`, `gauge-empty`, `gauge-full` |
| Combate a pantalla completa | estado de cada uno, experiencia, subida de nivel, mensaje | `scene-left`, `scene-right`, `scene-experience`, `scene-level`, `scene-message`, `emblem` |
| Opciones | pantalla completa | `options` |
| Comunes | mano, flecha de «sigue», objetos, habilidades, tipos de arma, opciones, evasión y curación del terreno | `extracted/icons` |

### Lo que queda para DAN-176 u otros

La columna del prólogo sale de leer cuándo abre cada pantalla el código, no de una partida completa.

| Pantalla | ¿Se ve en el prólogo? |
| --- | --- |
| Ficha de la unidad, en dos mitades | Sí |
| Página de sangre sagrada, dentro de la ficha | Sí |
| Lista de unidades, con seis páginas | Sí |
| Objetos, habilidades y datos, desde el menú del mapa | Sí |
| Patio del castillo propio | Sí |
| Ciudad y sus tiendas: objetos, segunda mano, reparación, depósito, adivino, arena | El patio y la ciudad sí. Qué tiendas abre cada castillo depende de sus servicios, y no se comprobó una por una |
| Guardar la partida | Sí |
| Cambio de clase | No de forma normal: pide nivel 20 |
| Revivir a un caído | No de forma normal: pide el bastón Valkyrie |
| Fin de la partida | Sí, si se pierde |
| Fondo de las conversaciones y narración | Sí, y ya están extraídos |

## Qué se eligió

- **Capturas del emulador recortadas.** Es rápido, pero mezcla la ventana con la letra y las sombras, y no da las variantes que el prólogo no muestra. No se puede repetir desde la ROM.
- **Cada ventana armada en su tamaño final.** Es fiel, pero el remake necesita otros tamaños y otra resolución.
- **Marco más una repetición del fondo, armados por el extractor (elegida).** Las ventanas de tamaño variable salen con su borde y un trozo del patrón. Las de tamaño fijo salen enteras. Los efectos que no son gráficos van como números en `windows.json`.

Cada imagen sale en todos sus colores, como `<nombre>-<color>.png`. Así DAN-138 no tiene que recolorear nada.

## No hay fondo elegible

El encargo suponía que el original deja elegir el fondo de las ventanas. **No es así**, y era un supuesto, no una decisión del autor:

- El código tiene un número de estilo (`$0756`, que lee `$89/9FDC`) con cuatro entradas, pero las cuatro cargan los mismos marcos (`$DD/72B0`) y la misma paleta (`$DE/0000`).
- El menú de opciones no ofrece cambiarlo. Tiene nueve filas: animación, ventana de terreno, ventana de unidad, velocidad de los mensajes, velocidad del enemigo, sonido, guardado automático, cursor automático e IA enemiga. La última aparece solo después de terminar el juego.

Lo que sí cambia es el **color**, según de quién es la ventana.

## Cómo arma el original cada ventana

Todo está en baldosas de 8 × 8 sobre una pantalla de 256 × 224.

### Borde y fondo

Un borde son 20 baldosas y las esquinas ocupan 2 × 2. El fondo es un patrón que se repite: 7 × 3 en los menús, 4 × 3 en la ventana lateral del pronóstico y 6 × 3 en las de combate y experiencia. Los tipos de marco están en la tabla `$85/89B5`.

La primera repetición del patrón es una columna más corta, porque el original cuenta el borde. La columna `c` de la ventana usa la `c − 1` del patrón si `c` es menor que el período, y si no, el resto de dividir `c − período` por el período. En las ventanas de tres filas, las esquinas de abajo tapan las de arriba.

Los cuadros de diálogo son un mapa entero ya armado (`$85/8000`), con un patrón de 4 × 4 que empieza justo después de la esquina.

En los PNG, lo que rodea al patrón es el margen (`margin`), de 16 píxeles. El color 0 es transparente.

### Tamaño y lugar

| Ventana | Tamaño | Lugar |
| --- | --- | --- |
| Terreno | 9 × 5 | fila 1, columna 2 o 21: el lado contrario al cursor |
| Unidad | 9 × 5 y una cola de 8 × 8 | junto al cursor; la cola se voltea hacia él |
| Menú del mapa | 9 × 16, o 9 × 14 sin *Guardar* | (4, 6) |
| Menú de la unidad | 9 de ancho, el alto según las órdenes | columna 4 o 19 |
| Lista de armas y sus datos | 16 × 6 y 11 × 10 | (2, 9) y (19, 4) |
| Pronóstico | 10 × 19 el rival, o 10 × 13 si se usa un bastón; 4 × 10 el atacante, encima | |
| HP en el mapa | 12 × 4 cada una | lado a lado |
| Experiencia en el mapa, tras un combate u otra acción | 22 × 3 | fila 13 |
| HP que curan al empezar el turno una iglesia, el castillo que se guarda o una habilidad, con el marco y la sombra de la experiencia | 12 × 3 | junto a la unidad |
| Descripción de un objeto | 10 × 11 | |
| Elegir la animación | 9 × 10 y 7 × 6 | |
| Usar un objeto | 9 × 6 | |
| Inventario lleno | 14 × 16 y 14 × 8 | |
| Avisos de los eventos, con marco de menú | 4 filas, el ancho según el texto | el nombre del castillo, en la fila 7 |
| Avisos de un combate en el mapa, con el marco de la experiencia | 4 filas, el ancho según el texto | fila 13, o junto a las ventanas de HP si siguen abiertas |
| Diálogo | 30 × 8 visibles | filas 1 y 19 en el mapa; 1 y 20 en las conversaciones |
| Fase | franja desde la línea 88, con el emblema de 24 × 32 en (120, 96) | |
| Guardar | 13 × 6 | |
| Estado en el combate a pantalla completa | 15 × 10 cada una | línea 128, desde x = 8 y x = 128 |
| Experiencia en ese combate | 31 × 4 | (4, 140), en píxeles |
| Subida de nivel | 30 × 10 | (8, 128), en píxeles |

### Colores

- **Relación con el jugador** (propio, enemigo, aliado, neutral). La ventana de terreno sobre un castillo y el nombre del castillo cambian los colores 8 a 15 (`$85/C51B`). La ventana de la unidad cambia uno solo (`$85/C9B7`). Fuera de un castillo, el terreno usa el color por defecto, `plain`.
- **Ejército en combate.** Hay nueve colores (`$85/D6B2`): 0 rojo oscuro, 1 gris, 2 verde, 3 morado, 4 blanco, 5 café, 6 azul, 7 naranja, 8 azul oscuro. El 3 no lo usa ningún ejército. Cada ejército dice su color y su emblema. En el prólogo: el jugador, 6 y 3; Evans, 7 y 13; Yngvi, 8 y 2; Arvis, 8 y 8. Están en `armies`.
- **Experiencia en el mapa:** siempre el color 4.
- **Fase:** ocho colores por relación (`$85/B0BF`).
- **Letra:** cada ventana tiene tres colores: suavizado, trazo y contorno. Están en `texts`.

El emblema de Belhalla (11) tiene un píxel con el dorado del borde de la ventana, no con su paleta.

### Sombras y transparencias

No están en ningún gráfico. La consola le resta un valor al rojo, al verde y al azul en cada línea, y el valor crece hacia abajo. `shades` tiene el nivel de cada línea, de 0 a 31.

| Sombra | Líneas | Niveles | De dónde sale |
| --- | --- | --- | --- |
| `castle-name` | 32 | 0 a 14 | 15 pasos, en el código |
| `fight` | 32 | 0 a 11 | 48 líneas en 20 pasos, en el código; empieza una línea antes de la ventana y sigue después de ella |
| `experience` | 24 | 0 a 9 | en el código. La curación al empezar el turno pide 24 líneas en 10 pasos (`$85/CB51`). La experiencia pide 32 en 14 (`$85/D385`), y las 24 que ocupa son iguales |
| `fight-notice` | 32 | 0 a 15 | 16 pasos, en el código (`$85/DAF6`) |
| `options` | 224 | 0 a 9 | tabla `$80/E98E` |
| `scene-status` | 80 | 0 a 12 | tabla `$98/ABFC` |
| `scene-level` | 80 | 0 a 12 | la misma, una línea antes. Ese corrimiento se midió en Mesen; no se encontró su causa en el código |
| `scene-experience` | 32 | 0 a 8 | tabla `$98/AC4C` |

`castle-name` es solo del nombre del castillo: los demás avisos de los eventos, los menús, el pronóstico, el terreno, la unidad y los diálogos no tienen sombra.

La franja de fase es la única que mezcla: cada píxel es la mitad del color de la franja y la mitad del mapa.

### Barras y animaciones

- La barra de HP tiene dos puntas y seis baldosas entre ellas. Se llena en 60 pasos: 6 por cada punta y 8 por cada baldosa. Cuando baja usa otros colores (`falling`): los cuatro últimos de la primera paleta del mapa.
- La de experiencia usa las mismas puntas con once baldosas, es decir, 100 pasos.
- Los avisos se abren desde 4 baldosas de ancho. Los diálogos se despliegan en 8 pasos.

La flecha que pide un botón parpadea entre dos dibujos. En el mapa usa la paleta de los sprites (`$8C/9D00`). En las conversaciones con fondo, ocho colores de `$8C/9700` y los ocho últimos del cuadro de diálogo. Son `next` y `next-conversation`.

## Traducción

Project Naga trae los mismos marcos, paletas, sombras e iconos en las mismas direcciones: solo reemplaza la letra y la hoja de etiquetas. Todo se extrae de la ROM japonesa, y la comparación se puede repetir con `--english`.

## Versión de los datos

`FormatVersion` no cambia, porque nada usa todavía estas carpetas. Lo sube DAN-138 cuando el juego las necesite. Quien trabaje en DAN-138, DAN-169 o DAN-170 tiene que volver a extraer.

## Qué se comparó

Con el **desensamblado** se comparan todas las imágenes en todos sus colores, las letras, los ejércitos, qué icono tiene cada objeto y habilidad, y las sombras que son tablas.

Con el **juego en Mesen** se comparan, píxel a píxel y con las dos ROMs:

- terreno fuera de un castillo, en uno propio y en uno aliado; unidad propia y enemiga con su cola;
- menú del mapa, menú de la unidad, lista de armas con sus datos, y las dos ventanas del pronóstico;
- HP de Sigurd y de un soldado de Evans en el mapa, experiencia, y el aviso del arma que se rompe;
- franja de la fase enemiga con el emblema de Evans;
- cuadros de diálogo del mapa con sus colas, los de la primera conversación, y el nombre del castillo;
- estado, experiencia, subida de nivel y mensaje del combate a pantalla completa;
- opciones;
- terreno en un castillo enemigo y en uno neutral, y el icono de curación (desde [DAN-179](2026-12-30-ventana-de-terreno.md));
- mano, la flecha del mapa y la de las conversaciones, 18 habilidades, 8 opciones, evasión, y los iconos de la espada de acero, la lanza de hierro y el tipo espada.

**Sin comparar con el juego**, solo con el desensamblado:

- los colores que ninguna de esas ventanas usa: unidad aliada y neutral, fases propia, aliada y neutral, siete de los nueve colores de combate y doce emblemas;
- las barras de HP, que se ocultan junto con las letras. Las comparó después [DAN-188](2026-12-31-bajar-la-barra-de-hp.md), llenas y al bajar;
- los demás iconos de objetos y tipos de arma, las habilidades *Holy* y *Darkness*, que ese menú no lista, y la opción de la IA enemiga;
- los avisos de los eventos y la ventana de guardar. Usan el marco de los menús, que sí se comparó, pero su tamaño y lugar salen solo de leer el código;
- la ventana de la curación al empezar el turno, que usa el marco de la experiencia;
- los avisos de objeto y de oro tras un combate, que abren la misma ventana que el del arma rota;
- las animaciones de apertura.

La primera versión daba los iconos de habilidades con otra paleta (`$DE/0160` en vez de `$DE/00C0`). El comparador del desensamblado tenía el mismo error, y lo encontró la comparación con el juego.
