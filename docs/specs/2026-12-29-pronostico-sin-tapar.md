# El pronóstico no tapa a quienes pelean (DAN-191)

El plan va en la descripción del PR.

## Qué hace el original

Pone sus dos ventanas juntas, a la misma altura, en la mitad de la pantalla donde no está el cursor. Solo mira la columna del cursor, que está sobre el enemigo: puede tapar a quien ataca. Fuente: `engine/menus/battle_forecast.asm`.

El juego hacía lo mismo, y por eso tapaba a Sigurd.

## Qué se eligió

La regla del original sigue siendo el lugar habitual. Las ventanas solo se corren si ahí taparían a alguien, al primer lugar de esta lista donde no tapan a nadie:

| Pronóstico | Lugares, en orden |
| --- | --- |
| Al costado | La mitad sin el enemigo, la otra mitad, o una ventana en cada costado. Si no basta, los mismos tres arriba del todo y luego abajo del todo |
| Abajo | Abajo, y si no, arriba |

- **Qué cuenta como tapar:** la casilla de cada unidad y un cuarto de casilla alrededor. Ahí caben la cabeza de un jinete y las esquinas del cursor.
- **Cambiar de arma:** en el flujo directo, cada arma puede atacar desde otra casilla. El lugar se elige contando todas, para que nada se mueva.
- **Cambiar de enemigo:** las ventanas se quedan donde están, salvo que tapen al nuevo o a quien ataca.
- **Cambiar el tamaño de la ventana del juego:** el lugar se vuelve a comprobar. Si el enemigo quedó cerca del borde o fuera, la cámara lo sigue, igual que al elegirlo.

Los tamaños, los textos y los controles no cambian. Abrir el pronóstico no mueve la cámara más que antes.

## Si no hay espacio

Se usa el lugar que tapa a menos unidades. Primero cuentan el enemigo y el atacante donde se ven ahora; después, las casillas de las otras armas. Entonces las ventanas sí pueden moverse al cambiar de arma, porque ver a los dos importa más.

No se encontró ningún caso así a distancia 1 y 2, en nueve tamaños, de 640 × 360 a 2400 × 1080, y con todos los acercamientos. Puede pasar con armas de más alcance, que el prólogo no le da al jugador.

## Enfoques

1. **Una lista de lugares y el primero que no tapa a nadie (elegido).** Es la idea de las ventanas de HP. Lo habitual no cambia.
2. **Mover la cámara.** Siempre encuentra espacio, pero mueve el mapa cada vez que se abre el pronóstico, y no sirve en los bordes del mapa.
3. **Ventanas más angostas.** No alcanza con cualquier acercamiento, y los nombres más largos no caben.
