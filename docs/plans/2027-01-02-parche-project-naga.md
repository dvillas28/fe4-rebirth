# Parche de Project Naga (DAN-148)

1. Guardar una referencia local con la CLI anterior y las dos ROMs del autor. Consultar la publicación de Project Naga indicada en el spec. Contrastar los IPS con y sin cabecera con el SHA-1 de la ROM inglesa.
2. Leer IPS en `src/Fe4.Extractor/IpsPatch.cs` y compartir la resolución de la segunda entrada entre `Extraction` y `RomSetup`. Probar con imágenes sintéticas los registros literales, repeticiones, expansión, límites, truncamientos, ambas cabeceras y la conservación del original. Verificar que una imagen incorrecta se rechaza antes de escribir.
3. Probar en la CLI la ROM japonesa suelta y en ZIP, con y sin cabecera, las dos variantes de IPS, la entrada anterior y la japonesa sola. Comparar los árboles de archivos byte a byte con las referencias correspondientes. Probar parches erróneos y dañados sobre destinos nuevos y existentes.
4. Actualizar la ayuda de la terminal, el README, las guías y los textos de preparación del juego. Verificar los filtros de escritorio y la lectura de archivos sin nombre en las pruebas de Godot. Probar error, reintento y apertura del título con un perfil aislado. Registrar pasos y resultados en `docs/PRUEBAS.md`.
5. Ejecutar `tools/check.sh` con ambas ROMs y sin omisiones. Comprobar CI y revisión independiente del último commit antes del squash en dev.
