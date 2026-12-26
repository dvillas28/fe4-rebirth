# DAN-122 · Audio del prólogo

El extractor convierte los datos de la ROM local. Godot elegirá los archivos
en DAN-115. Las escenas de batalla pertenecen a DAN-72.

## Selección del original

En el desensamblado 2bf7b75, las tablas aPlayerPhaseChapterSongIDs,
aChapterFirstPhaseSongIDs, aNonPlayerFactionPhaseSongIDs y aChapterIntroSongs
seleccionan la música de fase e introducción. Las órdenes PLAY_SONG de
events/ChapterPrologue seleccionan el resto. RESTORE_PHASE_MUSIC vuelve a
la fase que corresponda. El número es el guion de la CPU, no el comando SPC.

| Guion | Archivo WAV | Uso |
| --- | --- | --- |
| $11 | prologue | Primera fase y fase del jugador |
| $1D | allied | Fase de un ejército aliado, incluida Yngvi |
| $20 | victory | Fase del jugador sin enemigos vivos visibles |
| $21 | verdane | Fase enemiga de Verdane y Evans |
| $5E | world-map | Mapa del mundo |
| $68 | talk | Sigurd con Azel, Lex, Quan o Ethlyn |
| $6A | death | Muerte de Finn, Quan o Ethlyn |
| $6B | chapter-intro | Introducción del capítulo |
| $6C | abduction | Secuestro de Edain, dos órdenes |
| $72 | game-over | Derrota, una sola reproducción sin bucle |
| $73 | reinforcements | Llegada de Lex y Azel, grupo de Quan y toma de Yngvi |
| $74 | arvis | Aparición de Arvis y conversación con Sigurd |
| $76 | ending | Final del prólogo |

El guion $75 aparece solo en conversaciones sin uso de Naoise con Alec y
Alec con Ethlyn. La conversación sin uso de Midir con Azel pide $73.

## Conversión

Se elige ampliar el puente SPC de DAN-64. Grabar una partida en Mesen
mezclaría música y efectos, e interpretar las secuencias por separado
duplicaría el controlador. El mapa usa el puerto 2 para efectos con posición
estéreo y el 0 para los cursores y menús. Las tablas de movimiento de
sprites bajos y altos empiezan en $88C160 y $88C1A0.

## Contrato para DAN-115

Los nombres de las tablas llevan el prefijo `audio/` y la extensión
`.wav`. WAV PCM estéreo a 32 kHz, con fin de bucle inclusivo en `smpl`.
La posición central del puerto 2 es $10 en el byte alto. La posición
horizontal cambia con la unidad. Las órdenes de parada no son archivos.

| Puerto | Orden | Archivo | Momento |
| --- | --- | --- | --- |
| 0 | $05, $06 | map-cursor, menu-cursor | Mover el cursor del mapa o del menú |
| 0 | $08, $21 | confirm, cancel | Tomar una unidad o cancelar |
| 0 | $0B, $0C | exp-start | Iniciar y detener el contador de experiencia |
| 0 | $0D, $23 | exp-tick, stat-gain | Actualizar la barra de experiencia o aumentar PV, subir un atributo |
| 0 | $91 | level-up | Subir de nivel |
| 0 | $92 | obtained | Obtener oro o un objeto |
| 0 | $93 | loss | Rotura del arma o robo de oro |
| 0 | $94 | village-gold | Ventana del oro de una aldea |
| 0 | $95 | castle-taken | Ventana de castillo tomado |
| 2 | $1A | sortie | Salida de la IA desde un castillo, reubicación 4 |
| 2 | $01, $02 | walk, march | Movimiento de infantería y unidades pesadas |
| 2 | $03, $04, $05 | ride, gallop, flight | Movimiento según el sprite, incluidos los montados |
| 2 | $91, $93 | hit, ranged | Golpe según bit 0 del tipo de arma del atacante en $7F454A (0 da $91 y 1 da $93), a distancia $93 |
| 2 | $94, $95 | fatal, no-damage | Golpe mortal o retroceso sin daño |
| 2 | $97 | dodge | Esquiva especial de Junior Lord o Prince |
| 2 | $4E, $3D | critical, skill | Efecto adicional de crítico, activación de habilidad |
| 2 | $21, $22, $23 | cry-1, cry-2, cry-3 | Voz de derrota según $9EB0EC. También $21 al tomar un castillo o eliminar un ejército |
| 2 | $48, $49 | raid, destroyed | Saqueo con oro restante, $49 si queda sin oro o el enemigo destruye un castillo del jugador |
| 2 | $51, $4B | fire-launch, fire-impact | Lanzamiento e impacto de Fire |
| 2 | $4C | village-fire | Fuego de la aldea |
| 2 | $4D, $64 | valflame-orb, valflame-impact | Orbe e impacto de Valflame |
| 2 | $71 | heal | Inicio de Heal |
| 2 | $29, $2C | lovers, crit-arrival | Inicio y llegada en el crítico de amantes |
| 2 | $2C, $2D | crit-arrival, siblings | Inicio del crítico de hermanos y unión 32 cuadros después |

En el crítico de Sigurd y Ethlyn, rlProcScriptedCritSiblingEffectInit pide
$2C al comenzar. El guion espera 32 cuadros de juego antes de llamar a
rlScriptedCritSiblingMerge ($2D). El nombre crit-arrival alude a la llegada
en el crítico de amantes. El mismo archivo abre el de hermanos.

Durante el saqueo, rlUnitRaidVillage guarda el oro restante en el campo X
de la unidad de acción. No es la coordenada de la unidad. Véanse
engine/map/map_actions.asm y engine/battle/map_battle.asm. Los avisos de
combate bajan la música con $F7 y la restauran con $E8. En
engine/map/popups.asm la ventana del oro de una aldea envía $F7 antes
de $94 y $E8 al cerrar. La ventana de castillo tomado ($95) mantiene
el volumen. El archivo exp-start
contiene tres segundos sin bucle. Detenerlo con $0C al acabar la cuenta,
que avanza una unidad por cuadro hasta un máximo de 100. La orden de
salida de la IA se incluye por rsRelocateSortieFromCastle, sin afirmar
que se active en una partida concreta del prólogo.

Consultar engine/map/map_sprites.asm y unit_movement.asm para el movimiento.
El índice es el ID del sprite sin el bit alto, que selecciona la tabla de
sprites altos. No deducirlo de la montura. Por ejemplo, Sigurd usa $04 y
Duke Knight usa $05. El modo cero no suena y $10 detiene el primer canal.
Los modos se repiten hasta detenerse. Para el combate, las fuentes son
engine/battle/map_battle.asm, map_battle_hud.asm y map_magic_effects.asm.
Los efectos de magia tienen su propio momento de impacto.

## Medición

Se observó el puntero de patrones $24 del SPC después de cada cuadro
estéreo durante 240 segundos. La vuelta comienza en $C506, salvo $76
($C508). Se elige un período entero dentro de la variación de las vueltas
y una unión tras la introducción. El tema final requiere más de siete
segundos de introducción. En $6A la primera vuelta es más larga, por lo
que se conserva completa y se busca la unión entre los segundos 46 y 47.
El primer intervalo fue de 1398729 cuadros, 633 más que el período elegido.

| Guion | Tres pasos observados (cuadros) | Período WAV |
| --- | --- | --- |
| $11 | 113141, 1910713, 3708281 | 1797552 |
| $1D | 117538, 1107969, 2098231 | 990330 |
| $20 | 315454, 1010133, 1704853 | 694684 |
| $21 | 126730, 1636708, 3146592 | 1509941 |
| $5E | 4454, 2203560, 4402680 | 2199128 |
| $68 | 8407, 734294, 1460246 | 725933 |
| $6A | 1422733, 2820813, 4218893 | 1398096 |
| $6B | 7383, 1685335, 3363351 | 1677984 |
| $6C | 51710, 559007, 1066399 | 507373 |
| $73 | 158997, 749272, 1339548 | 590241 |
| $74 | 10031, 1209198, 2408302 | 1199147 |
| $76 | 250363, 1339264, 2428176 | 1088899 |

## Órdenes de eventos

El motor de eventos en engine/events/commands/presentation.asm distingue
las órdenes de un byte de las de dos. En el puerto 2, el secuestro de
Edain pide $006A (`edain-event.wav`) y la aparición de Evans pide $006B
(`evans-event.wav`), ambos con byte alto cero. En el puerto 0, $E0 y $E1
inician fundidos de la música. No generan un WAV propio. Al caer el último
enemigo, rlCheckVictoryTheme selecciona $20 también fuera del cambio de fase.


## Duración de los efectos

Los máximos de la señal de movimiento se repiten cada 8704 cuadros para
walk y flight, 9728 para march y 10752 para ride y gallop. Se contrasta
la envolvente de una vuelta con la siguiente a partir de la unión del WAV.

En 25 segundos de observación, los avisos $91 a $95 del puerto 0 y el
tema de derrota dejan un residuo de eco de amplitud 1. El último segundo
con amplitud mayor fue el sexto para $95 y el decimoséptimo para la
derrota. Se guarda hasta la última muestra que supera ese residuo.
El guion $72 usa $C9 y el puntero llega a $C518 en el cuadro 576362
sin volver a $C516 en los 240 segundos observados.
