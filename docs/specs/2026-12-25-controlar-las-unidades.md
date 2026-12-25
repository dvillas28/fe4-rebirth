# Controlar las unidades

[DAN-73](https://linear.app/daniel-villasenor/issue/DAN-73) · 25 de diciembre de 2026.

## Objetivo

Jugar un turno completo en el mapa con mouse, teclado o control: elegir, mover, atacar, esperar y terminar el turno.

## Cómo es el original

- **Elegir.** A sobre una unidad muestra su alcance. Las de otros bandos solo se pueden mirar. Si la unidad no tiene a dónde ir, se abre su menú de inmediato.
- **Mover.** A en una casilla del alcance la hace caminar y abre su menú. El movimiento no es definitivo hasta elegir una acción.
- **Menú.** Solo tiene lo que se puede hacer. De lo que cubre este ticket, el orden es *Assault*, *Attack* y *Wait*.
- **Arma.** Una lista con los usos de cada una y su poder, acierto y evasión, comparados con los de la primera. Esos números no cuentan los apoyos y sí el terreno.
- **Blanco.** El cursor salta de un enemigo a otro. Con armas de alcance 1 o 2 los recorre en el sentido del reloj desde arriba. Con las de más alcance, fila por fila.
- **Pronóstico.** Dos ventanas en el lado opuesto al cursor: vida, poder, defensa y acierto. No muestra el daño final. Quien no puede atacar tiene guiones en su poder.
- **Volver.** B retrocede un paso. Desde el blanco vuelve al menú, no a la lista de armas.
- **Canto.** Quien puede moverse de nuevo no puede renunciar: B lo deja donde está y abre su menú, que solo tiene *Wait*.
- **Menú del mapa.** A en una casilla vacía, o Select. La última de sus siete opciones termina el turno.

Fuente: capítulos 9 y 10 de la guía del desensamblado, `engine/menus/battle_forecast.asm`, `item_list.asm` y `engine/map/map_cursor.asm`.

## Decisiones del autor

Tomadas sobre una maqueta jugable.

- El pronóstico va en dos ventanas al costado. Una barra abajo queda como alternativa en las opciones.
- Un clic en el enemigo basta para atacar: el juego elige la casilla que gasta menos movimiento.
- El pronóstico puede decir el daño y en cuánto queda la vida. Se adelantó desde DAN-98.
- Los menús se abren junto a la unidad y la ruta se dibuja antes de caminar. El original no hace ninguna de las dos.
- Volver desde el menú deshace el movimiento y deja la unidad elegida. En el original queda sin elegir.

El daño y la vida que queda vienen apagados, como pide `SPEC.md` para toda comodidad. Se activan en *Options*, y la elección se guarda.

## Alternativas

**Quién sabe qué se puede hacer**

| Opción | A favor | En contra |
| --- | --- | --- |
| `game` prueba órdenes y mira si fallan | Sin código nuevo en las reglas | Gasta azar, y elegir la casilla sería una regla en `game` |
| `Fe4.Core` responde qué ataques hay (elegida) | Se prueba sin Godot y servirá para la IA | Repite las condiciones de `BattleRunner` |

Para que las dos no se separen, una prueba da todas las órdenes posibles y compara las que acepta `BattleRunner` con las ofrecidas.

**Cómo conviven los dos controles**

| Opción | A favor | En contra |
| --- | --- | --- |
| Un modo que se elige | Cada uno queda más simple | El ticket pide no tener que cambiar una opción |
| Un solo flujo (elegida) | Se decide con lo que se toca: una casilla sigue el camino clásico y un enemigo, el directo | Un enemigo alcanzable nunca es solo para mirar |

## Diseño

**`Fe4.Core`**

- `UnitChoices`: el alcance de una unidad, dónde puede terminar, qué ataques tiene desde una casilla y, por cada arma, el que gasta menos movimiento contra un enemigo. Con el mismo gasto, el de menos pasos. El pronóstico se abre con el que gasta menos de todos, y si empatan, con el arma equipada. Un asalto solo se usa con las armas que no llegan de otra forma.
- `BattleForecaster.WeaponNumbersOf`: los números de la lista de armas.
- `BattleForecast.HpLeft`: la vida que queda si el otro acierta todos sus ataques, sin críticos ni habilidades. Cada lado se calcula por separado: el del atacante cuenta el contraataque aunque el rival pueda caer antes.

**`game`**

- `BattleSession` guarda la batalla y ejecuta las órdenes.
- `BattleControl` sabe qué se espera del jugador (`BattleStep`) y convierte lo que hace en órdenes.
- `BattlePlayback` muestra cada suceso. Aceptar o volver lo acorta. La subida de nivel espera al jugador.
- `RangeOverlay` dibuja el alcance y la ruta. Las unidades caminan y se ponen grises con las imágenes y colores extraídos.
- `GameSettings` guarda las opciones en la carpeta del usuario.

El clic y el arrastre comparten botón: arrastrar mueve la cámara y no cuenta como clic. Con un menú abierto, la cámara queda quieta y un clic fuera equivale a volver.

## Fuera de alcance

- La IA (DAN-67): los otros bandos terminan su fase sin actuar.
- Entrar al castillo, guardarlo y conquistarlo (DAN-69). Mientras tanto nadie puede terminar en la puerta del castillo propio, y el alcance no la marca.
- Las escenas de batalla (DAN-72), los sonidos y el estilo visual definitivo (DAN-70).
- El crítico y los avisos en el pronóstico (DAN-98).
- Las demás opciones de los menús.

El azar empieza siempre igual, como al encender la consola.
