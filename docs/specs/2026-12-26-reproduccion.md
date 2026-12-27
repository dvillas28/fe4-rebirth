# DAN-115 · Reproducción del prólogo

Qué archivo corresponde a cada momento está en la
[selección del original](2026-12-26-audio-prologo.md). Este documento dice cómo
se reproduce. El sonido de las escenas de batalla es de DAN-72.

## Qué hace el original

Las rutas son de `engine/`, en 2bf7b75.

- **Fases.** Baja la música con $E0, espera 32 cuadros y empieza la de la fase.
- **Victoria.** `rlCheckVictoryTheme` (sound/music.asm) solo actúa en la fase del
  jugador, cuando no queda un enemigo en el mapa. Fuera de un evento funde con
  $E1 y cambia. Dentro de un evento solo cambia el tema de la fase, que se oye
  cuando el evento la retoma.
- **Avisos.** Subir de nivel, obtener algo, perder oro o un arma y el oro de una
  aldea bajan la música con $F7 y la suben con $E8 al cerrar la ventana. La de
  experiencia no la baja. Para el castillo se midió la atenuación en el
  [DSP](2026-12-27-finales-de-sonido.md) aunque no se envíe $F7.
- **Castillos.** La ventana de castillo tomado, con su sonido, es solo para el
  jugador (`rlQueueSeizePopupRelocation`, map/map_sprites.asm) y espera a que
  termine el evento de esa toma (`rlMapStep`, map/map_step.asm).
- **HP y atributos.** Mientras suben los HP suena $0D cada 7 cuadros. Suben uno por
  cuadro en combate y uno cada tres al empezar el turno. En ese caso suena antes el
  efecto de un bastón: $73 en la iglesia y $71 en el castillo defendido o por una
  habilidad (`aMapExperienceWindowEffectItems`, battle/map_battle_hud.asm, y
  units/turn_start.asm). Cada atributo que sube al ganar un nivel tiene $23,
  con 40 cuadros entre uno y otro.
- **Volumen.** El controlador de sonido cambia el volumen en pasos iguales. Se midió
  con el controlador de la ROM en la biblioteca SPC (`native/spc`): se envió cada
  orden con la canción de la fase sonando y se comparó la amplitud, cuadro a cuadro,
  con la misma canción sin la orden. Son valores aproximados:

| Orden | Llega a | Demora |
| --- | --- | --- |
| $E0 | 0 | unos 32 cuadros |
| $E1 | 0 | unos 64 cuadros |
| $F7 | 0,20 | unos 26 cuadros |
| $7FF7 | 0,48 | unos 17 cuadros |
| $E8 | 1 | al mismo ritmo, 1/32 por cuadro |

- **Golpes.** Uno puede tener varios sonidos a la vez. El crítico solo suma el
  suyo si hace daño. La magia suena al lanzarse y al llegar, aunque falle, y suma
  el del golpe si hace daño.
- **Robo.** Suena como premio si roba quien empezó la pelea, y como pérdida si no.
- **Pasos.** En los eventos se oyen dos de los que caminan, en dos canales.
- **Experiencia.** El contador suena un cuadro por punto.

### Conversación de Midir y Gerrard

El inventario de DAN-122 recorría PLAY_SONG. Hay otra vía:
SET_PRECOMBAT_DIALOGUE lleva $43 y prepara el guion en
engine/dialogue/death_quotes.asm. Baja la música, espera 35 cuadros, pone el
tema, y al terminar hace lo mismo para volver al de la fase. El autor aprobó
incluirlo, y exige volver a extraer los datos.

El guion de $F798EE referencia $F7A81E. En 240 segundos de observación del
puntero $24 del SPC, los primeros pasos por $C506 fueron 48190, 638019, 1227843 y
1817667. `audio/precombat.wav` guarda la introducción y un período de 589824
cuadros estéreo. Esta canción no fija el eco: conserva el de la anterior. El
archivo lleva el que dejan las canciones de fase y la del secuestro, que son las
que suenan antes en el prólogo.

## Qué se eligió

Se compararon tres lugares para los reproductores:

- **Uno por ventana.** Cerrar la ventana cortaría su propio sonido.
- **Un autoload.** Mezclaría las partidas de las pruebas y necesitaría la carpeta
  de datos antes de abrir.
- **Un nodo en `GameScreens`** (elegido). Recibe la carpeta de datos y dura lo que
  duran las pantallas.

`GameAudio` tiene una voz para la música, en el bus `Music`, y en el bus `Effects`
las de menús, avisos, contador de experiencia y HP, tres para efectos y dos para pasos. Los fundidos
cambian el volumen de la voz de la música, nunca el de los buses, que quedan libres
para los controles de DAN-116.

Si falta un sonido o está dañado, el juego lo dice al abrir, como con los demás
datos.

### Al saltar o apurar

- Al saltar un evento se cortan los efectos. Los cambios de música que se saltan no
  se oyen: al final se aplica solo el último, así que queda la misma música que
  mirándolo entero.
- Al apurar lo que se muestra se cortan los efectos y los avisos, y la música
  recupera su volumen. Dentro de un evento no se corta nada, porque el evento sigue
  a su ritmo.
- Al volver al título se detiene todo. El título solo tiene efectos de menú, por
  decisión del autor.
- Al cargar una partida suena el tema de la fase guardada.

## Diferencias con el original

- La música recupera su volumen cuando termina el aviso, no cuando se cierra la
  ventana: aquí los mensajes se cierran solos y duran menos que su sonido. Si en ese
  tiempo cambia la canción, la nueva empieza baja.
- Al apurar la ventana de nivel no suenan los atributos que faltan. Cómo se animan
  esa ventana y la de experiencia está en [otro spec](2026-12-27-animar-experiencia.md).
- Al curarse al empezar el turno, el efecto y la cuenta de los HP suenan a la vez, no
  uno tras otro, para no alargar el comienzo del turno. El primer tick siempre suena
  al empezar la cuenta; en el original, desde la segunda curación puede atrasarse
  hasta 6 cuadros.
  Si se curan varias unidades seguidas, el efecto de una puede seguir
  sonando cuando empieza el de la siguiente.
- Cuando otro ejército toma un castillo, el juego lo dice con un mensaje sin sonido.
  El original no muestra esa ventana.
- Si la toma de un castillo termina el capítulo, el mensaje sale antes del evento y
  sin sonido.
- Los efectos no cambian de lado según la posición de la unidad.
- Cuando el cursor sigue al mouse, suena al cambiar de casilla o de opción. El
  original no tiene mouse.
- Un ejército que pierde su castillo suena una vez y sus unidades desaparecen de a
  una. En el original desaparecen juntas.
- Faltan Pavise y los críticos entre hermanos o enamorados. Los datos de Pavise no
  se extraen todavía, y el juego no muestra esos críticos. Van en otros tickets.
- La música del castillo y del pueblo, y el sonido de las letras, están en
  [otro spec](2026-12-26-pueblo-y-letras.md).
