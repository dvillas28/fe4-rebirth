# Plan de exportación para Linux y Windows

[DAN-57](https://linear.app/daniel-villasenor/issue/DAN-57) · [Spec aprobado](../specs/2026-12-24-exportacion-de-escritorio.md)

El trabajo se hace en `../FE4-dan-57`, en la rama `chore/dan-57-desktop-exports` derivada de `dev`. Android queda en DAN-81. No configurar el SDK móvil, iniciar emuladores ni exportar para Android.

## 1. Preparar las plantillas de escritorio

- Usar el [paquete oficial de Godot 4.8 .NET](https://github.com/godotengine/godot-builds/releases/download/4.8-stable/Godot_v4.8-stable_mono_export_templates.tpz) descargado en la caché local. Comprobar que el editor y `game/Fe4.Game.csproj` usan la misma versión. Mantener `net10.0`.
- Extraer únicamente las plantillas de depuración de Linux y Windows x86-64, incluida la consola de Windows, y el archivo de versión en el directorio de plantillas de Godot para `4.8.stable.mono`. Conservar cualquier instalación existente. Ninguno de estos archivos va al repositorio.
- **Verificación.** Comparar el SHA-256 del paquete con el publicado en la versión oficial, comprobar la integridad del archivo y leer `templates/version.txt`. Verificar que Godot localiza los ejecutables correspondientes a los dos destinos.

## 2. Configurar y generar dos exportaciones reproducibles

- Crear `game/export_presets.cfg` con los perfiles `Linux x86_64` y `Windows x86_64` en modo de prueba. Usar las plantillas estándar, rutas relativas y directorios de salida distintos. No añadir certificados, credenciales ni rutas propias del equipo.
- Documentar en `README.md` los requisitos y comandos. Desde la raíz del worktree, compilar la solución, importar el proyecto y exportar a carpetas nuevas dentro de `build/`, ya ignorada por Git. Usar rutas absolutas al ejecutar los comandos para que el directorio del proyecto no cambie el destino.

  ```sh
  mkdir -p build/linux build/windows
  dotnet build FE4.slnx
  godot --headless --path game --import
  godot --headless --path game --export-debug "Linux x86_64" "$PWD/build/linux/FE4.x86_64"
  godot --headless --path game --export-debug "Windows x86_64" "$PWD/build/windows/FE4.exe"
  ```

- **Verificación.** Revisar los mensajes de exportación y usar `file` para confirmar ELF x86-64 y PE32+ x86-64. Comprobar los archivos de ejecución de .NET y los recursos empaquetados. Revisar inclusiones y salidas para descartar ROMs, parches, datos extraídos y secretos. Repetir con directorios vacíos.

## 3. Probar el arranque sin datos

- Copiar la salida completa de Linux a un directorio temporal fuera del repositorio, sin una carpeta vecina `extracted/`. Ejecutar desde allí en una sesión gráfica. Revisar la pantalla y la salida del proceso.
- **Verificación en Linux.** Confirmar que aparece el aviso previsto en `game/Main.cs` con instrucciones para extraer los datos, que la ventana responde y que se cierra normalmente. Distinguir el diagnóstico esperado de datos ausentes de cualquier error de carga de C# o de la escena.
- **Verificación en Windows.** Si se dispone de Windows, repetir la prueba con la carpeta completa de ese destino. En otro caso, informar que solo se generó e inspeccionó el ejecutable. No publicar ni transferir la compilación.
- En `docs/PRUEBAS.md`, anotar entorno, pasos, resultado esperado y observado por plataforma. Registrar las limitaciones en Linear. La extracción al primer inicio se mantiene en DAN-71.

## 4. Revisar los cambios

Ejecutar `tools/check.sh` con los datos locales del worktree y comprobar que no se omitieron pruebas. Revisar `git status --short` y el diff preparado. Incluir únicamente la configuración y documentación del ticket, con Codex como coautor de los commits. Con autorización, abrir el PR a `dev` con la evidencia y `Fixes DAN-57`. Registrar el resultado en Linear tras la integración autorizada.
