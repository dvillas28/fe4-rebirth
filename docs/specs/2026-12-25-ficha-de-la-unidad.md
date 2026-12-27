# Ver la ficha de una unidad

[DAN-109](https://linear.app/daniel-villasenor/issue/DAN-109), tercera parte de [DAN-75](https://linear.app/daniel-villasenor/issue/DAN-75) · 25 de diciembre de 2026.

## Objetivo

Que el jugador pueda ver todo lo que se sabe de una unidad, desde el mapa y desde el castillo.

## Cómo es el original

- **Se abre con X** sobre una unidad del mapa, si no hay otra elegida, o sobre un asiento del castillo. B vuelve a donde estaba. L y R pasan por las unidades del jugador, en un orden fijo, sin contar las capturadas.
- **Arriba:** nombre, clase, nivel, experiencia y HP. Con el arma equipada, ataque, golpe, alcance y evasión. La evasión no cuenta el terreno, y sin arma es lo único que aparece.
- **Primera mitad:** siete estadísticas, con lo que suma el equipo aparte, y los objetos. Atenúa los que la unidad no puede usar ahora. Una unidad en silencio no puede usar magia ni bastones.
- **Segunda mitad:** quién la comanda o sus estrellas de mando, amante, movimiento, con quién puede conversar, oro, nivel de arena, estado con los turnos que le quedan, rangos de arma y habilidades.
- **Otra página** para la sangre sagrada, y un modo aparte para los detalles de objetos y habilidades.
- **Habilidades:** solo las del personaje y las de su clase, no las de sus objetos. Hay algunas que nunca muestra, como el segundo movimiento de los jinetes.
- **De otros ejércitos** no muestra la experiencia, los usos ni las victorias de las armas, el amante, con quién conversa ni el nivel de arena. En lugar del amante aparece el ejército. El objeto que suelta al ser derrotada lleva una marca, hasta que el jugador lo tiene.

Fuente: capítulo 25 de la guía del desensamblado y `engine/menus/status_screen/`.

## Decisiones del autor

- Todo en una sola pantalla.

## Alternativas

**Quién decide qué se oculta**

| Opción | A favor | En contra |
| --- | --- | --- |
| La ventana mira de quién es la unidad | Menos código | La regla queda en `game` y no se prueba sin Godot |
| Las reglas entregan la ficha sin lo que no se sabe (elegida) | Se prueba sin ROM, y otra ventana puede usarla | Un tipo más |

**Cómo se ven los detalles**

| Opción | A favor | En contra |
| --- | --- | --- |
| Un modo aparte, como en el original | Igual que el original | Otro botón, y hay que entrar y salir |
| Siempre hay algo marcado, y sus datos están abajo (elegida) | Se recorre con flechas o apuntando | Ocupa dos líneas fijas |

## Diseño

**`Fe4.Core`**

- `UnitSheet`: la ficha de una unidad, sin lo que el jugador no puede saber, y cuál es la siguiente.
- `BattleForecaster.NumbersOf`: ataque, golpe y evasión con lo equipado, sin el terreno.
- `Equipment.IsUseful`: si un objeto le sirve a la unidad como está ahora.
- `CommanderOf` también encuentra a quien comanda desde dentro de un castillo.

**`game`**

- `UnitSheetScreen`: la ventana. Abajo, los datos del objeto o la habilidad que está marcada.
- `StarRow`: dibuja las estrellas, porque la fuente del juego no las tiene.
- Se abre con R, con Y en el control, o con clic derecho sobre la unidad cuando no hay otra elegida. En el castillo también hay un botón *Status*, porque ahí el clic derecho vuelve. Lo tienen también las unidades que ya actuaron.

**Diferencias con el original**

- La evasión y los demás números, las habilidades, la sangre y los rangos se ven a la vez. Los rangos que la unidad no tiene no aparecen.
- De los ejércitos dice si es enemigo, aliado o neutral, porque sus nombres en inglés no estaban extraídos. Desde [DAN-110](2026-12-26-descripciones-y-ejercitos.md) dice también el nombre.
- No se puede pasar por las unidades muertas con Select.

## Cómo se comprueba

1. `UnitSheetTests`, `EquipmentTests` y `BattleForecastTests`: qué se oculta, quién comanda, qué habilidades se ven, qué se puede usar y el orden de las unidades.
2. `InputCheck`: abrir, recorrer y cerrar con mouse, teclado y control, desde el mapa y las dos vistas del castillo. La ficha más llena posible cabe en 16:9, 21:9, 20:9 y 16:10.
3. Comparar con Mesen las fichas de Sigurd, Noish, Gandolf y Midir al empezar el prólogo.
4. Revisar capturas en 16:9, 21:9 y 20:9.
5. `tools/check.sh` sin errores.

## Fuera de alcance

- Las descripciones de objetos y habilidades (DAN-110).
- La marca de quien puede ascender (DAN-111) y el nivel de arena (DAN-104).
- El retrato (DAN-63).
- La interfaz táctil definitiva (DAN-77) y el estilo visual (DAN-70).
