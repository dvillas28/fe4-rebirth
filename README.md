<p align="center">
  <img src="docs/assets/fe4-rebirth.png" alt="FE4 Rebirth en dorado sobre un estandarte azul con una espada" width="200" height="200">
</p>

# FE4 Rebirth

Remake de *Fire Emblem: Genealogy of the Holy War* (SNES, 1996) en Godot con C#.
Proyecto de fans, sin afiliación con Nintendo ni Intelligent Systems.

Por ahora se puede jugar el prólogo hasta ganarlo: mover las unidades, atacar, visitar aldeas, tomar castillos, entrar, salir y defender el propio, usar los servicios de la ciudad, dar oro, conversar y ver la ficha de cada unidad. Los enemigos actúan y los refuerzos llegan como en el original. Las conversaciones y los eventos se ven, en inglés o en japonés, y se pueden saltar. La partida se guarda en cuatro espacios, y desde el título se retoma o se borra. Al ganar, el juego dice dónde enviar opiniones. El avance está en [Linear](https://linear.app/daniel-villasenor/project/fe4-rebirth-88971e5811d0).

El alcance y las decisiones del proyecto están en [SPEC.md](SPEC.md), y la forma de trabajar, en [AGENTS.md](AGENTS.md).

## Cómo jugar

### Controles

El juego los muestra en *Controls*, en el título y en el menú del mapa.

| Acción | Mouse | Teclado | Control |
| --- | --- | --- | --- |
| Elegir, aceptar o apurar lo que se muestra | Clic izquierdo | Enter, Espacio o Z | A |
| Seguir con una conversación, o mostrar de una vez lo que falta del texto | Clic izquierdo | Enter, Espacio o Z | A |
| Saltar la conversación | *Skip* | M | Start |
| Saltar el evento completo | *Skip event* | F | Back |
| Volver un paso | Clic derecho, o clic fuera del menú si está sobre el mapa | Esc, Retroceso o X | B |
| Abrir el menú del mapa | Clic en una casilla vacía | M, o aceptar en una casilla vacía | Start, o aceptar en una casilla vacía |
| Abrir el castillo propio | Clic en sus muros | Aceptar en sus muros | Aceptar en sus muros |
| Cambiar de enemigo o de arma en el pronóstico | Clic en otro enemigo, o en las flechas del arma | Flechas | Cruceta o palanca izquierda |
| Ir a la siguiente unidad que puede actuar, o a la anterior | — | Tab y Shift+Tab, o E y Q | RB y LB |
| Saltar a otra unidad en el castillo, o a otra pestaña en la ciudad y en *Controls* | Clic en ella | Q y E | LB y RB |
| Cambiar una opción | Clic en ‹ o › | Izquierda y derecha | Cruceta o palanca izquierda |
| Ver la ficha de una unidad | Clic derecho en ella, o *Status* en el castillo | R | Y |
| Pasar a otra unidad en la ficha | Clic en < o > | Q y E | LB y RB |
| Mover el cursor | Apuntar | Flechas (Shift: más rápido) | Cruceta o palanca izquierda (X: más rápido) |
| Mover la cámara | Arrastrar, o llevar el mouse al borde | WASD | Palanca derecha |
| Acercar y alejar | Rueda | + y - | RT y LT |

Los botones del control son los de uno de Xbox.

Hay dos formas de atacar, siempre disponibles:

- **Clásica:** elegir la unidad y la casilla, y después atacar, el arma y el enemigo en los menús.
- **Moderna:** elegir la unidad y directamente al enemigo. Va a la casilla que gasta menos movimiento, con el arma que lo permita.

Curar con un bastón se hace de las mismas dos formas.

En *Options*, del título o del menú del mapa, se cambia dónde aparece el pronóstico, si dice también el daño y la vida que queda, cómo se ve el castillo, la velocidad del texto, el volumen de la música y de los efectos, y si el juego usa la pantalla completa. Cada cambio se guarda al momento.

### Partidas guardadas

*Save*, en el menú del mapa, guarda en uno de los cuatro espacios. Como en el original, solo se puede antes de que alguna unidad actúe en el turno. En el título, *Continue* retoma la última y *Load game* deja elegir.

Las partidas (`saves/`) y las opciones (`settings.cfg`) quedan en la carpeta del usuario:

- Linux: `~/.local/share/godot/app_userdata/FE4`
- Windows: `%APPDATA%\Godot\app_userdata\FE4`

## ROMs

El repositorio no incluye ROMs ni assets del juego: cada persona usa los suyos.
Los hashes se calculan sin el header de 512 bytes, si lo hay.

| ROM | Uso previsto | SHA-1 |
| --- | --- | --- |
| Japonesa 1.0 | Datos, gráficos y audio | `90f0bdeaf0151899f96281258fcb30899fbd0d44` |
| Inglesa (Project Naga) | Texto en inglés | `2b6eb74646a527ba293b0e004db3e0134a28dc6c` |

El extractor genera en `extracted/audio` la música del mapa del prólogo
y los efectos de cursor del mapa (`map-cursor`), cursor de menú (`menu-cursor`),
confirmación y cancelación. Son WAV estéreo de
16 bits a 32 kHz. El bloque `smpl` marca el bucle de la música con final
inclusivo. La conversión usa las [bibliotecas SPC](native/spc/README.md)
incluidas para Linux y Windows x64.

## Desarrollo

Se necesitan el SDK de .NET 10 y Godot 4.8 (versión .NET). Desde la raíz del repositorio:

```sh
# Extraer los datos a extracted/ (la ROM inglesa es opcional y agrega nombres, descripciones y diálogos en inglés)
dotnet run --project src/Fe4.Extractor -- <rom japonesa> extracted [rom inglesa]

dotnet test                 # las pruebas que leen datos necesitan ambas ROMs en la raíz
dotnet build && godot --headless --path game --import && godot --path game
tools/check.sh              # todos los chequeos antes de integrar
tools/heavy.py <comando>    # correr algo pesado cuando no haya otra tarea pesada en curso

# Comparar lo que dibuja el juego con el mapa extraído (abre la ventana unos segundos; necesita Pillow)
python3 tools/check_map_view.py

# Comparar dos turnos del prólogo y comprobar el diagnóstico de diferencias (necesita Mesen)
python3 tools/compare_battle_with_game.py --check-diagnostic [rom japonesa]

# Comparar el mapa, los retratos y los fondos de las conversaciones y la narración con el juego original (necesitan Mesen y Pillow)
python3 tools/compare_map_with_game.py [rom japonesa]
python3 tools/compare_portraits_with_game.py
python3 tools/compare_backdrops_with_game.py
python3 tools/compare_narration_with_game.py

# Comparar los nombres y las descripciones en inglés con los rótulos y textos de la ROM inglesa
python3 tools/compare_english_names.py <rom inglesa>

# Comparar lo extraído con el desensamblado (los de mapas, sprites y fondos necesitan Pillow)
python3 tools/compare_audio_with_disassembly.py <carpeta del desensamblado>
python3 tools/compare_with_disassembly.py <carpeta del desensamblado>
python3 tools/compare_maps_with_disassembly.py <carpeta del desensamblado>
python3 tools/compare_sprites_with_disassembly.py <carpeta del desensamblado>
python3 tools/compare_chapters_with_disassembly.py <carpeta del desensamblado>
python3 tools/compare_plans_with_disassembly.py <carpeta del desensamblado>
python3 tools/compare_events_with_disassembly.py <carpeta del desensamblado>
# Los diálogos, la narración y sus retratos necesitan Pillow y fe4_english.smc en la raíz
python3 tools/compare_dialogue_with_disassembly.py <carpeta del desensamblado>
python3 tools/compare_narration_with_disassembly.py <carpeta del desensamblado>
python3 tools/compare_backdrops_with_disassembly.py <carpeta del desensamblado>
python3 tools/compare_terrain_with_disassembly.py <carpeta del desensamblado>
python3 tools/compare_holy_blood_with_disassembly.py <carpeta del desensamblado>
python3 tools/compare_combat_with_disassembly.py <carpeta del desensamblado>
python3 tools/compare_castle_seats_with_disassembly.py <carpeta del desensamblado>
```

`tools/check.sh` y las comparaciones que abren el emulador esperan su turno: solo corre una a la vez entre todos los worktrees. Si hay menos de 2 GB de memoria disponibles, no empiezan.

El juego usa [Noto Sans JP Regular 2.004](https://github.com/notofonts/noto-cjk/blob/Sans2.004/Sans/SubsetOTF/JP/NotoSansJP-Regular.otf) como respaldo para el japonés. Se distribuye con su [licencia SIL Open Font License 1.1](game/Fonts/OFL.txt). El paso `--import` prepara la fuente al clonar o actualizar el proyecto.

### Comparar con el juego original

Algunas comparaciones abren la ROM japonesa en el emulador Mesen 2.1.1, sin ventana. Solo se han probado en Linux x86-64.

1. Descargar `Mesen_2.1.1_Linux_x64.zip` de [su página](https://github.com/SourMesen/Mesen2/releases/tag/2.1.1) y descomprimirlo.
2. Indicar dónde quedó con `export MESEN=/ruta/a/Mesen`, o dejarlo en el `PATH`.

La ROM se busca en la raíz del repositorio si no se indica otra. Mesen usa una carpeta de configuración temporal, así que no cambia la del usuario. Las capturas también son temporales.

La comparación de turnos empieza una partida y elige «Fin de turno» dos veces sin mover a nadie.
Compara el inicio y cada vuelta al jugador, después de las fases de los demás ejércitos y los eventos.
Solo se pasa a Core la tabla inicial del azar y su índice. Los dos lados registran turno, ejército,
posición, HP, experiencia, usos por ranura (−1 si no se desgasta) y azar completo.
Para los enemigos de tipo 3, el registro usa dos constantes porque carecen de experiencia propia
y sus objetos no se desgastan. El 0 de experiencia y el −1 de usos cuentan como campos comparados,
aunque no se lean de memoria.
Cada unidad se identifica por personaje y primera casilla observada, para distinguir enemigos repetidos.
El primer desacuerdo termina el comando con error. Si todo coincide, `--check-diagnostic` resta
un HP en una copia del último registro de Core y verifica el mensaje. Los registros se eliminan al salir.

La secuencia está en `ORDERS` de `tools/compare_battle_with_game.py`. Por ahora solo admite
`end`. Para añadir otra orden hay que traducirla a botones y reconocer su final en
`tools/mesen/capture_battle.lua`, y construir la orden correspondiente en
`tools/BattleReplay/Program.cs`.

Para otra comparación, agregar un script Lua en `tools/mesen/` y correrlo con `run` de `tools/mesen/emulator.py`. `start_game.lua` ya empieza la partida y llega al primer turno del prólogo; ahí mismo se explica qué puede usar el script.

### Exportar para Linux y Windows

Los perfiles están en `game/export_presets.cfg`: x86-64, en modo de prueba. Además de lo anterior se necesitan las plantillas de exportación de Godot 4.8 .NET, en `~/.local/share/godot/export_templates/4.8.stable.mono/`. De [ese paquete](https://github.com/godotengine/godot-builds/releases/download/4.8-stable/Godot_v4.8-stable_mono_export_templates.tpz) (1,2 GB) bastan `version.txt`, `linux_debug.x86_64`, `windows_debug_x86_64.exe` y `windows_debug_x86_64_console.exe`. La primera exportación descarga unos 105 MB de NuGet con el runtime de .NET de cada plataforma.

Ejecuta los comandos desde la raíz del repositorio. Para evitar confundir una exportación anterior con una nueva, mueve las carpetas de salida que quieras conservar antes de empezar.

```sh
mkdir -p build/linux build/windows
dotnet build FE4.slnx
godot --headless --path game --import
godot --headless --path game --export-debug "Linux x86_64" "$PWD/build/linux/FE4.x86_64"
godot --headless --path game --export-debug "Windows x86_64" "$PWD/build/windows/FE4.exe"
```

Godot puede terminar con código 0 aunque la exportación falle: hay que revisar que no imprima `ERROR` y que cada carpeta tenga su `data_Fe4.Game_*`. Para mover el juego se copia la carpeta completa.

Al abrir la exportación por primera vez, elige la ROM japonesa 1.0 y, si quieres texto en inglés, Project Naga. Pulsa `Extract data`. Los datos quedan en `user://data`. Si cambia la versión del formato, el juego vuelve a pedir las ROMs.

Si el título abre pero *New game* o *Continue* indica que falta un archivo de los datos extraídos (por ejemplo, `map-sprites/cursor.png`), puedes volver a extraer sin perder las partidas. El mismo procedimiento permite añadir Project Naga después.

1. Cierra el juego y abre `~/.local/share/godot/app_userdata/FE4` en Linux o `%APPDATA%\Godot\app_userdata\FE4` en Windows.
2. Cambia el nombre de `data` a uno libre, como `data-respaldo`. Deja `saves` y `settings.cfg` donde están.
3. Abre el juego, elige las ROMs y pulsa *Extract data*. Conserva el respaldo hasta comprobar que puedes jugar.

Una exportación de prueba incluye rutas de la máquina donde se compiló, así que no es para distribuir.

### Paquetes de distribución

En Linux, con las dependencias de compilación, Python 3, tar y zstd, usa las plantillas .NET 4.8 del [paquete oficial](https://github.com/godotengine/godot-builds/releases/download/4.8-stable/Godot_v4.8-stable_mono_export_templates.tpz). En la misma carpeta instala `version.txt`, `linux_release.x86_64`, `windows_release_x86_64.exe` y `windows_release_x86_64_console.exe`.

Desde el commit que se va a distribuir, ejecuta `tools/heavy.py python3 tools/release.py`. Se exporta HEAD en una carpeta limpia, sin cambios locales ni ROMs. El comando comprueba ambos ZIP y los deja en `dist/<commit>/`. Si ya existe esa carpeta, muévela antes de repetir. Conserva los ZIP completos con sus licencias. Las rutas de compilación de AccessKit y GodotSharp de los servidores de Godot pueden aparecer en las plantillas oficiales.

Descomprime cada ZIP completo en una carpeta nueva de un equipo x86-64 sin Godot ni .NET. En Linux ejecuta `./FE4.x86_64`. En Windows abre `FE4.exe`. Con un perfil nuevo debe aparecer la pantalla para elegir las ROMs sin pedir instalar nada. Cierra el juego sin cargar datos. Si falla, guarda el mensaje de error y no publiques los adjuntos.

El ZIP de Linux usa el modo de globalización invariante de .NET para arrancar sin ICU. Las fechas de las partidas ya usan ese formato. Para repetir las pruebas de rechazo sin ROMs, ejecuta `python3 tools/test_release.py`.

### Carpetas

| Carpeta | Contenido |
| --- | --- |
| `src/Fe4.Core` | Datos y reglas del juego, sin dependencias de Godot |
| `src/Fe4.Extraction` | Biblioteca compartida que extrae e instala los datos |
| `src/Fe4.Extractor` | Comando de terminal y fuentes del extractor que compila la biblioteca |
| `game` | Proyecto de Godot |
| `tests` | Pruebas |
| `tools` | Chequeos |

## Licencia

El código se distribuye con la [GPL-3.0](LICENSE). No cubre el juego original, que pertenece a sus dueños, ni la fuente, que tiene su propia licencia.

## Referencias

- [Desensamblado de FE4](https://github.com/oliverwstein/FireEmblem4Disassembly):
  se consulta para saber qué hace el juego. No se copia su código.
- [Super Metroid: Rebirth](https://github.com/MrJackSpade/SuperMetroidDecomp):
  inspiración del proyecto.
