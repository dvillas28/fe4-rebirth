# Estilo de los diálogos y las ventanas de combate (DAN-169)

Lleva el [estilo de las ventanas](2026-12-28-estilo-de-ventanas.md) a los diálogos y a todo lo que aparece durante un combate. Los gráficos ya los extrae [DAN-137](2026-12-28-graficos-de-ventanas.md): no hay que volver a extraer.

## Decisiones del autor

Aprobó una muestra dentro del juego, en 1280 × 720 y en 844 × 390, y eligió entre variantes:

- **HP en el combate:** letra blanca con borde, no la del original para ese color. Sobre el café de Verdane casi no se leía.
- **Experiencia, subida de nivel y avisos de un combate:** letra oscura siempre. No siguen *Text color*.
- **Pronóstico:** el marco del original, con el nombre en el color del ejército.

## Qué hace el original y qué se hizo

| Ventana | Original | Aquí |
| --- | --- | --- |
| Diálogo | marco `dialogue`, colas y flecha | Igual. Sobre el mapa la cara va dentro del cuadro, como ya estaba, y por eso no hay cola |
| Botones para saltar | No los tiene | La etiqueta del nombre de `fight`, con el color claro |
| Pronóstico | marco de menú, sin color | El mismo marco. El nombre va en la etiqueta de `fight`, con el color del ejército |
| Datos del arma | marco de menú | Igual que antes, pero la flecha tiene su propio espacio |
| HP | `fight` en el color del ejército, su sombra y la barra. Las dos van juntas | Igual, y más ancha si el nombre lo necesita. Una va sobre los combatientes y la otra debajo, como ya estaban, o a un lado si no caben |
| Experiencia | `experience`, 3 filas, con sombra | Igual. En una sola línea: nombre, puntos y barra |
| Aviso de un combate | `experience`, 4 filas, con sombra | Igual |
| Subida de nivel | Solo se comparó la del combate a pantalla completa (DAN-72) | El marco de `experience`, sin sombra, porque es más alta |
| Aviso de un evento | marco de menú | Igual, y sigue *Text color* |
| Nombre de un castillo | marco de menú en el color del bando, con sombra | Igual |
| Castillo tomado y fin del capítulo | marco de menú | En el color del bando, para no perder ese dato |
| Cambio de fase | franja a media transparencia desde la línea 88, con el emblema | Igual, con el turno y el nombre de la fase. El emblema no se mezcla con el mapa, para que se distinga |

**Barra al bajar.** El original la vacía de a poco, con los colores `falling`. El juego cambia los HP de una vez, y esta tarea no toca las animaciones.

**Bandos.** Antes cada ventana llevaba el color del bando en el borde. Ahora lo dicen el color del ejército en el combate y el pronóstico, y el del bando en la fase y los castillos. La experiencia y el nivel no llevan ninguno, porque solo los gana el jugador.

## Enfoques

1. **Más temas en `WindowStyle` y un marco de alto fijo (elegido).** Las ventanas siguen pidiendo su estilo con `SetLook`. Las que en el original tienen siempre el mismo alto lo conservan, así que la sombra se guarda en la imagen, línea por línea.
2. **Dibujar la sombra aparte, encima de cualquier ventana.** Sirve para cualquier alto, pero también oscurece la letra o necesita un shader, y el original no la usa así.
3. **Imágenes enteras y sin repetición.** Es lo más fiel, pero los nombres largos no caben.

## Diseño

- `WindowLook` agrega `Dialogue`, `Experience`, `FightNotice`, `Level`, `CastleName`, `Phase` y `Buttons`. `FightThemeOf` da el tema de un ejército.
- `FrameBox.Strip` solo se repite hacia los lados. `GameWindow` ajusta su alto al tamaño real de cada píxel, que cambia con la ventana del juego.
- `Gauge` es la barra, y `PixelPicture`, el emblema. Los dos usan `PixelGrid`, como los marcos.
- `StyledButton` y `ArmyName` dan los botones y los nombres. Los botones lisos siguen en las pantallas de DAN-170. Miden lo mismo de alto, para tocarlos con el dedo.
- Los avisos, el nivel y el pronóstico se anclan a la pantalla, así que siguen en su lugar si cambia de tamaño.

### Que nada se mueva

El pronóstico tiene columnas de ancho fijo, donde cabe el nombre más largo del juego en inglés y en japonés. La línea del arma mide lo mismo con flechas o sin ellas. A los lados cada ventana mide 288 unidades: con más, taparían a un enemigo en el centro de la pantalla. Dónde van para no tapar a nadie está en [su propio spec](2026-12-29-pronostico-sin-tapar.md).

### Contraste

Las letras llegan a 4,5, contra su borde o contra el fondo, con una salvedad. **La experiencia y los avisos de combate** tienen sombra y letra sin borde: contra el tono medio de la línea del texto, la experiencia llega a 4,5 y el aviso se queda en 3,7. Contra las motas más oscuras del fondo es menos. En 1280 × 720 eso supera el 3 que la WCAG pide para una letra grande, pero en una ventana de teléfono la letra es más chica y no llega al 4,5 que le correspondería. Con el borde claro del original el número sube, pero en pequeño se lee peor. Se dejó como el autor lo aprobó.
