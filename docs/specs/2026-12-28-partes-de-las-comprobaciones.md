# Comprobaciones del juego por partes (DAN-178)

El juego no cambia, así que no hay nada que comparar con el original. Las esperas que comprueban una duración suya quedan igual.

## Qué pasaba

`tools/check.sh` corría 4657 comprobaciones en una sola ejecución de Godot, con un límite de 240 segundos. Medida aquí tardó 117, y en tareas anteriores hasta 185. Pocas se llevan casi todo:

| Comprobaciones | Segundos |
| --- | --- |
| Avisos de regalos, aldeas y castillos | 20,8 |
| Avisos de combate | 12,0 |
| Victoria, que juega el prólogo completo | 9,1 |
| Eventos vistos y saltados | 4,8 |
| Las otras, ninguna sobre 2,5 | 70 |

## Opciones

- **Subir el límite.** Una línea, pero cada tarea seguiría tardando más y un juego colgado se notaría más tarde.
- **Acortar esperas.** Las largas son justamente las que comprueban cuánto dura un aviso en el original.
- **Dividir en partes (elegida).** Cada una tiene su límite y se puede correr sola mientras se trabaja.

## Cómo queda

`game/Tests/CheckParts.cs` reparte las comprobaciones en diez partes por tema. `tools/check_game.py` le pregunta al juego cuáles hay y corre cada una en un Godot propio, con 120 segundos de límite. La más larga tarda unos 25, y 51 con los ocho núcleos ocupados por otros programas.

**Cada parte funciona sola.** Empieza con el juego cerrado, el mismo tamaño de ventana, `Engine.TimeScale` en 4 y sin ajustes ni partidas. Solo las primeras de `map` dependen unas de otras, y van juntas y en el mismo orden. Los ajustes y partidas van en una carpeta temporal por parte, así que tampoco se tocan los del usuario.

**Dos a la vez.** Un Godot llega a unos 0,5 GB. Dos juntos llegaron a 0,83 GB, dentro del GB que `tools/heavy.py` ya reservaba para `tools/check.sh`. Tres pasarían de ahí. Las dos corren dentro del mismo turno.

**Nada queda fuera en silencio:**

| Qué puede pasar | Qué lo detecta |
| --- | --- |
| Una comprobación nueva sin parte, o una parte fuera de la lista | No compila: nadie usa el método (IDE0051). También falla en la CI. Solo vale para métodos privados, como son todos. |
| Una parte no corre o se corta, aunque Godot termine con código 0 | Falta su línea final, que lleva su nombre. |
| Una parte no comprueba nada | Su línea final dice 0. |
| Una comprobación de la parte no comprueba nada | La parte falla y la nombra. No cuenta lo que se comprueba al abrir el juego. |
| Una parte se cuelga | El límite. |

Si una parte falla, las demás corren igual y al final se nombran las que fallaron. Cada falla dice ahora también el método, porque antes solo daba la línea y hay diez archivos. No dice el archivo: C# guardaría su ruta completa en el DLL, y *Release* rechaza los paquetes con rutas de la máquina.

**Límite conocido:** la cantidad total se muestra, pero no se compara con un número fijo, que habría que cambiar en cada tarea. Si alguien quita comprobaciones de un método que conserva otras, se ve en el diff y en la suma, no como un error.
