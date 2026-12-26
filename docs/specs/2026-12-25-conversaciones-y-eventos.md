# Conversaciones y eventos en pantalla

[DAN-74](https://linear.app/daniel-villasenor/issue/DAN-74) · 25 de diciembre de 2026.

## Objetivo

Que los eventos del prólogo se vean: conversaciones con retratos, unidades que caminan y cámara. Que ningún texto se corte, y que saltar un evento deje la partida igual que verlo.

## Cómo es el original

- **Sobre el mapa.** El mapa se oscurece y se abren dos cuadros, uno arriba y otro abajo, con los retratos frente a frente. Quien parte está arriba.
- **Dentro de un castillo.** Un fondo de 256 × 88 en el centro, los dos retratos delante y el texto arriba y abajo.
- **Texto.** Aparece letra por letra, cada 6, 3 o 1 cuadros. Caben tres líneas. Al pasar de página, suben 2 píxeles por cuadro. Al hablar se mueve la boca.
- **Botones.** A y B siguen. Start termina la conversación, y el evento continúa. No se puede saltar un evento completo: la rutina existe en la ROM, pero nada la usa.
- **Pasos a la vez.** Lo que toma tiempo sigue mientras empieza lo siguiente, hasta que el evento lo espera. Caminan cuatro sprites como máximo; el quinto espera su turno.
- **Velocidades.** Cada velocidad de un sprite es el doble de la anterior, y 4 es un píxel por cuadro. La de la cámara es en píxeles por cuadro. Un fundido son 15 pasos.
- **Conversar.** Una conversación del capítulo va primera en el menú. Si solo la quiere la unidad, va justo antes de esperar.

Fuente: `engine/dialogue/`, `engine/castle/conversation.asm`, `engine/events/`, `engine/map/map_sprites.asm` y `engine/menus/unit_menu.asm` del desensamblado, y capturas de la apertura en el emulador.

## Decisiones del autor

- Sobre el mapa van dos cuadros, como en el original.
- Hay dos formas de saltar: *Skip* termina la conversación, como en el original, y *Skip event* termina el evento completo.
- Aceptar mientras se escribe muestra de una vez lo que falta. Aceptar de nuevo sigue.
- La velocidad del texto se elige en *Options*: lenta, normal o rápida, las tres del original. Parte en normal.

## Alternativas

| Opción | A favor | En contra |
| --- | --- | --- |
| **A. El juego reproduce los pasos que ya entrega `BattleRunner` (elegida)** | El resultado se calcula antes de mostrar nada, así que verlo o saltarlo no puede cambiarlo | El dibujo tiene que llegar al mismo final por los dos caminos, y eso se prueba |
| B. Las reglas avanzan al ritmo de la escena | Lo mostrado y la partida nunca se separan | Saltar podría cambiar el resultado. Las reglas dependerían del tiempo |
| C. Escenas de Godot hechas a mano | Control total de cada una | No salen de la ROM, y habría que repetirlo en cada capítulo |

## Diseño

**`Fe4.Core`**

- `ChapterEventStarted` y `ChapterEventEnded` marcan dónde empieza y termina cada evento.
- `WaitForScene`: el evento espera a que termine lo que empezó. `UnitArrived` dice cómo camina quien llega.
- `SceneRoute`: el camino de una unidad en una escena. Pasa por encima de otras, como en el original.
- `UnitChoices.TalkTargetsFrom`: con quién se puede conversar desde una casilla.

**`Fe4.Extractor`**

- Los seis fondos, en `extracted/backdrops/`, y los nombres de los castillos.

**`game`**

- `DialogueScript` lleva una conversación cuadro a cuadro y `SceneWalk`, una caminata. No usan Godot, para poder probarlos solos.
- `DialogueView` y `DialogueSide` las dibujan. `ScenePlayer` reproduce los pasos.
- Al saltar, cada paso va directo a su final por el mismo código.

**Diferencias con el original**

- *Skip event* y los botones en pantalla no existen en el original.
- Aceptar muestra de una vez el texto que falta. En el original lo apura a una letra por cuadro.
- La pelea de la apertura del turno 1 se ve en el mapa, como las demás, y no en una escena aparte.
- La pantalla muestra más mapa que la original. La cámara de los eventos apunta al mismo centro.
- Los nombres de los castillos usan las ventanas del juego.

## Cómo se comprueba

1. `DialogueScriptTests` y `SceneWalkTests`, sin ROM: el contrato de DAN-63 sobre pasar de página con uno y con dos cuadros, los tiempos y las velocidades.
2. `EventRunnerTests` y `SceneRouteTests`, sin ROM: dónde empieza y termina un evento, y que lo que ofrece *Talk* es lo que acepta `BattleRunner`.
3. Las comparaciones de eventos, diálogos y fondos con el desensamblado, y la de fondos con Mesen, sin diferencias.
4. `InputCheck`: todas las conversaciones, en los dos idiomas, muestran cada línea completa y dentro de su cuadro. Seguir y saltar con mouse, teclado y control. Los eventos vistos y saltados dejan lo mismo: partida, unidades, mapa, cursor y cámara.
5. Capturas en 16:9 y 20:9.
6. `tools/check.sh` sin errores.

## Fuera de alcance

- La música y los efectos (DAN-115).
- La conversación de pareja en el castillo, que todavía no tiene reglas, y el agua de la fuente, que solo se usa ahí. Van en un ticket nuevo.
