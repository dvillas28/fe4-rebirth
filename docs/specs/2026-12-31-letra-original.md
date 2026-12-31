# Elegir entre la letra actual y la original (DAN-200)

Plan: [letra original](../plans/2026-12-31-letra-original.md).

## Qué hace el original

Leído en el desensamblado y comprobado con `tools/compare_letters_with_disassembly.py` y, en Mesen, con `tools/compare_world_map_with_game.py`.

| Letra | ROM | Dónde se usa | Qué tiene |
| --- | --- | --- | --- |
| Diálogos | Japonesa | Conversaciones, narración, historia, tarjeta y guardado | 1216 dibujos de 16 × 16: kana, números, mayúsculas y unos 960 kanji. Cada letra tiene su ancho, y algunas se acercan un píxel a la siguiente. No tiene minúsculas ni `％`, `＋`, `／` y `－` |
| Menús | Japonesa | Mapa, ficha, pronóstico, castillo, ciudad, opciones y nombres en un combate | Kana de 8 × 8, números y mayúsculas de 8 × 16, y 15 kanji |
| Naga | Inglesa | Todo | 151 letras, con tildes, en el lugar de la primera página de la de los diálogos. Los nombres y las descripciones de los menús son imágenes hechas con estas mismas letras |

Todas tienen tres tonos: trazo, suavizado y borde. Cada ventana pone sus colores.
