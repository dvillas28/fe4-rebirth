# Guardar y cargar partidas

[DAN-76](https://linear.app/daniel-villasenor/issue/DAN-76) · 25 de diciembre de 2026.

## Objetivo

Que `Fe4.Core` guarde una partida en un archivo y la retome sin que cambie nada de lo que viene después. Las pantallas son de DAN-114.

## Cómo es el original

- **Cuándo.** El menú del mapa ofrece guardar en la fase del jugador, desde el turno 1, hasta que una unidad suya termina su acción. Después, la opción desaparece hasta el turno siguiente.
- **Dónde.** Cuatro espacios en la memoria del cartucho. Cada uno lleva una suma de verificación.
- **Qué.** Capítulo, turno, unidades con sus objetos, castillos, oro de las aldeas, sucesos, cambios del mapa, cursor, opciones y los números al azar. Por eso, repetir lo mismo después de cargar da el mismo resultado.
- **Al cargar.** Sigue en la fase del jugador. No se repite lo que pasa al comenzar el turno.
- **Aparte.** Las bajas se escriben al momento y el tiempo de juego cada 2048 cuadros, unos 34 segundos. Apagar la consola no deshace lo que ya se escribió.
- **Autoguardado.** Una opción pregunta si guardar al comenzar cada turno, desde el segundo.

Fuente: `engine/save/save.asm`, `engine/menus/main_map_menu.asm`, `engine/map/map_step.asm` y `engine/map/deployment.asm` del desensamblado. El menú y los números al azar se vieron también en el emulador, en el turno 1.

## Alternativas

| Opción | A favor | En contra |
| --- | --- | --- |
| **A. JSON con el estado, su versión y una suma SHA-256 (elegida)** | Se carga al instante. Se puede leer e inspeccionar. Usa lo mismo que los datos extraídos | Ocupa más que un formato binario |
| B. Guardar las órdenes y repetirlas al cargar | Archivo pequeño | Corregir una regla cambiaría las partidas ya guardadas |
| C. Binario, como el original | Mínimo tamaño | Difícil de revisar y sin ventaja en un computador |

## Diseño

- `BattleState.CanSave` dice si se puede guardar, con la regla del original.
- `SavedGame.Of` toma el estado, los números al azar y la memoria de la IA. `Resume` los devuelve y rechaza lo que no calza con los datos del capítulo.
- Personajes, clases y objetos se guardan por su número. Lo que ya dicen los datos extraídos no se repite.
- `BattleMap.ReplacedTiles` tiene las casillas que cambiaron. Con ellas DAN-114 puede dibujar el mapa.
- `SaveFile.Write` escribe en un archivo aparte, con un nombre que ningún otro tiene, espera a que esté en el disco y recién entonces reemplaza el anterior.
- `SaveFile.Read` distingue tres problemas: no es una partida, es de otra versión, o está dañada. Falla con `InvalidDataException` y un mensaje que dice qué hacer.
- **Versión.** Solo se lee la versión exacta. Cualquier cambio en lo que se guarda, o en su significado, sube `SaveFile.Version`. Convertir partidas viejas se decidirá cuando exista una segunda versión.

**La memoria de la IA.** `ArmyAi` recuerda dos cosas de una fase a otra, igual que el original: la última fila de destino y el último terreno que miró. A veces las usa sin haberlas renovado, así que pueden cambiar una decisión.

**El turno 999.** Es el último número, y se repite. La IA creía que su fase ya había terminado y no actuaba más, salvo después de cargar. Ahora actúa siempre, como si el número cambiara.

**Diferencias con el original**

- El original no guarda esa memoria de la IA. Aquí se guarda, para que cargar no cambie nada. Decisión del autor.
- El formato es propio y no hay un máximo de espacios.

## Cómo se comprueba

1. `SavedGameTests`, sin ROM: una partida donde nada tiene su valor por defecto vuelve igual. Recorre las propiedades de `BattleUnit` y `BattleState`, así que una nueva que no se guarde hace fallar la prueba.
2. `SavedGameTests`: archivos cortados, cambiados, de otra versión, de otro tipo o que no calzan con los datos. También una escritura a medias y una que falla.
3. `ArmyAiTests`, sin ROM: las dos cosas que recuerda la IA cambian lo que decide y se conservan.
4. `PrologueSaveTests`, con la ROM: hasta 40 turnos del prólogo, jugados de corrido y cargando en cada turno, dan las mismas órdenes, HP, experiencia, oro, objetos y números al azar.
5. Matar muchas veces un programa que guarda sin parar. El archivo siempre se puede leer.
6. En Mesen: cuándo aparece la opción y qué pasa con los números al azar.

## Fuera de alcance

- Pantallas, espacios, cursor y opciones: DAN-114.
- Bajas y tiempo de juego, que el núcleo todavía no cuenta, el autoguardado y guardar entre capítulos: DAN-121.
- Importar partidas del original.
