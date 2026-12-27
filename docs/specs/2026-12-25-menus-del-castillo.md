# Tomar, visitar, entrar, defender y salir del castillo desde los menús

[DAN-107](https://linear.app/daniel-villasenor/issue/DAN-107), primera parte de [DAN-75](https://linear.app/daniel-villasenor/issue/DAN-75) · 25 de diciembre de 2026.

## Objetivo

Que se pueda ganar el prólogo en el juego. Las reglas ya existen (DAN-102); faltan los menús.

## Cómo es el original

- **Menú de la unidad.** En la puerta de un castillo o en una aldea se agregan, en este orden: entrar, tomar, visitar, defender y salir. Van después de atacar y antes de esperar.
- **Puerta del castillo propio.** No se puede esperar ahí. Si la acción termina en ella, el menú se abre de nuevo y no se puede cerrar: solo ofrece entrar o defender.
- **Quien defiende.** Su menú ofrece esperar, salir si la puerta está libre, y volver adentro al final.
- **Abrir el castillo.** A en cualquier casilla vacía de la sede. Un castillo mide 3 de ancho por 4 de alto, con la puerta.
- **El patio.** Tiene 24 lugares, en 6 filas de 4. Cada personaje tiene siempre el mismo, según la generación. El cursor va de lugar en lugar, también por los vacíos, y L y R saltan al siguiente ocupado. A abre las acciones de la unidad, en una fila; las que no se pueden usar están en gris. Quien ya actuó o duerme no las tiene. B vuelve al mapa.
- **Defender.** La unidad pasa a su puesto y el menú se abre de nuevo, solo con esperar. B lo deshace: la unidad vuelve a donde empezó, o a la puerta si venía de adentro o ya había atacado.
- **Menú general.** Select lo abre también desde el patio.
- **Salir.** La unidad aparece en la puerta con su alcance. B la devuelve adentro, o a su puesto si estaba defendiendo.

Fuente: capítulos 9, 10 y 15 de la guía del desensamblado, `engine/map/input.asm`, `engine/map/locations.asm` y `engine/castle/courtyard.asm`.

## Decisiones del autor

- El castillo se ve a pantalla completa, con un lugar por personaje. En *Options* se puede cambiar por una ventana sobre el mapa, con la lista de quienes están adentro y sus acciones al lado.

## Alternativas

**Quién sabe qué se puede hacer en una casilla**

| Opción | A favor | En contra |
| --- | --- | --- |
| `game` compara la casilla con los castillos y las aldeas | Sin código nuevo en las reglas | Son reglas: dueño, defensor, clase de la unidad |
| `UnitChoices` lo responde (elegida) | Se prueba sin Godot. Usa las mismas funciones que `BattleRunner` | Ninguno importante |

**Dónde se sienta cada uno**

| Opción | A favor | En contra |
| --- | --- | --- |
| En el orden en que se unieron | No hay que extraer nada | Cada uno cambia de lugar cuando otro sale |
| Los lugares de la ROM (elegida) | Es lo del original | Un extractor nuevo, de 48 valores |

## Diseño

**`Fe4.Core`**

- `UnitChoices.PlaceActionsAt`: qué se puede hacer en una casilla con el castillo o la aldea que hay ahí. `CanWaitAt` se separa de `CanEndAt`, porque ahora se puede llegar a la puerta propia sin poder esperar en ella.
- `UnitChoices` acepta que quien defiende salga, con `goesOut`.
- `AttacksOn` elige la puerta propia solo si el arma no llega desde otra casilla: atacar desde ahí obliga a entrar o defender.
- `Castles.IsAtHome`: si una casilla es parte de la sede.
- `Castles.CanActInside`: si una unidad que está adentro puede recibir órdenes.
- `CastleSeatData`: qué personaje va en cada lugar, para cada generación.

**`game`**

- `BattleControl` agrega las acciones al menú y abre el castillo.
- `CastleScreen` dibuja el patio, con los sprites del mapa. Sin dibujo de fondo hasta definir el estilo visual (DAN-70).
- `ChoiceMenu` deja marcar lo que no se puede elegir y dice por qué.
- Dos acciones nuevas de control saltan a la unidad anterior o siguiente: Q y E, o los botones superiores del control.

**Diferencias con el original**

- Lo que no se puede usar dice por qué. El original solo toca un sonido.

## Cómo se comprueba

1. `UnitChoicesTests`: en cada casilla, las acciones ofrecidas son las que acepta `BattleRunner`. `CastlesTests`: lo mismo dentro del castillo.
2. `tools/compare_castle_seats_with_disassembly.py`: los 48 lugares.
3. `InputCheck`: cada acción con mouse, teclado y control, en las dos vistas del castillo.
4. Ganar el prólogo en el juego dando solo órdenes con los botones, y revisar capturas en 16:9, 21:9 y 20:9.
5. `tools/check.sh` sin errores.

## Fuera de alcance

- La ciudad, visitar un castillo que no es la sede y dar oro (DAN-108). La ficha (DAN-109).
- Bastones, bailar y cambiar de clase dentro del castillo. En el prólogo nadie baila ni llega al nivel 20; los bastones no tienen reglas todavía.
- El nombre del castillo en inglés: el título es *Home castle*.
- La interfaz táctil definitiva (DAN-77).
