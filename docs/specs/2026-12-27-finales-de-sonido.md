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
Esa primera captura se sobrescribió al repetir la prueba. En el par
guardado a 1,05 s ambas versiones alcanzan 5181 y el paso ya está en
silencio al llegar. Ese par por sí solo no demuestra la mejora. Se duplica el primer cuadro del bucle en
ese índice sin alargar el período. En la captura corregida walk alcanzó
5181 tras remuestrear a 44,1 kHz. Se aplica también a los temas en bucle.

Los cinco bucles pueden detenerse en cualquier punto del paso. Cambiar la
unión del bucle no resuelve una parada intermedia. Esperar al final del
período añadiría hasta 336 ms de marcha. Al llegar, el juego deja de
contar la unidad como caminante, baja el volumen durante 35 ms y espera
25 ms antes de detener la voz. Al adelantar se usa el mismo fundido.
Se conserva una voz por cada sonido que continúa. Si dos unidades usan
el mismo sonido y una llega, continúa la primera voz coincidente, aunque
haya empezado con la unidad que llegó. Se reutilizan las voces que ya
terminaron el fundido.

Al detener walk en el cuadro 41, la amplitud máxima de los últimos 101
cuadros con señal pasó de 80 a 9. No siempre disminuye esa medida. En
march, a los 41 cuadros, pasó de 111 a 760. El 760 es el final natural
de la pisada en el cuadro de audio 30136, justo después de la orden en
el 30135. El fundido transcurre en silencio. En 57 paradas de los cuadros
18 a 74, el salto máximo entre muestras en los 35 ms finales fue 899.
En los casos 41 y 62 esos 35 ms coinciden muestra por muestra con los
mismos tramos de la grabación aprobada. El controlador SPC ya pasa de
−725 a cero y de −410 a cero en los cuadros 2375 y 7643 a 32 kHz.
La prueba del juego comprueba que la voz baja de volumen y queda detenida
a volumen cero, también al adelantar y al separarse dos unidades.

Para exp-start se midieron paradas en los cuadros 15, 30, 41 y 56.
Los picos finales fueron 396, 451, 336 y 403. En una sonda con el mismo
fundido de los pasos fueron 13, 22, 19 y 20. En el juego el fundido
ocupa los últimos 35 ms de la cuenta, o su duración si es más corta,
para respetar el tiempo que pide la animación. Al adelantar se cancela
la cuenta y se detiene la voz de inmediato, como los demás efectos de
la animación. Ese caso no usa el fundido del final normal ni se midió
en la sonda.

## Castillo

En dos arranques del primer turno en Mesen se compararon 600 cuadros.
En uno se puso $95 en la cola $04D8 en el cuadro 120. No se simuló una
conquista completa. En el 123 cambió la voz 0. Las voces 1 a 4
cambiaron entre los cuadros 124 y 125. Las voces 6 y 7 conservaron tono e instrumento durante los 340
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

En el original, adelantar resta 60 cuadros una sola vez. El autor aprobó
el salto completo del juego, que cierra la ventana y corta el aviso al
instante, con recuperación del volumen del mapa.
