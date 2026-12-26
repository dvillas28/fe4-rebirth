# DAN-119 · Narración del mapa del mundo

## Qué hace el original

Antes del prólogo se ve el mapa del continente. Un guion mueve la cámara, ilumina países y abre seis textos en una caja de dos líneas. Los textos también dan órdenes al mapa: ponen marcadores, iluminan países y muestran retratos en seis espacios.

- La lista de guiones, uno por capítulo, está en `$8DFC56`. El del prólogo empieza en `$8DFC70`.
- Project Naga conserva el guion byte por byte y solo cambia los punteros a los seis textos.
- Al mostrar un retrato sobre el mapa, el original cambia el color 14 de su paleta por un gris fijo (`$8B8372`).

## Alternativas

1. **Agregarla a `prologue-events.json` y `prologue-dialogue.json`.** Obliga al lector de eventos y a los diálogos del mapa de batalla a aceptar órdenes que ahí serían un error.
2. **Guardar solo los textos.** Es lo más corto, pero se pierde qué pasa en el mapa y cuándo.
3. **Un archivo propio con los pasos en orden.** Es la elegida: `chapters/prologue-narration.json`. Reutiliza los pasos y las órdenes de texto que ya existen y agrega los del mapa.

## Decisiones

- Los textos van dentro de su paso, en japonés y en inglés. Sin la ROM inglesa, solo en japonés.
- Los retratos van en `world-map/portraits`, con el gris que usa el mapa. Los de las conversaciones no cambian.
- Los marcadores quedan con su número: sus dibujos, el mapa y los países iluminados van en otro ticket.
- Una orden que el prólogo no usa detiene la extracción. Las del mapa solo se aceptan en la narración.
- `FormatVersion` sigue en 6. Se sube cuando las instalaciones existentes necesitan datos nuevos, y el juego todavía no lee estos. Subirla ahora le pediría las ROMs a cada jugador sin darle nada. La sube el ticket que muestre la narración.
