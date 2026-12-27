# Pronóstico de combate

[DAN-90](https://linear.app/daniel-villasenor/issue/DAN-90) · 24 de diciembre de 2026.

## Objetivo

Calcular en `Fe4.Core` lo que se muestra antes de atacar: daño, probabilidad de acertar, crítico y ataques de cada lado. No usa números al azar.

## Cómo es el original

**Armas.** El atacante usa la que elige. Una unidad del jugador responde con la que tiene equipada. Las demás responden con la primera de su inventario que alcance, aunque no puedan equiparla. Si ninguna alcanza, conservan la equipada.

**Espadas mágicas.** A distancia 2 o más, una espada como *Light Brand* pasa a ser el tomo que indica la ROM. De la espada solo quedan su efectividad, sus rasgos y su bono a la propia defensa.

**Valores.** Las estadísticas se calculan como si el arma ya estuviera equipada.

| Valor | Cálculo |
| --- | --- |
| Velocidad de ataque | Velocidad − peso. Puede ser negativa |
| Golpe | Precisión + 2 × habilidad, con mínimo 0 |
| Evasión | 2 × velocidad de ataque + suerte + terreno. Los enemigos genéricos no tienen suerte |
| Acertar | Golpe − evasión del otro, entre 0 y 100 |
| Poder | Poder del arma + fuerza, o + magia si es un tomo |
| Defensa | Resistencia contra un tomo, defensa contra lo demás |
| Daño | Poder − defensa del otro, entre 1 y 80 |

`Loptyr` reduce a la mitad el poder del rival, salvo que use `Naga`.

**Suman a golpe y evasión a la vez:**

| Causa | Bono |
| --- | --- |
| Tener ventaja en el triángulo de armas | 20 |
| Cada unidad propia o aliada con `Charm` a 3 casillas o menos | 10 |
| El amante, a 3 casillas o menos | 10 |
| El líder, a 3 casillas o menos | Según sus estrellas |
| Ser Sigurd, Seliph o líder de un grupo | Según las propias estrellas |

El líder del jugador es Sigurd o Seliph. El de otra unidad es el de su mismo ejército y plan. Un líder no recibe la ayuda de otro.

**Crítico.** Se usa la primera fila que corresponda:

| Causa | Probabilidad |
| --- | --- |
| Arma efectiva contra la clase del rival, si no se está dormido | 100 |
| Arma con 50 muertes o más, en personajes del jugador | Habilidad + muertes − 50 |
| `Critical` del personaje, la clase o el arma | Habilidad |

Al atacante se le suma además un solo bono, con tope de 100. Las otras unidades deben ser de su ejército:

| Causa, en orden | Bono |
| --- | --- |
| Trío que rodea al rival, atacando de cerca | 100 |
| Amante en una casilla vecina | 20 |
| Hermano en una casilla vecina | 20 |

**Ataques.** Cada lado ataca una vez, o dos con un arma *Brave*. Con `Pursuit` y más velocidad de ataque, repite. No ataca quien no tiene arma, no alcanza, está dormido, tiene un arma mágica y está en silencio, o defiende contra un arma que no admite contraataque.

**Asalto a un castillo.** El atacante está en la puerta, a dos casillas del defensor. El juego acerca una casilla al atacante, así que el combate se calcula a distancia 1. El terreno y las ayudas usan las casillas reales. Este párrafo decía distancia 0; se corrigió en DAN-91.

## Alternativas

| Opción | A favor | En contra |
| --- | --- | --- |
| **A. Un resultado con los valores de ambos lados (elegida)** | La pantalla y el combate leen los mismos números. Se compara valor por valor con el original. | Lleva valores que la pantalla no muestra. |
| B. Una función por valor | Cada una es corta. | Quien llama debe elegir bien el arma, la distancia y el orden de los pasos. |
| C. Simular el combate muchas veces | Incluye las habilidades al azar. | No es exacto, y el original no lo hace. |

## Diseño

**Datos.** `combat.json` guarda lo que no pertenece a un personaje, una clase o un objeto: debilidad de cada clase, triángulo de armas, bono por estrellas, hermanos, tríos y sus bonos de crítico. Lo escribe un extractor propio.

**Regla.** `BattleForecaster` recibe el estado, el atacante, el arma, el defensor y si es un asalto. Devuelve la distancia y los valores de cada lado, con el daño y los ataques ya calculados. No comprueba si el ataque se puede ordenar: eso lo hará la orden de atacar.

**Estado.** Un objeto guarda cuántas muertes lleva, y una unidad, quién es su amante. Hasta DAN-89 y DAN-91 nadie los cambia.

## Cómo se comprueba

1. Una prueba sin ROM por cada regla de las tablas.
2. Los datos se comparan completos con el desensamblado.
3. En Mesen, con la ROM japonesa: 10 combates del prólogo, y 2000 al azar con unidades alteradas para cubrir las reglas que el prólogo no tiene.
4. `tools/check.sh` sin errores.

## Fuera de alcance

- Resolver el combate y las habilidades que actúan en cada golpe, como `Adept`, `Wrath` o `Nihil`, y el efecto de `Hel` (DAN-91).
- Ordenar el ataque (DAN-91) y mostrar el pronóstico (DAN-73).
- Cómo se forman las parejas (DAN-89).
