# Alcance y rutas de movimiento

[DAN-60](https://linear.app/daniel-villasenor/issue/DAN-60) · Aprobado el 24 de diciembre de 2026.

## Objetivo

Calcular en `Fe4.Core` a qué casillas puede ir una unidad, por qué ruta y qué puede atacar desde ellas. Lo usarán el juego, el segundo movimiento de `Canto` y la IA.

## Cómo es el original

**Movimiento.** Cada punto de movimiento vale 10 décimas. Entrar a una casilla cuesta entre 7 y 70 décimas según el terreno y el tipo de movimiento de la clase, y hay terrenos prohibidos. La unidad puede gastar todo lo que tiene. Se avanza en cuatro direcciones, nunca en diagonal.

**Qué estorba.**

| En la casilla hay | Pasar | Detenerse |
| --- | --- | --- |
| Una unidad propia o aliada | Sí | No |
| Una unidad enemiga o neutral | No | No |
| El borde del mapa: primera y última fila y columna | No | No |
| Alguna zona cerrada, solo para el jugador | Sí | No |

La casilla de partida no se revisa: una unidad puede empezar en un terreno prohibido para ella, como un Brigand del prólogo que parte sobre un acantilado.

**Ataque.** Cuentan todas las armas que la unidad puede usar, no solo la equipada. Desde cada casilla donde puede detenerse, incluida la suya, se marcan las casillas a distancia 1 o 2 que alcanzan sus armas. No se marcan las casillas por las que puede pasar ni el borde del mapa. Los bastones no cuentan.

**Armas de 10 casillas.** Quien puede usar una no se mueve. Se marcan las casillas a distancia 3 a 10, sin importar el terreno ni las unidades. Las de distancia 1 y 2 dependen de los alcances mínimo y máximo de cada arma que puede usar:

- Un arma de alcance 1–10 marca la distancia 1, pero no la 2, aunque el original sí permite atacar ahí al elegir el blanco. Se conserva: este cálculo dice qué se marca, y la lista de blancos usa el alcance del arma.
- Una de 3–10 no marca ninguna de las dos.

**`Canto`.** Después de actuar, la unidad se mueve otra vez con lo que le quedaba en la casilla donde se detuvo. En ese segundo movimiento no se marcan casillas de ataque ni se aplica la regla de las armas de 10 casillas.

**Ruta.** Desde el destino se retrocede siempre a la casilla vecina con más movimiento restante. Si hay empate, el original elige según el cuadro en que se presionó A.

## Alternativas

| Opción | A favor | En contra |
| --- | --- | --- |
| **A. Un cálculo con todo el resultado (elegida)** | Alcance, ataque y ruta salen de los mismos números y no se contradicen. | Entrega más de lo que a veces se necesita. |
| B. Una función para cada pregunta | Cada una es más simple. | Repite el cálculo, y dos respuestas podrían no coincidir. |
| C. Copiar las tablas de memoria del original | Se compara directo con el emulador. | Arrastra los límites y los códigos de la SNES. |

## Diseño

**Consulta.** Recibe el campo de batalla, la unidad y las tablas de terreno y de sangre sagrada. Para `Canto` recibe además el movimiento restante. No cambia el campo de batalla.

**Resultado.** Responde:

- si la unidad puede detenerse en una casilla;
- cuánto movimiento le queda en cada casilla por la que puede pasar, en décimas;
- qué casillas puede atacar;
- si puede moverse, es decir, si puede entrar a alguna casilla vecina abierta. Como en el original, una vecina ocupada por un aliado cuenta;
- la ruta hasta un destino, de la primera casilla a la última. Quedarse en su lugar es una ruta vacía. Pedir un destino donde no puede detenerse es un error que nombra la unidad y la casilla.

**Empates.** La ruta retrocede primero hacia arriba, luego abajo, izquierda y derecha. Es una de las dos opciones del original y da siempre el mismo camino.

**Zonas.** El mapa de batalla pasa a guardar las zonas de cada casilla, y el campo de batalla, cuáles están abiertas. Al comenzar están todas cerradas. El prólogo no tiene ninguna.

## Cómo se comprueba

1. Pruebas sin ROM: terreno intransitable, partida desde terreno prohibido, gasto exacto del movimiento, paso entre aliados, bloqueo por enemigos y neutrales, bordes, zonas cerradas para el jugador y no para los demás, Leg Ring, cada alcance de arma, armas de 10 casillas, `Canto`, rutas y empates.
2. En Mesen, con la ROM japonesa y en el primer turno del prólogo, se comparan con la memoria del juego todas las casillas del alcance de Sigurd y de Arden, que va a pie: movimiento restante y ataque. Arden empieza dentro del castillo, donde no puede moverse, así que se compara también al salir a la puerta. Se agregan algunos enemigos, para cubrir los alcances 2 y 1–2 y la partida desde un acantilado.
3. `tools/check.sh` sin errores.

## Fuera de alcance

- La lista de blancos de un arma al atacar (DAN-61).
- Mostrar el alcance en pantalla y elegir un destino.
- Mover la unidad, gastar su turno y decidir cuándo se activa `Canto` (DAN-62).
- Alcance de los bastones de estado de otro ejército (DAN-86).
- Abrir zonas durante un capítulo, que harán los eventos.
- Entrar y salir de castillos, y unidades ocultas o silenciadas.
