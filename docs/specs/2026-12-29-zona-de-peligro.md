# Mostrar la zona de peligro, como opción (DAN-158)

El plan va en la descripción del PR. Los cambios del 30 de diciembre (DAN-197) ya están incluidos: la zona empieza escondida y sigue visible en la fase enemiga.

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
| Enemigos sueltos | Se deja para después. Elegir uno ya muestra su alcance |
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

DAN-194 puede usar lo mismo: la batalla que se ve ya sirve para `DangerZone.Of` con un solo enemigo.

## Enfoques

1. **Calcular la unión en `Fe4.Core` cada vez que cambia la batalla que se muestra (elegido).** Es una sola función, `DangerZone.Of`, y no guarda nada.
2. **Mantener la zona al día por enemigo.** Sería más rápido, pero hay que saber a quiénes afecta cada cambio, y un error mostraría una casilla segura que no lo es.
3. **Que `game` junte el alcance de cada enemigo.** Dejaría en `game` reglas como quién cuenta y qué pasa en las puertas.

## *Options* en el título

Reemplaza lo que dejó [terminar el turno automáticamente](2026-12-29-terminar-el-turno-solo.md), donde el emblema se achicaba. Se ven 7 filas y la línea que dice qué botón muestra la zona, que es lo que cabe con el emblema en su tamaño, y el resto aparece al bajar o con la rueda. Al cambiar un valor, la lista queda donde estaba, para que el mouse siga sobre la misma fila. En el mapa nada cambia: ahí caben 13.
