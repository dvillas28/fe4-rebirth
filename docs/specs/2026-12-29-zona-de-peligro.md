# Mostrar la zona de peligro, como opción (DAN-158)

El plan va en la descripción del PR.

## Qué hace el original

Muestra el alcance de una unidad a la vez, también el de un enemigo ([controlar las unidades](2026-12-25-controlar-las-unidades.md)). Nunca muestra el de todos juntos. Esto es una comodidad: viene apagada y, mientras lo esté, el mapa se ve igual que antes.

## Decisiones del autor

Tomadas el 29 de diciembre de 2026, sobre un prototipo en el juego.

| Tema | Decisión |
| --- | --- |
| Cómo se muestra | *Danger zone*, en *Options*, justo debajo de *Auto end turn*. Encendida, la zona empieza visible, y un botón la esconde o la muestra: F, Back o clic con la rueda |
| Enemigos sueltos | Se deja para después. Elegir uno ya muestra su alcance |
| Color | Violeta, con rayas y borde. Las rayas la distinguen del alcance de la unidad elegida aunque se confundan los colores |
| Quién cuenta | Todo enemigo que podría atacar, aunque espere sin moverse. Mostrar solo a los que se moverán revelaría sus planes |
| *Options* en el título | La lista se desplaza, y el emblema ya no se achica con cada opción nueva |

F y Back son los botones que saltan un evento, que en el mapa no hacían nada. Arrastrar con la rueda sigue moviendo la cámara.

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

Mientras el jugador mira el mapa: al elegir, mover, en los menús sobre el mapa y en el pronóstico. No se ve mientras se muestra lo que hizo una orden, en un evento, en la fase enemiga, en el castillo, en la ciudad ni al terminar la batalla. Va debajo del alcance, la ruta, las unidades y el cursor.

El botón vale hasta salir de la partida, y no se guarda. Apagar y encender la opción vuelve a mostrar la zona.

## Enfoques

1. **Calcular la unión en `Fe4.Core` cada vez que cambia la batalla que se muestra (elegido).** Es una sola función, `DangerZone.Of`, y no guarda nada.
2. **Mantener la zona al día por enemigo.** Sería más rápido, pero hay que saber a quiénes afecta cada cambio, y un error mostraría una casilla segura que no lo es.
3. **Que `game` junte el alcance de cada enemigo.** Dejaría en `game` reglas como quién cuenta y qué pasa en las puertas.

## *Options* en el título

Reemplaza lo que dejó [terminar el turno automáticamente](2026-12-29-terminar-el-turno-solo.md), donde el emblema se achicaba. Se ven 8 filas, que son las que caben con el emblema en su tamaño, y el resto aparece al bajar o con la rueda. Al cambiar un valor, la lista queda donde estaba, para que el mouse siga sobre la misma fila. En el mapa nada cambia: ahí caben 13.
