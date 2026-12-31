# Plan de DAN-200

Spec: [letra original](../specs/2026-12-31-letra-original.md).

| Tarea | Archivos | Cómo se verifica |
| --- | --- | --- |
| Muestra | Ninguno: se borra después | La aprueba el autor. |
| Extraer las letras | `src/Fe4.Extractor/LetterExtractor.cs`, `DialogueFont.cs`, `DialogueLetters.cs`, `EnglishFont.cs`, `src/Fe4.Core/Data/LetterData.cs` | `LetterExtractorTests` y `LetterDataTests`. `tools/compare_letters_with_disassembly.py`: cada píxel, ancho y par. `tools/compare_world_map_with_game.py`, con las dos ROMs: las líneas de la narración en Mesen. |
| Convertirlas en una fuente | `game/Style/OriginalFont.cs`, `OriginalLetters.cs`, `SignLetters.cs` | Parte `letters`: en diez tamaños, píxeles enteros, las medidas del original y las líneas de un diálogo sin cortes. |
| Usarla en todo el juego | `game/Play/LabelText.cs` y lo que escribe texto | Partes `letters-…` y `japanese-…`: las comprobaciones de que todo cabe, con la letra original, en inglés y en japonés, y con solo la ROM japonesa; ningún texto con otra letra ni con una que falte. |
| La opción | `game/GameSettings.cs`, `game/Menus/OptionsMenu.cs`, `game/Style/WindowStyle.cs` | Partes `letters` y `settings`: cambia al momento, se guarda y viene en *Modern*. |
| Que la letra actual no cambie | Ninguno | Capturas de antes y después, idénticas. |
| Pedir las ROMs otra vez a quien ya tenía datos | `src/Fe4.Extraction/DataInstallation.cs` | `DataInstallationTests`, y a mano con una carpeta de usuario propia que venga de la versión 13. |
