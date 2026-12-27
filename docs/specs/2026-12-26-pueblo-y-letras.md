# Música del pueblo y sonido de las letras

[DAN-131](https://linear.app/daniel-villasenor/issue/DAN-131) · 26 de diciembre de 2026.

## Objetivo

Que el castillo, su pueblo y las conversaciones suenen como en el original.

## Qué hace el original

Las rutas son del desensamblado, en 2bf7b75.

- **Canción de cada pueblo.** `aCastleSongs` (`$8A9D79`, engine/castle/courtyard.asm) la da por el número del nombre del castillo. Los de Grannvale usan `$6D` y los de Verdane, `$88`.
- **Patio del castillo.** Al abrirlo envía `$F7`: sigue la misma canción, a 0,20 de su volumen (engine/castle/castle_screen.asm).
- **Pueblo.** Al elegirlo, si la canción es otra, la que suena se va con `$E0` mientras cambia la pantalla. `rlPlayCastleSong` empieza la del pueblo y envía `$E8`, que devuelve el volumen. Al volver al patio, la del pueblo sigue, otra vez a 0,20.
- **Vuelta al mapa.** `rlResumePhaseMusic` retoma la de la fase, y `$E8` el volumen.
- **Terminar el turno desde el patio.** No retoma la canción de la fase: la que suena se va con el cambio de fase (`rlMapMenuTurnEnd`, engine/menus/main_map_menu.asm).
- **Letras.** `rsDialoguePlayTextSound` (engine/dialogue/dialogue.asm) pide `$01` por el puerto 0 en cada cuadro en que se dibuja una letra, y también un espacio. Si sale una letra por cuadro, solo suena uno de cada cuatro cuadros.

En el prólogo, Evans no tiene pueblo: la canción de Verdane se extrae porque su castillo la pide, pero no se oye.

## Alternativas

| Opción | A favor | En contra |
| --- | --- | --- |
| **A. Leer de la ROM la canción de cada castillo (elegida)** | Sirve para los demás capítulos | Agrega un campo a los datos |
| B. Elegirla en el juego según el nombre del castillo | No cambia los datos | Repite a mano una tabla de la ROM |

Para el volumen, `GameAudio` recuerda cuánto suena la música cuando no hay nada encima. La otra opción, bajarla con cada ventana del castillo, la subiría y bajaría al pasar de una a otra.

## Diseño

- **`AudioExtractor`** agrega `text`, `town-grannvale` y `town-verdane`. Las canciones usan la orden `$CB`, como las de fase, pero tienen menos eco: el puente SPC (`native/spc/render.cpp`) lo distingue y se recompiló para Linux y Windows.
- **`LocationData.TownSong`** guarda el número de la canción. Una que no se extrae detiene la extracción.
- **`GameAudio`** tiene `Courtyard`, `Town`, `LeaveCastle` y `EndTurn`, y una voz para las letras.
- **`BattleControl`** los llama al abrir el castillo o el pueblo, y al volver al mapa. Mientras se muestra algo que pasó dentro, como una curación, la música sigue baja.
- **`DialogueScript`** dice si en el último cuadro salió una letra que suena. Al mostrar el texto de una vez, o al saltarlo, no suena.

### Medición

Como en la [selección del original](2026-12-26-audio-prologo.md#medición), con el puntero `$24` del SPC en `$C506`:

| Guion | Tres pasos observados (cuadros) | Período WAV |
| --- | --- | --- |
| $6D | 1982, 1440067, 2878083 | 1438045 |
| $88 | 1833, 700846, 1399918 | 699051 |

## Diferencias con el original

- La canción del pueblo empieza sin esperar a que se vaya la anterior, porque aquí el pueblo se abre sin transición.
- Si el jugador apura una conversación, el texto aparece de una vez y sin sonido. En el original sale una letra por cuadro, con sonido.
- Si la lista del castillo se muestra sobre el mapa, la música baja igual.

## Cómo se comprueba

1. `tools/compare_audio_with_disassembly.py <desensamblado> --mesen`: los archivos, los registros de sonido y los bucles.
2. `tools/compare_chapters_with_disassembly.py <desensamblado>`: la canción de cada castillo.
3. Pruebas de cuándo suena cada letra, e `InputCheck` para la música del castillo.
4. El autor lo escucha.
5. `tools/check.sh` sin errores.
