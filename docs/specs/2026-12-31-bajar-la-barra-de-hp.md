# Vaciar de a poco la barra de HP en el combate del mapa (DAN-188)

Completa el [estilo de las ventanas de combate](2026-12-29-dialogos-y-ventanas-de-combate.md). Los colores ya los extrae [DAN-137](2026-12-28-graficos-de-ventanas.md): no hay que volver a extraer.

## Qué hace el original

Leído en el desensamblado (6d88911, `engine/battle/map_battle_hud.asm`, `$85/CFC0`, y `map_battle.asm`, `$9E/91CF`) y medido en Mesen, con la ROM japonesa, salvo el crítico y el golpe que cura, que son solo del código. Los tiempos son cuadros de 1/60 s.

| Pregunta | Respuesta |
| --- | --- |
| Cuándo empieza | El sonido del golpe y la orden de bajar salen en el mismo cuadro. El primer punto baja 2 cuadros después |
| Cuánto tarda | Un punto por cuadro, sea cual sea el máximo |
| Cuándo cambia el número | En cada punto, junto con la barra |
| Colores | La barra entera usa `falling` desde el primer punto. Vuelve a los suyos un cuadro después del último. El número no cambia de color |
| Golpe mortal | Igual, hasta 0. La ventana se cierra después, y entonces cae la unidad |
| Crítico | Igual. Solo agrega un sonido |
| Dos golpes seguidos | No se juntan: del sonido de un golpe al siguiente pasan unos 100 cuadros |
| Daño 0 | La barra no se mueve |
| Golpe que cura | La del que cura sube un punto por cuadro, con sus colores de siempre, mientras baja la otra |

El juego no espera a que la barra termine, porque siempre alcanza. Los HP avanzan un punto por cuadro, pero la pantalla se actualiza cada 2 cuadros, así que se ven bajar de a 2.

## Decisiones del autor

Tomadas el 31 de diciembre de 2026, con un video del original y de las dos formas.

- **Golpes de más de 30 HP:** el golpe espera a que la barra termine de bajar, aunque dure más que antes.
- **De a 1 punto:** es más suave, y así sube ya la curación. Se aparta de lo que se ve en el original, que baja de a 2.

## Qué se eligió

| Enfoque | Por qué |
| --- | --- |
| Bajar en un tiempo fijo, como 0,3 s | Se descartó: el original tarda según el daño |
| Seguir bajando de fondo mientras pasa lo siguiente | Se descartó: podría caer la unidad o llegar otro golpe con la barra a medias |
| **Bajar mientras se muestra el golpe** | Usa el mismo tiempo y la misma forma de apurar que ya tenía el golpe, igual que la curación |

- El golpe se muestra 0,55 s, 33 cuadros, como antes. Alcanza para 30 puntos. Con más, dura lo que tarde la barra: un cuadro más por punto. Quitar 40 HP agrega 0,17 s, y 80, el máximo del juego, 0,83 s. En el original el golpe dura siempre más que eso.
- **Apurar** muestra de inmediato los HP finales, con los colores de siempre. Si la barra iba a medias, quedan a la vista 0,1 s, porque lo que sigue puede cerrar la ventana. **Saltar un evento** no espera nada.
- El golpe final de una escena y los críticos usan lo mismo. La curación, la experiencia y las demás barras no cambian.

## Diferencias con el original

- Se ve bajar de a un punto, no de a 2. Dura lo mismo. Lo decidió el autor.
- Los HP que cura un golpe suben después de que baja la otra barra, no a la vez. Ya era así.
- La ventana de quien cae se va cuando termina de desvanecerse. En el original se cierran las dos antes. Ya era así.
