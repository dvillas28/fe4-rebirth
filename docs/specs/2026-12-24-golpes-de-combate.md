# Golpes de un combate

[DAN-91](https://linear.app/daniel-villasenor/issue/DAN-91) · 24 de diciembre de 2026.

## Objetivo

Agregar en `Fe4.Core` la orden de atacar y resolver el combate golpe por golpe, con las habilidades y el azar del original.

## Cómo es el original

**Orden de los golpes**

1. Empieza el atacante. Quien tiene `Vantage` y la mitad de su HP o menos se adelanta. Si ambos cumplen, va primero el lado del jugador.
2. Cada lado tiene su turno de golpes.
3. Con `Pursuit` y más velocidad de ataque, un lado tiene otro turno.
4. Con `Accost` y 25 de HP o más, un lado puede repetir todo desde el paso 2, y empieza él. Se prueba primero con el atacante. El combate no se repite más si la lista de golpes del original ya tiene 40 entradas, que incluyen los avisos de habilidades.

El combate termina cuando alguien queda sin HP.

**Cada golpe**, en este orden: acertar, `Pavise`, gastar el arma, robar, `Wrath`, crítico, daño, y el efecto del arma.

**Habilidades**

| Habilidad | Probabilidad | Efecto |
| --- | --- | --- |
| `Astra` | Habilidad | Cinco golpes, o diez con un arma *Brave* |
| `Luna` | Habilidad | Acierta siempre e ignora la defensa |
| `Sol` | Habilidad | Acierta siempre y recupera el daño, aunque el rival tuviera menos HP |
| `Holy`, `Darkness` | Habilidad | +20 de ataque y defensa hasta el siguiente turno de golpes |
| `Adept` | Velocidad de ataque + 20 | Dos golpes. No se suma a *Brave* ni se prueba con `Astra` |
| `Accost` | HP / 2 + diferencia de velocidad de ataque | Repite el combate |
| `Miracle` | Siempre | Con 10 de HP o menos, resta (11 − HP) × 10 a la probabilidad del rival. Requiere haber recibido en ese turno un golpe que lo dejó así |
| `Pavise` | Nivel | Anula el golpe. No sirve contra `Hel` ni las armas que drenan |
| `Critical` | Habilidad | Dobla el ataque, no el daño |
| `Wrath` | Siempre, con HP hasta la mitad más 1 | Crítico seguro |
| `Nihil` | Siempre | Impide al rival las cinco primeras y los críticos |
| `Steal` | Siempre que acierta | Se lleva todo el oro. Guarda hasta 50000 |
| `Canto` | Siempre | Después de atacar, el atacante se mueve con lo que le quedaba. No puede volver a atacar, y nada más ocurre hasta que termina de moverse |

Las cinco primeras necesitan una espada, se prueban en ese orden y solo cuenta la primera que funciona. Ambos lados las prueban en cada turno de golpes, pero las tres primeras solo sirven a quien golpea.

**Armas**

| Arma | Efecto |
| --- | --- |
| Las que drenan | Recupera el HP que perdió el rival |
| Las que causan un estado | Probabilidad de 30 − resistencia. Dura de 4 a 6 turnos |
| `Hel` | Deja al rival con 1 de HP |

**Desgaste.** Solo se gastan las armas de los personajes del jugador, un uso por golpe acertado. Al llegar a 0, el arma pasa a ser la versión rota de su tipo y rango, y no golpea más en ese combate. Un tomo agotado además deja de estar equipado.

**Al vencer.** El personaje del jugador suma una victoria, y su arma, una muerte, hasta 100. También recibe el objeto que suelta el enemigo, aunque este no lo lleve. Cada uno de esos objetos existe una sola vez: si el jugador ya lo obtuvo, no se entrega de nuevo. Varios personajes comparten uno, como Duvall y Travant. El vencido con `Escape` huye, el que tiene la habilidad de prisionero queda capturado y los demás mueren.

**Asalto a un castillo.** El juego acerca una casilla al atacante, así que se pelea a distancia 1 y no a 0, como decía el [spec del pronóstico](2026-12-24-pronostico-de-combate.md). Un arco que solo alcanza 2 casillas no sirve para asaltar ni para responder. Puede atacar desde la puerta, sin asalto.

**Errores del original que se conservan**, porque cambian el resultado con el mismo azar:

- Un ladrón que no encuentra oro usa `Wrath` y el HP del rival en lugar de los suyos.
- Un arma de estado siempre funciona contra quien tiene más de 30 de resistencia.
- Un arma de estado gasta números al azar aunque el rival ya haya sido vencido.

**Error que no se conserva:** el juego se congela si alguien con `Adept` tiene una velocidad de ataque menor que −20. Aquí `Adept` no funciona y no gasta azar.

**Prisionero vencido con un arma de estado.** El original lo lleva al castillo, pero el estado del arma puede reemplazar la marca de prisionero, y según el desensamblado solo libera a quien la tiene. Aquí se informa la captura. Qué pasa al liberar el castillo se resuelve en DAN-69.

## Alternativas

| Opción | A favor | En contra |
| --- | --- | --- |
| **A. Resolver todo el combate y devolver los sucesos (elegida)** | Una orden, un resultado. La pantalla anima los sucesos a su ritmo y la IA usa lo mismo. | La pantalla no puede interrumpir un combate. El original tampoco lo permite. |
| B. Una orden por golpe | La pantalla avanza sola. | El estado guardaría combates a medias, y otra orden podría colarse entre dos golpes. |
| C. Copiar la lista de golpes del original | Se compara directo. | Son bytes pensados para su animación y no dicen cosas como el oro o el arma rota. |

## Diseño

**Orden.** `AttackOrder` lleva la unidad, el destino, el arma, el rival y si es un asalto. Una orden inválida se rechaza sin mover a nadie ni gastar azar.

**Regla.** `Fight` recibe el estado y el pronóstico, y devuelve a ambas unidades y los sucesos. `BattleRunner` mueve, equipa, aplica la derrota, entrega el objeto y da paso a `Canto`. Mientras una unidad tenga pendiente su segundo movimiento, rechaza cualquier orden que no sea terminarlo.

**Estado.** `BattleState.TakenDrops` guarda qué objetos únicos ya obtuvo el jugador. Los identifica `CharacterData.DropId`, porque dos objetos distintos pueden ser del mismo tipo.

**Sucesos.** Inicio del combate con su pronóstico, habilidad de espada, golpe, robo, arma rota, estado causado, derrota, objeto obtenido y `Canto`.

**Datos.** Se extrae en qué se convierte cada objeto al romperse, y el objeto que sueltan los jefes con estadísticas propias. La habilidad que se llamaba `PowerOfWill` es `PrisonerOfWar`: la abreviatura del desensamblado es de prisionero de guerra.

## Cómo se comprueba

1. Una prueba sin ROM por cada habilidad, efecto y orden inválida.
2. Los datos nuevos se comparan completos con el desensamblado.
3. En Mesen, con la ROM japonesa: ocho combates del prólogo y miles al azar. Se comparan los golpes en orden, el HP que quita cada uno, el estado final del generador de azar y cómo queda cada unidad.
4. `tools/check.sh` sin errores.

## Fuera de alcance

- Experiencia (DAN-92).
- Elegir el objetivo y animar el combate en pantalla (DAN-73).
- Elegir qué hacer cuando el vencedor ya lleva muchos objetos: aquí el objeto se agrega.
- Las derrotas propias de un capítulo, como el jefe que sigue en el mapa o los prisioneros que mueren en el capítulo 11.
- Atacar desde la puerta del castillo propio, que se rechaza hasta que existan los castillos (DAN-69).
