# Plan para la música del pueblo y el sonido de las letras

[DAN-131](https://linear.app/daniel-villasenor/issue/DAN-131) · [Spec](../specs/2026-12-26-pueblo-y-letras.md) · 26 de diciembre de 2026.

El trabajo se hace en la rama `feat/dan-131-town-music`.

1. **Sonidos.** `AudioExtractor.cs`, `native/spc/render.cpp` y las dos bibliotecas, `tools/compare_audio_with_disassembly.py` y `tools/mesen/capture_audio.lua`. *Verificación:* la comparación con el desensamblado y Mesen, y `AudioExtractorTests.cs`.
2. **Canción de cada castillo.** `ChapterData.cs`, `ChapterExtractor.cs` y `tools/compare_chapters_with_disassembly.py`. *Verificación:* esa comparación, `ChapterExtractorTests.cs` y `ChapterDataTests.cs`.
3. **Castillo y pueblo.** `game/GameAudio.cs` y `game/Play/BattleControl.cs`. *Verificación:* `CheckCastleMusic`, en `AudioChecks.cs`.
4. **Letras.** `DialogueScript.cs` y `ScenePlayer.cs`, en `game/Play`. *Verificación:* `DialogueScriptTests.cs` y `SceneChecks.cs`.
5. **Cerrar.** `docs/PRUEBAS.md`, que el autor lo escuche, `tools/check.sh` sin omisiones, PR, revisión e integración según `AGENTS.md`.
