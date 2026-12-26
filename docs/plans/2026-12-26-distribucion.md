# Verificación de DAN-95

1. Exportar con tools/release.py desde una copia limpia del commit. Verificar que ambas exportaciones incluyen el runtime y las licencias.
2. Abrir los ZIP finales, revisar sus entradas y el PCK y probar el rechazo de datos privados con muestras sintéticas.
3. Descomprimir y arrancar en Linux con datos de usuario aislados y sin acceso a las instalaciones de Godot y .NET. Preparar una prueba equivalente para Windows y distinguir la verificación estática del arranque real.
4. Documentar el comando en README.md y los adjuntos en AGENTS.md. Ejecutar tools/check.sh y revisar el PR antes de integrar en dev. No crear tags ni releases.
