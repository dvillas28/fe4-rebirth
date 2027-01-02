# Mostrar los controles mientras se juega (DAN-174)

Plan: [controles en pantalla](../plans/2026-12-31-controles-en-pantalla.md).

## Qué hace el original

No dice en ninguna parte qué botón hace qué. Por eso es una opción y viene apagada. Con ella apagada, nada cambia.

## Decisiones del autor

La opción la pidió el 28 de diciembre de 2026. El resto lo decidió el 31, sobre una muestra en el juego.

| Tema | Decisión |
| --- | --- |
| Lugar | Una franja abajo, con las teclas dibujadas. El mapa y sus ventanas le dejan ese lugar, así que no tapa nada |
| Contenido | Solo lo que un botón hace en ese momento. No incluye mover el cursor, la cámara ni el zoom |
| Botones | Los del último dispositivo usado: mouse, teclado o control |
| Pantallas | El mapa y sus menús, el castillo, la ciudad, la ficha, el guardado y *Controls*. En los diálogos y eventos, no |
| Nombre | *On-screen controls*, en *Options*, debajo de *Terrain window* |

Se descartaron una línea flotando sobre el mapa, que tapa su borde y choca con la ventana de la unidad; una ventana en la esquina; y las teclas solo con letras.

## En el juego

- **La franja** ocupa 38 de las 720 unidades de alto. El mapa mide eso menos: su última fila se puede ver entera encima de ella, y un clic en la franja es como uno fuera del mapa. Cuando aparece o se va, cambia solo el borde de abajo del mapa. Si con menos alto no cabe el zoom elegido, baja un nivel, y vuelve al irse la franja si el jugador no movió el mapa. Llevar el mouse hasta la franja mueve el mapa, como en el borde de la ventana. Si apunta a una casilla que asoma a medias sobre ella, el mapa sube lo justo para mostrarla entera. Las esquinas del cursor, que salen 3 píxeles del mapa de su casilla, se pueden cortar ahí como en el borde de la ventana (decisión del autor).
- **Lo que se puede hacer** depende de la casilla. Con nadie elegido, aceptar puede ser *Choose*, *See range*, *Castle* o *Menu*. Con una unidad elegida, *Go here*, *Attack* o *Heal*. Lo que ahora no se puede hacer no se ve, pero guarda su lugar, para que lo demás no se mueva con el cursor.
- **Las otras opciones** mandan: *Danger zone*, *Mark* y *Unmark* aparecen solo con *Danger zone* encendida.
- **El dispositivo** cambia con una tecla, un botón, la rueda, 16 unidades de recorrido del mouse o media palanca. Menos que eso es un temblor. El mouse no muestra lo que solo tiene tecla, como pasar a la siguiente unidad.
- **Mientras el juego muestra algo**, como el turno enemigo, dice *Speed up*. No está en los avisos que no se pueden apurar, ni mientras se desvanece quien cae o se retira.
- **Donde dice *Next unit*,** Q y LB van a la anterior, como dice *Controls*. La franja nombra solo la siguiente, como en la muestra. Si únicamente la anterior lleva a otra casilla, dice *Previous unit*. Excepción conocida: con el cursor en la puerta del castillo y alguien listo dentro, un salto puede quedarse ahí y contar solo para el siguiente. Si ninguno de los dos mueve el cursor, no se nombra, aunque después de apretarlo sí, si queda alguien listo en otra casilla. El autor decidió no tocar el salto en esta tarea: se arregla en DAN-204.
- **En un evento** la pantalla es toda suya y sus botones ya están a la vista. En una conversación dentro de un combate, la franja se queda en su lugar, vacía, para que el mapa no salte.
- **Con poco alto,** *Options* se desplaza, y *Controls*, la ficha y los mensajes del guardado juntan sus líneas. En 21:9 con 720 de alto, la ficha no muestra la rueda de la sangre, que repite lo que dice su lista.

## Los mismos datos que *Controls*

Cada fila de `ControlsScreen.Pages` tiene ahora un nombre corto por dispositivo, en `Short`. La franja nombra la fila, no el botón. Una prueba compara los nombres largos con `project.godot`, y otra, los cortos con los largos.

## Cómo una pantalla nueva dice qué botones tiene

1. La pantalla implementa `IHinted`, en `game/Play/ControlHint.cs`. `Hints` devuelve un `ControlHint` por botón, en el orden en que se ven: la fila de `ControlsScreen`, qué hace ahora y si está disponible. Se pregunta en cada cuadro, así que tiene que ser rápido.
2. Si la fila no existe, se agrega a `ControlsScreen` con su nombre corto. Con `null`, ese dispositivo no la muestra.
3. Se agrega la pantalla a `BattleControl.Screen`, en `game/Play/BattleHints.cs`.
4. Si llena la pantalla, llama a `FillRoom()` en vez de fijar sus anclas. Si calcula tamaños, usa `this.Room()` en vez de `GetViewportRect().Size`. Cuando la franja aparece o se va, la pantalla recibe `SizeChanged`, igual que si cambiara la ventana.
5. Se agregan sus momentos a `Moments`, en `game/Tests/HintChecks.cs`, que aprieta cada botón nombrado y exige que haga algo. Sus pruebas de tamaño se repiten dentro de `WithControls`.

Un botón que en esa pantalla nunca sirve no se devuelve. Uno que a veces sirve se devuelve con `IsAvailable` en falso.

## Enfoques

1. **Una franja propia, y que todo lo demás sepa cuánto lugar queda (elegido).** Nada se tapa por construcción. Hay que cambiar a las pantallas que miden la ventana entera.
2. **Mostrar el juego dentro de una ventana interna más baja.** Ninguna pantalla se entera, pero todo se dibuja dos veces, y los clics y la escala de los píxeles pasan por otra capa, también con la opción apagada.
3. **Achicar toda la interfaz para hacerle lugar.** Las letras y los marcos del original ya no caerían en píxeles enteros.

## Pantallas táctiles

Con un dedo no hay botones que nombrar, así que la franja se va y el mapa recupera su lugar. DAN-77 decide si ahí van botones para tocar.
