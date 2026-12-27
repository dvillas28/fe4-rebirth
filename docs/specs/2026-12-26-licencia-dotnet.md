# Licencia del .NET incluido en Windows (DAN-144)

Lo escribió una IA a partir de las fuentes citadas. No lo revisó un abogado.

## Qué licencia tiene

Las fuentes de Microsoft no coinciden sobre `microsoft.netcore.app.runtime.win-x64` 10.0.16, el paquete que se usa:

| Fuente | Qué dice |
| --- | --- |
| `LICENSE.TXT` y metadatos del paquete | Todo es MIT. |
| [Licencias de .NET para Windows](https://github.com/dotnet/core/blob/main/license-information-windows.md) | `coreclr.dll` y `Microsoft.DiaSymReader.Native.amd64.dll` usan la .NET Library License; lo demás que se incluye es MIT. |
| [Licencias de .NET](https://github.com/dotnet/core/blob/main/license-information.md) y su [modelo](https://github.com/dotnet/runtime/blob/main/docs/project/licensing-assets.md) | En Windows, los paquetes de runtime de NuGet usan la .NET Library License. |
| ZIP oficial del runtime 10.0.16 para Windows | Su `LICENSE.txt` es la .NET Library License. Su `coreclr.dll` y las demás bibliotecas nativas tienen el mismo CRC-32 y tamaño que las del paquete. |

Se sigue la segunda: es la única que explica archivo por archivo, y el ZIP oficial la confirma con el mismo binario. Además es la más exigente: si en realidad todo fuera MIT, cumplirla no haría daño.

## Por qué hace falta el permiso

La GPL pide entregar el código de todo el programa bajo sus términos. Las bibliotecas del sistema se exceptúan, pero [no si se distribuyen con el programa](https://www.gnu.org/licenses/gpl-faq.html#WindowsRuntimeAndGPL). La FSF indica [agregar un permiso adicional](https://www.gnu.org/licenses/gpl-faq.html#GPLIncompatibleLibs) y da el texto, que se sigue en `NOTICE`. Solo puede darlo el titular del código: todos los commits son del autor o de sus agentes.

`LICENSE` no cambia. El permiso cubre solo lo del autor:

- **Game Music Emu (LGPL-2.1 o posterior).** Es una biblioteca aparte y reemplazable. Para cambiarla y volver a usarla no hace falta nada de `coreclr.dll`, así que la prohibición de Microsoft de aplicarle ingeniería inversa no choca con la sección 6. `coreclr.dll` tampoco está hecho para usar esa biblioteca. Es una interpretación.
- **Noto Sans JP (OFL) y Godot (MIT).** Ninguna condiciona lo que se distribuye al lado.

## Qué pide la .NET Library License

| Exigencia | Cómo se cumple |
| --- | --- |
| Distribuirlo dentro de un programa con función propia, no suelto | Va dentro del juego. |
| Que quien lo use o redistribuya acepte términos que lo protejan igual | Aviso y licencia en el ZIP, y aviso en el README junto a la descarga. |
| Mostrar el aviso de copyright del programa | `NOTICE` y propiedades de `FE4.exe`. |
| No usar marcas de Microsoft como si respaldara el juego | El aviso dice que no lo respalda. |
| No someterlo a una licencia que obligue a entregar su código o a dejar modificarlo | El permiso lo deja fuera de la GPL y se distribuye sin cambios. |
| Avisar si se recolectan datos | El aviso explica los informes de errores de Windows. |
| Defender e indemnizar a Microsoft por reclamos sobre el juego | No se cumple con un archivo: es una obligación del autor al distribuirlo. |

No prohíbe distribuir gratis ni con código abierto. La versión web y la del ZIP tienen redacciones distintas; la tabla reúne las exigencias de ambas. Se incluye la del ZIP, que acompaña al mismo binario, y se enlaza la web.

## Alternativas

- **Permiso adicional (elegida por el autor).** El ZIP sigue sin pedir instalaciones.
- **Pedir que el jugador instale .NET.** Evita distribuirlo, pero agrega un paso y Godot no lo exporta así.
- **Compilar CoreCLR desde su código MIT.** Lo dejaría todo libre, pero hay que mantener esa compilación en cada versión.

`Microsoft.DiaSymReader.Native.amd64.dll` se quita, también de `Fe4.Game.deps.json`: solo lee símbolos de depuración, y así la licencia queda en un solo archivo.
