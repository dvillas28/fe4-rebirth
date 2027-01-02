# Mostrar la zona de peligro, como opción (DAN-158)

El plan va en la descripción del PR. Los cambios del 30 de diciembre (DAN-197) ya están incluidos: la zona empieza escondida y sigue visible en la fase enemiga. Marcar enemigos sueltos (DAN-194) está [al final](#marcar-enemigos-sueltos-dan-194).

## Qué hace el original

Muestra el alcance de una unidad a la vez, también el de un enemigo ([controlar las unidades](2026-12-25-controlar-las-unidades.md)). Nunca muestra el de todos juntos. Esto es una comodidad: viene apagada y, mientras lo esté, el mapa se ve igual que antes.

## Decisiones del autor

Tomadas el 29 de diciembre de 2026, sobre un prototipo en el juego. Las que dicen DAN-197 son del 30, después de jugar con ella, y reemplazan a las primeras.

| Tema | Decisión |
| --- | --- |
| Cómo se muestra | *Danger zone*, en *Options*, justo debajo de *Auto end turn*. Un botón muestra o esconde la zona: F, Back o clic con la rueda |
| Cómo empieza (DAN-197) | Escondida, también si la opción ya estaba encendida o se enciende durante la partida. Antes empezaba visible |
| Fase enemiga (DAN-197) | Si está visible, sigue visible y se actualiza. Antes se escondía |
| Órdenes del jugador (DAN-197) | También sigue visible y se actualiza durante la caminata y el combate, para que no parpadee en cada orden. Antes se escondía y volvía al terminar |
| Enemigos sueltos | Se dejó para después: DAN-194 |
| Color | Violeta, con rayas y borde. Las rayas la distinguen del alcance de la unidad elegida aunque se confundan los colores |
| Quién cuenta | Todo enemigo que podría atacar, aunque espere sin moverse. Mostrar solo a los que se moverán revelaría sus planes |
| *Options* en el título | La lista se desplaza, y el emblema ya no se achica con cada opción nueva |

F y Back son los botones que saltan un evento, que en el mapa no hacían nada. Mientras se muestra una orden o la fase enemiga también muestran o esconden la zona. No chocan: durante un evento la zona no se ve y el botón lo salta. Arrastrar con la rueda sigue moviendo la cámara.

## Qué casillas marca

La unión de lo que puede atacar cada enemigo desde donde puede detenerse, con todas las armas que puede usar.

- **Incluye las casillas a las que puede entrar.** El alcance de una unidad las pinta de otro color, pero ahí también se puede recibir un ataque.
- **No cuentan** los dormidos ni los demás que no podrán actuar en su fase por su estado, los que no tienen un arma que puedan usar, los que solo llevan bastones, ni los ejércitos neutrales o aliados. Un enemigo silenciado no cuenta con su magia, pero sí con sus otras armas.
- **Quien cuida un castillo** ataca desde ahí y a quien esté en la puerta. Las reglas también lo dejan salir y atacar, pero la IA del original nunca lo hace.
- **La casilla del castillo del jugador** se marca si algún enemigo llega a la puerta con un arma de alcance 1, porque desde ahí puede asaltar a quien lo cuide.
- **Quien puede usar un arma de 10 casillas** no se mueve, igual que en su alcance.

**Mientras se da una orden.** Al elegir una unidad, la zona se calcula sin ella, porque al irse deja libre el camino que cerraba. Con su menú abierto, se calcula con la unidad en la casilla elegida.

**Límite.** Cada enemigo se calcula con los demás donde están ahora. En la fase enemiga se mueven uno por uno: si uno deja libre una casilla, o derrota a quien cerraba un camino, el siguiente podría llegar un poco más lejos. En las pruebas con el prólogo no ocurrió.

## Cuándo se ve

Mientras el jugador mira el mapa (al elegir, mover, en los menús sobre el mapa y en el pronóstico) mientras se muestra lo que hizo una orden y durante la fase enemiga. No se ve en un evento, en el castillo, en la ciudad ni al terminar la batalla. Va debajo del alcance, la ruta, las unidades y el cursor.

Solo el botón la muestra o la esconde de a poco, y mientras tanto sigue al día. Al empezar un evento, abrir el castillo o apagar la opción se va en ese mismo cuadro, y al volver aparece completa.

Empieza escondida en cada partida, y lo que elige el botón vale hasta salir de ella: no se guarda. Apagar y encender la opción la deja escondida. Como encenderla no muestra nada, *Options* dice debajo de la lista qué botón la muestra.

## Durante una orden y la fase enemiga

La zona es la de las unidades como se ven en ese momento. Mientras un enemigo camina, sigue contando donde estaba. Al llegar, cuenta desde su casilla nueva. Una unidad del jugador que camina no cierra el paso hasta llegar, igual que al elegir adónde va. Quien cae deja de contar cuando desaparece del mapa.

Las reglas dan de una vez la batalla después de cada orden, y el juego muestra lo que pasó paso a paso. `BattleOnMap.After`, en `Fe4.Core`, aplica un evento a la batalla que se ve: solo posiciones, estados, casillas del mapa y dueños de castillos, que es de lo que depende la zona. Al terminar cada orden se vuelve a usar la batalla completa. Lo que pasa dentro de un castillo no trae la zona, porque al dar esa orden no estaba a la vista.

La zona se calcula a lo más una vez por cuadro. Muchos enemigos pueden terminar su orden en el mismo cuadro, si no se mueven, y calcular la de cada uno frenaría el juego.

Enfoques que se compararon:

1. **Aplicar cada evento a la batalla que se ve (elegido).** La zona cambia justo cuando el enemigo llega o cae.
2. **Actualizarla solo al terminar cada orden.** No necesita nada nuevo en `Fe4.Core`, pero durante todo un combate quedaría la zona de donde estaba el enemigo.
3. **Leer las posiciones de los sprites.** Haría que `game` arme una batalla con lo que dibuja, y no sabría de estados ni de dueños de castillos. Se usa en las pruebas, como segunda forma de obtener lo mismo.

## Enfoques

1. **Calcular la unión en `Fe4.Core` cada vez que cambia la batalla que se muestra (elegido).** Es una sola función, `DangerZone.Of`, y no guarda nada.
2. **Mantener la zona al día por enemigo.** Sería más rápido, pero hay que saber a quiénes afecta cada cambio, y un error mostraría una casilla segura que no lo es.
3. **Que `game` junte el alcance de cada enemigo.** Dejaría en `game` reglas como quién cuenta y qué pasa en las puertas.

## *Options* en el título

Reemplaza lo que dejó [terminar el turno automáticamente](2026-12-29-terminar-el-turno-solo.md), donde el emblema se achicaba. Se ven 7 filas y la línea que dice qué botón muestra la zona, que es lo que cabe con el emblema en su tamaño, y el resto aparece al bajar o con la rueda. Al cambiar un valor, la lista queda donde estaba, para que el mouse siga sobre la misma fila. En el mapa nada cambia: ahí caben 13.

## Marcar enemigos sueltos (DAN-194)

El jugador marca uno o varios enemigos y ve solo lo que ellos pueden atacar. El original no tiene nada parecido. Es parte de la misma opción, *Danger zone*: apagada, nada cambia.

### Qué hacen los Fire Emblem modernos

| Juego | Qué se encontró | De dónde sale |
| --- | --- | --- |
| Awakening | Un botón muestra u oculta el área de peligro | [Manual de Nintendo](https://www.nintendo.com/eu/media/downloads/games_8/emanuals/nintendo_3ds_2/fire_emblem__awakening_1/ElectronicManual_Nintendo3DS_FireEmblemAwakening_EN.pdf), que lo llama *Show / Hide Danger Area* |
| Fates | X con el cursor sobre un enemigo muestra u oculta la zona de ataque | Una guía de [SuperCheats](https://www.supercheats.com/fire-emblem-fates/walkthrough/tips-and-tricks), leída solo en el resumen del buscador |
| Three Houses | A sobre un enemigo marca su alcance y le pone una señal amarilla; otra vez A lo quita. ZR muestra la de todos | Respuestas en el foro [Serenes Forest](https://forums.serenesforest.net/topic/88769-follow-up-attacks-and-else/), leídas solo en el resumen del buscador |
| Engage | A sobre un enemigo muestra su zona en rosado, y ZL la de todos en morado | Guía de [GameFAQs](https://gamefaqs.gamespot.com/switch/380177-fire-emblem-engage/faqs/80313/battle-basics), leída solo en el resumen del buscador |

**Sin comprobar:** no se jugó ninguno. No se encontró una fuente que diga si las marcas pasan de un turno a otro, cómo se combinan con la zona de todos ni cómo se quitan todas de una vez. Lo primero lo decidió el autor.

Se toma de ellos: que cada marca se ponga y se quite con el mismo botón, una señal sobre el enemigo marcado, y otro color para su zona.

### Decisiones del autor

Tomadas el 30 y el 31 de diciembre de 2026. Las tres últimas, sobre un prototipo.

| Tema | Decisión |
| --- | --- |
| Cómo empieza | Sin ninguna zona a la vista |
| Fase enemiga | La zona de los marcados sigue visible y al día |
| De un turno a otro | Las marcas se conservan |
| Con qué botón | El mismo de la zona: F, Back o clic con la rueda. Con el cursor sobre un enemigo lo marca o desmarca; en otro lugar muestra u oculta la zona de todos. Elegir a un enemigo muestra su alcance, sin marcarlo |
| Cómo se distinguen | Un círculo naranja con "!" sobre el enemigo, y su zona naranja con rayas en el otro sentido |
| Con la zona de todos | Se ven las dos, y lo que alcanzan los marcados queda naranja. Ocultar la de todos no quita las marcas |
| Quitarlas todas | *Clear marks*, en el menú del mapa, que aparece solo si hay alguna |

Se descartó marcar al elegir al enemigo, como en Three Houses: funciona con un dedo, pero mirar un alcance dejaría una marca. En un teléfono hará falta un botón en pantalla, que queda para DAN-77.

Se marca con el cursor libre, mirando un alcance o eligiendo adónde va una unidad. En los menús, el pronóstico y la fase enemiga no hay cursor sobre el mapa, y el botón es siempre el de la zona de todos.

### Quién puede tener una marca

Cualquier enemigo del jugador que esté en el mapa, también si ahora no puede atacar.

- **Si se duerme, o se queda sin un arma que pueda usar,** conserva la marca, sin zona. La zona vuelve cuando pueda atacar otra vez.
- **Si cae, se va, lo capturan o deja de ser enemigo,** pierde la marca, y no la recupera aunque vuelva.
- **Si entra a un castillo,** la conserva, pero no se ve mientras esté adentro.

Las marcas no se guardan con la partida, igual que la zona: cargar una empieza sin ninguna, y el formato no cambia. Apagar la opción las quita.

### Cómo funciona

`EnemyMarks`, en `Fe4.Core`, sabe a quién se puede marcar, quién pierde la marca y qué zona suman. `game` guarda las marcas de la partida y las dibuja. Usa la misma batalla que la zona de todos, así que se actualiza en los mismos momentos y se ve en los mismos lugares. Se calcula a lo más una vez por cuadro, y solo si cambió la batalla o una marca. Si también se ve la de todos, el alcance de cada enemigo se calcula una sola vez: la de todos es la de los marcados más la del resto. La zona de los marcados aparece y se va de inmediato.

Enfoques que se compararon:

1. **Un conjunto de marcas en `Fe4.Core`, y la unión de sus zonas (elegido).** Reutiliza las reglas de `DangerZone` y se prueba sin el juego.
2. **Guardar la marca en cada unidad de la batalla.** Se borraría sola cuando la unidad cae, pero la batalla se guarda con la partida y cambiaría el formato, por algo que no es parte de las reglas.
3. **Guardar las marcas en los sprites.** No necesita limpiarlas, pero dejaría en `game` quién es enemigo, y los sprites se crean de nuevo en algunos eventos.
