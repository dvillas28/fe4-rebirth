# Curar con bastones

[DAN-113](https://linear.app/daniel-villasenor/issue/DAN-113) · 25 de diciembre de 2026.

## Objetivo

Que Ethlyn, que llega en el turno 3 con el bastón Heal, pueda curar en el mapa y dentro del castillo, con el resultado del original.

## Cómo es el original

- **A quién.** A una unidad propia o aliada a la que le falte HP, a distancia 1. Nunca a sí misma, ni a neutrales. Desde el mapa no se cura a quien está dentro de un castillo.
- **Quién.** Quien lleva un bastón que no está roto y tiene el rango para usarlo. En silencio, no. Tampoco en el segundo movimiento de `Canto`.
- **Cuánto.** La magia de quien cura, con su equipo, más 10. No pasa del HP máximo. No falla, no se responde y no usa números al azar.
- **El último uso cura el doble.** El juego gasta el uso antes de mirar qué hace el bastón. Al gastarse, el bastón ya es otro objeto, uno roto, que el cálculo confunde con uno mejor.
- **Experiencia.** Costo / usos máximos / 20 + 10. Con Heal, 15. `Paragon` la duplica.
- **Después.** En el mapa, quien tiene `Canto` se mueve de nuevo, como al atacar. El arma equipada no cambia.
- **Dentro del castillo.** Sirve cualquier unidad herida del mismo castillo, sin importar su lugar. La cantidad, el uso y la experiencia son los mismos. La acción termina y nadie se mueve de nuevo.
- **Si el bastón se rompe.** Lo dice el mismo aviso del arma rota, después de la experiencia y de la subida de nivel, en el mapa y dentro del castillo. Dura 150 cuadros, o 134 si ya subió de nivel, y ningún botón lo acorta (medido en DAN-177).
- **Menús.** `Staff` va después de atacar y antes de lo demás; en el patio, entre defender y dar. Primero se elige el bastón y luego a quién.

Fuente: capítulos 3, 7, 10 y 15 de la guía del desensamblado, `engine/items/staves.asm`, `engine/items/inventory.asm`, `engine/battle/effects.asm` y `engine/castle/courtyard.asm`. La cantidad, los usos, la experiencia, `Canto`, el silencio, el patio y el último uso se vieron también en el emulador.

## Decisiones del autor

- El comando va donde en el original.
- Se elige de una lista de heridos, cada uno con su HP antes y después, como al dar oro.
- También se cura con un clic directo en un aliado herido al alcance, como al atacar. La forma clásica se mantiene.
- En el mapa, la barra de HP se llena, aparece el número en verde y un destello sobre la unidad. El original lo muestra en una escena aparte.

## Alternativas

| Opción | A favor | En contra |
| --- | --- | --- |
| **A. Una orden `HealOrder`, solo con las reglas de Heal (elegida)** | Cubre el prólogo. La orden dice lo mismo en el mapa y en el castillo | Los demás bastones necesitan ampliarla u otra orden |
| B. Una orden general para todos los bastones | Un solo camino | Habría que definir ahora reglas que el prólogo no usa ni permite comprobar |
| C. Usar `AttackOrder` con un bastón | Reutiliza el pronóstico | Un ataque exige un enemigo, golpes y respuesta. Nada de eso existe al curar |

## Diseño

**`Fe4.Core`**

- `Healing`: qué bastones sirven, a quién se puede curar, con qué HP queda y cuánto se aprende.
- `Wear`: gastar un uso y romper el objeto. Sale de `Fight`, que ahora la comparte.
- `UnitChoices.HealsFrom` y `HealsOn`: a quién se cura desde una casilla y desde dónde conviene curar a alguien. `Healing.ChoicesInside` es lo mismo dentro del castillo. Todas entregan el HP final, que el juego solo muestra.
- Suceso `StaffUsed`, seguido de `UnitHealed` con la fuente `Staff`.

**`game`**

- `BattleControl` agrega los menús y el clic directo. En la lista de heridos, un clic en el mapa marca a esa unidad y otro la elige. La lista para dar oro ahora funciona igual, porque usa el mismo código.
- `HealGlow` dibuja el destello. Dentro del castillo, un mensaje dice cuánto se recuperó.
- Una ventana que taparía algo a los dos lados puede ir también arriba o abajo.

**Diferencias con el original**

- La lista muestra el HP que quedará, incluido el doble del último uso. El original muestra solo el actual.
- El clic directo y el destello no existen en el original.
- En el patio, si no se puede curar, se dice por qué.
- En el patio se omite un paso del original, que pregunta por dónde usar el bastón: con Heal solo ofrece el castillo.

## Cómo se comprueba

1. `HealingTests`, sin ROM: cada regla y cada rechazo. En cada casilla, lo que se ofrece es lo que acepta `BattleRunner`, y termina con el HP anunciado.
2. En Mesen, con la ROM japonesa: Ethlyn cura a Quan en el mapa y dentro del castillo, con un bastón nuevo y con el último uso, al subir de nivel y en silencio.
3. `PrologueEventsTests`, con la ROM: los mismos casos dan los números del emulador.
4. `InputCheck`: las dos formas de curar en el mapa y las dos vistas del castillo, con mouse, teclado y control.
5. Capturas en 16:9, 21:9 y 20:9.
6. `tools/check.sh` sin errores.

## Fuera de alcance

- Los demás bastones, que no aparecen en el prólogo (DAN-118).
- Que la IA use bastones (DAN-101) y el alcance de los bastones de otros ejércitos (DAN-86).
