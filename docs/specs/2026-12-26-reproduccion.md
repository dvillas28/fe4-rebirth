# DAN-115 · Reproducción del prólogo

La [selección del original](2026-12-26-audio-prologo.md) distingue los
comandos de interfaz, los de mapa y los temas de fase y evento. El título
combinado solo usa efectos por decisión del autor. Los dos buses parten a
0 dB. El audio de escenas de batalla corresponde a DAN-72.

Un reproductor por ventana cortaría la confirmación al cerrarla. Un autoload
mezclaría partidas de pruebas y necesitaría conocer la ruta antes de abrir.
Se elige un nodo por GameScreens, que recibe la carpeta de datos. Sus hijos
comparten buses Music y Effects. Las órdenes de escena cambian la música
sin esperar al reloj de audio. Al saltar se descartan los efectos y se aplica
el estado musical final. Cada movimiento mantiene su voz mientras camina.
Al cargar se elige el tema desde la fase guardada. Al volver al título se
detienen las voces del mapa. Los WAV quedan fuera del proyecto de Godot.

## Diálogo de Midir y Gerrard

El inventario anterior recorría PLAY_SONG. En events/ChapterPrologue.asm
hay otra vía. SET_PRECOMBAT_DIALOGUE lleva $43 y el motor prepara el guion
en engine/dialogue/death_quotes.asm. Con escenas de combate desactivadas,
la plantilla baja la música durante 35 cuadros, cambia al tema del diálogo,
espera, vuelve a bajar el volumen y restaura la fase. El autor aprobó
incluirlo en DAN-115. Se requiere una nueva extracción.

El guion de $F798EE referencia $F7A81E. En 240 segundos de observación del
puntero $24 del SPC, los primeros pasos por $C506 fueron 48190, 638019,
1227843 y 1817667. Se conserva la introducción y un período de 589824
cuadros estéreo en audio/precombat.wav. La carga independiente usa la
secuencia $C9 y los instrumentos $218 de audio/sound_data.asm en 2bf7b75.
