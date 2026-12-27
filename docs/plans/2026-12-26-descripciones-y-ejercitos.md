# Plan para las descripciones y los nombres de los ejércitos

[DAN-110](https://linear.app/daniel-villasenor/issue/DAN-110) · [Spec](../specs/2026-12-26-descripciones-y-ejercitos.md) · 26 de diciembre de 2026.

El trabajo se hace en la rama `feat/dan-110-descriptions`.

1. **Datos.** `Records.cs`, `ChapterData.cs` y `SkillDescriptions.cs`. *Verificación, sin ROM:* `EnglishNameTests` y `SkillDescriptionsTests`.
2. **Extractor.** `DescriptionExtractor.cs`, `MenuLabelReader.cs`, `EnglishNameExtractor.cs`, `TableExtractor.cs`, `ChapterExtractor.cs`, `Extraction.cs` y la versión 6 en `DataInstallation.cs`. *Verificación:* `DescriptionExtractorTests`, `ChapterExtractorTests`, `TableExtractorTests` y `DataInstallationTests`.
3. **Comparaciones.** `compare_with_disassembly.py`, `compare_chapters_with_disassembly.py` y `compare_english_names.py`. *Verificación:* ninguna diferencia, y fallan si se cambia un texto a propósito.
4. **Ficha.** `UnitSheetScreen.cs`, `BattleSession.cs` y `Names.cs`. *Verificación:* `InputCheck.cs` y capturas en 16:9, 21:9 y 20:9.
5. **Cerrar.** Exportación con datos de la versión 5, `docs/PRUEBAS.md`, `tools/check.sh` sin omisiones, PR, revisión, visto bueno del autor e integración según `AGENTS.md`.
