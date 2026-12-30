# Marcar quién puede hablar con quién, como opción (DAN-161)

El plan va en la descripción del PR.

## Qué hace el original

Dice con quién quiere hablar cada personaje en su ficha y en la lista de unidades, y solo de las conversaciones que el personaje tiene pendientes. En el mapa no marca nada. Esto es una comodidad: viene apagada y, mientras lo esté, el mapa se ve igual que antes.

## Decisiones del autor

Tomadas el 29 de diciembre de 2026, sobre un prototipo en el juego.

| Tema | Decisión |
| --- | --- |
| Cómo se ve | Un globo blanco con tres puntos sobre quien puede empezar. Con el cursor encima, o al elegirlo, se vuelve dorado y una flecha dorada señala al otro. Se descartaron el globo del menú de opciones del original, que de lejos casi no se nota, y un anillo, que se confunde con el cursor |
| Conversaciones de un evento | También se marcan, desde que los dos están en la batalla |
| Con quién | Se señala al otro sea del ejército que sea. Dentro de un castillo, la marca va sobre el castillo. Fuera de la pantalla, la ventana de la unidad dice con quién puede hablar |
| Nombre | *Talk markers*, en *Options*, justo debajo de *Danger zone*. En la ventana, *Can talk to Sigurd* |

## Cuáles son en el prólogo

| Conversación | Clase | Aparece | Desaparece |
| --- | --- | --- | --- |
| Azel → Sigurd y Lex → Sigurd | Pendiente del personaje | Turno 2, al llegar | Al hablar, o si falta uno de los dos |
| Quan → Sigurd y Ethlyn → Sigurd | Pendiente del personaje | Turno 3, al llegar | Igual |
| Sigurd → Arvis | Del capítulo | Cuando llega Arvis, después de tomar Yngvi | Al hablar, porque Arvis se va. Él también puede empezarla en su fase |

La de Quan y Ethlyn en el castillo no cuenta: ocurre sola al entrar, y nadie elige *Talk*.

## Cuáles se marcan

`PossibleTalks.Of` devuelve quién puede empezar, con quién y si es del capítulo. Solo quien puede empezar lleva globo. El cursor sobre quien no puede empezar vuelve dorados los globos de quienes pueden hablarle, sin ninguna flecha. Si puede hacer las dos cosas, como Sigurd cuando llega Arvis, se ven los globos dorados y la flecha. Varios dentro del mismo castillo comparten el lugar, y el dorado va adelante.

- **Siguen marcadas** aunque quien empieza ya haya actuado, duerma o esté lejos, porque puede hacerlo en otro turno. También si uno está dentro de su castillo, del que puede salir.
- **No se marcan** las que ya ocurrieron, las de quien murió o se fue, las de un prisionero o alguien encerrado en un castillo ajeno, ni las que solo puede empezar otro ejército.

## Cuándo se ven

Mientras el jugador mira el mapa, igual que la zona de peligro. No se ven mientras se muestra lo que hizo una orden, en un evento, en la fase enemiga, en el castillo, en la ciudad ni al terminar la batalla. Van sobre las unidades y debajo del cursor. No usan ningún botón.

## Enfoques

1. **Preguntar por cada pareja a la misma regla que acepta *Talk* (elegido).** `EventRunner.CanTalk` ya decide las dos clases, así que la marca no puede decir otra cosa.
2. **Extender `UnitSheet`.** Cambiaría la ficha, que es fiel al original y no incluye las del capítulo.
3. **Marcar solo a quien puede llegar en este turno.** Escondería justo lo que se busca: a quién conviene acercar.
