# FE4 Rebirth

FE4 Rebirth es un remake de *Fire Emblem: Genealogy of the Holy War* (SNES, 1996) para jugarlo en equipos actuales, a partir de la ROM de cada jugador.

Este documento dice **qué** es el producto. El avance vive en [Linear](https://linear.app/daniel-villasenor/project/fe4-rebirth-88971e5811d0), y el detalle de cada funcionalidad, en `docs/specs/`.

## Alcance

- El juego completo: doce capítulos y dos generaciones. La primera meta es el prólogo, jugable de principio a fin.
- Windows, Linux y Android.
- Widescreen, iluminación dinámica y efectos 3D.
- Controles clásicos (cursor y botones) y modernos (mouse y táctil).
- Textos en inglés y japonés, tomados de las ROMs.

## Decisiones

| Fecha | Decisión |
| --- | --- |
| 2026-12-23 | Godot con C#. |
| 2026-12-23 | Las reglas son fieles al original. Todo cambio de balance o comodidad es opcional y viene apagado. |
| 2026-12-23 | Los datos salen de la ROM japonesa 1.0; el texto en inglés, de la ROM con Project Naga. |
| 2026-12-25 | Cargar una partida no cambia nada de lo que viene después. Para eso se guarda lo que la IA recuerda entre fases, que el original olvida al cargar. |
| 2026-12-25 | El código se publica con la licencia GPL-3.0. |
| 2026-12-26 | El juego se llama FE4 Rebirth. |
| 2026-12-26 | La GPL-3.0 lleva un permiso adicional para distribuir el juego con el .NET de Windows, que no es del todo libre. El texto está en [NOTICE](NOTICE). |
| 2026-12-28 | El pronóstico siempre permite cambiar de arma, también con el flujo clásico y sin una opción para apagarlo. Es una excepción a que las comodidades vengan apagadas: el original no lo permite, pero no cambia ninguna regla. |
| 2026-12-28 | El aviso del oro robado en un combate muestra siempre el total correcto. El original se equivoca si pasa de 65 535, porque el número no cabe, y no se copia ese error. |
| 2026-12-29 | La tarjeta con el nombre del capítulo se puede saltar, igual que la historia de Jugdral. El original obliga a verla completa. Si nadie la salta, se ve igual, y la partida no cambia. |
| 2026-12-29 | En la narración sobre el mapa del continente, aceptar mientras se escribe completa el texto, como en los diálogos. En el original no hace nada hasta que aparece la flecha. La partida no cambia. |
| 2026-12-30 | La narración usa la letra del juego, siempre blanca con borde, como los diálogos. La historia de Jugdral y la tarjeta del capítulo siguen con la original. |
| 2026-12-30 | La ventana de terreno viene encendida, como en el original, y se puede apagar. También se ve al elegir adónde mover y al mirar el alcance de un enemigo, donde el original la esconde. Ninguna regla cambia. |
| 2026-12-31 | El juego se puede escribir con su letra o con la del original, con una sola opción. Viene con la suya. La narración también la sigue, y reemplaza en eso la decisión del día anterior. La historia de Jugdral y la tarjeta del capítulo usan siempre la original. Los signos que el original no tiene los dibuja el proyecto. Con solo la ROM japonesa, que no tiene minúsculas, los textos en inglés quedan con la letra del juego. |
| 2027-01-01 | La lista de unidades agrupa las seis páginas originales en tres a lo ancho. Un segundo clic invierte el orden de una columna. La página y el orden solo se conservan durante la sesión. |
| 2027-01-02 | El campo opcional de Project Naga acepta el parche IPS o la ROM inglesa ya preparada. El parche se aplica en memoria a la ROM japonesa 1.0. No se modifica ni se guarda ninguna ROM. |

## Fidelidad

Desde el mismo estado y con las mismas órdenes, el resultado es el del original: movimiento, combate, azar, experiencia, IA y eventos. Se comprueba contra el juego original en un emulador.

No se reproducen la lentitud de la consola ni la protección anticopia, que altera los números aleatorios.

## Fuera de alcance

- Distribuir ROMs, parches o assets del juego.
- Otras versiones de la ROM.
- Importar partidas guardadas del original.
- Contenido nuevo: capítulos, personajes u objetos.

## Por definir

- Estilo visual: mapa 2D con luces o terreno 3D (DAN-70).
- Cómo se convierte la música (DAN-64).
