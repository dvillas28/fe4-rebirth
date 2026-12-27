# DAN-119 · Plan

1. **Datos.** `NarrationData.cs` en `Fe4.Core/Data`, con los pasos y las órdenes nuevas. Prueba: guardar y cargar todos, y rechazar los inválidos.
2. **Lectura.** `NarrationExtractor.cs` para el guion y `MapCueReader.cs` para las órdenes de los textos. `DialogueReader` las acepta solo en la narración. Se agregan a `DialogueFont` los caracteres que faltan, revisados contra los dibujos de la ROM. Prueba: guiones armados a mano y valores conocidos de la ROM.
3. **Retratos.** `PortraitExtractor` cambia el color del mapa. Prueba: solo cambia ese color.
4. **Comparación con el desensamblado.** `compare_narration_with_disassembly.py`: cada paso, cada orden en los dos idiomas y cada pixel de los retratos. Se altera el archivo para comprobar que detecta diferencias.
5. **Comparación con el juego.** `compare_narration_with_game.py` reproduce la narración en Mesen y compara las órdenes que ejecuta el original y los retratos en pantalla.
6. **Cierre.** El resto de `extracted/` no cambia respecto de `dev`. `tools/check.sh` pasa sin pruebas omitidas.
