# Estado del campo de batalla y estadísticas

[DAN-54](https://linear.app/daniel-villasenor/issue/DAN-54) · Aprobado el 24 de diciembre de 2026.

## Objetivo

Definir en `Fe4.Core` qué es una unidad en juego, qué es el campo de batalla y cuánto vale cada estadística. Movimiento, combate, turnos e IA se construyen sobre esto.

## Cómo es el original

Ninguna estadística final está guardada: se calcula cada vez que se consulta, como una base más un bono.

| Estadística | Base con estadísticas propias | Base de un enemigo genérico |
| --- | --- | --- |
| Fuerza, magia, habilidad, velocidad, defensa, resistencia | Clase + personal, hasta 30 | Clase + crecimiento × nivel / 100, sin tope |
| HP máximo | Personal, hasta 80 | Igual que las demás |
| Suerte | Personal | No tiene |
| Movimiento | El de la clase | El de la clase |

El bono viene del equipo, no tiene tope y vale para los dos tipos de unidad:

- **Anillos:** +5 a su estadística, o +3 al movimiento. Basta con llevarlos, y dos iguales no se acumulan.
- **Arma sagrada equipada:** los bonos de la fila de su linaje en la tabla de sangre sagrada.
- **Barrier Sword (バリアの剣) y Shield Sword (まもりの剣) equipadas:** +7 a resistencia y a defensa, respectivamente.

El rango de arma sale de la clase. Con sangre menor del tipo de arma sube un nivel; con sangre mayor pasa a ★. Si la clase no usa ese tipo de arma, la sangre no ayuda. El original revisa los linajes del último al primero y se detiene cuando uno menor llega a A, aunque quede uno mayor por revisar. Ese detalle se conserva.

Al comenzar, cada unidad equipa la primera arma de su inventario que puede usar. Un enemigo lleva también el ítem que suelta, si no está ya entre los suyos, y sus ítems no se gastan.

## Alternativas

| Opción | A favor | En contra |
| --- | --- | --- |
| **A. Estado inmutable (elegida)** | Rechazar una orden, cancelar un movimiento, guardar y probar jugadas de la IA no exigen deshacer nada. | Copia algunos objetos por orden. |
| B. Estado mutable | Más directo de escribir. | Es fácil dejar un cambio a medias. |
| C. Copiar la memoria del original | Facilita comparar con el emulador. | Arrastra los límites de la SNES. |

## Diseño

**Unidad en juego.** Tiene número propio, porque varios enemigos comparten personaje. Guarda personaje, clase, nivel, estadísticas personales, HP actual, ejército, casilla e inventario con los usos de cada ítem y cuál está equipado. También conserva si es líder, su IA y su formación, que ya vienen en los datos del capítulo.

**Mapa de batalla.** Tamaño y terreno de cada casilla.

**Campo de batalla.** Reúne mapa, ejércitos y unidades. Responde qué unidad ocupa una casilla y qué relación hay entre dos ejércitos. Cambiar una unidad devuelve un campo nuevo. Rechaza dos unidades en una casilla, unidades fuera del mapa y ejércitos inexistentes.

**Estadísticas.** Entregan base y bono por separado, como la ficha del original, y el total. Los enemigos no tienen suerte: el resultado es nulo, no cero. La ficha del original escribe 0. Amplían el `UnitStats` actual, que solo calcula el HP máximo.

**Inicio.** El campo de batalla se arma con las tablas del juego, el capítulo y el mapa de batalla.

**Sangre sagrada.** Un extractor nuevo escribe `extracted/holy-blood.json`: para cada uno de los 13 linajes, su tipo de arma, su arma sagrada, los bonos de crecimiento y los del arma.

Los hijos de la segunda generación dan un error que indica que se harán en M5.

## Cómo se comprueba

1. Pruebas sin ROM: topes, redondeo, anillos, arma sagrada, rangos con sangre menor y mayor, equipo inicial y cada rechazo del campo de batalla.
2. Los valores de la tabla de sangre sagrada, comparados uno por uno con el desensamblado.
3. Las fichas de Sigurd, Gandolf y un enemigo genérico del prólogo, comparadas con la ROM japonesa en Mesen. Gandolf lleva un Skill Ring, así que comprueba también el bono.
4. Las 37 unidades iniciales del prólogo se cargan sin errores.
5. `tools/check.sh` sin errores.

Valores que se esperan en la ficha, calculados con los datos ya extraídos:

| Unidad | HP | Fue | Mag | Hab | Vel | Def | Res | Sue |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Sigurd, nivel 5 | 35 | 14 | 0 | 11 | 12 | 9 | 3 | 7 |
| Gandolf, nivel 20 | 60 | 17 | 0 | 11 + 5 | 18 | 16 | 5 | – |
| Barbarian, nivel 1 | 36 | 5 | 0 | 0 | 7 | 5 | 0 | – |

## Fuera de alcance

- Extraer el terreno de cada casilla (DAN-85, que bloquea DAN-60). Aquí el mapa se prueba con datos armados a mano.
- Turnos y órdenes (DAN-62), azar (DAN-55), experiencia y subida de nivel (DAN-61).
- Estados como silencio o sueño, dinero, amor y unidades dentro de castillos. Cada uno se agrega con la regla que lo usa.
- Cambios en la pantalla del juego.
