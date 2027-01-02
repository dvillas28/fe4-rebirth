# Pruebas a mano

Una sección por prueba, con la más reciente arriba. Las capturas no se suben al repositorio, salvo las del README, en `docs/images`.

## 2027-01-02 · Preparar el juego con Project Naga (DAN-148)

**Caso**

Corregir un IPS dañado y abrir el título sin preparar una ROM inglesa por separado.

**Pasos**

1. Abrir la exportación local de Linux con un perfil nuevo y revisar la pantalla de preparación a 1280 × 720.
2. En la escena principal de Godot, abrir esa pantalla con otro perfil aislado. Simular con un script temporal la selección de la ROM japonesa 1.0 en ZIP con cabecera y un IPS truncado. Pulsar *Extract data*.
3. Cambiar solo el segundo archivo por el IPS para ROM con cabecera de Project Naga beta 7 y reintentar. Repetir con el IPS para ROM sin cabecera en un perfil nuevo.
4. Revisar las capturas locales y comparar cada instalación con la extracción anterior hecha con la ROM inglesa.

**Esperado**

La pantalla permite elegir el IPS o la ROM inglesa en el mismo campo. El error explica qué archivo elegir y permite reintentar. Ambas variantes abren el título y dan los mismos archivos.

**Obtenido**

Se leyeron completos los rótulos de los dos campos. Tras el error se pudo elegir otro IPS sin perder la selección japonesa. Las dos instalaciones abrieron el título y coincidieron en los 462 archivos, byte a byte. Para ejecutar la extracción desde el editor hubo que indicar en `LD_LIBRARY_PATH` la carpeta de compilación que contiene `libfe4spc.so`. La exportación de Linux incluye la biblioteca. El selector de Android se comprobó con entradas simuladas en Godot.

## 2027-01-02 · Puntero del mouse A1 · Plata (DAN-207)

**Caso**

Comprobar la flecha de la ventana y distinguirla del cursor de casillas y de la mano del menú.

**Pasos**

1. En Linux, abrir Godot con un perfil aislado y las ayudas de controles activadas. Usar una ventana de 1280 × 720 en una pantalla virtual Xwayland. Salir con el mouse de la ventana y volver a entrar.
2. En el prólogo, hacer clic en una casilla vacía del camino, en la fila `Units` y en el botón `>`. Volver al mapa, apuntar al bosque, pulsar → y mover el mouse.
3. Cerrar el proceso y abrir el juego en pantalla completa a 1600 × 900. Pasar del título al menú. Comparar la imagen y la punta del cursor de X11 con la referencia de Linear y comprobar el puntero al cerrar.

**Esperado**

Una sola flecha de 36 × 36 píxeles, con la punta en (1, 1). El clic actúa donde apunta. Los indicadores del juego y el cambio de dispositivo siguen funcionando. Fuera del juego vuelve el puntero anterior.

**Obtenido**

Con entradas simuladas por XTest se abrió el menú en la casilla indicada, `Units` abrió la lista y `>` pasó de 1/3 a 2/3. Las ayudas pasaron de mouse a teclado y de vuelta a mouse. El cursor de casillas siguió la selección. Para revisar el contraste se superpuso el cursor leído con XFixes en su posición sobre capturas de la ventana. Se distingue en el camino, el bosque y el menú, sin otra flecha dibujada en la escena.

En ambos tamaños coincidieron los píxeles y la punta de A1. Al salir de la ventana y al terminar el proceso volvió el cursor previo de la pantalla virtual. No se probó en Windows, en Wayland nativo ni con dispositivos físicos.

## 2027-01-01 · Número de versión en el título y al ganar (DAN-206)

**Caso**

Comprobar que el jugador puede leer la versión que debe indicar al informar de un error.

**Pasos**

1. Con un perfil aislado, ejecutar la parte `ending` de `InputCheck` en Godot a 1280 × 720 con entrada simulada hasta ganar el prólogo.
2. Abrir el juego con el mismo perfil y tamaño de ventana y esperar a que aparezca el título completo.
3. Revisar las capturas locales del título y del menú de victoria, tomadas con scripts temporales.

**Esperado**

Se lee `v0.3.3` en el título y `FE4 Rebirth v0.3.3` al ganar, sin recortes.

**Obtenido**

El número se ve completo en la esquina inferior derecha del título y debajo del enlace para informar de errores en el menú de victoria. La partida terminó en el turno 60. Pasaron las 45 comprobaciones de `ending`.

## 2027-01-01 · Lista de unidades (DAN-168)

**Caso**

Consultar las unidades en el tercer turno del prólogo, compararlas entre sí y volver de la ficha sin perder la fila.

**Pasos**

1. Con los datos de usuario aislados, enviar teclas al juego desde una escena temporal. Abrir el menú en el primer turno, terminar dos turnos y elegir *Units* con la franja encendida.
2. Recorrer las tres páginas en 1280 × 720, bajar a Noish, abrir la ficha con R y volver. Revisar las capturas locales junto a las muestras de Mesen.
3. Reducir a 844 × 390, cambiar a letra negra original y nombres japoneses, ordenar por oro ascendente en 1680 × 720, mover el mouse de las cabeceras a Noish y revisar la última página en 640 × 360.
4. En una partida de prueba con 24 filas, marcar a Noish como usado y a Alec como dormido. Desde Alec, pulsar E dos veces, Q, M y F con la franja visible. En 640 × 360, desde Noish, enviar RB, LB, Start y Back.

**Esperado**

*Units* aparece primero. Las nueve unidades del turno tienen las columnas del original en tres páginas. La ficha vuelve a Noish. La franja deja espacio para las filas y los iconos. Solo Noish y Alec tienen el nombre atenuado en la partida de prueba. Los saltos por pantalla conservan la altura del cursor hasta el extremo.

**Obtenido**

Se ven las tres páginas, el regreso a Noish y el orden de menor a mayor oro. En 640 × 360 se ven los diez tipos de arma y los iconos de habilidades. Se corrigió el ancho que ocupaban los iconos al redondear su escala. La muestra japonesa cambia los nombres de las unidades, clases y objetos en una partida con ambos idiomas. Al repetir tras la revisión, el nombre del interlocutor también sale en japonés en las cuatro filas con conversación. Al mover el mouse desde la cabecera queda una sola mano, en Noish.

En la lista de prueba se atenúan los nombres de Noish y Alec junto a las figuras grises. En 1280 × 720 el teclado llevó de la fila 3 a la 13, 17, 7, 24 y 1. En 640 × 360 el control llevó de la 2 a la 8, 2, 24 y 1. Caben los nuevos botones con ambas letras.

La entrada fue simulada. No se usaron un control físico ni una pantalla táctil.

## 2026-12-31: los controles a la vista mientras se juega (DAN-174)

**Caso:** con *On-screen controls* encendida, una franja abajo dice qué hace cada botón en ese momento y no tapa nada. Apagada, nada cambia.

**Pasos**

1. Con una escena temporal que envía teclas, capturar tres lugares y dos aspectos de la franja, y mostrárselos al autor.
2. Con lo elegido, capturar el mapa sobre un enemigo, una unidad elegida, el pronóstico, *Options*, *Controls*, el guardado, la ficha con todo lo que puede tener una unidad, el castillo lleno y la ciudad. En 1280 × 720, 1680 × 720, 844 × 390 y 640 × 360, con la letra moderna y la original, blanca y negra.
3. Sin ventana, `tools/check_game.py strip hints-mouse hints-keyboard hints-gamepad strip-windows strip-fights strip-forecast strip-forecast-below strip-castle strip-sheet strip-saves strip-letters strip-letters-hp strip-letters-saves strip-letters-sheet strip-letters-forecast strip-letters-forecast-below strip-letters-castle`.

**Esperado:** el autor elige. Cada botón nombrado hace algo en ese momento, todo se lee y nada queda debajo de la franja.

**Obtenido:** lo esperado. El autor eligió la franja abajo con las teclas dibujadas, solo con los botones de acción, y el nombre *On-screen controls*.

- En 31 momentos del juego se aprieta cada botón que la franja nombra, con mouse, teclado y control, y todos cambian algo. Con teclado y control se aprietan también los demás botones de acción, que no hacen nada. Las excepciones son repetidos de uno nombrado: aceptar también vuelve al mirar un alcance, el botón de la ficha también la cierra, y Q va a la unidad anterior donde se nombra E. Con el cursor en la puerta del castillo, E y Q pueden quedarse ahí: por eso no se nombran, aunque desde ese salto el siguiente ya lleva a otra unidad, si queda alguna lista en otra casilla. Es una excepción conocida, que se arregla en DAN-204. No se prueban los clics que la franja no nombra, ni las flechas y la cruceta fuera de los menús y del pronóstico: en el mapa, el castillo, la ficha y el guardado mueven el cursor o la marca; en *Controls*, izquierda y derecha hacen lo mismo que Q y E; y en la ciudad, izquierda y derecha cambian de servicio como Q y E, arriba y abajo eligen un artículo, y al confirmar una compra cambian la respuesta.
- Las pruebas de tamaño de las ventanas, el castillo lleno, la ciudad, la ficha y el guardado se repiten con la franja, en 7 tamaños, o 9 con la letra original.
- En el primer turno enemigo la franja no cambia ni una vez. Decidir qué muestra tarda unos 10 µs por cuadro en este equipo.

Las pruebas y las capturas encontraron tres problemas, ya corregidos:

- La ficha, el guardado y *Controls* no cabían sobre la franja en algunas ventanas. Ahora juntan sus líneas. En las más chicas, las filas de la ficha usan una letra menor.
- Con la letra original y una ventana chica, el texto de la franja perdía filas de píxeles: *See* se leía *Gcc*.
- *Options* tiene 15 filas y se ve entero sin la franja. Con ella muestra 14 y se desplaza.

La revisión encontró ocho más, también corregidos: el mouse podía dejar una casilla medio tapada; *Options* abierta con el dedo quedaba bajo la franja al volver al teclado; encender y apagar la opción podía quitar un nivel de zoom; decía *Next unit* sin otra unidad, y *Left, right* con un volumen en su extremo; faltaba *Other unit* en el castillo sobre el mapa; un primer movimiento largo del mouse no contaba; y decía *Speed up* mientras se desvanecen los que caen o se retiran, que nada apura.

Con la opción apagada, `tools/check_map_view.py` compara 226 capturas del mapa con los datos extraídos, sin ninguna diferencia.

**Sin probar:** un control real y una pantalla táctil real.

## 2026-12-31: el bastón que se rompe y el sonido de subir de nivel (DAN-177)

**Caso:** al subir de nivel, la música baja y el sonido llega 16 cuadros después de abrirse la ventana. Al romperse un bastón, el aviso sale en el mismo orden y dura lo mismo que en el original.

**Pasos**

1. En Mesen 2.1.1, con la ROM japonesa y las animaciones de combate apagadas, terminar dos turnos sin mover a nadie. En el turno 3, curar a Finn con Ethlyn desde los menús. En la memoria se cambian el HP de Finn, los usos del bastón (50 o 1) y la experiencia de Ethlyn (0 o 90). Con un script temporal, anotar el cuadro de cada ventana y de cada sonido.
2. Repetir el bastón que se rompe pulsando sin parar A, B, X, Y, Start o Select.
3. Entrar con los dos a Chalphy y, en el turno 4, romper el bastón curándolo, con 0 y con 90 de experiencia.
4. Atacar con Ethlyn y 90 de experiencia, para comparar la subida de nivel tras un combate.
5. `tools/check_game.py level-sound units`. `CheckLevelSound` mide la subida de nivel tras un combate, al curar, dos veces en una fase enemiga, con un aviso después, al apurarla y con la música o los efectos en 0 %. `CheckBrokenStaff` rompe un bastón de verdad en el mapa y en el castillo. `CheckExperience` apura la subida de nivel mientras baja la música, cuando suena y con el primer aumento.

**Esperado:** los mismos cuadros en los dos, con dos de margen, y ningún sonido suelto.

**Obtenido:** lo esperado. En el original:

| Caso | Cuadros |
| --- | --- |
| Subir de nivel, tras un combate o al curar: desde que baja la música hasta el sonido | 16 |
| Desde ese sonido hasta el primer aumento | 107 |
| Bastón roto, sin subir de nivel: ventana abierta | 150, los primeros 16 sin sonido, con un cuadro de margen |
| Bastón roto, tras subir de nivel | 134, con sonido desde el principio |
| Bastón roto con A, B, X, Y, Start o Select | 150 |
| Dentro del castillo | Lo mismo que en el mapa |

El orden es experiencia, subida de nivel y bastón roto. El texto es el del arma rota: 「ライブの杖は こわれてしまった」. La música baja una sola vez y vuelve 8 cuadros después de cerrarse el aviso.

**Límites**

- El aviso del bastón roto ya era igual al original: solo faltaba medirlo.
- Aquí la música vuelve cuando termina cada sonido, no al final de todo, como antes de este cambio.
- Con las animaciones de combate encendidas, el original lo muestra en su escena de combate, que el juego no tiene. No se comparó.
- No se escuchó el resultado: la prueba revisa qué suena, cuándo y el volumen de la música.

## 2026-12-31: releer lo que se dijo en un evento (DAN-159)

**Caso:** con *Conversation log* encendida, un evento se puede detener para leer lo que ya se dijo, y sigue donde estaba. Apagada, nada cambia.

**Pasos**

1. Con una escena temporal que envía teclas, capturar tres aspectos de la lista en el primer evento del prólogo, y mostrárselos al autor.
2. Con el aspecto elegido, abrir la lista a mitad de una palabra y capturar el diálogo antes, la lista, el mapa entre dos conversaciones, *Options* y *Controls*, en 1280 × 720, 844 × 390 y 640 × 360, con la letra moderna y la original, blanca y negra.
3. Medir cuánto tarda en abrirse con el evento más largo, en inglés y en japonés.
4. Sin ventana, `tools/check_game.py conversation-log letters-log settings fight-style`.

**Esperado:** el autor elige. La lista termina en la misma palabra a medias que la caja del diálogo. Los botones no tapan textos ni caras, y *Options* se ve entero.

**Obtenido:** lo esperado. El autor eligió la ventana con retratos, y pidió *Log* debajo de *Skip event* y *Skip*.

La parte `conversation-log` prueba con mouse, teclado y control: abrirla a mitad de una línea, recorrerla hasta los dos extremos, que *Skip*, *Skip event* y aceptar no hagan nada, y cerrarla. Además:

- 1500 cuadros de un evento son iguales al abrir la lista 41 veces o ninguna. La lista se cierra por turnos con H, Esc, Retroceso, X, Y, B, clic derecho, *Back* y *Log*.
- Lo que se apuró justo antes de abrirla espera a que se cierre, también en el combate del primer turno enemigo.
- La música y un efecto se detienen y siguen desde el mismo punto. Las letras y los pasos se detienen, pero una letra dura menos que la precisión de la medida, así que no se compara su punto.
- Las 36 conversaciones del prólogo, en los dos idiomas, aparecen letra por letra junto con su caja, y completas al final. Los dos encuentros en casa cuentan como una cada uno, y los dos nombres de castillos no son conversaciones.
- El juego se cierra bien con la lista abierta.

Las pruebas encontraron tres problemas, ya corregidos:

- En japonés y con la letra moderna, el evento más largo tardaba 1,5 s en abrirse, porque Godot buscaba cada letra en las fuentes del sistema. Las 149 intervenciones del prólogo en ese idioma y los dos nombres de castillos, todo en una lista, pasaron de unos 7,5 s a 0,07 s.
- *Back* quedaba encima de *Skip event*, y un doble clic habría saltado el evento. La ventana ya no pasa sobre los botones.
- La fila nueva hacía que *Options* se desplazara en el mapa.

La revisión encontró dos más, también corregidos: *Log* se escondía con la lista abierta y no servía para cerrarla, y apurar un combate de un evento justo antes de abrirla lo dejaba seguir por detrás.

**Sin probar:** un control real, un teléfono real y arrastrar la lista con el dedo.

## 2026-12-31: la barra de HP baja de a poco en el combate (DAN-188)

**Caso:** con cada golpe, la barra y el número bajan un punto por cuadro, con los colores del original.

**Pasos**

1. En Mesen, con la ROM japonesa y un script temporal, jugar el primer ataque de Sigurd con las animaciones en el mapa. Anotar el cuadro de cada sonido, orden y dibujo de la barra, y capturar cada cuadro de los tres golpes. Repetirlo con el enemigo en 3 HP, para un golpe mortal, y con 80 HP y más fuerza, para golpes de 35.
2. Armar la barra con los gráficos extraídos y compararla con las dos ventanas en las 319 capturas.
3. En el juego, con una escena temporal, capturar un golpe de 19 HP y la respuesta de 10, en 1280 × 720 y 844 × 390, con *Font* en *Modern* y *Original* y *Text color* en *White* y *Black*. Comparar 12 barras de 1280 × 720 con los gráficos extraídos.
4. Sin ventana, `tools/check_game.py units`.

**Esperado:** los tiempos y colores del original, y lo mismo en el juego. Apurar deja los HP finales.

**Obtenido:** lo esperado.

- En el original el primer punto baja 2 cuadros después del sonido, y luego uno por cuadro. Cada una de las 319 capturas es igual a la barra armada con lo extraído, con esos HP. La pantalla los muestra de a 2 cada 2 cuadros.
- En el juego no hay píxeles distintos en las 12 barras.
- `units` prueba golpes de 1, 12, 30, 45 y 60 HP, crítico, mortal, daño 0, fallo, bloqueo, tres golpes seguidos con caída, un golpe que cura, y apurar en tres momentos, también el último golpe.
- El autor vio un video con el original y las dos formas de bajar, y eligió de a 1 punto.

**Sin probar:** cómo se siente jugando, un teléfono real, y en Mesen un crítico, un golpe con magia y uno que cura, que solo se leyeron en el desensamblado.

## 2026-12-31: elegir cuánto espera el fin de turno automático (DAN-201)

**Caso:** *Auto end turn* deja elegir cuánto dura el aviso, y sin espera el turno termina sin mostrarlo.

**Pasos**

1. Con una escena temporal que envía teclas, capturar *Options* en el mapa y en el título, con *Font* en *Modern* y en *Original*, en 1280 × 720 y 844 × 390. Una vez con una fila aparte para la espera y otra con los valores dentro de *Auto end turn*. Mostrárselas al autor.
2. Sin ventana, `tools/check_game.py end-delay end-at-once auto-end-turn settings title`.

**Esperado:** la fila se lee entera con las dos letras. Con 1, 2 y 3 segundos el aviso dura eso y se puede cancelar o adelantar. Sin espera no aparece ni un instante, y el turno termina después de la última acción y de lo que causó.

**Obtenido:** lo esperado. Con la fila aparte, la lista tenía 14 filas y *Display* quedaba escondida en el mapa, donde caben 13. El autor eligió los valores dentro de *Auto end turn*, que es lo que hay ahora.

`end-delay` prueba con mouse, teclado y control los cinco valores, en el título y en el mapa, y cada duración: que el aviso siga 0,2 segundos antes de su tiempo y ya no esté 0,2 segundos después, que se cancele y que se adelante. El mouse solo cancela. Con 1 segundo, también que ignore dos botones apurados y conteste después de la pausa. `end-at-once` anota si el aviso entra alguna vez a la pantalla, y prueba con los tres controles la última orden y los cambios en *Options* con el turno en curso. Solo con teclado: el `Canto`, el castillo, un evento, una unidad de guardia, una partida cargada, y que el turno siguiente sea igual con la opción apagada y con cada espera.

**Sin probar:** un teléfono real, un control real, y una partida completa con cada espera.

## 2026-12-31: la letra original en todo el juego (DAN-200)

**Caso:** con *Font* en *Original*, todo el juego se escribe con las letras de la ROM, completas y sin que nada se corte ni se tape. Con *Modern*, nada cambia.

**Pasos**

1. Con una escena temporal que usa el teclado simulado, capturar en el juego la letra actual y la original, con letra blanca y negra: título, *Options*, *Controls*, narración, un diálogo, mapa, menú, guardado, ficha, pronóstico, castillo, ciudad y las ventanas de un combate. También con datos extraídos solo de la ROM japonesa. Mostrarle al autor una muestra.
2. Con la misma escena, capturar la letra actual antes y después del cambio, en 1280 × 720, 1680 × 720 y 1366 × 768, y comparar cada píxel.
3. `python3 tools/compare_letters_with_disassembly.py` y, en Mesen, `python3 tools/compare_world_map_with_game.py` con las dos ROMs.
4. Armar el paquete de Linux y abrirlo con una carpeta de usuario propia que tiene datos de la versión 13, ajustes y una partida.
5. Sin ventana, las partes `letters…` y `japanese-…` de `tools/check_game.py`. Las segundas usan solo las letras japonesas.
6. Capturar en 1120 × 630, 1470 × 630 y 1280 × 720, con las letras inglesas y con solo las japonesas, un diálogo de tres líneas con letras altas y bajas, la ficha con todo lo que puede tener, el pronóstico de abajo y el castillo lleno.

**Esperado:** el autor elige. Solo cambia *Options*, por la fila nueva. Las letras extraídas son las del original. El paquete pide las ROMs otra vez y conserva la partida y los ajustes.

**Obtenido:** lo esperado. El autor eligió tres unidades por píxel en los diálogos y la narración, dos en los menús, y el borde del original.

- De 108 capturas con la letra actual, 96 son idénticas a las de antes. Las 12 que cambian son de *Options*: en el mapa tiene una fila más, y en el título cambia el largo de la barra de la lista. Dos corridas del código anterior dan las mismas imágenes.
- La historia de Jugdral y la tarjeta son idénticas con las dos opciones, en 14 capturas. Solo cambia el botón *Skip*, que es del remake.
- 1180 letras japonesas, 151 inglesas y 1417 pares que se acercan: 343 250 valores iguales a los del desensamblado y de la ROM inglesa. En Mesen, los textos de la narración son idénticos a los que se arman con las letras extraídas: 61 233 píxeles en japonés y 87 947 en inglés. En 9 líneas inglesas el original no envía la última columna, y ahí se comprueba que se vea el fondo de la caja.
- El paquete pide las ROMs con los datos de la versión 13. Con los datos extraídos de nuevo abre el título, con *Font* en *Modern* y en *Original*, y la partida no cambia. Los datos se extrajeron con el mismo código, pero desde un programa aparte y no desde la pantalla.

Las pruebas encontraron cuatro problemas antes de terminar, ya corregidos: al cambiar el tamaño de la ventana, la letra conservaba las medidas anteriores; en 1024 × 768 era demasiado grande; faltaban `<`, `>` y otros signos; y el pronóstico se movía al cambiar de arma, porque no todos los números miden lo mismo. Una captura mostró además una habilidad de la ficha borrosa.

La revisión encontró otros, también corregidos: en 1120 × 630 y tamaños parecidos se cortaba la primera línea de un diálogo en japonés, y la ficha y el pronóstico de abajo no cabían; en ventanas chicas los píxeles de la narración no eran enteros; y con solo las letras japonesas no cabían la ficha ni el castillo. La segunda revisión encontró tres más: al achicar la ventana con el pronóstico abierto, este conservaba sus medidas y se movía al cambiar de arma; un aviso largo de guardado salía de la pantalla en 1088 × 612 con solo las letras japonesas; y un archivo de letras sin el espacio cerraba el juego en vez de pedir las ROMs. Después de corregir los de la primera se repitieron las capturas con la letra actual: además de *Options*, solo cambia *Controls*, por la fila que agregó DAN-194.

**Sin probar:** un teléfono real, y cómo se ve la letra en una pantalla distinta de la del equipo.

## 2026-12-31: marcar enemigos sueltos en la zona de peligro (DAN-194)

**Caso:** con *Danger zone* encendida, el botón de la zona marca al enemigo bajo el cursor y muestra solo lo que alcanzan los marcados. Las marcas siguen en la fase enemiga y en el turno siguiente, sin frenar el juego.

**Pasos**

1. Con una escena temporal que envía teclas, en 1280 × 720, marcar dos enemigos del prólogo, mostrar también la zona de todos, mirar el alcance de un marcado y de otro enemigo, elegir adónde va Sigurd, abrir el menú y grabar la fase enemiga. Mostrárselo al autor.
2. Capturar *Controls*, *Options* en el título y en el mapa, y el menú con *Clear marks*, con las ventanas del juego.
3. Sin límite de velocidad, medir cada cuadro de la primera fase enemiga sin nada a la vista, y con todos los enemigos marcados más la zona de todos. Dos veces cada una, y otra vez apurando todo lo que se muestra.
4. Sin ventana, `tools/check_game.py marked-enemies danger-zone settings title`.

**Esperado:** los marcados y su zona se distinguen de la de todos, del alcance, de la ruta y del cursor. La zona cambia cuando un marcado llega o cae.

**Obtenido:** lo esperado. El autor eligió lo que mostraba el prototipo.

| Primera fase enemiga, en el mismo notebook | Sin nada a la vista | Todos marcados y la zona de todos |
| --- | --- | --- |
| Duración | 8,37 y 8,38 s | 8,40 y 8,38 s |
| Un cuadro, mediana | 1,75 y 1,69 ms | 2,05 y 2,07 ms |
| Cuadro más lento | 107,2 y 99,7 ms | 101,1 y 98,7 ms |

Apurando todo, la fase tomaba 0,22 y 0,24 s sin nada a la vista, y 0,42 y 0,39 s con todo, porque las dos zonas se calculaban por separado. Lo encontró la revisión. Ahora el alcance de cada enemigo se calcula una sola vez. Medido de nuevo, tres veces cada caso:

| Apurando todo | Duración |
| --- | --- |
| Sin nada a la vista | 0,23, 0,24 y 0,23 s |
| Solo la zona de todos | 0,29, 0,28 y 0,28 s |
| Dos marcados | 0,23, 0,23 y 0,22 s |
| Todos marcados | 0,28, 0,27 y 0,33 s |
| Todos marcados y la zona de todos | 0,29, 0,28 y 0,27 s |

En las capturas, una esquina del cursor tapaba la señal del marcado: ahora la señal va encima. La revisión encontró que podía taparse con el globo de *Talk markers* de un vecino: ahora la señal pasa a otra esquina de su casilla. También, que marcar con la rueda cerca del borde movía el mapa y el mouse quedaba sobre otra casilla. Corregido. La línea de ayuda ensanchaba *Options*, y se acortó después de las capturas. `settings` encontró que un texto de *Controls* no cabía en su columna. Corregido.

La parte `marked-enemies` prueba con mouse, teclado y control: marcar y desmarcar con el cursor libre, mirando un alcance y eligiendo adónde ir, derrotar a un marcado, pasar la fase enemiga, *Clear marks* y apagar la opción. En cada cuadro mira que estén las señales, y cada vez que alguien se mueve o cambia la zona, la compara con la que da la posición de los sprites. No prueba un cambio de estado sin movimiento durante la fase enemiga. Solo con teclado: el castillo, un marcado que se duerme o cambia de bando, guardar y cargar, y la señal junto a cada globo. Con el mouse, que marcar no mueva el mapa.

**Sin probar:** un teléfono real, un control real, un enemigo que cambie de bando durante una partida y una marca junto a la flecha de *Talk markers*.

## 2026-12-30: la versión v0.3.2 y las imágenes del README (DAN-199)

**Caso:** quien viene de `v0.3.1` tiene que extraer los datos una vez y conserva sus partidas y sus ajustes. Las imágenes del README muestran el juego tal como es.

**Pasos**

1. Con el código del tag `v0.3.1`, una carpeta de usuario propia y una escena temporal: extraer los datos desde la pantalla de las ROMs, cambiar cuatro ajustes en *Options*, terminar un turno y guardar en el espacio 2.
2. Armar los paquetes con `tools/release.py`. Abrir el de Linux con una copia de esa carpeta y jugarlo con teclas y clics enviados solo a su ventana: escribir las rutas de las dos ROMs, *Extract data* y *Continue*. Comparar los ajustes y la partida, antes y después, y los datos con los de `src/Fe4.Extractor`.
3. En ese mismo paquete, mirar qué biblioteca de audio carga y si el sistema recibe su sonido.
4. Buscar en los dos ZIP el nombre de usuario y la carpeta del equipo, y archivos de ROMs, partidas o datos extraídos.
5. Con otra escena temporal que envía teclas al juego y partidas hechas para esto, capturar las 10 escenas del README y tres nuevas: la narración, la zona de peligro y las marcas de conversación. Comparar cada una con la imagen anterior. Mirar en *Options* los nombres y los valores iniciales.

**Esperado:** el paquete pide las ROMs, extrae y abre la partida con los ajustes elegidos, sin cambiar los dos archivos. Cada ZIP lleva solo la biblioteca de audio de su sistema y nada de la máquina ni de la ROM.

**Obtenido:** lo esperado. La extracción toma 8,7 s y sus archivos son idénticos a los del extractor. *Continue* abre el turno 2 guardado, y los menús siguen con la letra negra. Los datos de `v0.3.1` quedan en la carpeta y ocupan 127 MB. *Auto end turn*, *Danger zone* y *Talk markers* empiezan en *Off*, y *Terrain window* en *On*. De las 10 imágenes anteriores, en la conversación, el combate, la ficha y el guardado solo cambian el cuadro de una animación, dos píxeles de la cámara o la fecha, así que se dejan.

**Sin probar:** elegir las ROMs con *Browse…*, cómo se oye, y el paquete de Windows en un equipo real. Ese lo abre *Release* en GitHub.

## 2026-12-30: la zona de peligro empieza escondida y sigue a los enemigos (DAN-197)

**Caso:** con *Danger zone* encendida, la zona no se ve hasta apretar su botón. Si está visible, sigue visible y al día mientras se muestran las órdenes del jugador y la fase enemiga, sin frenar el juego.

**Pasos**

1. Con una escena temporal que usa el teclado simulado, grabar en 1280 × 720 el primer turno del prólogo: empezar, mostrar la zona, atacar con Sigurd y terminar el turno. Dos veces: escondiendo la zona durante la orden y manteniéndola. Mostrárselas al autor.
2. Capturar *Options* en el mapa y en el título, con *Danger zone* marcada.
3. En la misma escena, sin límite de velocidad, medir cada cuadro de la fase enemiga con la zona y sin ella, dos veces cada una. Repetirlo apurando todo lo que se muestra.
4. Sin ventana, `tools/check_game.py danger-zone settings title`.

**Esperado:** el autor elige. La zona cambia cuando un enemigo llega o cae, y no parpadea.

**Obtenido:** lo esperado. El autor eligió mantenerla durante las órdenes propias.

| Fase enemiga del primer turno, en el mismo notebook | Sin la zona | Con la zona |
| --- | --- | --- |
| Duración | 8,41 y 8,37 s | 8,40 y 8,42 s |
| Un cuadro, mediana | 1,83 y 1,56 ms | 1,74 y 1,91 ms |
| Cuadro más lento | 108,7 y 99,3 ms | 99,1 y 100,0 ms |
| Duración apurando todo | 0,28 y 0,25 s | 0,28 y 0,29 s |

El cuadro más lento aparece también sin la zona.

La parte `danger-zone` prueba con mouse, teclado y control: encender la opción, atacar, terminar el turno con la zona visible, escondida y mostrándola en medio, y que F y Back salten los eventos sin mostrar la zona. Solo con teclado, empezar una partida y cargarla, salir del castillo a atacar y curar adentro. En cada cuadro compara la zona con la que da la posición de los sprites. La revisión encontró que la zona tardaba ocho cuadros en irse al empezar un evento, que salir del castillo a atacar cerraba la puerta durante la caminata, que arrastrar con la rueda en la fase enemiga la escondía, y que la prueba de saltar eventos no probaba el botón. También, que tardaba en irse al abrir el castillo y en volver después de un evento, y que al esconderla con el botón quedaba una zona vieja durante siete cuadros si un enemigo llegaba en ese momento. Corregido. Con la línea que dice el botón, *Options* tapaba el aviso legal del título. Ahora ahí se ven 7 filas en vez de 8. Esa línea se acortó después de las capturas.

**Sin probar:** un teléfono real, un control real y una partida completa con la opción encendida.

## 2026-12-30: extraer los datos en un teléfono Android (DAN-71)

**Caso:** en el Galaxy S23 del autor, con Android 16, basta con elegir las ROMs para que el juego extraiga los datos y abra el título. Los datos tienen el mismo contenido que los del computador, y una extracción cortada no se confunde con una completa.

**Pasos**

El 29 de diciembre, con un APK del commit `981fc18` y las dos ROMs en *Downloads*:

1. El autor elige la ROM inglesa en el campo de la japonesa. Después, la japonesa en ZIP y la inglesa en `.smc`.
2. Tocar *Extract data* y cerrar la app con `adb shell am force-stop` cuando ya hay audio escrito. Mirar su carpeta de datos con `run-as`, abrirla y mirarla otra vez.
3. Elegir las ROMs de nuevo y extraer. A los 2 segundos, pasar la app a segundo plano, y luego apagar la pantalla. El autor desbloquea el teléfono y vuelve a la app.
4. Cerrar la app y abrirla.

El 30 de diciembre, con el APK de `d27e630`, que trae los datos de la versión 13:

5. Instalarlo encima del anterior, que tenía los datos de la versión 10, y abrirlo.
6. El autor abre el selector y vuelve atrás sin elegir. Después elige las dos ROMs.
7. Extraer con la app delante. Medir cada 0,4 s la memoria y los archivos, y seis veces los últimos 127 cuadros con `dumpsys SurfaceFlinger --latency`.
8. Comparar cada archivo con los que extrae la terminal del computador desde el mismo commit. Si un PNG difiere, comparar sus píxeles descomprimidos.
9. El autor empieza una partida y mira la introducción.

**Esperado:** la ROM incorrecta dice qué se esperaba. Después del cierre no hay datos que parezcan completos, y al abrir se piden las ROMs. Los datos tienen el mismo contenido y la pantalla no se congela.

**Obtenido:** lo esperado.

- El cierre dejó 398 archivos y ningún `current-v10`. Al abrir, la app los borró y pidió las ROMs.
- En segundo plano, la extracción se detuvo en 241 archivos por más de un minuto. Al volver siguió desde ahí y abrió el título. Los 449 archivos tienen el mismo contenido que los del computador.
- Al actualizar, la app borró los datos de la versión 10 y pidió las ROMs.
- Volver atrás en el selector no cambia nada, y los botones siguen funcionando.
- La extracción completa tomó 8,8 s. La memoria residente pasó de 443 MB, con las dos ROMs elegidas, a un máximo de 578 MB. Los datos ocupan 131 MB y la app instalada, 116 MB. El APK pesa 50,0 MB y no pide permisos.
- En los 762 cuadros medidos, el más lento tomó 25 ms. Lo normal fue 8,3 ms, unos 120 por segundo.
- De los 459 archivos, 262 son idénticos, entre ellos todos los JSON y WAV. Los otros 197 son PNG con los mismos píxeles y distinta compresión.
- El autor confirma que el título se oye y que la historia, el mapa del mundo y la narración se ven bien.
- El registro de la app no tiene errores de Godot ni excepciones de C#.

Al terminar se borraron las ROMs del teléfono y se desinstaló la app.

**Sin probar:** quedarse sin espacio en el teléfono, que solo se probó en Linux; *Atrás* durante la extracción; un archivo de la nube; dos toques seguidos en los dos *Browse…*; otros teléfonos y otras versiones de Android; ni un APK de *release*.

## 2026-12-30: la narración con la letra del juego (DAN-196)

**Caso:** la narración del prólogo usa la letra de los diálogos, en inglés y en japonés, y ningún texto se corta, se sale de la caja o toca la flecha. Lo demás no cambia. Funciona con los datos que ya estaban instalados y con los nuevos.

**Pasos**

1. Con una escena temporal, capturar en el juego el texto más largo y uno corto, en los dos idiomas, en 1280 × 720, 1680 × 720, 640 × 360, 1511 × 647 y 1920 × 1080, y con letra negra. Mostrárselas al autor.
2. `python3 tools/check_opening_view.py`: sin las letras, cada captura de la narración es la que se arma con los datos extraídos. Con ellas, solo cambia el lugar del texto. Con un programa temporal, poner un píxel fuera de ese lugar, a cada lado y sobre la flecha, y quitar las letras: tiene que avisar.
3. Volver a extraer y comparar todos los archivos con los de antes.
4. `tools/check_game.py narration` con los datos de antes y con los nuevos. Abrir el juego exportado para Linux con cada uno, en una carpeta de usuario propia.
5. `compare_world_map_with_disassembly.py`, `compare_opening_with_disassembly.py`, `compare_narration_with_disassembly.py` y `compare_world_map_with_game.py`, este con las dos ROMs.

**Esperado:** el autor elige. Ninguna diferencia, salvo los tres archivos de la letra original, que ya no se extraen. El juego abre con los dos datos.

**Obtenido:** lo esperado.

- El autor aprobó la letra blanca siempre, porque la negra casi no se lee sobre la caja, con 30 de tamaño en japonés y 27 en inglés.
- 1978 capturas sin diferencias, en siete tamaños de ventana, con 716 de la narración. Las seis fallas puestas a propósito se detectaron.
- Todas las líneas de los dos idiomas caben en nueve tamaños de ventana. Lo mide la parte `narration`.
- Lo extraído es idéntico, menos esos tres archivos. La historia y la tarjeta no cambian.
- La parte `narration` pasa con los datos de antes y con los nuevos: 959 comprobaciones con cada uno. El juego exportado abre el título con los dos, y ese cuadro es idéntico.
- Con el desensamblado, ninguna diferencia. Con Mesen tampoco: 6386 cuadros con la ROM japonesa y 11 444 con la inglesa. Del texto solo revisa que tenga los colores extraídos.

**Sin probar:** un teléfono real y un control real.

## 2026-12-30: la ventana de terreno (DAN-179)

**Caso:** el mapa dice el terreno bajo el cursor como el original, en inglés y en japonés, sin tapar nada. Quien ya tenía datos recibe la petición de elegir las ROMs.

**Pasos**

1. Con una escena temporal, capturar en el juego la ventana sobre terrenos y castillos de cada dueño, en 1280 × 720, 1680 × 720 y 640 × 360, al elegir adónde mover y junto a la ventana de la unidad más alta. Mostrárselas al autor.
2. `python3 tools/compare_terrain_with_game.py`, con las dos ROMs: nombres, valores, colores de cada dueño, superficie de los castillos y cuándo la esconde el original.
3. `python3 tools/compare_english_names.py fe4_english.smc`.
4. `python3 tools/check_map_view.py`.
5. Exportar el juego para Linux y abrirlo con una carpeta de usuario propia, con datos marcados como de la versión 12, ajustes y un archivo en la carpeta de partidas. Comparar su pantalla con `tools/rom_screen.png`. Después, abrirlo con los datos nuevos.
6. Sin ventana, `tools/check_game.py terrain terrain-places settings`.

**Esperado:** el autor elige, ninguna diferencia con el original salvo cuándo se esconde, y los ajustes y la partida intactos.

**Obtenido:** lo esperado.

- El autor eligió el lugar del original, encendida, con la evasión de tierra, y que también se vea al elegir adónde mover.
- 2115 comprobaciones de letras y valores con la ROM japonesa y 724 con la inglesa, 5 comprobaciones de colores y 15 momentos con cada una, sin diferencias. Tampoco en los nombres en inglés.
- Las 226 capturas del mapa son idénticas a los archivos extraídos.
- La pantalla que pide las ROMs tiene 0 píxeles distintos, y los ajustes y el archivo de la partida quedaron iguales. Con los datos nuevos se abre el título.
- Las comprobaciones del juego encontraron que, con nombres en japonés, la ventana mide 2 unidades más de alto que en inglés. No cambia mientras se juega, porque los datos tienen un solo idioma.

**Sin probar:** un teléfono real, un control real y castillos de otros capítulos en su mapa. De esos solo se comprobó que el nombre cabe.

## 2026-12-29: marcas de quién puede hablar, como opción (DAN-161)

**Caso:** con *Talk markers* encendida, el mapa dice quién puede empezar una conversación y con quién, se nota con el mapa alejado y no tapa a quien la lleva. Apagada, el mapa se ve igual que antes.

**Pasos**

1. Con una escena temporal que usa acciones simuladas, llegar al turno 3 del prólogo y capturar tres variantes en 1280 × 720, 1680 × 720 y 640 × 360, de cerca y con el mapa alejado: con el cursor en Quan, en Sigurd y en Azel, y con Azel elegido. Mostrárselas al autor.
2. Capturar lo mismo con la versión final y con *Danger zone* encendida.
3. En la misma escena, medir 600 cuadros sin límite de velocidad, dos veces con las marcas y dos sin ellas.
4. Con la opción apagada, `python3 tools/check_map_view.py`.
5. Sin ventana, `tools/check_game.py talk-markers settings danger-zone map`.

**Esperado:** el autor elige. Las marcas se distinguen sobre la zona de peligro y el alcance, y no tapan el cursor.

**Obtenido:** lo esperado. El autor eligió el globo con puntos y la flecha dorada. Un cuadro tarda entre 1,82 y 1,97 ms sin las marcas, y entre 1,89 y 1,91 ms con ellas. Con la opción apagada, las 226 capturas del mapa son idénticas a los archivos extraídos. El globo puede tapar un poco a quien esté en la casilla de al lado. La revisión encontró que, al tomar la guardia desde el castillo, se perdía la flecha, y que un globo blanco podía tapar al dorado de otro en el mismo castillo. Corregido.

La parte `talk-markers` prueba con mouse, teclado y control: apagada, encender, apuntar, elegir, mover, cancelar, hablar y terminar el turno. También la conversación del capítulo, con Arvis puesto a mano, un combate, uno o los dos dentro del castillo, tomar la guardia desde adentro y las esquinas del mapa. El turno siguiente, con sus números aleatorios, es igual con las marcas y sin ellas.

**Sin probar:** un teléfono real, un control real y una partida completa con la opción encendida.

## 2026-12-29: la narración del mapa del mundo (DAN-143)

**Caso:** entre la historia y la tarjeta, una partida nueva muestra la narración como el original, en inglés y en japonés y en cualquier forma de ventana. Quien ya tenía datos recibe la petición de elegir las ROMs.

**Pasos**

1. Con una escena temporal, capturar en el juego la narración en 1280 × 720, 1680 × 720 y 640 × 360, con las variantes por decidir, y dos secuencias animadas. Mostrárselas al autor.
2. `python3 tools/compare_world_map_with_game.py`, con las dos ROMs: la letra extraída, armada en líneas, es la que se ve en Mesen cada vez que el texto espera, sin píxeles de más ni de menos. Repetirla sin un píxel de una letra: tiene que fallar.
3. `python3 tools/compare_world_map_with_disassembly.py`: las letras, sus anchos y las parejas que se acercan.
4. Con dos programas temporales que usan el código del juego y la captura de Mesen del paso 2, con las dos ROMs:
   - avanzar la narración pulsando cuando se pulsó en el original, y comparar en qué cuadro sale cada letra y cada espera, y dónde está el mapa en cada cuadro de sus movimientos;
   - dar a `WorldMapStage` cada orden en el cuadro en que corrió, poner el mapa donde estaba en el original, pintar con `NarrationPainter` y comparar cada píxel.
5. `python3 tools/check_opening_view.py`: lo que dibuja el juego es lo que se arma con los datos extraídos.
6. Con un script temporal de Mesen, medir cuándo suena la primera nota de la canción.
7. Exportar el juego para Linux y abrirlo con una carpeta de usuario propia, con datos de la versión 11, un archivo de partida y ajustes. Comparar su pantalla con `tools/rom_screen.png`. Después, abrirlo con los datos nuevos.
8. Con otro programa temporal y los textos extraídos, completar cada tramo en su primera letra y anotar qué líneas se llegan a ver enteras.
9. `python3 tools/compare_audio_with_disassembly.py`: el sonido de cada letra.

**Esperado:** el autor elige. Ninguna diferencia en los pasos 2, 3, 5 y 9, y ninguna línea perdida en el 8. En el 4, solo lo que la consola tarda en cargar. El juego exportado pide las ROMs, y con los datos nuevos abre el título. La partida y los ajustes no cambian.

**Obtenido:** el autor aprobó el mapa a todo el ancho, la letra original, ver toda la pantalla y que pulsar complete el texto.

- **Letra:** 61 233 píxeles en japonés y 87 974 en inglés, en las 85 esperas. La única diferencia es la que se tolera: el contorno que la consola no envía al final de ocho líneas en inglés.
- **Tiempos:** las 932 letras en japonés y las 2276 en inglés salen en el mismo orden y a la misma distancia, salvo uno o dos cuadros en 29 lugares de cada una, casi siempre porque el original está cargando algo. Los cinco movimientos del mapa pasan por los mismos lugares en los mismos cuadros.
- **Mapa:** 6386 cuadros en japonés y 11 444 en inglés. En 6281 y 11 366, todo es igual al cuadro siguiente del original. En 99 y 74, una parte llega uno o dos cuadros más tarde que otra, porque la consola las prepara por separado. Quedan 6 y 4 cuadros con un retraso mayor en alguna parte, de 24 a 1257 píxeles, siempre al aparecer o desaparecer un marcador o un retrato.
- **Completar el texto:** en 2 de las 44 esperas en inglés no cabe todo de una vez, y en japonés cabe siempre. No se pierde ninguna línea.
- **Sonido de la letra:** igual al del desensamblado con los instrumentos de la canción de la narración, 3148 muestras.
- **En el juego:** 1978 capturas sin diferencias, en siete tamaños de ventana.
- **Canción:** la primera nota suena unos 10 cuadros después de que el mapa empieza a aparecer. En el juego son 9.
- **Exportado:** con los datos de la versión 11, la pantalla que pide las ROMs tiene 0 píxeles distintos. Con los nuevos, abre el título. La partida y los ajustes no cambiaron.

**Sin probar:** un control físico, un teléfono y el sonido de oído. Los botones están cubiertos con eventos simulados, y la música, con qué canción suena y a qué volumen. El archivo de partida del paso 7 no es una partida real: solo se comprobó que no cambia.

## 2026-12-29: la zona de peligro, como opción (DAN-158)

**Caso:** con *Danger zone* encendida, el mapa marca dónde pueden atacar los enemigos, se distingue del alcance de la unidad elegida y no frena el juego. En el título, la lista de *Options* se desplaza.

**Pasos**

1. Con una escena temporal que usa el teclado simulado, capturar un prototipo al principio del prólogo y con Sigurd, Noish y Alec entre los enemigos, en 1280 × 720, 1680 × 720 y 640 × 360, con tres variantes de color. Simular en ellas la deuteranopía. Mostrárselas al autor.
2. Capturar la versión final en 1280 × 720: al empezar, al elegir a dónde va Sigurd, con su menú y con el pronóstico. En el título, *Options* arriba y abajo de la lista.
3. En la misma escena, medir 30 veces cuánto tarda el cálculo, con los enemigos del prólogo y con 90 más. Medir también 400 cuadros sin límite de velocidad, con la zona y sin ella.
4. Sin ventana, `tools/check_game.py danger-zone settings title saves`.

**Esperado:** el autor elige. La zona no tapa el cursor, las unidades ni la ruta.

**Obtenido:** lo esperado. El autor eligió el violeta con rayas, el botón y la lista que se desplaza.

| Medida, en un notebook con Intel UHD 620 | Resultado |
| --- | --- |
| Cálculo con los 32 enemigos del prólogo | 3,2 ms, máximo 3,7 |
| Cálculo con 122 enemigos | 10,4 ms, máximo 17,3 |
| Un cuadro sin la zona | 1,63 ms |
| Un cuadro con la zona | 1,68 ms |

El cálculo se repite solo cuando cambia lo que se muestra: al elegir una unidad, al abrir su menú en otra casilla y después de cada acción. No se hace en cada cuadro. Después de las capturas finales, las rayas se hicieron un poco más opacas, para que se vean como en el prototipo. La revisión encontró que las rayas y el borde no se desvanecían a la par al esconder la zona. Corregido, y capturado con la opacidad al 100, 50 y 20 %.

La parte automática `danger-zone` encontró que la zona seguía a la vista durante los combates y la fase enemiga. Corregido. Prueba con mouse, teclado y control: apagada, encender, esconder y mostrar, elegir, mover, cancelar, atacar y terminar el turno. También el castillo en sus dos vistas, tomar la guardia y arrastrar con la rueda. El turno siguiente, con sus números aleatorios, es igual con la zona y sin ella.

**Sin probar:** un teléfono real, un control real, una partida completa con la opción encendida y otros tipos de daltonismo.

## 2026-12-29: el turno termina solo, como opción (DAN-160)

**Caso:** con *Auto end turn* encendida, el turno termina solo cuando nadie más puede actuar, y el aviso se ve bien.

**Pasos**

1. Con una escena temporal que usa el teclado simulado, dejar a Noish como el único que no ha actuado, además de Arden, que está de guardia. Mover a Noish y elegir *Wait*. Capturar el aviso en 1280 × 720, 1680 × 720 y 844 × 390.
2. Con un prototipo anterior, capturar *Options* y dejar pasar los 2 segundos.
3. Sin ventana, `tools/check_game.py auto-end-turn settings`.

**Esperado:** aparece *Ending turn…* con *Cancel*, sin que Arden lo impida, y el turno pasa.

**Obtenido:** lo esperado. El autor vio la opción y el aviso del prototipo, y pidió el texto y el clic que cancela, que son los de ahora.

`tools/check.sh` encontró que la fila nueva de *Options* tapaba el aviso del proyecto en la pantalla de título. Corregido, se capturó en 1280 × 720: el emblema se achica un poco y nada se tapa.

La parte automática `auto-end-turn` prueba con mouse, teclado y control: apagada, encendida a mitad del turno, cancelar, adelantar, esperar y pulsar muchas veces seguidas. También las dos formas de atacar con `Canto`, el castillo en sus dos vistas, una aldea con evento, y un turno y una partida cargada donde todos duermen. El turno siguiente, con sus números aleatorios, es igual si lo termina la opción o el menú.

**Sin probar:** un teléfono real, y una partida completa con la opción encendida.

## 2026-12-29: el pronóstico no tapa a quienes pelean (DAN-191)

**Caso:** al elegir un enemigo, se ven enteros él y quien ataca, con las dos posiciones del pronóstico.

**Pasos**

1. Con una escena temporal, poner a Sigurd junto a un bárbaro, dar a Sigurd una jabalina y elegir al bárbaro directamente. Capturar lo mismo antes y después del cambio.
2. Casos: Sigurd a la derecha, a distancia 1, en 1600 × 900, en medio del mapa y cerca del borde de arriba. A distancia 2, en 1600 × 900, 1680 × 720 y 844 × 390. Con el pronóstico abajo, los dos en la parte baja de la pantalla, en 1600 × 900.
3. Sin ventana, `tools/check_game.py forecast-style forecast-attacks forecast-places`.

**Esperado:** nadie queda tapado, y las ventanas siguen en su lugar habitual si ahí no estorban.

**Obtenido:** lo esperado. Antes, Sigurd quedaba tapado en cinco de las seis capturas. Ahora se ven los dos en todas:

- En las tres del costado en 1600 × 900, queda una ventana en cada costado.
- En 844 × 390, las dos pasan a la otra mitad.
- En 1680 × 720 ya había espacio y nada cambió.
- La barra de abajo pasa arriba.

Las partes automáticas prueban las dos formas de atacar, los cuatro lados y las diagonales, a distancia 1 y 2, y cambian de arma. `forecast-places` recorre las casillas visibles con cada acercamiento en nueve tamaños. Si se quita la elección del lugar, las dos partes nuevas fallan. También achican la ventana de 1680 × 720 a 640 × 360 con el pronóstico abierto, y los dos siguen en pantalla y a la vista. Y prueban un caso sin espacio para las casillas de dos armas: la barra cambia de lado con el arma, y siempre se ven los dos.

**Sin probar:** un teléfono real, y armas de alcance 3 o más.

## 2026-12-29: la historia de Jugdral y la tarjeta del capítulo (DAN-183)

**Caso:** una partida nueva muestra la historia y la tarjeta como el original, en inglés y en japonés y en cualquier forma de ventana. Quien ya tenía datos recibe la petición de elegir las ROMs.

**Pasos**

1. Con una escena temporal, capturar en el juego la historia y la tarjeta en 1280 × 720, 1680 × 720, 1920 × 1080 y 640 × 360, con las variantes por decidir. Mostrárselas al autor.
2. `python3 tools/compare_opening_with_game.py`, con las dos ROMs: lo que se ve en Mesen es lo que se arma con los datos y los tiempos extraídos.
3. `python3 tools/check_opening_view.py`: lo que dibuja el juego es lo que se arma con esos datos y tiempos. No compara el juego con Mesen: las nubes y la textura de la tarjeta parten del origen de su imagen, y no se suma lo que la memoria de la consola agrega a ocho líneas de la textura. Son uno de cada 13 cuadros de la historia y todos los de la tarjeta, en los dos idiomas, y seis cuadros en otros cuatro tamaños.
4. Con un script temporal de Mesen, medir cuánto queda en negro la pantalla antes de la tarjeta y antes del mapa, con las dos ROMs, viendo la narración completa y saltándola.
5. Exportar el juego para Linux y abrirlo con una carpeta de usuario propia, que tiene los datos de la versión 10, un archivo de partida y ajustes. Comparar su pantalla con `tools/rom_screen.png`. Después, marcar esos datos como de la versión 11 y abrirlo otra vez.

**Esperado:** el autor elige. Ninguna diferencia en los pasos 2 y 3. Los tiempos del paso 4 son los del spec de DAN-181. El juego exportado pide las ROMs, y con los datos nuevos abre el título. La partida y los ajustes no cambian.

**Obtenido:** lo esperado, salvo dos tiempos en negro. El autor eligió la letra original, el negro a los lados, la distancia original de las líneas y poder saltar la tarjeta. En Mesen, 871 cuadros por ROM sin diferencias. En el juego, 1238 capturas sin diferencias. La pantalla de las ROMs tiene 0 píxeles distintos.

Antes de la tarjeta son 21 cuadros con la japonesa, como decía el spec, y 26 con la inglesa. Antes del mapa son 57 y 45, y no 27. Se corrigió el spec. Es lo que tarda en cargar la consola, así que el juego no cambia.

**Sin probar:** un control físico y el sonido de oído. Los botones están cubiertos con eventos simulados, y la música, con qué canción suena y a qué volumen. El archivo de partida del paso 5 no es una partida real: solo se comprobó que no cambia.

## 2026-12-29: el juego abre en un teléfono Android (DAN-81)

**Caso:** un APK de prueba se instala en el Galaxy S23 del autor, con Android 16, y muestra la pantalla que pide las ROMs. Con los datos ya extraídos, el prólogo se puede jugar.

**Pasos**

1. Exportar con el preset `Android arm64`, como explica [la guía](guide/releases.md#try-it-on-android), e instalar con `adb install`.
2. Abrir la app, tocar *Extract data* sin elegir una ROM y apretar *Atrás*. Cerrarla y abrirla cinco veces más.
3. Con `adb` y `run-as`, copiar el contenido de `extracted/` a `files/data/<id>/`, dentro de la carpeta privada de la app. Se hace con la app cerrada. `<id>` es un GUID de 32 dígitos hexadecimales, en minúsculas y sin guiones. Escribir ese mismo `<id>` en `files/data/current-v10` y comparar la suma MD5 de cada archivo copiado.
4. Abrir la app, que ahora muestra el título, y empezar una partida con toques simulados por `adb`: saltar la escena, abrir un castillo, mover una unidad, arrastrar el mapa, cambiar *Display*, guardar, terminar el turno y seguir la escena hasta el combate de Midir. Pasar la app a segundo plano y volver. Cerrarla y elegir *Continue*.
5. El autor escucha el sonido, juzga el tamaño de los textos, aprieta *Atrás* en el mapa y abre *Browse…*.

**Esperado:** la app abre y pide las ROMs. Lo demás se prueba para saber qué falta.

**Obtenido**

- La app abre al primer intento y pide las ROMs. El toque funciona como un clic.
- El APK pesa 49,7 MB. Instalada ocupa unos 120 MB, más 133 MB de datos, y usa entre 580 y 630 MB de memoria.
- La primera vez, Android tardó 3,8 s en darla por dibujada. En las cinco siguientes, la primera ventana salió en 0,34 a 0,38 s, y el motor terminó de iniciar los gráficos cerca de 1,1 s después de nacer el proceso. No se midió hasta ver la pantalla de las ROMs.
- Los 433 archivos copiados son idénticos y el prólogo se juega. Los diálogos y los retratos aparecen, el combate de la escena termina con Midir en 0, y la partida guardada abre después de cerrar la app.
- Se midieron 126 cuadros seguidos en 16 momentos. En 14 fueron de 112 a 120 por segundo. En los otros dos, al mover una unidad y en un diálogo, 59 y 74. El cuadro más lento tomó 67 ms.
- El registro de la app, revisado hasta el turno enemigo y al continuar la partida, no tiene errores de Godot ni excepciones de C#. El del combate no se guardó.
- El sonido se oye bien, según el autor.

**Lo que falta para jugar en un teléfono**

- *Atrás* cierra el juego, también en el mapa, sin preguntar.
- El juego parte con *Display* en *Window*, y en Android eso muestra las barras del sistema. Con *Full screen* desaparecen, y el ajuste se conserva.
- Si un arrastre termina en el borde de la pantalla, el mapa sigue moviéndose solo hasta su límite: para el juego, el mouse quedó ahí.
- Los textos son algo más pequeños de lo que el autor prefiere.
- *Browse…* muestra carpetas, pero no se comprobó que aparezcan las ROMs ni que se puedan abrir. El autor prefiere el selector de archivos de Android.
- No se extrajeron datos en el teléfono. El APK lleva `libfe4spc.so`, que hace falta para extraer el audio, compilada para Linux x86-64, así que ahí no puede cargar.
- No se probaron otros teléfonos, dos dedos a la vez, un control, sesiones largas ni un APK de *release*.

## 2026-12-29: la versión v0.3.1 y las imágenes del README (DAN-190)

**Caso:** quien viene de `v0.3.0` tiene que extraer los datos una vez y conserva sus partidas y sus ajustes. Las imágenes del README muestran el juego tal como es.

**Pasos**

1. Con el código del tag `v0.3.0` y una carpeta de usuario propia: instalar los datos de esa versión, cambiar tres ajustes y guardar en el espacio 2.
2. Armar los paquetes con `tools/release.py` y abrir el de Linux con esa carpeta. Comparar su pantalla con `tools/rom_screen.png`, y los ajustes y la partida, antes y después.
3. Con los datos nuevos y esa misma carpeta, abrir el juego en el editor, elegir *Continue* y mirar las opciones.
4. Buscar en los dos ZIP la carpeta personal y el nombre de usuario del equipo, y archivos de ROMs, partidas o datos extraídos.
5. Con una escena temporal que envía teclas al juego, jugar desde el título y capturar las 10 escenas del README. Antes, con otra partida, guardar en los turnos 1, 2 y 3.

**Esperado:** el paquete pide las ROMs. La partida abre, los ajustes son los elegidos y los dos archivos no cambian. Los ZIP no tienen nada de la máquina ni de la ROM. Las imágenes dicen `v0.3.1`.

**Obtenido:** lo esperado. La pantalla de las ROMs tiene 0 píxeles distintos y los dos archivos quedan idénticos. La versión solo se ve en la imagen del título.

**Sin probar:** elegir las ROMs a mano en el paquete después de actualizar, ni el paquete de Windows en un equipo real. Ese lo abre *Release* en GitHub.

## 2026-12-29: la ficha muestra el retrato de la unidad (DAN-134)

**Caso:** cada unidad del prólogo muestra el retrato del original, la ficha se lee completa en cualquier forma de ventana, y quien ya tenía datos recibe la petición de elegir las ROMs.

**Pasos**

1. Con `tools/compare_unit_portraits_with_game.py`, abrir en Mesen la ficha de diez unidades del primer turno. Para las otras diez, que están lejos o llegan después, cambiar en la memoria qué retrato carga la ficha de Sigurd. Comparar cada píxel que no es transparente.
2. Con una escena temporal, capturar dentro del juego la ficha de Sigurd, Arden, Midir (aliado), Gandolf (jefe) y un Barbarian (genérico), en 1280 × 720, 1680 × 720 y 844 × 390. También una unidad con más datos de los que tiene cualquiera del juego, en 1280 × 720, 1600 × 900, 1024 × 768, 844 × 390 y 640 × 360.
3. Exportar el juego y abrirlo con una carpeta de datos propia que tiene la instalación de la versión 9, unos ajustes y un archivo en `saves`. Comparar los dos archivos antes y después. Repetirlo con la versión 10.

**Esperado:** ninguna diferencia con el original. Textos completos y legibles, y el retrato entero y sin deformar. Con la versión 9, la pantalla de las ROMs. Con la 10, el título. Los ajustes y la partida, intactos en las dos.

**Obtenido:** 20 retratos y 49 981 píxeles sin diferencias. La pantalla de las ROMs es idéntica a `tools/rom_screen.png`, y lo demás es lo esperado, con una excepción: en 640 × 360, la unidad con más datos que cualquiera no deja ver el borde de abajo del marco. Con Midir, sí se ve. En 844 × 390, la primera versión se pasaba 8 unidades de alto y *Movement* quedaba pegado a la descripción: se corrigió y se capturó otra vez.

**Sin probar:** un teléfono real. Diez de los retratos no se vieron en la ficha de su propia unidad.

## 2026-12-29: el juego abre con el título del original y nuestro emblema (DAN-167)

**Caso:** el título se arma con los tiempos y la música del original, se ve bien en cualquier ventana, y quien ya tenía datos recibe la petición de elegir las ROMs.

**Pasos**

1. En Mesen, con la ROM japonesa, dejar correr la presentación y anotar en qué cuadro el controlador de sonido empieza `title-intro-end` y en cuál cambia de parte.
2. Con una escena temporal, abrir el juego y capturar cinco momentos de la animación, el título armado, el emblema subiendo, el menú, las opciones, los controles, *Load game* y el mensaje de una partida que no se puede cargar. En 1280 × 720, 1680 × 720, 844 × 390 y 640 × 360, salvo la animación, que se capturó solo en la primera. Las opciones, también con letra negra. Con el sonido real del equipo, anotar en qué segundo va la canción durante la animación.
3. Exportar el juego y abrirlo con una carpeta de datos propia que tiene la instalación de la versión 8, unos ajustes y un archivo en `saves`. Comparar los dos archivos antes y después. Repetirlo con la versión 9.

**Esperado:** la animación completa, textos legibles y nada tapado. La canción, en el mismo lugar que en el original. Con la versión 8, la pantalla de las ROMs. Con la 9, el título. Los ajustes y la partida, intactos en las dos.

**Obtenido:** lo esperado. En el original, la canción empieza en el cuadro 4422 y cambia de parte en el 6286. En el juego, en el cuadro 6246 iba en el segundo 30,36, y en el original va en el 30,35. El autor aprobó antes una muestra: el emblema solo, el menú al pulsar un botón, los costados en negro y el inicio desde negro.

**Sin probar:** cómo se oye, porque la música se comprobó con números y no escuchándola. Tampoco un teléfono ni un control reales: los botones se comprobaron con eventos simulados.

## 2026-12-29: el castillo y la ciudad tienen el estilo del original (DAN-184)

**Caso:** las pantallas se leen completas en cualquier forma de ventana, y los dibujos no se deforman.

**Pasos:** con una escena temporal, capturar dentro del juego el patio con las órdenes de Noish y con los 24 lugares ocupados, las cinco pestañas de la ciudad, la pregunta de reparar y una ciudad sin servicios. En 1280 × 720, 1680 × 720 y 844 × 390. También con los nombres en japonés y con letra negra. Repetir el patio y la calle a la escala de los marcos, como segunda variante.

**Esperado:** textos completos y legibles, y el dibujo con sus proporciones.

**Obtenido:** lo esperado. En una ventana de 844 × 390, las esquinas de los marcos con una sola línea salían cortadas, y se corrigió. El autor eligió la variante del patio agrandado, pero ninguna lo convence: el aspecto queda como provisional.

**Sin probar:** un teléfono real, ni estas pantallas junto al original en Mesen. Los dibujos ya se compararon con el juego en DAN-176. Después de las capturas se trajo DAN-185 y se quitó el aspecto anterior de las ventanas; eso se comprobó con las pruebas, no con capturas nuevas.

## 2026-12-29: el guardado, los controles y el fin de la partida tienen el estilo del original (DAN-185)

**Caso:** las pantallas se leen completas en cualquier forma de ventana, y los dibujos no se deforman.

**Pasos:** con una escena temporal, capturar dentro del juego guardar, reemplazar, cargar una partida dañada (desde el título), las dos primeras páginas de los controles, el cierre del prólogo y el fin de la partida. En 1280 × 720, 1680 × 720 y 844 × 390. En 1280 × 720, también guardar, los controles y el cierre con letra negra.

**Esperado:** textos completos y legibles, el dibujo a su tamaño con negro a los lados, y el guardado con letra blanca también al elegir la negra.

**Obtenido:** lo esperado. El autor aprobó la muestra: eligió la espada y no la mano, y *Game Over* sobre negro y no sobre el mapa. En 844 × 390, las filas claras de los controles se leen menos que las oscuras, y prefirió dejarlas así.

**Sin probar:** un teléfono real, ni estas pantallas junto al original en Mesen. Los dibujos ya se compararon con el juego en DAN-176. Los tiempos con que aparece *Game Over* salen del desensamblado.

## 2026-12-29: la ficha tiene el estilo del original (DAN-170 y DAN-157)

**Caso:** la ficha se lee completa en cualquier forma de pantalla, y quien ya tenía datos recibe la petición de elegir las ROMs.

**Pasos**

1. Con una escena temporal, capturar dentro del juego la ficha de Sigurd, la de Gandolf (enemigo), una habilidad marcada, los nombres en japonés, la letra negra y una unidad con más datos de los que tiene cualquiera del juego. En 1280 × 720, 1680 × 720, 844 × 390 y 1024 × 768.
2. Exportar el juego y abrirlo con una carpeta de datos propia que tiene la instalación de la versión 7, unos ajustes y un archivo en `saves`. Comparar los dos archivos antes y después. Repetirlo con la instalación en la versión 8.

**Esperado:** textos completos y legibles. Con la versión 7, la pantalla de las ROMs, y los ajustes y la partida intactos. Con la 8, el título.

**Obtenido:** lo esperado. La muestra la aprobó el orquestador, por delegación del autor. Después solo se alinearon las habilidades, las armas y la sangre en una columna, como pidió, y se ajustaron unos píxeles del alto.

**Sin probar:** un teléfono real, ni la ficha junto al original en Mesen. Los fondos ya se compararon con el juego en DAN-176, y a 256 × 224 el juego los arma iguales a los archivos extraídos con su degradado.

## 2026-12-29: los diálogos y las ventanas de combate tienen el estilo del original (DAN-169)

**Caso:** las ventanas se ven como los gráficos extraídos, se leen y no se cortan en ninguna forma de pantalla.

**Pasos**

1. Con una escena temporal, abrir el juego en 1280 × 720, 1680 × 720 (con letra negra) y 844 × 390, y capturar sobre el mapa del prólogo: conversación con fondo, diálogo sobre el mapa, pronóstico en sus dos lugares, comparación de armas, combate, experiencia, subida de nivel, avisos y cambio de fase.
2. Repetir el diálogo, el pronóstico y el combate con los nombres en japonés, en 1280 × 720.
3. En las capturas de 1280 × 720, comparar los bordes con los PNG de `extracted/windows`, con la sombra de cada línea. En la fase, comparar una zona de la franja con la mitad de su color más la mitad del mapa.

**Esperado:** textos completos y legibles, y ninguna diferencia.

**Obtenido:** los textos se leen completos. Los bordes de las ventanas de HP de Sigurd y de Verdane, la experiencia, el aviso, el nivel, el pronóstico, el diálogo y el nombre de castillo son iguales a los extraídos. En la fase propia y en la enemiga solo difiere el sprite de una unidad, que se anima. El autor aprobó la muestra.

Después de las revisiones se repitieron dos capturas. En la conversación con fondo, la línea clara del cuadro sigue a la misma altura a través de cada cola, en 1280 × 720, 844 × 390, 1024 × 768, 1366 × 768 y 1680 × 720. En un combate en 1280 × 720 en la primera fila del mapa, las ventanas de HP no tapan a los combatientes.

**Sin probar:** un teléfono real.

## 2026-12-29: el mapa se ve igual y no se rompe al cerrarse al instante (DAN-182)

**Caso:** abrir y cerrar un mapa en el mismo cuadro no cierra Godot ni da errores, y el mapa se dibuja igual que antes.

**Pasos**

1. Con una escena temporal, abrir y cerrar mapas durante 8 segundos mientras otro hilo corre el recolector de C# sin parar. Dos corridas a la vez, con las mismas condiciones antes y después del arreglo.
2. `python3 tools/check_map_view.py`. Repetirlo con seis capturas más por tamaño y acercamiento, en las que la cámara avanza de a fracciones de píxel.
3. Capturar la luz del bastón antes y después, en cinco momentos.

**Esperado:** ninguna falla después del arreglo, y ninguna diferencia en las imágenes.

**Obtenido**

| Corridas con fallas | Antes | Después |
| --- | --- | --- |
| Solo el dibujo del mapa | 6 de 6 | 0 de 6 |
| La pantalla completa del mapa | 1 de 4 | 0 de 4 |
| La luz del bastón | 4 de 4, con texturas sin liberar | 0 de 4 |

Las 226 capturas del mapa son idénticas a los archivos extraídos, y también las 406 de la segunda corrida. Cubren 16:9 y 21:9, seis tamaños de ventana y todos los acercamientos. Las cinco de la luz también son idénticas.

La fila de la pantalla completa no es concluyente: con tan pocas corridas, la diferencia puede ser azar. La revisión la repitió sin el arreglo y no falló en 3 corridas. La falla es rara en el juego y las corridas la provocan a propósito. No prueban que Godot no pueda fallar con otros recursos.

## 2026-12-28: la pantalla de las ROMs y la letra negra (DAN-180)

**Caso:** la pantalla que pide las ROMs tiene el estilo del juego, queda centrada y se lee con las dos letras. Los menús se leen con la letra negra.

**Pasos**

1. Mostrar la pantalla en 1280 × 720, 1680 × 720 y 844 × 390: al abrir, con el error de un archivo que no existe, y con la barra puesta a mano en 45 %. En 1280 × 720, también con la letra negra y con el selector de archivos abierto.
2. Con la letra negra, capturar el título, el menú del mapa y las opciones.
3. Exportar el juego para Linux y abrirlo con `tools/open_package.py`. Correr `tools/test_open_package.py` con ese paquete.

**Esperado:** textos completos y legibles, la ventana al centro, y las herramientas reconocen la pantalla nueva y rechazan los paquetes rotos.

**Obtenido:** como se esperaba. El paquete da 0 píxeles distintos de `tools/rom_screen.png`, y los tres paquetes rotos se rechazan. El autor aprobó las capturas de la pantalla.

Tras la revisión se oscurecieron un poco los textos secundarios de la letra negra, y un mensaje que no cabe ahora se desplaza. La pantalla al abrir, con la letra blanca, quedó igual a `tools/rom_screen.png`.

No se extrajo una ROM completa desde la pantalla nueva: el código que extrae no cambió.

## 2026-12-28: los menús tienen el estilo del original (DAN-138)

**Caso:** los menús del mapa, de la unidad y del castillo, las opciones, los datos del arma y la información de la unidad usan los marcos del original, nítidos y legibles. Quien ya tenía datos recibe la petición de las ROMs.

**Pasos**

1. Abrir el juego en ventanas de 1280 × 720, con los nombres en inglés, y de 844 × 390 y 1366 × 768, en japonés. Capturar el título, la unidad propia y una enemiga, el menú del mapa con *Save* elegido, las opciones, la lista de armas, el castillo en ventana y el cierre del prólogo.
2. En las capturas, comparar el borde de las ventanas, píxel a píxel, con los PNG de `extracted/windows` ampliados por un número entero.
3. Exportar el juego y abrirlo con un perfil que tiene datos de la versión 6, un archivo de ajustes y uno en la carpeta de partidas. Comparar la pantalla con `tools/rom_screen.png` y los archivos con los de antes.
4. Agregar datos de la versión 7 a ese perfil, como los deja el extractor, y volver a abrir.

**Esperado:** textos completos y legibles, bordes sin píxeles deformados, y la pantalla de las ROMs sin cambios. Los ajustes y las partidas siguen ahí.

**Obtenido**

- Todo se lee y nada se corta. En 844 × 390 la letra de los menús mide unos 13 píxeles y la de los motivos, 12. Es la ventana más pequeña que se probó.
- El borde coincide en las tres ventanas de menú que se pudieron medir: opciones a 1280 × 720 y a 1366 × 768, y el castillo a 1366 × 768. Lo único distinto es la punta de la mano, que lo tapa. En 844 × 390 la mano cubre la esquina que usa la comparación, así que ahí solo se miró a ojo.
- Con datos de la versión 6 aparece la pantalla de las ROMs, con 0 píxeles distintos, y ningún archivo cambió. Con los de la versión 7 abre el título.

No se eligieron las ROMs a mano en esa pantalla: los datos nuevos se copiaron. Tampoco se probó en un teléfono real.

## 2026-12-28: los avisos de combate y del castillo siguen al original (DAN-175)

**Caso:** los avisos de lo que deja un combate salen al terminar, después de la experiencia, duran lo mismo que en el original y no se pueden apurar. El del castillo tomado se apura una sola vez, sin cortar su sonido, y en el mando también sirven X, Y y Start.

**Pasos**

1. En Mesen 2.1.1, con la ROM japonesa y las animaciones de combate apagadas, llevar a Sigurd a atacar en (51, 14). Al terminar la pelea, guardar el estado y escribir en la memoria qué dejó: un objeto, oro ganado, oro perdido, un arma rota o los cuatro. Con un script temporal, anotar los cuadros en que se abre cada ventana, suena y se cierra. Repetirlo pulsando sin parar A, B, X, Y y Start.
2. Repetir la pelea sin tocar el resultado: Sigurd empieza con 99 de experiencia y un solo uso en la espada, sube de nivel y la rompe.
3. En otra partida, visitar la aldea de (28, 30) con Sigurd puesto en (28, 28), y cambiar la ventana del oro por la del castillo justo antes de que el original la cree. Medirla sin botones, con cada botón, con varias pulsaciones, con A mantenido y con una pulsación tardía.
4. En la revisión del PR, en Mesen, activar el robo de Sigurd en un combate que él empieza y fijar los impactos, la vida y el oro, y dejar que el original calcule los robos y las caídas. Para el total que no cabe se escribieron antes 50 000 en el acumulador, y para la música ya baja, su marca. Los importes se leyeron en la memoria. Repetirlo con dos robos seguidos, con robos de los dos lados, con la caída de cada uno y con más oro del que cabe.
5. `InputCheck`: `CheckFightNotices` mide cada aviso, los cuatro seguidos, tras subir de nivel, en dos combates, cuando ataca un enemigo, con robos repetidos y cuando alguien cae. También rompe una espada en un combate real mientras se pulsa cada botón, y en otro en que Sigurd sube de nivel, como en el paso 2. `CheckCastleNotice` toma un castillo de verdad y apura el aviso con ratón, teclado y mando.

**Esperado:** los mismos cuadros en los dos, con dos de margen, y ningún sonido cortado.

**Obtenido:** lo esperado. Cuadros del original, desde que se crea la ventana hasta que empieza a cerrarse:

| Aviso | Primero del combate | Si la música ya bajó |
| --- | --- | --- |
| Oro que gana el bando del jugador | 134 | 118 |
| Objeto | 134 | 118 |
| Oro que le roban al bando del jugador | 150 | 134 |
| Arma rota | 150 | 134 |

La diferencia son los 16 cuadros en que la ventana espera, abierta, mientras baja la música. Pasa una vez por combate, y la subida de nivel también cuenta. Entre un aviso y el siguiente hay 8 cuadros. Ningún botón cambia estas duraciones. Los avisos salen en este orden: oro ganado, oro perdido, objeto y arma rota.

Los dos robos se midieron también con un enemigo atacando, durante la revisión del PR: el aviso sigue siendo de ganancia o de pérdida según el bando del jugador, no según quién ataca.

Los robos del paso 4:

| Caso | Avisos y cuadros |
| --- | --- |
| Sigurd roba 5000 dos veces | Uno de 10 000: 134, o 118 si la música ya bajó |
| Roban los dos, y si cae el enemigo | Ganancia, 134, y pérdida, 134 |
| Roban los dos y cae Sigurd | Solo la pérdida, 150 |
| Solo roba Sigurd y cae | Ninguno |
| Con 50 000 escritos en el acumulador, Sigurd roba 25 500 | Uno de 9964: el total no cabe |

| Botón en el aviso del castillo | Cuadros |
| --- | --- |
| Ninguno, Select, L, R o arriba | 366 |
| A, B, X, Y o Start, a los 10 cuadros | 306 |
| A varias veces, o mantenido | 306 |
| A a los 340 cuadros | 340 |

**Límites**

- En Mesen se escribió en la memoria lo que dejaba el combate, salvo en los pasos 2 y 4, y el aviso del castillo se abrió sin tomar uno. Las ventanas y sus esperas son las del original.
- El bastón que se rompe al curar usa la misma duración que el arma rota. En el desensamblado comparten el mismo código, pero no se midió. Está en DAN-177, con la espera antes del sonido de subir de nivel.
- Si en un combate se roban más de 65 535 de oro, el original muestra un total equivocado, como en el último caso del paso 4. Aquí se muestra el correcto, por decisión del autor.
- El aviso del castillo que toma un enemigo y el del que termina el capítulo no cambian: duran 0,9 segundos y se cierran al pulsar.
- El sonido de la pérdida dura más que su aviso y sigue después. Si viene otro aviso, corta el final, como en el original.
- No se escuchó el resultado: la prueba revisa qué suena y si se corta. El mando se probó con eventos simulados.

## 2026-12-28: cambiar de arma en el pronóstico con el flujo clásico (DAN-156)

**Caso:** al elegir *Attack*, el arma y el enemigo, el pronóstico permite cambiar de arma y de enemigo sin volver al menú.

**Pasos**

1. Abrir el juego en una ventana de 1280 × 720. Con una copia temporal de `InputCheck`, dar una jabalina a Sigurd y poner tres enemigos cerca de (52, 14): dos al lado y uno a dos casillas.
2. Con teclado, llevar a Sigurd a (52, 14) y elegir *Attack* y *Steel sword*. Pulsar derecha dos veces, luego abajo, y volver atrás. Capturar cada paso, con el pronóstico al lado y abajo.
3. Abrir *Controls* y capturar la página *Attacking*.
4. `InputCheck`, sin ventana: `CheckClassicForecast` y `CheckModernForecast` con ratón, teclado y mando, y `CheckForecastAtCastle` con teclado.

**Esperado**

- Izquierda y derecha, o las flechas del arma, recorren las armas que alcanzan a ese enemigo. Arriba y abajo, o un clic, recorren los enemigos que alcanza esa arma.
- Sigurd no cambia de casilla. Volver atrás abre su menú, sin cambiar el arma equipada. Al atacar queda equipada la que se mostraba.
- En el flujo directo, las cuatro flechas siguen cambiando el arma.

**Obtenido:** lo esperado. A dos casillas solo llega la jabalina, y ahí no aparecen las flechas del arma. Los textos caben en las dos posiciones del pronóstico y en *Controls*.

**Límites**

- Los enemigos y la jabalina se pusieron a propósito: no es una situación de una partida normal.
- El ratón y el mando se probaron con eventos simulados, no con los dispositivos.

## 2026-12-28: los avisos del objeto y del oro duran como en el original (DAN-165)

**Caso:** el aviso del objeto que entrega un evento y el del oro de una aldea duran lo mismo que en el original, se apuran igual y dejan oír su sonido completo.

**Pasos**

1. En Mesen 2.1.1, con la ROM japonesa, poner a Sigurd en (28, 28) en el primer turno, que es lo único que se cambia en la memoria, y visitar la aldea de (28, 30), que entrega un objeto y oro.
2. Con un script temporal, anotar el cuadro en que se abre y se cierra cada aviso, en cinco partidas: sin tocar botones, con una pulsación de A, con varias, con A pulsado todo el tiempo y con una pulsación tardía.
3. `InputCheck`: `CheckNotices` mide los avisos sin apurarlos y `CheckHurriedNotices` repite la visita con ratón, teclado y mando.
4. Repetir la visita sin `--fixed-fps`, para que el audio avance en tiempo real, y mirar si el sonido de cada aviso sigue al cerrarse. Se hizo con una copia temporal de la prueba.

**Esperado:** los mismos cuadros en los dos, con dos de margen, y ningún sonido cortado si nadie apura el aviso.

**Obtenido:** lo esperado. Cuadros del original:

| Botón | Aviso del objeto | Aviso del oro |
| --- | --- | --- |
| Ninguno | 148 | 181 |
| Una pulsación, a los 10 cuadros | 88 | 121 |
| Varias | 88 | 121 |
| Pulsado desde el aviso del objeto | 88 | 181 |
| Una pulsación, a los 100 y 150 cuadros | 101 | 151 |

Una pulsación quita 60 cuadros una sola vez, y si ya queda menos, el aviso se cierra. Sin apurarlos, los dos sonidos terminan antes que su aviso, también en tiempo real.

**Límites**

- Los objetos obtenidos en un combate siguen en 0,9 segundos. Según el desensamblado, el original los muestra en otra ventana, que se cierra 117 cuadros después de empezar el sonido. Antes puede esperar otros 16, mientras baja la música. No se midió en Mesen.
- Si se apura el aviso del objeto, el sonido del oro corta el que quedaba. En el original, el aviso del oro también empieza antes de que termine ese sonido.
- El original acepta A, B, X, Y y Start. Aquí se apura con los botones de aceptar y cancelar, como los demás avisos; en el mando, A y B.
- El original devuelve el volumen a la música al cerrar el aviso. Aquí vuelve al terminar el sonido, como antes.
- No se escuchó el resultado: la prueba revisa qué suena y si se corta.

## 2026-12-27: los avisos de un evento salen al terminar (DAN-162)

**Caso:** el aviso del objeto que entrega un evento, y el del oro de una aldea, salen después de la conversación, igual que en el original.

**Pasos**

1. En Mesen 2.1.1, con la ROM japonesa, seguir la ruta de `tools/compare_battle_with_game.py` hasta que llega Arvis. En una partida Sigurd le habla; en otra espera en (27, 10) y Arvis le habla en su fase. Las conversaciones se saltan con Start.
2. En una partida nueva, poner a Sigurd en (28, 28), que es lo único que se cambia en la memoria, y visitar la aldea de (28, 30).
3. Con un script temporal, anotar el cuadro en que se entrega el objeto, en que empieza y termina el evento, y en que se abre y se cierra cada aviso, sin tocar botones mientras hay uno.
4. `InputCheck`: `CheckNotices` juega los mismos tres casos y la aldea de (49, 7), viendo el evento y saltándolo.

**Esperado:** el mismo orden en los dos.

**Obtenido:** lo esperado. Cuadros del original, contados desde que se entrega el objeto o, en la aldea de (49, 7), desde que empieza el evento:

| Caso | Termina el evento | Aviso del objeto | Aviso del oro |
| --- | --- | --- | --- |
| Sigurd habla con Arvis | 266 | 308 a 456 | |
| Arvis habla con Sigurd | 277 | 316 a 464 | |
| Aldea de (28, 30) | 136 | 136 a 284 | 287 a 468 |
| Aldea de (49, 7) | 134 | | 136 a 317 |

Con Arvis, el aviso espera a que cargue la música de la fase, que suena baja mientras dura.

**Límites**

- El original deja el aviso del objeto 148 cuadros, unos 2,5 segundos, y el del oro 181, unos 3. Aquí los dos duran 0,9 segundos, como antes. Por eso, en la aldea de (28, 30) el sonido del oro corta el del objeto.
- El original solo puede saltar la conversación. Saltar el evento completo es propio de este juego.
- No se escuchó el resultado: la prueba revisa qué sonido y qué canción suenan, y que la música baje y vuelva.

## 2026-12-27: la guarda simétrica y la hoja completa (DAN-164)

**Caso:** los dos brazos de la guarda del emblema se ven simétricos, y la hoja no se adelgaza entre las letras.

**Pasos**

1. Comparar píxel a píxel, en color y transparencia, `docs/assets/fe4-rebirth.png` con el de `dev`.
2. Reducir ese PNG a 660 píxeles con Lanczos y compararlo con `game/Menus/emblem.png`.
3. Con los datos extraídos y el proyecto compilado e importado, ejecutar `XDG_DATA_HOME="$dir" tools/heavy.py godot --path game --resolution 1280x720 --write-movie "$dir/title.png" --quit-after 6` con una carpeta temporal en `dir`. Revisar el emblema en el sexto cuadro.
4. El autor revisa la imagen.

**Esperado:** solo cambian la guarda y los tramos de la hoja entre las letras. El título muestra la misma imagen, sin recortes.

**Obtenido:** cambian 38.828 píxeles, todos en la guarda, el hueco entre la F y la E, y el hueco de la E. La reducción coincide con `emblem.png`. En el título se ven completas la guarda, la hoja, las letras y la punta. El autor aprobó la imagen.

## 2026-12-27: equipar otra arma sin atacar (DAN-153)

**Caso:** una unidad cambia de arma desde su menú, la conserva al deshacer el movimiento y responde con ella en la fase enemiga, igual que en el original.

**Pasos**

1. `python3 tools/compare_battle_with_game.py --equip --check-diagnostic`. En Mesen y en Core, Sigurd se equipa la lanza tras moverse y deshace, ataca con la espada, vuelve a la lanza en su segundo movimiento, deshace, espera y recibe la fase enemiga. Después cambia de arma en la puerta del castillo, en el menú que confirma la guardia y en el puesto de guardia.
2. `python3 tools/compare_battle_with_game.py --check-diagnostic`, el prólogo completo.
3. `InputCheck`, con mouse, teclado y control: cambiar el arma, deshacer, el aviso al salir, guardar, cargar, ver *Attack* con la elegida primero y recibir la fase enemiga. Solo con teclado: el segundo movimiento, la puerta, el puesto de guardia y guardar desde adentro.
4. Capturas en 1280 × 720 del menú y de la lista, con un script temporal y una carpeta de usuario aislada.

**Esperado:** los mismos valores que el original después de cada orden. Equipar no gasta la acción ni impide guardar.

**Obtenido:** lo esperado. La ruta corta da 5062 valores iguales tras 11 órdenes, y en la primera fase enemiga Sigurd gasta la lanza y no la espada. El prólogo completo da 21320 iguales y termina con la victoria. `InputCheck` pasó sin fallos. En las capturas, *Equip* está debajo de *Wait*, la lista compara cada arma con la equipada y la elegida queda primera.

**Límites:** en Mesen no se probó el menú que obliga a entrar o guardar después de pelear en la puerta propia, porque en el prólogo solo Sigurd empieza con dos armas y él tiene segundo movimiento. Tampoco una unidad silenciada. En los dos casos la regla sale del desensamblado y la cubren pruebas propias.

## 2026-12-27. Sonidos del mapa (DAN-154)

**Caso.** Final del menú, llegada de las unidades y conquista de un castillo.

**Pasos.** Capturar en Godot a 60 cuadros por segundo aceptar, confirmar,
abrir menú y mover el cursor. Reproducir cada tipo de paso durante 1,05 s
y detenerlo. Comparar el aviso de conquista sobre la música del mapa en
Mesen y en Godot, antes y después. Probar también el salto del aviso.

**Esperado.** El mezclador conserva el final de los sonidos, la marcha
termina sin picos y la música deja oír el aviso.

**Obtenido.** A los 1,05 s la marcha pesada ya estaba entre pisadas.
Ambas grabaciones conservan el pico de 754 de la última pisada. El valor
de 4 al final de la segunda corresponde a un residuo posterior. Al parar
la marcha en los cuadros 30 y 56, los picos de los últimos 101 cuadros
de audio hasta el silencio pasaron de 473 a 2 y de 432 a 6. El autor
confirmó que ya no oye chasquidos en los menús ni en los pasos de Arden.
Aprobó el volumen y la duración con salto del aviso. Se activó
la orden del aviso en el primer turno de Mesen. La prueba de la ventana
en el juego usa eventos de conquista en la escena de pruebas de Godot.

## 2026-12-27: la experiencia y los niveles se ven subir (DAN-155)

**Caso:** la barra y los aumentos siguen los tiempos del original, y al autor le gusta cómo se ven.

**Pasos**

1. En Mesen 2.1.1, con la ROM japonesa, repetir la ruta de `tools/compare_battle_with_game.py` hasta la primera subida de nivel, con un script temporal. Cambia la opción de animación a *mapa* y anota en qué cuadro suena cada efecto, cambia la barra y se dibuja cada aumento.
2. Grabar el juego con `--write-movie` y una escena temporal con sucesos de ejemplo: +23 de experiencia, y después +45, que pasa de 100 y sube a nivel 6 con cuatro aumentos. Revisar las imágenes.
3. El autor ve el video.

**Esperado:** los mismos tiempos entre la barra o los aumentos y sus sonidos, y la aprobación del autor.

**Obtenido**

| En el original | Cuadros |
| --- | --- |
| De abrir la ventana al sonido, en 6 ganancias | 32 en cinco y 31 en una |
| Cada punto, desde el cuadro que sigue al sonido | 1 |
| Del final del sonido a cerrar | 50 |
| Curar con bastón: entre un sonido de los HP y el siguiente | 7 |
| De la música del nivel al primer aumento | 107 |
| Entre los tres primeros aumentos | 40 y 43 |

El juego usa 32, 1, 50, 7, 107 y 40. La ventana se ve como antes, salvo que los valores dejan lugar para el aumento y no se mueven cuando aparece. El autor aprobó la duración del original y que se apure en dos pasos.

**Límites:** solo se midió una subida de nivel. El video que vio el autor es anterior a reservar el lugar del aumento, y no muestra una curación. Los HP al curar se comprobaron cuadro a cuadro en `InputCheck`.

## 2026-12-27: la espada del emblema (DAN-147)

**Caso:** la espada se ve recta en el README y en el título, con la guarda original completa.

**Pasos**

1. Trazar una recta por la gema (260, 281) y la punta (1112, 1196) en una copia del PNG de 1254 × 1254. Comparar la guarda con la del logo anterior, desplazada 111 píxeles hacia la izquierda.
2. Ver el emblema a 200 y 310 píxeles sobre fondos claro y oscuro.
3. Con los datos extraídos y el proyecto compilado e importado, ejecutar `XDG_DATA_HOME="$dir" tools/heavy.py godot --path game --resolution 1280x720 --write-movie "$dir/title.png" --quit-after 6` con una carpeta temporal en `dir`. Revisar el emblema en el sexto cuadro.

**Esperado:** el eje cruza el pomo, la gema y la hoja. Se ven los dos extremos de la guarda, las letras y la punta sin recortes.

**Obtenido:** el eje cruza los tres elementos. Los 61.901 píxeles opacos del recorte de la guarda coinciden con los originales. A ambos tamaños y en el título de Godot se ven la guarda completa, las letras y la punta.

## 2026-12-26: el ZIP arranca sin DiaSymReader (DAN-144)

**Caso:** los dos ZIP arrancan sin .NET instalado, y el de Windows ya no trae `Microsoft.DiaSymReader.Native.amd64.dll`.

**Pasos**

1. `tools/heavy.py python3 tools/release.py`. Comparar los archivos nativos de .NET del ZIP de Windows con los del paquete de NuGet.
2. Linux: abrir el ZIP sin ventana, en un entorno donde no se ven .NET, Godot ni la carpeta del usuario.
3. Windows: lo mismo con el Wine de Proton Experimental, con un prefijo nuevo. El ICU de Wine está incompleto y detiene a .NET, así que se usó `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1`, que no hace falta en Windows.
4. Quitar de un ZIP real cada aviso nuevo y verificarlo otra vez.
5. Windows real, hecho por el usuario el 2026-12-27 con el ZIP del commit `4c37a00`: comprobar en PowerShell que no reconoce el comando `dotnet`, extraer el ZIP en una carpeta nueva y abrir `FE4.exe`.

**Esperado:** ambos cargan la pantalla para elegir las ROMs y terminan sin errores. La verificación falla sin cada aviso.

**Obtenido:** lo esperado en los pasos 1 a 4. Los archivos nativos son iguales byte a byte, salvo el que se quita. En el paso 5, el usuario informó que en su equipo con Windows no existe el comando `dotnet` y que el juego se abrió correctamente.

**Límites:** la prueba en Windows se hizo en un solo equipo. No se anotó su versión, qué pantalla apareció ni cómo cerró el juego.

## 2026-12-26: cerrar mientras suena algo (DAN-135)

**Caso:** al cerrar justo después de *Continue* y de abrir el menú del mapa, Godot no avisa de sonidos sin liberar.

**Pasos**

1. Con un script temporal y una carpeta de usuario aislada, sin ventana y con `--verbose`: empezar, guardar en el turno 1 y cerrar. Abrir, elegir *Continue*, abrir el menú del mapa y cerrar. Repetir 20 veces, con el arreglo y sin él.
2. Lo mismo 8 veces con PulseAudio y el sonido silenciado, midiendo cuánto tarda la pantalla principal en salir.
3. Un proyecto mínimo de Godot, sin código del juego: dos sonidos WAV que se detienen antes de cerrar, 12 veces cerrando enseguida y 12 esperando 100 ms.
4. `InputCheck`, tres veces con el arreglo y tres sin él. Ahora termina con sonidos recién empezados, y `tools/check.sh` falla si queda algo sin liberar.

**Esperado:** ningún aviso con el arreglo, y los mismos sonidos durante el juego.

**Obtenido:** lo esperado. Sin el arreglo avisaron los 20 cierres del paso 1 y las tres corridas de `InputCheck`. Antes de ese cambio en `InputCheck` avisaron tres corridas de seis, con 6, 11 y 12 objetos, todos de audio. El proyecto mínimo avisó 12 de 12 veces al cerrar enseguida y ninguna al esperar: el error es de Godot 4.8. Con PulseAudio no hubo avisos ni sin el arreglo, y salir pasó de unos 12 ms a unos 53. Sin dispositivo pasó de unos 11 a unos 197.

**Límites:** no se probó en Windows ni con la exportación. Que no se pierden sonidos lo dicen las pruebas de audio de `InputCheck`, no alguien que escuche.

## 2026-12-26: descripciones en la ficha y nombre de los ejércitos (DAN-110)

**Caso:** la ficha dice qué hace cada objeto y cada habilidad, y de qué ejército es una unidad ajena. El juego exportado vuelve a pedir las ROMs si tiene datos de la versión 5.

**Pasos**

1. Capturas en 1280 × 720, 1680 × 720 (21:9) y 1600 × 720 (20:9, como un teléfono), con un script temporal y una carpeta de usuario aislada: Sigurd como empieza, Sigurd con ocho objetos y seis habilidades, Gandolf, y Sigurd con objetos en japonés.
2. `InputCheck`, que corre `tools/check.sh`: marca los 76 objetos con descripción, en inglés y en japonés, y las 18 habilidades, y abre la ficha de una unidad de un ejército sin nombre. Revisa el texto, que quepa y que la ventana no cambie de tamaño.
3. Exportar para Linux con un script temporal que abre la pantalla principal. Abrirla con datos de la versión 5, extraer con ambas ROMs y abrirla otra vez.
4. Comparar cada texto con el desensamblado y con la ROM inglesa, y repetir con nueve textos cambiados a propósito.

**Esperado:** los textos se leen completos y son los de las ROMs. La exportación pide las ROMs una sola vez.

**Obtenido:** lo esperado, y el autor aprobó las capturas. Los datos que extrajo la exportación son idénticos a los de la terminal. Las comparaciones no tienen diferencias, y encontraron los nueve cambios.

**Límites:** el teléfono se probó solo con su proporción. La exportación de Windows no se probó.

## 2026-12-26: la pantalla de controles (DAN-133)

**Caso:** *Controls* dice lo que hace el juego, se abre y se cierra con mouse, teclado y control, y se lee completa.

**Pasos**

1. Capturas en 1280 × 720, 1680 × 720 (21:9) y 1600 × 720 (20:9, como un teléfono) del título, del menú del mapa y de las tres pestañas, con un script temporal y una carpeta de usuario aislada.
2. `InputCheck`, que corre `tools/check.sh`: compara las teclas, los botones del control y los del mouse que están en `project.godot` con los de la pantalla, y su orden; la abre y la cierra desde el título, el mapa y el castillo con los tres controles, y revisa que quepa en 4:3, 16:9, 20:9 y 21:9.
3. Otra captura del título en 1280 × 720 con el emblema de 310 píxeles, que antes medía 330. `InputCheck` abre desde ahí una partida de un capítulo que no existe, para ver un error de dos líneas.
4. `InputCheck`, en el castillo *Over the map*: pasar de una unidad a otra con Q, E, LB y RB, que antes no hacían nada ahí.

**Esperado:** ningún texto se corta ni se junta con el de al lado. Al cerrarla queda el menú de antes, con *Controls* marcado. El error del título no toca el aviso legal.

**Obtenido:** lo esperado, y el autor aprobó las capturas. En la primera captura tres textos chocaban con la columna siguiente. Se acortaron, y ahora la prueba falla si vuelve a pasar.

**Límites:** lo que se hace con un clic en algo, como *Skip* o una casilla vacía, no está en `project.godot`: se comprobó leyendo el código, y la mayoría también lo usa `InputCheck` al jugar con el mouse. El control se probó con eventos simulados y el teléfono, solo con su proporción.

## 2026-12-26: primer arranque de la distribución (DAN-95)

**Caso:** equipo x86-64 sin Godot ni .NET 10 instalados.

**Pasos:** descomprimir el ZIP completo de 9181f37 en una carpeta nueva. En Windows abrir `FE4.exe` con un perfil nuevo. En Linux ejecutar `./FE4.x86_64 --headless --quit-after 10` en Bubblewrap con HOME vacío y sin acceso a las instalaciones de desarrollo.

**Esperado:** en Windows aparece el selector de ROMs. En Linux el proceso termina sin errores.

**Obtenido:** el autor confirmó el selector sin instalar nada en Windows (versión no indicada). Linux salió con código 0 con la ICU del sistema. El revisor reprodujo un fallo al ocultar ICU en ese primer paquete. El arranque sin ventana no comprueba la interfaz gráfica.

**Repetición sin ICU en 7775ff1:** descomprimir el nuevo ZIP de Linux y repetir el arranque en Bubblewrap con las bibliotecas `libicu*.so.*` ocultas mediante montajes de `/dev/null` y con `--verbose`. Cargó Main y RomSetup y terminó con código 0, sin errores. El revisor confirmó el resultado sin red con LANG en C.UTF-8, es_CL y tr_TR.

## 2026-12-26: alejarse más en pantalla completa (DAN-136)

**Caso:** en 1920 × 1080 a pantalla completa se llega a 2×, igual que con la ventana maximizada, con franjas negras de 28 píxeles arriba y abajo.

**Pasos**

1. `python3 tools/check_map_view.py`, que ahora incluye la pantalla completa de 1920 × 1080 y unidades altas en la primera fila del mapa.
2. `InputCheck`, que corre `tools/check.sh`: pasar de 1920 × 1020 a 1920 × 1080 con 2×; hacer clic izquierdo y derecho en una franja, junto a una unidad de la primera fila, y también con una unidad elegida, con el menú abierto y mirando a un enemigo; llevar el cursor con las flechas a dos esquinas opuestas.
3. Con un script temporal, en Linux con X11: maximizar la ventana, alejarse al máximo, pasar a pantalla completa, ver el comienzo del prólogo, atacar con Sigurd, llevar el mouse (con eventos simulados) a los bordes y a las franjas, y volver a la ventana maximizada.

**Esperado:** el mapa queda centrado y las franjas, negras. El acercamiento se conserva al cambiar de pantalla. Un clic en una franja no elige nada. Cierra el menú o el alcance de un enemigo, pero no suelta a la unidad elegida. Eventos, paneles y combates se ven completos.

**Obtenido:** lo esperado. Las 226 capturas son idénticas, 15 de ellas con franjas. Al quitar las franjas a propósito, esas 15 fallan. La ventana maximizada midió 1920 × 1020 y siguió en 2× en ambos cambios.

**Límites:** Windows y las pantallas de otro tamaño no se probaron. Los tamaños de 21:9, 4:3, vertical y 3840 × 2160 están solo en las pruebas de `MapFrame`.

## 2026-12-26 · Extracción v5 en Windows 10 y 11 (DAN-94)

**Caso y pasos.** El autor probó `FE4-DAN-94-v5-Windows-x64.zip` en Windows 10 y Windows 11. Eligió las ROMs, extrajo los datos, comprobó el sonido, cambió el volumen y la pantalla completa, guardó una partida y usó *Continue*.

**Esperado y obtenido.** El autor confirmó que todos esos pasos funcionaron en ambos sistemas y que pudo retomar la partida.

## 2026-12-26 · Extracción v5, audio y vuelta al título en Linux (DAN-94)

**Caso y pasos.** En copias de la exportación con un script temporal, abrir con una carpeta de usuario nueva, con datos v4 y con una referencia v5 a una carpeta vacía. Elegir las ROMs con ventana, extraer, empezar una partida y guardar en el espacio 1. Cerrar y abrir sin ventana para continuar.

**Esperado y obtenido.** En los tres casos se solicitó la extracción, se generaron archivos idénticos a los de terminal (74 WAV) y se retomó el turno 1 sin volver al selector. Durante el juego con ventana se midieron picos entre −12 y −11 dB en Music y entre −13 y −10 dB en Effects. Se comprobó la señal en Godot, sin escucha humana. Al salir inmediatamente tras continuar sin ventana hubo avisos intermitentes de objetos de audio sin liberar (DAN-135).

**Vuelta al título.** En una copia temporal se retiró `maps/prologue/tiles.png` con la batalla abierta. Al elegir *Return to title* se mostró el selector con el aviso para volver a extraer, como se esperaba.

**Recuperación y compatibilidad.** Tras el fallo al volver al título se extrajo de nuevo sin reiniciar, se abrió otra partida y se midió señal de música y efectos en el mapa. En otra prueba se actualizó una instalación v4 con una partida del turno 1 y ajustes previos. *Continue* retomó ese turno y los hashes de la partida y de los ajustes no cambiaron.

## 2026-12-26 · Extracción v4 y título en Linux (DAN-94)

**Caso y pasos.** Con la exportación de Linux, un script temporal y carpetas de usuario aisladas, probar una primera apertura, una instalación v3 y una referencia v4 a una carpeta sin mapa. En cada una elegir las ROMs en el selector con ventana, extraer, abrir *New game*, saltar el evento y guardar en el espacio 1. Cerrar y volver a abrir sin ventana para elegir *Continue*.

**Esperado y obtenido.** En los tres casos se llegó al título, se guardó y se retomó el turno 1 sin pedir las ROMs otra vez. La instalación coincidió archivo por archivo con la extracción de terminal, incluidos los 69 WAV. En otra recuperación con una partida y ajustes previos se retomó el turno 1 y los hashes de `saves/slot-1.json` y `settings.cfg` no cambiaron. Ambos están junto a `data/` en `godot/app_userdata/FE4`.

**DAN-124.** Se repitieron sin ventana el arranque del proyecto sin `extracted/` y el de la exportación con una referencia a una carpeta vacía. El editor informó de la falta de `map.json` y la exportación ofreció extraer otra vez. Ya no aparecieron los avisos de recursos sin liberar.

**Fallo al continuar.** En una copia sin `map-sprites/cursor.png`, el título abrió y *Continue* indicó qué archivo faltaba. Tras cerrar, renombrar `data` a `data-respaldo` y extraer de nuevo desde el selector, *Continue* retomó el turno 1. Los hashes de la partida y los ajustes se conservaron.

## 2026-12-26 · Primera ejecución en Linux (DAN-94, versiones 1 a 3)

**Caso y pasos.** En una copia de la exportación con carpeta de usuario vacía, un script temporal de Godot rellenó los campos y activó el botón de extracción. Primero usó Project Naga como japonesa, después el ZIP japonés y Project Naga en sus campos. Se volvió a abrir la exportación original con esa carpeta.

**Esperado y obtenido.** Indicó que esperaba la japonesa 1.0, permitió reintentar y abrió el mapa de 64 × 32 con 37 unidades en ambos arranques. Se repitió con ventana de 1280 × 720. El script activó Browse en ambos campos, indicó el nombre en los diálogos y confirmó con Open. Se inspeccionaron el panel, el filtro con ambos archivos visibles, el error completo con los hashes y el progreso al 20 %. Windows se exportó con la DLL x64, sin ejecutar.

**Recuperación en Linux.** En copias temporales sin ventana se abrió el proyecto sin `extracted/` y la exportación con `current-v1` apuntando a una carpeta vacía. Como se esperaba, el editor registró un error con la ruta de `map.json` y la exportación mostró en el panel que se debían elegir las ROMs otra vez. Al salir, ambos casos avisaron de un Canvas, un CanvasItem y cinco instancias de ObjectDB sin liberar (DAN-124).

**Cambio de formato.** Tras integrar los estandartes de DAN-83 en la rama, la exportación Linux se abrió con una copia de los datos de la versión 1. Volvió a pedir las ROMs, instaló la versión 2 y abrió el prólogo también al reiniciar. La comparación recursiva con la extracción por terminal no encontró diferencias. La misma prueba con la versión 2 y los cambios de DAN-123 generó la versión 3 con 40 conversaciones, también idéntica a la salida de terminal.

## 2026-12-26: música del pueblo y sonido de las letras (DAN-131)

**Caso:** la música baja dentro del castillo, el pueblo tiene su canción y el mapa recupera la de la fase. Las letras de las conversaciones suenan.

**Pasos**

1. `InputCheck`, que corre `tools/check.sh`: con el castillo a pantalla completa y sobre el mapa, entrar al pueblo, volver, salir, elegir *Sortie* y *Guard* y arrepentirse. Visitar otro pueblo sin que quede movimiento. Curar dentro del castillo. Terminar el turno desde el castillo después de visitar el pueblo, y seguir la música hasta la fase enemiga. Ver una conversación.
2. `python3 tools/compare_audio_with_disassembly.py <desensamblado> --mesen` y `python3 tools/compare_chapters_with_disassembly.py <desensamblado>`.
3. El autor abre el juego en Linux y lo escucha: `XDG_DATA_HOME=/tmp/fe4-prueba tools/heavy.py godot --path game`.

**Esperado:** en cada paso suena la canción que toca, con su volumen. Los archivos son iguales a los que arma el desensamblado, y los registros de sonido, a los de Mesen.

**Obtenido:** los pasos 1 y 2, lo esperado: coinciden los 74 archivos, las 16 canciones y los 934 valores del capítulo. La primera comparación falló porque los períodos de las dos canciones estaban intercambiados.

El autor aprobó cómo suena.

**Límites:** Windows no se probó. La canción de Verdane no se oye en el prólogo, porque Evans no tiene pueblo.

## 2026-12-26: ajustes generales y cierre del prólogo (DAN-116)

**Caso:** el volumen y la pantalla completa se cambian desde el título y desde el mapa y se conservan. Al ganar, el juego dice que llega hasta ahí y dónde enviar opiniones, y se puede empezar otra partida.

**Pasos**

1. `InputCheck`, que corre `tools/check.sh`, con mouse, teclado y control: cambiar cada ajuste en el título y en el mapa, volver a leer el archivo y aplicarlo. Abrir el juego con nueve archivos de ajustes dañados. Achicar la vista con las opciones abiertas sobre el mapa. Ganar el prólogo jugando, abrir la página de opiniones (con un navegador simulado), mirar el mapa, volver al título y empezar de nuevo.
2. Con un script temporal y otra carpeta del usuario, en Linux con X11: pasar una ventana de 1280 × 720 a pantalla completa y de vuelta, y cerrar y abrir el juego en pantalla completa.
3. Con el mismo script, capturar el título, las opciones y el cierre a 1280 × 720, 1680 × 720 y 1024 × 768.
4. Con otro script y una ventana de 1024 × 768, cambiar *Display* desde el mapa, ida y vuelta. Luego poner pantalla completa por código, sin tocar los ajustes, y cambiar *Music*.

**Esperado:** cada cambio se aplica al momento y sigue ahí al abrir de nuevo. Un archivo dañado deja los valores de siempre. Nada se corta.

**Obtenido:** lo esperado. La pantalla completa ocupó 1920 × 1080 y siguió así al volver a abrir. El menú quedó siempre dentro de la pantalla, y cambiar *Music* no tocó la ventana. La primera revisión encontró que un ajuste de pantalla dañado contaba como activado y que el menú podía quedar fuera de la vista; las pruebas nuevas fallan sin esos arreglos.

El autor aprobó las capturas y el texto del cierre.

**Límites:** Windows no se probó. Si la ventana estaba maximizada, al salir de la pantalla completa queda en 1280 × 720. El enlace no funciona hasta que el repositorio cambie de nombre (DAN-126) y sea público (DAN-127).

## 2026-12-26: música y efectos (DAN-115)

**Caso:** la música sigue a las fases y a los eventos, y cada acción suena según el [spec](specs/2026-12-26-reproduccion.md). Nada queda sonando ni con la música baja.

**Pasos**

1. `InputCheck`, que corre `tools/check.sh`: jugar el prólogo hasta ganar y hasta perder; ver y saltar todos los eventos; guardar, cargar, borrar y volver al título con mouse, teclado y control. En cada paso se revisa qué suena y si paró.
2. `python3 tools/compare_audio_with_disassembly.py <desensamblado> --mesen`, con el tema nuevo de Midir y Gerrard.
3. El autor abre el juego en Linux y lo escucha: `XDG_DATA_HOME=/tmp/fe4-prueba tools/heavy.py godot --path game`.

**Esperado:** después de cada evento queda la misma música al verlo que al saltarlo. Los archivos son iguales a los que arma el desensamblado, y los registros de sonido, a los de Mesen.

**Obtenido:** lo esperado. Los 71 archivos y las 14 canciones coinciden. La primera comparación del tema de Midir y Gerrard falló en el eco: esa canción conserva el de la anterior, y la captura la pedía después de la derrota. Ahora la pide después de la música del jugador.

El autor aprobó cómo suena, y decidió dejar el sonido de las letras de las conversaciones para DAN-131.

**Límites:** Windows no se probó. Qué suena en cada momento sale del desensamblado, no de una grabación del original. Lo que falta está en el spec.

## 2026-12-26: volver al título sin sus archivos (DAN-130)

**Caso:** si faltan los datos del título al volver de una batalla, el juego lo dice y no queda un título a medio abrir.

**Pasos**

1. `InputCheck`, que corre `tools/check.sh`: empezar una batalla con una copia de los datos, borrar `maps/prologue/tiles.png` de la copia, elegir *Return to title* y pulsar Enter, con teclado.
2. Con un cambio temporal y otra carpeta del usuario, capturar el aviso a 1280 × 720, 1680 × 720 y 1024 × 768.
3. Abrir el juego sin la carpeta `extracted/`, sin ventana.
4. Sin ventana, abrir el juego con `extracted/maps/prologue/tiles.png` sin permiso de lectura (`chmod 000`), y devolverle el permiso.

**Esperado:** en todos los casos se ve el mismo aviso, con el archivo que falta o que no se puede leer y cómo seguir. Enter no hace nada.

**Obtenido:** lo esperado. Sin el arreglo, la prueba del paso 1 falla con el error del ticket.

**Límites:** Windows no se probó.

## 2026-12-26: borrar una partida guardada (DAN-128)

**Caso:** desde el título se borra una partida, también una dañada, sin perder otra por error.

**Pasos**

1. Con un script temporal y otra carpeta del usuario, capturar a 1280 × 720, 1680 × 720 y 1024 × 768 el título, la lista y la pregunta; a 1024 × 768, también la lista después de borrar y el título sin partidas. Hay una partida en el espacio 2 y una dañada en el 3.
2. `InputCheck`, que corre `tools/check.sh`: cancelar, borrar una partida dañada y una sana con mouse, teclado y control. Con teclado, borrar una que otro cambió o borró mientras se preguntaba, y algo que no se puede abrir. Al borrar y al reemplazar, pulsar una dirección junto con lo que abre la pregunta.

**Esperado:** nada se corta ni se tapa. La pregunta parte en *Cancel*. Solo se borra el espacio elegido, y solo si tiene lo mismo que se mostró.

**Obtenido:** lo esperado.

**Límites:** Windows no se probó. Cómo borra el original sale del desensamblado, no del emulador.

## 2026-12-26: título, guardar y cargar (DAN-114)

**Caso:** el juego empieza en el título, y una partida guardada en el mapa se retoma igual desde ahí.

**Pasos**

1. Con un script temporal, capturar a 1280 × 720 el título, guardar, reemplazar, cargar con un archivo dañado y volver al título. Repetir a 1680 × 720 y 1024 × 768.
2. Mostrar las capturas al autor, con dos versiones del título.
3. `InputCheck`, que corre `tools/check.sh`: guardar, reemplazar, cargar y volver con mouse, teclado y control. Cargar partidas dañadas, de otra versión, de otro capítulo, con un personaje que no existe y sin unidades del jugador.
4. Abrir el proyecto con el nombre nuevo e imprimir la carpeta del usuario.

**Esperado:** nada se corta ni se tapa. La partida cargada es la guardada. Una que no se puede usar dice por qué y no impide usar las demás. La carpeta del usuario no cambia.

**Obtenido**

- El autor aprobó las pantallas y eligió el título con el emblema que dice "Rebirth".
- La partida cargada es igual a la guardada con los tres controles.
- La carpeta sigue siendo `~/.local/share/godot/app_userdata/FE4`, con el `settings.cfg` que ya existía.

**Límites:** el título elegido se capturó solo a 1280 × 720; las otras resoluciones son de la primera versión. La carpeta de Windows no se probó. Cómo guarda el original sale del desensamblado, no del emulador.

## 2026-12-26: Quan y Ethlyn conversan al encontrarse en el castillo (DAN-123)

**Caso:** cuando uno de los dos entra al castillo propio y el otro está adentro, conversan una vez frente a la fuente, y el agua se mueve como en el original.

**Pasos**

1. `python3 tools/compare_backdrops_with_game.py`: poner cada fondo detrás de la primera conversación en Mesen y comparar 30 pantallas seguidas de cada uno, ahora también con el agua.
2. En el juego, a 1280 × 720 y con un script temporal: pasar al turno 3, entrar con Ethlyn y después con Quan. Revisar 6 capturas de la conversación.
3. `InputCheck`, que corre `tools/check.sh`: repetirlo con mouse, teclado y control, una vez viendo la conversación y otra saltándola. Comparar el mapa y la partida del turno siguiente.

**Esperado:** Quan a la izquierda y Ethlyn a la derecha desde el comienzo, cada uno con su línea. Con solo Ethlyn adentro no pasa nada. Saltar deja lo mismo que ver.

**Obtenido**

- Los seis fondos son iguales al original en 2.903.040 píxeles. El agua mueve 96 píxeles, con sus tres imágenes y el ritmo extraído.
- La conversación se ve completa, con los dos retratos y el agua en movimiento.
- Verla y saltarla dejan la misma partida con los tres controles.

**Límites:** cuándo ocurre y qué cambia sale del desensamblado. No se miró en el emulador: esa comparación es de DAN-66. El orden inverso, con Quan esperando, está en las pruebas automáticas y no en las capturas.

## 2026-12-26: cada castillo tiene el estandarte de su dueño (DAN-83)

**Caso:** en el primer turno los estandartes son los del original, y el de un castillo cambia cuando alguien lo toma.

**Pasos**

1. `python3 tools/compare_map_with_game.py`: comparar en Mesen todo el mapa del primer turno con el que arman los archivos extraídos, que ahora incluyen los estandartes.
2. `python3 tools/check_map_view.py`: comparar el mapa que dibuja el juego con el que arman los archivos.
3. `InputCheck`, que corre `tools/check.sh`: mirar qué casilla dibuja el juego en los tres castillos al empezar y después de tomar Evans, con mouse, teclado y control.

**Esperado:** Chalphy tiene el del jugador, Yngvi el aliado y Evans el enemigo. Al tomar Evans, pasa al del jugador.

**Obtenido**

- 495 pantallas del original, sin diferencias.
- 169 capturas del juego, sin diferencias.
- Evans cambia al del jugador cuando ya se fue el ejército que lo tenía, y los otros dos quedan igual.

**Límites:** el cambio al tomar un castillo sale del desensamblado; no se miró en el emulador. El estandarte neutral tampoco: ningún castillo del prólogo empieza así.

## 2026-12-25: las conversaciones y los eventos se ven (DAN-74)

**Caso:** los eventos del prólogo se ven completos, en los dos idiomas, y saltarlos deja lo mismo que verlos.

**Pasos**

1. Abrir el juego en una ventana de 1280 × 720 y dejar correr la apertura y los dos primeros turnos, con un script temporal que acepta, salta algunas conversaciones y captura la pantalla. Revisar las 110 capturas.
2. Repetirlo en 1600 × 720, sin los textos en inglés. Revisar 6 de las 75 capturas.
3. Comparar a la vista la apertura con capturas del original en Mesen, una cada 50 cuadros.
4. `python3 tools/compare_backdrops_with_game.py`: poner cada fondo detrás de la primera conversación en Mesen y comparar 30 pantallas seguidas de cada uno.
5. `InputCheck`, que corre `tools/check.sh`: ver los eventos y después saltarlos, con el mismo comienzo. Después de cada uno, comparar lo que se guardaría de la partida, con el azar y la memoria de la IA, y las unidades dibujadas, las casillas, el cursor y la cámara. Los que piden jugar mucho se provocan a mano: se calcula su resultado, se pone en la partida y se muestra.

**Esperado:** ningún texto cortado, retratos frente a frente y con la boca en movimiento, y el mismo resultado por los dos caminos.

**Obtenido**

- La apertura tiene los mismos pasos que el original: la llegada a Yngvi, la primera conversación, el recorrido hasta Chalphy y la segunda. Después de eso no se comparó.
- Las conversaciones se leen en los dos idiomas y ninguna línea sale de su cuadro. `InputCheck` revisa las 34, letra por letra y con prisa.
- 23 momentos quedan iguales al ver y al saltar, con 32 conversaciones: la apertura, dos turnos y 20 eventos provocados. Ocho de esos 20 solo muestran texto y no cambian la partida. El último es la victoria: como ya no se puede guardar, de la partida solo se compara que está ganada.
- Los fondos 1 a 5 son iguales al original en 2.419.200 píxeles. En la fuente cambian 96 píxeles, que son agua en movimiento y no se extraen. El prólogo no la muestra.

**Límites**

- La duración de cada paso sale del desensamblado. No se midió cuadro a cuadro contra el emulador.
- Los eventos provocados no gastan azar ni mueven a la IA. Eso solo puede cambiar en la apertura y en los dos turnos.
- Mouse, teclado y control se probaron con eventos simulados. Ninguna persona lo ha jugado todavía.

## 2026-12-25: Guardar cuando el original lo permite y sin perder la partida anterior (DAN-76)

**Caso:** se puede guardar en los mismos momentos que en el original, cargar conserva los números al azar, y un cierre a mitad del guardado no daña la partida.

**Pasos**

1. En Mesen 2.1.1, con la ROM japonesa, abrir el menú del mapa en el turno 1. Mover a Sigurd, elegir *Esperar* y abrirlo de nuevo.
2. En otra partida, cambiar en la memoria la posición y uno de los números al azar, para que no sean los del encendido. Guardar en el primer espacio, reiniciar la consola y cargar. Anotar los 55 números y su posición antes de guardar, después de reiniciar y después de cargar.
3. Correr un programa temporal que guarda una partida grande sin parar con `SaveFile.Write`, y matarlo con SIGKILL en un momento al azar. Leer el archivo con `SaveFile.Read`. Repetir 150 veces.
4. Correr `PrologueSaveTests`: el prólogo con un jugador que ataca y con uno que no hace nada, de corrido y cargando en cada turno.

**Esperado:** la opción de guardar desaparece cuando Sigurd termina su acción. Los números vuelven a ser los guardados. El archivo siempre se lee, y tiene la última partida guardada o la que se estaba guardando. Las dos partidas del prólogo son iguales.

**Obtenido**

| Caso | Resultado |
| --- | --- |
| Menú en el turno 1, sin mover a nadie | Ofrece guardar |
| Menú después de que Sigurd espera | No ofrece guardar |
| Números al azar | Al reiniciar son los del encendido; al cargar, los guardados, en la misma posición |
| Menú después de cargar | Ofrece guardar |
| 150 cierres forzados | 150 partidas legibles. En 126 quedó un archivo a medias aparte |
| Jugador que ataca | 40 turnos y 76 ataques entre todos los ejércitos, sin diferencias |
| Jugador que no hace nada | 20 turnos y 99 ataques, hasta perder, sin diferencias |

**Límites**

- Que la opción vuelva en el turno siguiente, el autoguardado, y las bajas y el tiempo, que se escriben aparte, salen del desensamblado. No se vieron en Mesen.
- Matar el programa no es lo mismo que un corte de luz. Ese caso depende de que el disco cumpla cuando se le pide escribir.
- Se probó en Linux. En Windows y en Android no.
- En estos 40 turnos, olvidar la memoria de la IA no cambia nada. Que puede cambiar una decisión lo prueban los casos de `ArmyAiTests`.

## 2026-12-25 · Música del mapa del prólogo (DAN-64)

**Caso**. Comprobar de oído el tema y la continuidad al repetir.

**Pasos**

1. Ejecutar el extractor con la ROM japonesa 1.0.
2. Reproducir `extracted/audio/prologue.wav` desde el principio.
3. Escuchar los cinco segundos que terminan en el último cuadro del
   bucle, seguidos de los cinco segundos desde el inicio indicado en
   `smpl`. Así se prueba la unión aunque el reproductor ignore ese bloque.

**Esperado**. Se reconoce el tema y la unión no produce un corte.

**Obtenido**. El autor reconoció el tema y aprobó la continuidad de la
primera conversión. La revisión detectó que esa versión omitía el eco.
La conversión corregida activa el eco y la unión cambia en 98 y 120
unidades de PCM de 16 bits en los canales izquierdo y derecho.
El autor volvió a escuchar la versión con eco y confirmó que reconoce el
tema y que la repetición se oye sin cortes.

## 2026-12-25: Tab recorre las unidades como el botón R del original (DAN-112)

**Caso:** Tab lleva el cursor a las mismas unidades que el botón R del original, en el mismo orden, y funciona en una ventana real.

**Pasos**

1. En Mesen 2.1.1, con la ROM japonesa, apretar R varias veces y anotar la casilla del cursor: en el turno 1, en el turno 3 y en el turno 4. En la memoria se marca a Noish como que ya actuó, a Alec como dormido y, al final, a todos como que ya actuaron. En el turno 3 se acercan Ethlyn y Quan a Chalphy, también en la memoria, y entran con los menús. En el turno 4 se usan sus órdenes *Staff* y *Guard*, con Arden fuera de su puesto y Quan herido, también desde la memoria.
2. Repetir los recorridos de los turnos 3 y 4, y el que sigue a entrar al castillo, con las reglas del remake y los datos de la ROM (`CursorGoesThroughTheUnitsInTheOriginalsOrder`).
3. Correr `InputCheck`. `CheckJumps` recorre las unidades con Tab, con Q y E, y con LB y RB.
4. Abrir el juego en Linux (X11) a 1280×720. Enviar a su ventana Tab cuatro veces, Shift+Tab, E, Q y M, y mirar una captura después de cada tecla.

**Esperado:** el mismo recorrido que en el original. Cada captura muestra el cursor y el panel de la unidad que corresponde.

**Obtenido:** ninguna diferencia.

| Caso | Recorrido en el original |
| --- | --- |
| Turno 1 | Sigurd, Noish, Alec, Arden y de nuevo Sigurd |
| Noish ya actuó, o Alec duerme | Los salta |
| Turno 3 | Los cuatro, Azel, Lex, Quan, Finn, Ethlyn y de nuevo Sigurd |
| Turno 4, con Quan y Ethlyn listos dentro de Chalphy | Los cuatro, Azel, Lex, Finn, la puerta de Chalphy y de nuevo Sigurd |
| Turno 3, justo después de que entran Ethlyn y Quan | Con el cursor en la puerta sigue desde Quan: Finn, los cuatro, Azel, Lex y de nuevo Finn. No se detiene en Chalphy |
| Turno 4, después de que Ethlyn cura a Quan dentro de Chalphy | Sigue desde la última unidad elegida en el mapa, no desde Ethlyn |
| Turno 4, después de que Quan guarda Chalphy desde adentro | Sigue desde Quan: Finn, Sigurd, Noish |
| Nadie puede actuar | El cursor no se mueve |

En la ventana: Sigurd, Noish, Alec, Arden, Alec con Shift+Tab, Arden con E, Alec con Q, y el menú del mapa con M.

**Límites**

- El original no tiene un botón para ir a la unidad anterior, ni sigue desde la unidad bajo el cursor. Esas dos partes solo tienen pruebas automáticas.
- Que también se detenga en el castillo con alguien en la puerta sale del desensamblado. No se comparó en Mesen.
- La ventana se probó antes de corregir desde dónde sigue el recorrido después de entrar al castillo. Ese caso, y el de guardar desde adentro, están en `InputCheck`. El de curar adentro no tiene prueba automática.
- Las teclas de la ventana fueron eventos enviados por un script, no un teclado físico. No se probó con un control real.

## 2026-12-25: Ethlyn cura lo mismo que en el juego (DAN-113)

**Caso:** curar con el bastón Heal en el mapa y dentro del castillo tiene el mismo resultado que en el original, y se puede hacer con mouse, teclado y control.

**Pasos**

1. En Mesen 2.1.1, con la ROM japonesa, llegar al turno 3 sin mover a nadie. Todo se elige en los menús, con los botones. En la memoria se cambian la posición de las unidades, para alejar a los enemigos, y el HP de Quan, que queda en 5 de 80 para que el máximo no limite la cura; y, según el caso, los usos del bastón, la experiencia de Ethlyn o su estado.
2. Curar a Quan en el mapa: con 50 usos, con 1 uso y con 90 de experiencia. Abrir el menú con Ethlyn en silencio.
3. Entrar con los dos a Chalphy y curarlo desde el patio en el turno 4, con 50 usos y con 1.
4. Repetir todos los casos con las reglas del remake y los datos de la ROM (`EthlynHealsQuan`, `EthlynGainsALevelByHealing` y `SilencedEthlynCannotHeal`).
5. Correr `InputCheck`. `CheckHealing` cura de la forma clásica, con un clic directo y en las dos vistas del castillo, con los tres controles. `CheckClicksOnTargets` elige con clics entre dos heridos, y entre dos unidades al dar oro.
6. En el juego, con la Ethlyn del turno 3, abrir los menús, curar en el mapa y dentro del castillo en ventanas de 1280×720, 1680×720 y 1600×720, y mirar capturas de cada paso.

**Esperado:** los mismos HP, usos, experiencia y movimiento, y todo se lee.

**Obtenido:** ninguna diferencia.

| Caso | En el original |
| --- | --- |
| Mapa, 50 usos | HP de 5 a 23, 49 usos, 15 de experiencia. Ethlyn se mueve de nuevo. El generador de azar no avanza |
| Mapa, último uso | HP de 5 a 41: cura el doble. 0 usos, 15 de experiencia |
| Mapa, con 90 de experiencia | Sube a nivel 2 y quedan 5. El azar avanza 8 números, los de la subida |
| En silencio | El menú no ofrece el bastón |
| Castillo, 50 usos y último uso | Lo mismo que en el mapa. La acción termina, Ethlyn sigue adentro y no se mueve de nuevo |

En el segundo movimiento el original guarda 61 décimas y las reglas 60, la misma diferencia sin efecto que se vio en DAN-103.

La primera corrida de `InputCheck` mostró que la lista podía tapar al herido y que el clic en él no llegaba. Se corrigió: la ventana ahora también puede ir arriba o abajo.

**Límites**

- No se compararon en Mesen `Paragon`, curar a un aliado de otro ejército, el orden de los heridos ni que un neutral no se pueda elegir. Salen del desensamblado y tienen pruebas automáticas.
- De la subida de nivel se compararon el nivel, la experiencia, el HP, la magia y el azar gastado. Las demás estadísticas no se anotaron.
- El aspecto se revisó en un PC, no en un teléfono ni con un control real.

## 2026-12-25 — Fuente japonesa sin respaldo del sistema (DAN-82)

**Caso.** El panel de una unidad muestra el nombre y la clase con la ROM japonesa en Linux, aunque el sistema no aporte letras japonesas. Al añadir la ROM inglesa se conserva la presentación anterior.

**Pasos**

1. Ejecutar Godot con `FONTCONFIG_FILE` apuntando a una configuración temporal de Fontconfig que solo incluya el directorio de DejaVu. Comprobar con el mismo entorno que `fc-list :lang=ja` no devuelve fuentes.
2. Extraer con la ROM japonesa sola. Compilar e importar según el README. Abrir el juego en 1280 × 720 y 1680 × 720 y situar el cursor en (60, 13) y (5, 13). Usé un script local para moverlo y capturar los dos paneles. Revisar las capturas a ambos lados de la pantalla.
3. Repetir con ambas ROMs y comparar el panel en inglés con el de `468f40e` en el mismo entorno.
4. Exportar para Linux y Windows según el README. Buscar en cada PCK el contenido de la fuente importada y de `Fonts/OFL.txt`.

**Esperado.** Nombres y clases completos, sin cuadros ni recortes. Mismo tamaño y posición del texto en inglés. Ambos paquetes incluyen la fuente y su licencia.

**Obtenido.** Antes del cambio aparecían cuadros en japonés. Ahora se leen シグルド y ロードナイト a la izquierda, y ゲラルド y アクスファイター a la derecha en ambas resoluciones. En inglés los cuatro paneles conservaron los 260 × 116 px y la misma máscara de texto (los tres canales RGB por encima de 100). Los dos PCK contienen la fuente importada y la licencia completas. También comprobé con `cmp` la copia legible en `data_Fe4.Game_*/Fonts/OFL.txt` de cada exportación. La revisión visual se hizo en Linux.

**Menús y símbolos.** Con la misma configuración de fuentes y ambas ROMs, revisé capturas locales del juego a 1280 × 720 durante `CheckClassicAttack`, `CheckOptions` y `CheckTown`. Al elegir la lanza se ven `26 ▲` y `27 ▼`, en el pronóstico detallado se ve `35 → 25` y al confirmar la venta se ve `7 → 387`. Las flechas usan el respaldo también en inglés. Se leen completas y sin superposiciones. La comparación de píxeles con la versión anterior solo cubre el panel de la unidad.

En una lista de dos opciones alterné entre una sin aviso y otra con el nombre de Sigurd en japonés. Antes, el menú crecía de 318 × 118 a 342 × 119 px. Con la corrección mantuvo 342 × 119 px en las dos opciones. También comprobé que el salto de línea del aviso de turno en inglés ya no activa el respaldo.

**Compra con nombre japonés.** En `CheckTownKeys`, con ambas ROMs y sin el nombre inglés de Noish, alterné entre dos espadas de 60 y 120 de oro con 60 disponibles. El aviso de falta de oro debe aparecer y desaparecer sin mover la ventana. Antes cambiaba de 898 × 575 a 898 × 577 px. Tras el arreglo, en las dos capturas a 1280 × 720 la ventana conserva la posición y mide 898 × 577 px. El nombre japonés se lee completo en el título y el aviso.

## 2026-12-25: la ficha de una unidad dice lo mismo que el original (DAN-109)

**Caso:** la ficha se abre desde el mapa y el castillo, y sus datos son los del juego.

**Pasos**

1. En Mesen 2.1.1, con la ROM japonesa y sin cambiar la memoria, abrir en el primer turno del prólogo las fichas de Sigurd, Noish, Gandolf y Midir, y bajar a la segunda mitad.
2. Comparar cada dato con la ficha del remake. `CheckSheet` y `CheckSheetKeys` de `InputCheck` los dejan escritos.
3. Correr `godot --headless --fixed-fps 60 --path game res://Tests/InputCheck.tscn`. Abre, recorre y cierra la ficha con mouse, teclado y control simulados, desde el mapa y las dos vistas del castillo.
4. Abrir la ficha en ventanas de 1280×720, 1600×720 y 1680×720, también con 8 objetos, 7 habilidades, los 10 rangos y silencio. Mirar las capturas.

**Esperado:** los mismos números, y todo cabe y se lee.

**Obtenido:** ninguna diferencia en lo que ambas muestran.

| Unidad | Ataque, golpe, alcance, evasión | Oro | Mando |
| --- | --- | --- | --- |
| Sigurd | 24, 102, 1, 25 | 5000 | 2 estrellas |
| Noish | 21, 94, 1, 14 | 2000 | Lo comanda Sigurd |
| Gandolf, enemigo | 27, 82, 1–2, −4 | 3000 | 2 estrellas |
| Midir, aliado | 19, 84, 2, 5 | 2000 | Nadie |

También coinciden las estadísticas, los objetos, los rangos y la cantidad de habilidades. Gandolf tiene 11 de habilidad y 5 más por su anillo, que está marcado como lo que suelta. De Gandolf y Midir el original tampoco muestra experiencia ni usos.

**Límites**

- La página de la sangre sagrada, el modo de detalles, el silencio y los otros estados no se abrieron en Mesen: salen del desensamblado. La ficha desde el castillo tampoco se comparó.
- La ventana se abrió en un PC. No se probó en un teléfono, con pantalla táctil ni con un control real.

## 2026-12-25: la ciudad y dar oro se usan desde los menús (DAN-108)

**Caso:** desde los menús se repara, compra, vende, guarda y retira, se visita Yngvi y se da oro.

**Pasos**

1. Correr `godot --headless --fixed-fps 60 --path game res://Tests/InputCheck.tscn`. Con mouse, teclado y control simulados:
   - `CheckTown`: Noish entra a la ciudad de Chalphy con 107 de oro y una Iron Sword de 33 usos. Repara, vende, guarda y retira; Alec compra lo vendido. Una reparación se cancela con *No* y otra con volver.
   - `CheckVisit`: Noish visita Yngvi, sale, entra de nuevo y se mueve.
   - `CheckGifts`: Noish da su oro a Alec en el mapa y dentro del castillo, en las dos vistas.
   - `CheckManyGifts`: Noish, con la habilidad `Steal`, elige entre 23 unidades. La lista se desplaza.
2. Abrir la ciudad en ventanas de 1280×720, 1600×720 y 1680×720, con 14 objetos en venta y con la pregunta abierta. Mirar las capturas.

**Esperado:** los precios de DAN-103, todo cabe y se lee, y lo que no se puede hacer dice por qué.

**Obtenido:** lo esperado. Con 107 de oro recupera 5 usos y quedan 7, como en el original. En la primera captura la pregunta agrandaba la ventana y la lista de *Give* quedaba detrás de las unidades; se corrigieron.

**Límites**

- La ventana se abrió en un PC. No se probó en un teléfono, con pantalla táctil ni con un control real.
- La prueba pone a las unidades y su oro donde hacen falta. En el prólogo, Yngvi se marca como del jugador.
- No se repitió nada en Mesen: los precios y el movimiento al salir de Yngvi se compararon en DAN-103. El orden de los menús sale del desensamblado.

## 2026-12-25: el prólogo se puede ganar en el juego (DAN-107)

**Caso:** con los menús del castillo y de la unidad se juega el prólogo completo, hasta tomar Evans.

**Pasos**

1. Correr `godot --headless --fixed-fps 60 --path game res://Tests/InputCheck.tscn`. `CheckVictory` juega solo con teclas simuladas: visita aldeas, ataca, vuelve a Chalphy a curarse, sale y toma Evans. No cambia el estado de la batalla.
2. La misma prueba repite cada acción del castillo con mouse, teclado y control, en las dos vistas.
3. Abrir el castillo con cuatro unidades adentro en ventanas de 1280×720 y 1600×720, y en una de 1680×720 con todas ya usadas. Repetir a 1280×720 con *Castle: Over the map*, en los dos casos.

**Esperado:** aparece *Chapter complete*. En el castillo todo cabe y se lee, y lo que no se puede hacer dice por qué.

**Obtenido:** lo esperado. El prólogo se ganó en el turno 60, con 2 aldeas visitadas y 14 entradas a Chalphy para curarse. En el camino los enemigos recuperaron Yngvi después de que Sigurd lo tomó; el castillo quedó destruido y la partida siguió.

**Límites**

- La ventana se abrió en un PC. No se probó en un teléfono ni con un control real.
- La visita a la aldea y la toma de Evans con cada dispositivo parten con las unidades ya cerca. Lo mismo el ataque desde la puerta de la sede.
- Nada de esto se comparó con el original en Mesen. DAN-102 comparó tomar, visitar y entrar. Defender, salir y atacar desde la puerta sin segundo movimiento salen solo del desensamblado.

## 2026-12-25: los servicios de la ciudad cuestan lo mismo que en el juego (DAN-103)

**Caso:** comprar, vender, reparar, guardar objetos, visitar un castillo y dar oro tienen el mismo resultado que en el original.

**Pasos**

1. En Mesen 2.1.1, con la ROM japonesa, entrar con Alec a Chalphy y terminar el turno. En la memoria solo se cambian los usos del arma, el oro y dónde están las unidades; todo se elige en los menús, con los botones.
2. Con una Iron Sword de costo 1000 y 50 usos, reparar, vender y volver a comprar. Repetir con el arma usada, rota y nueva, y con poco oro.
3. Guardarla en el depósito y retirarla. Cambiarla por Tyrfing e intentar venderla.
4. Tomar Yngvi con Sigurd y visitarlo con la unidad que defendía Chalphy, puesta a dos casillas de la puerta.
5. En el turno 3, dar el oro de Ethlyn a Quan, que tiene 48 000: una vez en el mapa y otra dentro de Chalphy.
6. Comparar con lo que dan las reglas.

**Esperado:** los mismos precios, usos, oro y movimiento.

**Obtenido:** ninguna diferencia.

| Qué | En el original |
| --- | --- |
| Reparar con 33 usos | 340 de oro. Con 107 recupera 5 usos y quedan 7 de oro. Con 19 no se puede |
| Reparar rota | 1000 de oro, y vuelve a tener 50 usos |
| Vender y comprar con 33 usos | 330 y 660. Conserva sus usos y sus 60 victorias |
| Vender y comprar rota | 0 y 1000 |
| Vender y comprar nueva | 500 y 1000 |
| Vender Tyrfing | La tienda no la acepta |
| Depósito | Se conserva igual. Después de todo esto, Alec todavía puede actuar |
| Visitar Yngvi | Ofrece reparación, casa de empeño, depósito y adivina. Al salir queda en la puerta y se mueve de nuevo con lo que le quedaba: 34 décimas. En las reglas son 33, porque el original suma una al comienzo y no deja llegar a 0; el alcance es el mismo |
| Dar 3000 a quien tiene 48 000 | Recibe 2000 y se devuelven 1000. Solo termina la acción de quien da |

**Límites**

- En el juego todavía no se pueden elegir estas acciones: el menú es de DAN-75.
- No se compararon en Mesen `Bargain`, dar oro con `Steal`, el máximo de 7 objetos ni el orden en que se listan los objetos. Salen del desensamblado.

## 2026-12-25: tomar castillos y visitar aldeas da lo mismo que en el juego (DAN-102)

**Caso:** al tomar un castillo, visitar una aldea, entrar al castillo propio y hablar con Arvis, pasa lo mismo que en el original.

**Pasos**

1. En Mesen 2.1.1, con la ROM japonesa, empezar una partida y terminar el turno 1. En la memoria solo se cambia dónde están las unidades y algún HP; las acciones se eligen en el menú del juego, con los botones.
2. Alejar a los enemigos de Yngvi, poner a Sigurd a dos casillas de la puerta y tomarlo.
3. Visitar con Naoise la aldea de (28, 30). Dejar a Alec con 10 HP, entrar con él a Chalphy y terminar dos turnos.
4. En el turno 3, hablar con Arvis. En una partida empieza Sigurd y en otra se deja que empiece Arvis en su fase.
5. En el turno 4, alejar a los enemigos de Evans y tomarlo.
6. Atacar con Alec desde la puerta de Chalphy.
7. Comparar con lo que dan las reglas.

**Esperado:** las mismas casillas, objetos, HP y oro.

**Obtenido:** ninguna diferencia.

| Qué | En el original |
| --- | --- |
| Midir al tomar Yngvi | Queda en (32, 25), con todos sus HP y sin haber actuado. Sigurd queda en la puerta, (33, 25) |
| Visitar la aldea | Naoise pasa de 2000 a 7000 de oro y recibe el Speed Ring. La aldea queda cerrada |
| Curarse dentro de Chalphy | Alec pasa de 10 a 16 y a 22 HP, y paga 30 de oro cada vez |
| Hablar con Arvis | Sigurd recibe la Silver Sword y Arvis se va, empiece quien empiece |
| Tomar Evans | Cada unidad recibe 1000 de oro, también Alec, que estaba dentro de Chalphy, y termina el capítulo |
| La puerta de Chalphy | El menú ofrece entrar, pero no esperar. Después de atacar, Alec puede moverse de nuevo por `Canto`; si se queda, solo puede entrar |

**Límites**

- En el juego todavía no se pueden elegir estas acciones: el menú es de DAN-75.
- No se comparó liberar prisioneros, porque en el prólogo nadie puede ser capturado, ni atacar desde la puerta con una unidad sin `Canto`. Ambas reglas salen del desensamblado.

## 2026-12-25: los eventos del prólogo ocurren como en el juego (DAN-68)

**Caso:** el rapto de Edain, los refuerzos y el puente ocurren en el mismo turno y con el mismo resultado que en el original.

**Pasos**

1. En Mesen 2.1.1, con la ROM japonesa, terminar los turnos sin mover a nadie y anotar cada decisión de los enemigos, las unidades, los eventos ocurridos y el generador de azar. Tres partidas:
   - **Normal:** cinco turnos completos y el comienzo del sexto.
   - **Con Yngvi tomado:** en el turno 2 se marca en la memoria que el jugador tomó Yngvi, para que salgan las tropas de Evans y Arvis.
   - **Con las casillas ocupadas:** en el turno 1 se pone a Sigurd, Naoise y Alec donde llegan los refuerzos.
2. Repetir las tres con `BattleRunner`, `ArmyAi` y los eventos extraídos, sin aplicar ninguno a mano.
3. En el juego, terminar tres turnos seguidos en una ventana de 1280 × 720, con una escena temporal que captura la pantalla cada medio segundo, y revisar las capturas.

**Esperado:** ninguna diferencia, y que se vea quién se va, quién llega y qué castillo cambió de dueño.

**Obtenido**

- **Normal:** 6837 valores comparados y ninguna diferencia. Azel y Lex llegan en el turno 2, y Quan, Finn y Ethlyn en el 3.
- **Con Yngvi tomado:** 10826 valores y ninguna diferencia. Las 15 unidades de Evans salen en su fase del turno 2, y Arvis llega en la suya, del mismo turno.
- **Con las casillas ocupadas:** 4685 valores y ninguna diferencia. Los refuerzos quedan en las mismas casillas vecinas.
- **En el juego:** en el turno 1, Midir y Gandolf desaparecen, se avisa que Yngvi fue tomado y DiMaggio pasa a cuidarlo. Los refuerzos aparecen en su turno y la cámara los sigue.

La segunda partida mostró un error, ya corregido: para el original, la pelea del rapto también cuenta como una derrota de Midir, y sus palabras de esa escena no se repiten si cae después.

**Límites**

- En el juego todavía no se puede tomar un castillo. La llegada de Midir y el fin del capítulo se compararon después, en DAN-102.
- Las escenas no se ven (DAN-74): las unidades aparecen y desaparecen sin caminar ni hablar.
- Hablar con otra unidad tiene reglas, pero no está en el menú (DAN-74).

## 2026-12-25: los enemigos deciden lo mismo que en el juego (DAN-67)

**Caso:** en la misma situación y con el mismo azar, los enemigos dan las mismas órdenes. En el juego se ve lo que hacen.

**Pasos**

1. En Mesen 2.1.1, con la ROM japonesa, empezar una partida y terminar seis turnos sin mover a nadie. Anotar cada decisión, la posición y el HP de todas las unidades, y el generador de azar.
2. Repetir los seis turnos con `ArmyAi` y `BattleRunner`. A mano se aplica solo lo que hacen los eventos del capítulo: Gandolf y Midir salen, DiMaggio cuida Yngvi, y llegan Azel, Lex, Quan, Finn y Ethlyn.
3. Cambiar en la memoria del turno 3 las unidades, sus objetos, estadísticas y estados, el turno, los dueños de los castillos, las aldeas, el plan que se sigue y el azar. Dejar que el juego decida, y comparar la primera unidad que actúa, su orden y el generador.
4. En el juego, terminar tres turnos seguidos en una ventana de 1280 × 720, con una escena temporal que captura la pantalla, y revisar las capturas.

**Esperado:** ninguna diferencia, y que se vean los ataques y los saqueos.

**Obtenido**

- **Seis turnos:** 6837 valores comparados y ninguna diferencia. Las órdenes quedaron como prueba automática, en `PrologueAiTests`.
- **Al azar:** 700 situaciones con los planes de los enemigos, sin diferencias. Hubo 433 ataques, 190 avances, 23 castillos tomados, 17 combates entre un castillo y su puerta, 9 saqueos y 28 fases sin órdenes.
- **Con el plan de hablar:** 300 situaciones y 4 diferencias, todas con Sigurd muerto. El original todavía va hacia él. No puede ocurrir, porque su muerte termina la partida.
- **Mapa:** tras los seis turnos se compararon las 2048 casillas. Los derrumbes de las cinco aldeas saqueadas son los mismos. Solo difieren el puente (12, 15) y los estandartes de dos castillos, (6, 15) y (34, 25), que no cambian su terreno.
- **En el juego:** se ven los movimientos, los ataques y los avisos de saqueo, y la cámara los sigue. Cada fase enemiga tardó entre 16 y 20 segundos. En otra partida de diez turnos, la aldea de (49, 7) se va derrumbando hasta quedar en ruinas.

Al preparar esta comparación se corrigieron tres errores: el azar que se gasta con un tomo agotado, el uso de magia en silencio y el terreno de una casilla intransitable. Las situaciones al azar no cubren las casillas derrumbadas: lo encontró la revisión, y se corrigió con el ensamblador.

**Límites**

- El juego todavía no tiene los eventos del capítulo (DAN-68). Por eso sus turnos no son los del original: Gandolf ataca a Midir en Yngvi y no llegan refuerzos.
- Las situaciones al azar levantan el puente de (12, 15), como hace el original en la apertura. En el juego sigue abajo.
- No se comparó a una unidad que empieza la fase con el segundo movimiento de `Canto` pendiente, porque no puede ocurrir.

## 2026-12-25: se puede jugar un turno en el mapa (DAN-73)

**Caso:** los menús, el pronóstico y el resultado de un combate se ven completos y no tapan a quien importa, en 16:9 y 21:9.

**Pasos**

1. Abrir el juego en ventanas de 1280 × 720 y 1680 × 720, con una escena temporal que envía los botones.
2. Elegir a Sigurd, ir al bosque junto al bárbaro de (51, 14) y abrir el menú, la lista de armas y el pronóstico. Volver, y repetir eligiendo directamente al bárbaro.
3. Cambiar las dos opciones, atacar, moverse de nuevo, esperar y terminar el turno.
4. Capturar cada paso y revisar las capturas a la vista.

**Esperado:** se ve todo lo de la maqueta aprobada, con los valores de `Fe4.Core`.

**Obtenido:** correcto en los dos tamaños, después de dos arreglos.

- El menú tapaba al enemigo cuando estaba de ese lado. Ahora se abre del otro.
- El daño tapaba al atacante. Ahora aparece al lado de quien lo recibe.
- La ventana de subida de nivel se revisó con datos de ejemplo.

Los turnos completos con mouse, teclado y control están en `game/Tests/InputCheck.cs`, con eventos simulados. No se probó con un control real ni con una pantalla táctil.

## 2026-12-25: la experiencia y las subidas de nivel son las del juego (DAN-92)

**Caso:** el mismo combate, con el mismo azar, da la misma experiencia y las mismas estadísticas.

**Pasos**

1. Preparar los combates en Mesen 2.1.1 con la ROM japonesa, como en la prueba de DAN-91. Agregar experiencia inicial, niveles hasta 30, `Paragon` y crecimientos de 0 a 255.
2. Hacer que el juego ejecute su propia rutina de combate. Al terminar, anotar lo de DAN-91 y, además, la experiencia ganada, si subió de nivel, el nivel, la experiencia y las estadísticas propias de cada unidad. El generador de azar se lee después de la subida.
3. Repetir con 8 combates entre unidades del prólogo, cada uno con 0 y con 95 de experiencia, y con 13 000 al azar.
4. Dar la misma orden a `BattleRunner` y comparar.

**Esperado:** ninguna diferencia.

**Obtenido:** ninguna diferencia.

- En los del prólogo hay 5 subidas de nivel. Cuatro quedaron como pruebas automáticas, en `PrologueBattleTests`.
- En total hay 5805 unidades que ganan experiencia, 908 de ellas con `Paragon` (857 propio y 51 por un objeto), y 1355 subidas de nivel, 672 con sangre sagrada. En 31 se llega a nivel 30. En 1081 combates hay una unidad del jugador que ya estaba en ese nivel y no gana nada.
- En 158 casos el juego muestra más puntos de los que caben en la estadística. Se comparó lo que guarda, no lo que muestra.
- Con el tope de suerte en 29 fallan 2 de 1000. Sin duplicar la diferencia de nivel en una derrota, 180 de 1000. Si se conserva el resto al llegar a 30, 2 de 1000.
- Del azar se compara cómo queda el generador, no cada número por separado. No se compararon los personajes hijos, la arena ni la ventana que muestra la subida.

## 2026-12-24: los golpes de un combate son los del juego (DAN-91)

**Caso:** el mismo combate, con el mismo azar, da los mismos golpes y deja igual a ambas unidades.

**Pasos**

1. Abrir la ROM japonesa en Mesen 2.1.1, empezar una partida nueva y llegar al primer turno. Se hizo con un script de Mesen.
2. Cambiar en la memoria las unidades y la tabla de números al azar, y hacer que el juego ejecute su propia rutina de combate.
3. Anotar los golpes en orden, con el HP que quita cada uno, los avisos de habilidades y el estado final del generador de azar. Después, de cada sobreviviente: HP, estado, oro, inventario, arma equipada, victorias, y si puede moverse por `Canto`. De cada vencido: HP, oro y si murió, huyó o quedó capturado.
4. Repetir con 8 combates entre unidades del prólogo y con 16 500 al azar en que cambian personajes, clases, habilidades, armas, usos, HP, oro, estados y objetos que sueltan. De ellos, 5000 favorecen combates largos con `Accost` y 1500, ladrones con `Wrath`.
5. Dar la misma orden a `BattleRunner` y comparar.

**Esperado:** ninguna diferencia.

**Obtenido:** ninguna diferencia, después de corregir tres reglas.

- Los 8 combates del prólogo coinciden y quedaron como pruebas automáticas, en `PrologueBattleTests`.
- Los 16 500 al azar coinciden. Contando los del prólogo, hay 2305 asaltos, 6004 derrotas (261 huidas y 184 capturas), 3637 habilidades de espada, 2389 armas rotas, 1136 robos, 4350 `Canto` y 19 combates de 30 golpes o más.
- En 685 derrotas el enemigo tenía un objeto que soltar. El jugador lo recibió en 466, de ellas 226 anillos, y en 219 ya lo había obtenido antes. En 165 el enemigo no lo llevaba, y eso no cambia nada.
- La comparación encontró un error: un prisionero recién vencido ya no cuenta como silenciado, y el juego gasta números al azar que el código no gastaba.
- La revisión encontró otros dos, y se corrigieron antes del resultado de arriba: un objeto único se podía obtener dos veces, y otra unidad podía actuar antes de que terminara el `Canto`. Lo segundo se comprobó con una prueba automática, no en el emulador.
- Si se quita la regla de no repetir objetos, fallan 9 de 1000. Si se informa mal lo que quita `Hel`, fallan 8 de 2500. Con una versión anterior de la comparación, repetir `Accost` hasta 44 entradas en vez de 40 fallaba en 1 de 2000, y quitar el error del ladrón con `Wrath`, en varios de 1500.

**Límites de la comparación**

- Del azar se compara cómo queda el generador, no cada número por separado.
- El movimiento que queda para `Canto` lo calcula `Fe4.Core` y se le entrega al juego. Solo se compara que se conserve.
- De un arma rota se comparan el objeto original y sus 0 usos. En qué se convierte se compara con el desensamblado.
- Con `Hel`, el juego muestra el HP que el rival tenía al empezar menos 1, aunque haya cambiado durante el combate. Por eso, en los 291 golpes de `Hel` lo perdido se midió con el HP en la memoria del juego justo antes de cada golpe. En 44 no es lo que el juego muestra.
- No se compararon los combates con `Adept` y velocidad de ataque menor que −20, porque el juego se congela. Tampoco los personajes hijos, un inventario lleno, las derrotas propias de un capítulo ni la animación.

## 2026-12-24: el pronóstico de combate es el del juego (DAN-90)

**Caso:** los valores que el juego calcula antes de atacar, para el atacante y el defensor.

**Pasos**

1. Abrir la ROM japonesa en Mesen 2.1.1, empezar una partida nueva y llegar al primer turno. Se hizo con un script de Mesen.
2. Cambiar en la memoria la posición de las unidades y hacer que el juego ejecute su propia rutina del pronóstico. Anotar velocidad de ataque, golpe, evasión, probabilidad de acertar, crítico, poder y defensa de cada lado.
3. Dejar el golpe en negativo, para que nadie muera, y ejecutar la rutina que arma el combate. Contar los ataques de cada lado.
4. Repetir con 10 combates entre unidades del prólogo, y con 2000 al azar en que también cambian clases, niveles, personajes, armas, muertes, estados, líderes, amantes, hermanos y tríos.
5. Comparar con `BattleForecaster`.

**Esperado:** ninguna diferencia.

**Obtenido:** ninguna diferencia.

- Los 10 combates del prólogo coinciden. Siete quedaron como pruebas automáticas, en `PrologueBattleTests`.
- Los 2000 combates al azar coinciden. Hay 163 asaltos a un castillo, 158 atacantes con una espada mágica usada de lejos, 128 armas sin contraataque, 120 defensores sin arma, y 916 atacantes con el bono de crítico por amante, hermano o trío.
- Los 163 asaltos se hicieron mal: se marcó a ambas unidades como asaltantes, y el juego marca solo a la que actúa. Por eso se creyó que se pelea a distancia 0, cuando es a distancia 1. Se corrigió y se volvió a comprobar en DAN-91.
- La cantidad de ataques se comparó en los 1233 combates en que nadie tiene `Adept`, `Accost` ni `Astra`, que agregan ataques al azar.
- Al cambiar la ayuda de `Charm` de 10 a 11 en el código, fallan 72 de 500.
- No se comparó el daño contra el emulador, porque la ventana del juego no lo muestra: se hizo en DAN-91. Tampoco los anillos, los hijos de la segunda generación, ni la ventana en pantalla: se leyeron los valores que ella dibuja.

## 2026-12-24: un comando compara el mapa con el juego (DAN-80)

**Caso:** `tools/compare_map_with_game.py` repite la comparación de DAN-51 y falla cuando debe.

**Pasos**

1. Correr `python3 tools/compare_map_with_game.py` tres veces.
2. Correrlo con los datos alterados: una casilla del mapa, la del estandarte de cada castillo, la duración de la animación, y dos de sus imágenes intercambiadas. Además, con las capturas de una corrida, alterar una por una las 45 casillas animadas que usa el mapa, cada una en una sola imagen al azar.
3. Correrlo sin Mesen, con otro programa en su lugar, sin la ROM, con la ROM inglesa y sin los datos extraídos.
4. Revisar la carpeta de configuración del usuario y el repositorio.

**Esperado:** ninguna diferencia en el paso 1; un error claro en los pasos 2 y 3; ningún archivo nuevo en el paso 4.

**Obtenido:** lo esperado. Cada corrida compara 495 capturas desde 15 lugares, que cubren todo el mapa menos el borde de 8 píxeles que el juego no muestra. En cada lugar se ven las 32 imágenes de la animación, en orden. Los 45 cambios se detectaron.

El mapa extraído tiene en todos los castillos el estandarte del jugador, y el juego pone el de cada dueño. La comparación calcula cuál corresponde con la tabla de la ROM, así que también revisa esas casillas. Con eso se explican las 14 diferencias de DAN-51.

El original cambia el agua en dos mitades, una en cada cuadro, así que uno de cada ocho cuadros mezcla dos imágenes. Las capturas evitan ese cuadro. El remake cambia todo a la vez.

## 2026-12-24: el panel muestra la clase en inglés (DAN-84)

**Caso:** el panel usa el nombre inglés de la clase si se extrajo, y el japonés si no.

**Pasos**

1. Extraer con ambas ROMs, abrir el juego y poner el cursor sobre Sigurd.
2. Correr `godot --headless --path game res://Tests/InputCheck.tscn`, que apunta a Sigurd y a Gerrard con los datos completos, sin las clases en inglés y sin ningún nombre en inglés.
3. Repetir el paso 2 con los datos extraídos solo con la ROM japonesa.

**Esperado:** "Knight Lord" y "Fighter" con ambas ROMs; "ロードナイト" y "アクスファイター" en los demás casos.

**Obtenido:** lo esperado. En el paso 3 fallan solo las cuatro comprobaciones que piden nombres en inglés; las dos con todo en japonés pasan.

## 2026-12-24: los números al azar son los del juego (DAN-55)

**Caso:** la secuencia que da el juego desde que se enciende, y los números con límite.

**Pasos**

1. Abrir la ROM japonesa en Mesen 2.1.1. Se hizo con un script de Mesen.
2. Cuando el juego termina de preparar su tabla, hacer que ejecute su propia rutina 500 veces seguidas, y después la de números con límite una vez con cada límite de 0 a 255. En una partida normal se pide un número cada tanto, así que se forzó.
3. Anotar cada resultado y la posición en la tabla. Anotar la tabla completa al comienzo, tras las 500 tiradas y al final.
4. Comparar con `RandomNumbers`.

**Esperado:** ninguna diferencia.

**Obtenido:** ninguna diferencia en las 759 comprobaciones. La tabla se mezcló 13 veces. Al alterar la mezcla a propósito, 750 fallan. No se comparó cargar una partida guardada en el original.

## 2026-12-24: las fases comienzan como en el juego (DAN-62)

**Caso:** el oro inicial, quién defiende un castillo, el orden de las fases y lo que les pasa a las unidades al comenzar cada una.

**Pasos**

1. Abrir la ROM japonesa en Mesen 2.1.1 y empezar una partida nueva. Se hizo con un script de Mesen.
2. Anotar las 37 unidades antes de la primera fase.
3. Justo antes de los efectos de cada fase, cambiar el HP, el oro, el estado y el terreno de las unidades del ejército, con 16 combinaciones que se van turnando. Anotarlas antes y después.
4. Terminar cada fase con el mismo aviso interno que usan el menú y la IA, para que nadie ataque.
5. Comparar con `BattleSetup` y `BattleRunner`.

**Esperado:** ninguna diferencia.

**Obtenido:** ninguna diferencia.

- Las 37 unidades empiezan con el mismo oro, y las mismas tres defienden un castillo.
- Las fases siguieron el orden 0, 1, 2 y 3 en dos turnos completos.
- 105 casos, a lo largo de 10 fases: curación en iglesias y castillos, con oro suficiente, escaso y menos de 5; ejércitos que se curan gratis, y el fin de *Cured* y *Freelancer*. No se compararon 7 casos de unidades que llegaron después.
- En la fase del ejército 1, DiMaggio defiende el castillo de Yngvi, que un evento del turno 1 le da a su ejército. Los eventos llegan con DAN-68, así que ese cambio de dueño se hizo a mano en la comparación.
- Al cambiar el costo por HP en una copia, la comparación falla.

No se comparó con el juego: `Recover`, `Renewal`, el descuento de estados al comenzar el turno, esperar, ni las órdenes que se rechazan. Se tomaron del desensamblado y tienen pruebas automáticas.

## 2026-12-24: el alcance de las unidades es el del juego (DAN-60)

**Caso:** dónde puede entrar cada unidad, cuánto movimiento le queda y qué casillas se marcan para atacar, en el primer turno del prólogo.

**Pasos**

1. Abrir la ROM japonesa en Mesen 2.1.1, empezar una partida nueva y llegar al primer turno.
2. Llenar la tabla de movimiento del juego con un valor de prueba, para detectar si no se vuelve a calcular. Llevar el cursor a una unidad y presionar A. Se hizo con un script de Mesen.
3. Leer la tabla y comparar sus valores en las 2048 casillas del mapa con los de `MovementRange`.

**Esperado:** ninguna diferencia.

**Obtenido:** ninguna diferencia en 11 alcances:

- Sigurd, Noish y Alec.
- Arden, al salir a la puerta del castillo.
- Midir, dentro de su castillo, donde no puede moverse y ataca a distancia 2.
- Seis enemigos a pie, en (51, 14), (43, 26), (42, 22), (36, 18), (36, 25) y (31, 28). Cubren armas de alcance 1, 2 y 1–2, y una partida desde un acantilado.

Arden dentro del castillo también coincidió, en una corrida anterior sin el valor de prueba. Al alterar un costo de terreno a propósito, la comparación falla. En Gandolf, Gerrard y otros dos enemigos el script no logró seleccionar a la unidad, así que no se compararon.

No se comparó con el juego: las rutas, `Canto`, las zonas cerradas ni las armas de 10 casillas, que no aparecen en este turno. Solo tienen pruebas automáticas.

## 2026-12-24: el terreno del mapa es el del juego original (DAN-85)

**Caso:** el terreno de cada posición del prólogo es el que usa el original.

**Pasos**

1. Abrir la ROM japonesa en Mesen 2.1.1 y llegar al primer turno del prólogo, con un script temporal.
2. Leer de la memoria el terreno de las 2048 posiciones y compararlo con el que sale de `map.json`.
3. Poner el cursor sobre una posición de cada terreno del mapa, menos el castillo, y comparar el nombre y la evasión de la ventana con `terrain.json`.

**Esperado:** los mismos terrenos, nombres y evasión.

**Obtenido**

- Las 2048 posiciones coinciden.
- De los 15 terrenos visitados, 12 muestran su nombre. En la muralla, la puerta y la parte del río junto a Yngvi, la ventana muestra el nombre del castillo.
- La evasión coincide donde la ventana la muestra. En la cima, el acantilado y la muralla no muestra ninguna.
- Un Brigand empieza en (43, 26), un acantilado donde su clase no puede entrar. El juego lo muestra igual: una unidad puede empezar en un terreno prohibido para ella.

## 2026-12-24: las unidades empiezan como en el juego original (DAN-54)

**Caso:** las 37 unidades del primer turno, armadas por `BattleSetup`, tienen el HP, los ítems y las estadísticas del original.

**Pasos**

1. Abrir la ROM japonesa en Mesen 2.1.1 y llegar al primer turno del prólogo, con un script temporal.
2. Leer de la memoria de cada unidad el personaje, la casilla, el HP, los ítems, el arma equipada y los bonos de anillos y armas. Compararlos con lo que arma `BattleSetup` desde `extracted/`.
3. Abrir con X las fichas de Sigurd, Gandolf y un Barbarian de nivel 1, y compararlas con `UnitStats`.

**Esperado:** los mismos valores, con el bono de Gandolf separado de su base.

**Obtenido**

- Las 37 unidades coinciden en todos esos campos.
- Las tres fichas coinciden:

| Unidad | HP | Fue | Mag | Hab | Vel | Sue | Def | Res |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Sigurd, nivel 5 | 35 | 14 | 0 | 11 | 12 | 7 | 9 | 3 |
| Gandolf, nivel 20 | 60 | 17 | 0 | 11+5 | 18 | 0 | 16 | 5 |
| Barbarian, nivel 1 | 36 | 5 | 0 | 0 | 7 | 0 | 5 | 0 |

- La ficha escribe suerte 0 en los enemigos genéricos. `UnitStats.Luck` devuelve nulo, porque no tienen: al mostrarla hay que escribir 0.
- En la ficha, los ítems de los enemigos no tienen usos: no se gastan.
- Las armas sagradas, los rangos con sangre menor y las dos espadas con bono no salen en el primer turno. Se comprobaron solo con pruebas automáticas y con el desensamblado.

## 2026-12-24: el juego exportado abre sin datos (DAN-57)

**Caso:** las exportaciones de Linux y Windows se generan desde cero, y la de Linux avisa que faltan los datos al abrirla fuera del repositorio.

**Entorno:** Ubuntu 24.04.5, KDE en X11, Vulkan sobre Intel UHD 620, Godot 4.8 .NET y .NET 10.0.16.

**Pasos**

1. Borrar `build/`, `game/.godot/` y las carpetas `bin` y `obj`, y seguir los comandos de exportación del README.
2. Revisar los binarios con `file`, la lista de archivos empaquetados y el contenido de `build/`.
3. Copiar `build/linux/` a una carpeta fuera del repositorio, sin `extracted/` al lado, y ejecutar `./FE4.x86_64`.
4. Capturar la ventana, cambiarle el tamaño a 900 × 600, capturarla de nuevo y pedirle al gestor de ventanas que la cierre. Se hizo con un script.

**Esperado:** dos exportaciones x86-64 sin datos de la ROM. En Linux se ve el aviso con instrucciones, la ventana responde y se cierra sin fallar.

**Obtenido**

- Linux, generación: ELF x86-64, con el runtime de .NET incluido. Pesa 159 MB.
- Linux, ejecución: se ve "The game's data is missing or damaged", la ruta que falta y "Run the extractor, as the README explains". Al cambiar el tamaño, el aviso se vuelve a dibujar centrado. Se cierra con código 0. El único error en la salida es el de los datos ausentes. No se probó con mouse, teclado ni control.
- Windows, generación: PE32+ x86-64, con el runtime de .NET incluido. Pesa 178 MB.
- Windows, ejecución: **no se probó**, porque no había un equipo con Windows.
- Ninguna de las dos lleva ROMs, parches ni datos extraídos. Sí llevan las escenas de `game/Tests` y los símbolos de depuración.
- El primer intento falló aunque Godot terminó con código 0: buscaba la solución en `game/`. Se arregló con `project/solution_directory` en `project.godot`.
- El juego busca los datos en `extracted/`, junto a la carpeta del ejecutable y no dentro de ella. Elegir la ROM y extraerla al primer inicio es de DAN-71.

## 2026-12-24: el autor aprueba las unidades y el panel (DAN-65)

**Caso:** el autor revisa las unidades y el panel antes de integrar.

**Pasos:** `dotnet build && godot --path game`, y pasar el cursor sobre las unidades.

**Esperado:** se ven las unidades, y el panel aparece al apuntar a una.

**Obtenido:** aprobado, sin ajustes. No quedó registrado si se probó en el juego o con las capturas, ni con qué dispositivo.

## 2026-12-24: los nombres en inglés son los del menú del juego (DAN-56)

**Caso:** los nombres extraídos de personajes, clases e ítems son los que muestra la ficha de cada unidad en Project Naga.

**Pasos**

1. Abrir la ROM de Project Naga en Mesen 2.1.1, llegar al primer turno del prólogo y abrir con X la ficha de ocho unidades: Sigurd, Midir, el jefe Gandolf y cinco enemigos "Verdane", tres de ellos con el mismo personaje. Se hizo con un script que además anota qué entradas de las tablas de rótulos lee el juego.
2. Comparar esas entradas con las que corresponden a cada unidad de `extracted/`, y los nombres con la pantalla.
3. En una copia temporal de la ROM, cambiar el nombre, la clase y los ítems de cuatro enemigos por otros que no salen en el prólogo, y repetir.

**Esperado:** los mismos nombres, y que el juego los elija por el ID del nombre, la clase y el ítem.

**Obtenido**

- Las ocho fichas muestran el nombre, la clase y los ítems extraídos, y el juego leyó justo esas entradas.
- En la copia modificada se ven "Commander", "Dithorba's", "André" y "Lopt. Bishop"; "Paladin", "Armr. Sword", "Armr. Lance" y "Pegasus Kn."; y "Gáe Bolg", "Mjölnir", "Circlet" y "Broken sword", entre otros. El juego siguió el ID del nombre y no el del personaje.
- Los demás nombres no se vieron en el emulador. `tools/compare_english_names.py` los comprobó dibujando cada uno con la fuente de la ROM: los 779 son idénticos a su rótulo.

## 2026-12-24: el panel muestra los nombres en inglés de los enemigos (DAN-56)

**Caso:** el panel del mapa usa los nombres nuevos, y sigue funcionando con solo la ROM japonesa.

**Pasos:** extraer con ambas ROMs, abrir el juego y poner el cursor sobre Sigurd, Gandolf, un enemigo "Verdane" y Gerrard. Repetir con los datos extraídos solo de la ROM japonesa. Se hizo con un script que captura la ventana.

**Esperado:** nombres en inglés en el primer caso y en japonés en el segundo.

**Obtenido:** como se esperaba. La clase sigue en japonés en ambos, porque el panel todavía no usa su nombre en inglés: cambiarlo queda fuera de DAN-56.

## 2026-12-24: las unidades del prólogo se ven como en el juego (DAN-65)

**Caso:** las 37 unidades del primer turno están en su casilla, con el sprite, los colores y el HP del juego original.

**Pasos**

1. En Mesen 2.1.1, empezar una partida nueva y llegar al primer turno. Leer de la memoria la casilla y el HP de cada unidad.
2. Recorrer el mapa con pausas y capturar la pantalla. Se hizo con un script de Mesen.
3. Comparar, píxel a píxel, los 32 × 32 píxeles alrededor de cada unidad con la misma zona armada con los archivos extraídos.
4. Correr `python3 tools/check_map_view.py`, que compara la ventana del remake con ese mismo armado.

**Esperado:** ninguna diferencia, salvo lo que el juego dibuje encima.

**Obtenido**

- Las 37 casillas y los 37 HP son iguales.
- 565 comparaciones: 516 idénticas, con al menos una de cada unidad. Las otras 49 tienen algo encima que no es la unidad: un cuadro de texto, el cursor o el estandarte del castillo.
- 169 capturas de la ventana, idénticas al armado. Ocho muestran un grupo inventado de 64 unidades pegadas, de los cuatro bandos, para probar cómo se superponen.
- En el primer turno ninguna unidad tapa a otra, así que el orden de superposición no se comparó con el juego. Sale del desensamblado.
- Diferencia conocida: el original no cambia la imagen de todos los sprites en el mismo cuadro, y el remake sí.

## 2026-12-24: el juego se cierra sin fallar (DAN-65)

**Caso:** al cargar las unidades, Godot a veces fallaba al cerrarse (12 de 40 veces en una de las versiones probadas).

**Pasos:** abrir y cerrar el juego 200 veces con `godot --headless --path game --quit-after 5`.

**Esperado:** ningún error.

**Obtenido:** 200 cierres sin errores, después de liberar los recursos en `Main`.

## 2026-12-24: las unidades del prólogo parten donde deben (DAN-53)

**Caso:** `extracted/chapters/prologue.json` tiene las mismas unidades que el juego original en el primer turno.

**Pasos**

1. Abrir la ROM japonesa en Mesen 2.1.1, llegar al primer turno del prólogo y anotar, con un script, la casilla, el bando y el sprite de cada unidad en la memoria del juego.
2. Elegir el sprite de cada unidad extraída con las reglas de `map-sprites.json`, y su bando con las relaciones entre ejércitos.
3. Comparar ambas listas.

**Esperado:** ninguna diferencia.

**Obtenido:** 37 unidades en las mismas casillas, con el mismo bando y el mismo sprite: 4 del jugador, 1 aliada y 32 enemigas. El segundo grupo de Evans todavía no aparece en ese turno, así que quedó comprobado solo con el desensamblado.

## 2026-12-24: el mouse mueve el cursor y la cámara (DAN-58)

**Caso:** el autor prueba el mapa con el mouse.

**Pasos:** `dotnet build && godot --path game`. Mover el mouse, arrastrar y usar la rueda.

**Esperado:** el cursor sigue al mouse, y arrastrar mueve la cámara.

**Obtenido:** solo funcionaba la rueda, desde DAN-59. La escena principal se quedaba con los movimientos y los clics, y `InputCheck` no lo notaba porque abría el mapa sin ella. Ahora la prueba pasa por la escena principal: falló en 6 de 27 chequeos antes del arreglo y en ninguno después. El autor autorizó la integración después del arreglo, sin detallar qué probó con su mouse.

## 2026-12-24: los sprites de mapa y el cursor se ven como en el juego (DAN-58)

**Caso:** los sprites, los colores de cada bando y el cursor de `extracted/map-sprites/` son iguales a los que muestra el juego original, en su lugar y con su ritmo.

**Pasos**

1. Abrir la ROM japonesa en Mesen 2.1.1 y llegar al primer turno del prólogo.
2. Con un script, mover a Sigurd, a un jinete y a Arden, y dejar a los tres esperando. Capturar cada cuadro sin el fondo y anotar la posición y el estado de cada unidad.
3. Dibujar cada cuadro con los archivos extraídos y compararlo, píxel a píxel, con la captura.

**Esperado:** ninguna diferencia en los sprites ni en el cursor.

**Obtenido:** 1798 cuadros seguidos.

- 1345 son idénticos.
- 435 solo difieren en la mano que señala el menú, que no es parte de lo extraído.
- 18 caen justo al elegir una unidad o al terminar su turno. En los que se revisaron a la vista, el juego muestra unos cuadros más la imagen anterior de la unidad mientras carga la nueva.
- Aparecen los colores de jugador, enemigo y gris, las tres imágenes en espera, el cursor normal y el de unidad elegida, y unidades caminando en las cuatro direcciones.
- Duraciones: unos 10 cuadros por imagen al caminar, 16 en espera, y 8 cerrado y 24 abierto para el cursor. El juego se atrasa a veces uno o dos cuadros.
- No aparecen en esta partida los colores de aliado y neutral ni los voladores, que son los que más se corren al caminar. Eso quedó comprobado solo con el desensamblado.

## 2026-12-24: el juego dibuja el cursor original (DAN-58)

**Caso:** el cursor se ve igual a la imagen extraída, en 16:9 y 21:9 y con cada acercamiento.

**Pasos:** `python3 tools/check_map_view.py`, que ahora también captura el cursor abierto y cerrado.

**Esperado:** ninguna diferencia.

**Obtenido:** 161 capturas idénticas, 46 de ellas con el cursor.

## 2026-12-24: recorrer el mapa se siente bien (DAN-59)

**Caso:** el autor recorre el mapa del prólogo a mano.

**Pasos:** `dotnet build && godot --path game`. Mover el cursor y la cámara, y acercar y alejar.

**Esperado:** velocidad, bordes y acercamiento cómodos.

**Obtenido:** aprobado, sin ajustes. No quedó registrado con qué dispositivos se probó. Mouse, teclado y control están cubiertos con eventos simulados en `game/Tests/InputCheck.cs`.

## 2026-12-24: el juego dibuja el mapa sin deformarlo (DAN-59)

**Caso:** el mapa se ve igual a los archivos extraídos, sin líneas entre casillas ni píxeles deformados, en 16:9 y 21:9.

**Pasos:** `python3 tools/check_map_view.py`. Abre el juego en ventanas de 1280 × 720, 1600 × 900, 1366 × 768, 1680 × 720 y 1511 × 647. En cada una, y con cada acercamiento, captura las cuatro esquinas y un punto intermedio, y compara cada píxel.

**Esperado:** ninguna diferencia.

**Obtenido:** 115 capturas idénticas. Al cambiar una casilla a propósito, o al ignorar el escalado de la ventana, la comparación falla.

## 2026-12-23: el mapa del prólogo se ve como en el juego (DAN-51)

**Caso:** el mapa armado con los archivos de `extracted/maps/prologue/` es igual al que muestra el juego original, incluida el agua en movimiento.

**Pasos**

1. Abrir la ROM japonesa en Mesen 2.1.1 y empezar una partida nueva. Saltar la introducción con Start.
2. Ocultar los sprites y las capas 2 y 3, para ver solo el mapa.
3. Recorrer el mapa entero con la cámara y capturar la pantalla cada 8 cuadros. Se hizo con un script de Mesen.
4. Comparar cada captura, píxel a píxel, con la misma zona del mapa armado, en cada una de las 32 imágenes de la animación.

**Esperado:** ninguna diferencia.

**Obtenido:** 195 capturas.

- 181 son idénticas. En dos de ellas la cámara estaba en movimiento y hubo que correr la zona 16 píxeles para que calzaran.
- 14 difieren en 20 o 28 píxeles, siempre en el estandarte de los castillos de las casillas (6, 15) y (34, 25). El juego lo cambia según el dueño del castillo, así que no es parte del mapa inicial.
- Aparecen las 32 imágenes de la animación, y cada una dura 8 cuadros.
- El borde exterior del mapa, de 8 píxeles, no se pudo comparar: el juego nunca lo muestra. Sí coincide con el desensamblado.
