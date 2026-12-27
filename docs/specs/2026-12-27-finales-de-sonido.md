# Finales de los efectos y aviso de conquista

## Menús

Se compararon diez segundos del controlador SPC de la ROM con los WAV
estéreo a 32 kHz. Coinciden todos los cuadros de accept (4926), confirm
(9515), menu-open (5932) y menu-cursor (2572). Después solo hay ceros.
El último valor de accept es 5, el de confirm es −3 y el de menu-open es 3.
El pico de los últimos 10 ms no mide el salto a silencio.

En Godot 4.8 a 44,1 kHz, AudioEffectCapture registró que menu-open acaba
en −102 en el cuadro 511 de un bloque. Al dejar silencio tras el sonido
aparecen 52 cuadros más y el último valor tiene magnitud inferior a 1.
Se probaron 50 WAV sin bucle de hasta tres segundos, ocho acabaron
en el límite de bloque sin margen. La prueba exploratoria usó 2048
cuadros de margen. Para el juego se eligieron 512 cuadros estéreo a
32 kHz (16 ms), suficientes para un bloque a 44,1 o 48 kHz.

Se añade el silencio al cargar los sonidos sin bucle. Cambiar el extractor
obligaría a reinstalar los mismos datos audibles. Un fundido sobre el WAV
alteraría el final que sí produce el SPC. El contador exp-start dura tres
segundos y se detiene por orden del juego antes de ese límite.

## Pasos

Godot 4.8 (6b1d9928d, AudioStreamPlaybackWAV::mix) puede leer el
cuadro de índice LoopEnd y continuar por LoopBegin + 1. El archivo
terminaba justo antes de ese índice. En una captura walk alcanzó 24291
en el cuadro 39596 de salida, frente a un pico de 5164 en la fuente.
El pico no aparece siempre. Se duplica el primer cuadro del bucle en
ese índice sin alargar el período. En la captura corregida walk alcanzó
5181 tras remuestrear a 44,1 kHz. Se aplica también a los temas en bucle.

Los cinco bucles pueden detenerse en cualquier punto del paso. Cambiar la
unión del bucle no resuelve una parada intermedia. Esperar al final del
período añadiría hasta 336 ms de marcha. Al llegar, el juego deja de
contar la unidad como caminante, baja el volumen durante 35 ms y espera
25 ms antes de detener la voz. Si la misma voz vuelve a usarse, se
cancela la parada y se recupera el volumen.

## Castillo

En dos arranques del primer turno en Mesen se compararon 600 cuadros.
En uno se puso $95 en la cola $04D8 en el cuadro 120. No se simuló una
conquista completa. En el 123 cambió la voz 0 y en el 124 las voces
1 a 4. Las voces 6 y 7 conservaron tono e instrumento durante los 340
cuadros desde el 125. La 5 coincidió en 333. En intervalos de 30 cuadros
entre 150 y 449 la mediana de las razones de volumen de las voces 5 a 7
estuvo entre 0,16 y 0,19 (valores de referencia de 6 a 127). Desde el
450 volvió a 1. La rutina de engine/map/popups.asm espera la carga de
música y mantiene la ventana 366 cuadros, salvo que se adelante.

### Diferencias con el original

El mapa es una grabación estéreo. El juego conserva sus ocho voces y baja
el conjunto al 20 % con el mismo fundido de otros avisos. El original
reemplaza cinco voces y atenúa las otras tres. Se descartó silenciar el
mapa porque sigue oyéndose en la consola. La música se carga de forma
síncrona en Godot. El aviso del jugador con sonido dura 366/60 segundos
en vez de 0,9 y se puede adelantar. Se conservan las excepciones del
último castillo y de las conquistas enemigas.
