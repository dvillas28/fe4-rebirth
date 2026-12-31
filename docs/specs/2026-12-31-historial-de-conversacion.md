# Releer lo que se dijo en un evento (DAN-159)

Plan: [historial de conversación](../plans/2026-12-31-historial-de-conversacion.md).

## Qué hace el original

No tiene nada parecido: lo que sale de la caja de un diálogo no se puede volver a leer. Por eso es una opción y viene apagada. Con ella apagada, nada cambia.

## Decisiones del autor

La opción la pidió el 28 de diciembre de 2026. El resto lo decidió el 31, sobre una muestra en el juego.

| Tema | Decisión |
| --- | --- |
| Aspecto | Una ventana con el marco de los menús, el retrato y el nombre de quien habla, y la letra del tamaño de los diálogos |
| Botones | *Log*, H e Y la abren y la cierran. También cierran *Back*, clic derecho, Esc, Retroceso, X y B |
| Recorrerla | Rueda, barra, flechas, cruceta o palanca izquierda. Q/E y LB/RB pasan una página |
| Lugar del botón | Debajo de *Skip event* y *Skip*, que no se mueven |
| Opción | *Conversation log*, en *Options*, debajo de *Text color*. Apagada |
| Qué guarda | Solo el evento en curso, incluidas las conversaciones entre unidades en el mapa. No incluye la narración antes del prólogo |

Se descartaron una lista más baja, solo con nombres, y una de casi toda la pantalla con cada uno en su lado.

## En el juego

- **Qué se lee:** cada vez que alguien toma la palabra hay un retrato, un nombre y sus líneas, cortadas como en su caja. Una raya separa las conversaciones de un mismo evento.
- **Lo que aún se escribe** aparece a medias, igual que en su caja. La lista guarda cada letra cuando se escribe, así que no puede adelantar nada. Lo que se salta con *Skip* no se dijo, y no aparece.
- **Se abre** en lo último que se dijo. Si nadie ha hablado, lo dice.
- **El botón** está durante todo el evento. Cuando no hay conversación, el lugar de *Skip* queda vacío, para que *Log* no se mueva y nadie salte un diálogo sin querer. Con la lista abierta sigue ahí, solo, para cerrarla. La ventana queda un poco a la izquierda si hace falta para no taparlo.
- **La pausa** es la de Godot: se detienen el texto, los movimientos, la cámara, las esperas, la música y los efectos, y siguen desde el mismo punto. Solo se oyen los sonidos de la lista. *Skip*, *Skip event* y el botón de aceptar no hacen nada mientras está abierta, y el botón que la cierra no llega al diálogo.
- **No se guarda** con la partida, y `FormatVersion` no cambia.

### Los nombres

El número de un retrato es el del personaje, así que el nombre sale de `characters.json`, en el idioma de los datos. Seis retratos del prólogo no son de un personaje de esa tabla. El [desensamblado](https://github.com/oliverwstein/FireEmblem4Disassembly/tree/2bf7b75) dice de quién son, en `data/character/PortraitDataIDs.csv`:

- 639 es Oifey de niño, y usa el nombre del personaje 39.
- 634 es un emisario y del 683 al 686 son civiles. El original no los nombra. Aquí son *Messenger* y *Villager*, que son textos del remake y están en inglés como el resto de la interfaz.

Un retrato de otro capítulo que no esté en ninguna de las dos listas se muestra sin nombre.

## Enfoques

1. **Pausar el árbol de Godot y mostrar la lista en un nodo que sigue activo (elegido).** Un solo interruptor detiene todo, también lo que se agregue después. Dos esperas del juego cuentan cuadros por su cuenta y tienen que mirar la pausa.
2. **Una bandera en `ScenePlayer` que deje de avanzar.** Hay que repetirla en las unidades, el cursor, el combate, la música y cada animación. Lo que se olvide sigue andando.
3. **Armar la lista desde los datos del evento.** No hace falta guardar nada, pero habría que calcular hasta dónde llegó el texto, y un error mostraría algo que aún no se dice.

## Pantallas táctiles

Se abre con *Log* y se cierra con *Back*, sin teclas. La lista de Godot se arrastra con el dedo si la pantalla es táctil. No se probó: le toca a DAN-77.
