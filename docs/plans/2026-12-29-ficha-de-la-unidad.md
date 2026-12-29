# Plan de DAN-170 y DAN-157

Spec: [estilo de la ficha](../specs/2026-12-29-ficha-de-la-unidad.md).

| Tarea | Archivos | Cómo se verifica |
| --- | --- | --- |
| Cargar, oscurecer y agrandar las pantallas en un solo lugar | `game/Style/ScreenPictures.cs`, `ScreenBackdrop.cs`, `WindowStyle.cs`, `game/Map/PictureFile.cs` | Parte `sheet-style`: a 256 × 224, cada pantalla es igual a sus capas con su degradado; más grande, los bordes no cambian y no hay huecos. Parte `saves`: si falta un gráfico, el juego lo dice al abrir. |
| Muestra de la ficha | Ninguno: se borra después | La aprueba el orquestador, por encargo del autor. |
| Dar el estilo a la ficha | `game/Play/UnitSheetScreen.cs`, `StarRow.cs`, `game/Style/BloodMarks.cs` | Parte `sheet-style`: en siete tamaños, en inglés y japonés, ningún texto se corta, se sale de su marco ni tapa a otro. Las letras llegan al contraste. Parte `units`: mismos datos, y mouse, teclado y control siguen igual. |
| Que los valores no se muevan (DAN-157) | `game/Play/UnitSheetScreen.cs` | Parte `sheet-style`: con todas las armas del juego, cada valor queda en el mismo lugar. Partes `fight-style` y `forecast-style`: el pronóstico y la comparación. |
| Pedir las ROMs otra vez a quien ya tenía datos | `src/Fe4.Extraction/DataInstallation.cs`, `tools/check.sh` | `DataInstallationTests`, y a mano con el juego y una carpeta de datos propia. |
| Explicar la base | `docs/guide/development.md` | Revisión. |
