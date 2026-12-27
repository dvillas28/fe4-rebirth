# Experiencia y subida de nivel

[DAN-92](https://linear.app/daniel-villasenor/issue/DAN-92) · 25 de diciembre de 2026.

## Objetivo

Dar en `Fe4.Core` la experiencia de cada combate y subir de nivel, con las reglas y el azar del original.

## Cómo es el original

**Cuánto vale**

| Caso | Experiencia |
| --- | --- |
| Golpe acertado | 10 + nivel del rival − nivel propio |
| Derrota | 30 + 2 × (nivel del rival − nivel propio) |

- El resultado queda entre 0 y 100.
- En un combate cuenta solo el último golpe acertado. No se suman.
- Fallar, un golpe anulado por `Pavise` y `Hel` no dan nada.
- `Paragon`, del personaje o de un objeto que lleve, la duplica, hasta 100. Un objeto que se obtiene al vencer se entrega después y no ayuda en ese combate.

**Quién la recibe.** Las unidades vivas del jugador, ataquen o se defiendan, con nivel menor que 30. No la reciben los aliados, los enemigos ni los jefes con linaje.

**Subir de nivel.** Se sube al juntar 100 y se conserva el resto. Al llegar a 30 no sobra nada, y lo ganado se recorta a lo que faltaba. En una acción se sube como máximo un nivel.

**Estadísticas**

- El crecimiento es el del personaje más el de cada linaje, doble si es mayor.
- Se tira un número por estadística en este orden: HP, fuerza, magia, habilidad, velocidad, suerte, defensa y resistencia. Se gasta aunque el resultado ya se sepa.
- Con un crecimiento de 100 o más, un punto es seguro y lo que pasa de 100 es la probabilidad de otro. El máximo es 2.
- Los topes son de lo propio del personaje, sin su clase: 80 de HP, 30 de suerte y 15 en las demás.
- Sube el HP máximo, no el actual.

Cuando una estadística gana 2 puntos y solo le cabía 1, el original muestra 2 y guarda 1. Aquí el suceso informa lo que se ganó de verdad.

## Alternativas

| Opción | A favor | En contra |
| --- | --- | --- |
| **A. Darla al terminar el combate, dentro de la misma orden (elegida)** | Los números al azar salen en el orden del original, y la pantalla recibe todo junto. | La orden de atacar hace una cosa más. |
| B. Una orden aparte para reclamarla | Separa el combate de la subida. | Quedarían estados a medias, y otra orden podría gastar azar entre ambos. |
| C. Darla en cada golpe | Parece más directa. | No es el original: cuenta solo el último, y un nivel nuevo cambiaría el resto del combate. |

## Diseño

**Regla.** `Experience`, en `Rules/Experience.cs`, calcula lo que vale un golpe y se lo da a la unidad. `Fight` recuerda el valor del último golpe acertado de cada lado. `BattleRunner` lo entrega, primero al atacante, después de contar la derrota y antes de dar el objeto.

**Estado.** `BattleUnit.Experience`. Al subir cambian `Level` y `PersonalStats`.

**Sucesos.** `ExperienceGained`, con lo ganado, y `LevelGained`, con el nivel nuevo y lo que subió cada estadística.

## Cómo se comprueba

1. Pruebas sin ROM de cada valor, del orden de las tiradas, de los topes, del nivel 30, de un crecimiento de 100 o más, de los linajes y de `Paragon`.
2. En Mesen, con la ROM japonesa: combates del prólogo y miles al azar. Se comparan la experiencia, el nivel, las estadísticas y cómo queda el generador de azar.
3. `tools/check.sh` sin errores.

## Fuera de alcance

- Promoción de clase, y experiencia por bastones, baile o ayuda.
- La arena.
- Mostrar la experiencia y la subida en pantalla (DAN-73).
- Contar las subidas para la evaluación del final del juego.
- Los hijos de la segunda generación, cuyos crecimientos salen de sus padres.
