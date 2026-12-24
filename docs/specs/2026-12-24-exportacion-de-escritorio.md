# Exportación del juego para Linux y Windows

[DAN-57](https://linear.app/daniel-villasenor/issue/DAN-57) · Opción A aprobada el 24 de diciembre de 2026.

## Objetivo

Comprobar que el proyecto actual de Godot 4.8 .NET con `net10.0` produce una aplicación de escritorio para Linux y Windows. La prueba usa el juego real fuera del árbol del repositorio.

## Alternativas

| Opción | Ventaja | Costo |
| --- | --- | --- |
| **A. Guardar dos configuraciones de exportación y documentar los comandos de Godot (elegida)** | Permite repetir la prueba con los mismos ajustes desde la terminal. | Hay que mantener las dos configuraciones al actualizar Godot. |
| B. Configurar y exportar manualmente desde el editor | Permite probar sin guardar configuraciones en Git. | Es más difícil repetir la prueba en otra máquina. |

## Alcance

Usar Linux y Windows x86-64 en modo de prueba. Mantener los archivos generados en directorios separados e ignorados por Git. El autor autorizó descargar el paquete oficial de plantillas .NET de la misma versión del editor (aproximadamente 1,2 GB). No se incluirán ROMs, datos extraídos, claves, credenciales ni rutas personales en los archivos versionados.

La aplicación busca los datos en una ruta del repositorio. Al abrir la exportación sin esos archivos debe aparecer el aviso de datos faltantes con instrucciones para continuar. La selección de ROM y la extracción al primer inicio corresponden a DAN-71.

Por decisión del autor, Android queda para el final en [DAN-81](https://linear.app/daniel-villasenor/issue/DAN-81). Esta prueba excluye configurar Android, iniciar emuladores y generar paquetes móviles.

## Cómo se comprueba

- Generar ambas exportaciones desde una compilación limpia, comprobar la plataforma y arquitectura de los binarios y revisar que las salidas no contengan datos extraídos de las ROMs.
- Abrir la exportación en Linux sin acceso a la carpeta de datos del repositorio. Verificar el aviso en pantalla, comprobar que la aplicación sigue respondiendo y cerrarla normalmente.
- Generar el ejecutable de Windows y probarlo en Windows si se dispone de ese entorno. Distinguir en el informe la generación del ejecutable de la prueba de arranque.
- Documentar los comandos y requisitos en el README, la prueba de arranque en `docs/PRUEBAS.md` y las limitaciones en Linear. Ejecutar `tools/check.sh` y revisar los archivos que se van a versionar.
