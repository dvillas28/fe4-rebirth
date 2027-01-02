# DAN-155 · Animar la barra de experiencia y la subida de nivel

## Qué hace el original

Con las animaciones en el mapa (desensamblado 6d88911,
`engine/battle/map_battle_hud.asm` y `map_battle.asm`). Los tiempos, en cuadros
de 1/60 s, se midieron en Mesen, salvo donde dice que son del código.

1. **Experiencia.** La ventana abre con la experiencia anterior. A los 31 o 32
   cuadros empieza el sonido $0B, y desde el cuadro siguiente sube un punto por
   cuadro. Al llegar a 100 vuelve a 0 y sigue. Con el último punto, $0C detiene
   el sonido. La ventana se cierra 50 cuadros después. Al curar es igual.
2. **Aviso de nivel.** Baja la música, aparece el aviso y a los 16 cuadros suena
   $91.
3. **Aumentos.** El primero sale 107 cuadros después de $91, 123 desde el aviso.
   Cada uno aparece con $23, cada 40 cuadros. Una estadística que no sube
   agrega un cuadro, según el código.
4. **HP al curar en el mapa.** Suben uno por cuadro, según el código, con $0D
   cada 7.

En ese código no hay nada que permita apurarlo.

## Qué se eligió

| Enfoque | Por qué |
| --- | --- |
| Comprimir el conteo en 0,9 s | Se descartó: no se alcanza a ver subir y se aparta del original. |
| Copiar el aviso con letras que saltan sobre la unidad | Se descartó: es rediseñar la ventana, que es de DAN-138. |
| **Animar las ventanas actuales con los tiempos del original** | Muestra lo que pidió el autor sin cambiar su aspecto. |

- La ventana de experiencia dura 82 cuadros más uno por punto: 1,9 s con 30
  puntos y 3 s con 100, el máximo. Antes duraba 0,9 s.
- La de nivel abre con el nivel nuevo, que es el aviso, y las estadísticas
  anteriores. Cada una cambia cuando suena, y su valor no se mueve de lugar: el
  espacio del aumento está reservado desde el principio. Espera a que el jugador la cierre,
  como antes.
- **Apurar** muestra de inmediato el resultado final y corta el sonido. Apurar
  otra vez cierra la ventana. En la de nivel, la segunda vez es siempre
  necesaria, así que no se cierra sin haber mostrado todos los aumentos.
- **Sonido del nivel** (DAN-177). La ventana se abre, la música baja y a los 16
  cuadros suena $91, como en el original. El primer aumento sigue saliendo 107
  cuadros después. La espera ocurre una sola vez por combate o curación: el aviso
  que venga después ya no la repite. Si el jugador apura durante esos 16 cuadros,
  se ven todos los aumentos, $91 no suena y la música vuelve a su volumen.
- **Saltar un evento** cierra todo de inmediato, como antes.
- El valor anterior de cada estadística se calcula con las mismas reglas de la
  ficha. Restar el aumento al total fallaría si el total está en su tope.
- Los HP al curar con bastón suben uno por cuadro, junto con su sonido, como en el
  original. Antes se repartían en al menos 0,55 s y seguían subiendo después del
  último sonido. Vale también para los que se recuperan con un golpe, que antes
  aparecían de una vez. La cifra sobre la unidad y el brillo duran lo mismo que antes.

## Diferencias con el original

- Las estadísticas que no suben no agregan cuadros.
