# FE4

Remake de *Fire Emblem: Genealogy of the Holy War* (SNES, 1996) en Godot con C#.
Proyecto de fans, sin afiliación con Nintendo ni Intelligent Systems.

Por ahora se puede recorrer el mapa del prólogo; todavía no hay nada jugable. El avance está en [Linear](https://linear.app/daniel-villasenor/project/fe4-remake-88971e5811d0).

El alcance y las decisiones del proyecto están en [SPEC.md](SPEC.md), y la forma de trabajar, en [AGENTS.md](AGENTS.md).

## ROMs

El repositorio no incluye ROMs ni assets del juego: cada persona usa los suyos.
Los hashes se calculan sin el header de 512 bytes, si lo hay.

| ROM | Uso previsto | SHA-1 |
| --- | --- | --- |
| Japonesa 1.0 | Datos, gráficos y audio | `90f0bdeaf0151899f96281258fcb30899fbd0d44` |
| Inglesa (Project Naga) | Texto en inglés | `2b6eb74646a527ba293b0e004db3e0134a28dc6c` |

## Desarrollo

Se necesitan el SDK de .NET 10 y Godot 4.8 (versión .NET). Desde la raíz del repositorio:

```sh
# Extraer los datos a extracted/ (la ROM inglesa es opcional y agrega nombres en inglés)
dotnet run --project src/Fe4.Extractor -- <rom japonesa> extracted [rom inglesa]

dotnet test                 # las pruebas que leen datos necesitan ambas ROMs en la raíz
dotnet build && godot --path game
tools/check.sh              # todos los chequeos antes de integrar

# Comparar lo que dibuja el juego con el mapa extraído (abre la ventana unos segundos; necesita Pillow)
python3 tools/check_map_view.py

# Comparar los nombres en inglés con los rótulos y textos de la ROM inglesa
python3 tools/compare_english_names.py <rom inglesa>

# Comparar lo extraído con el desensamblado (los de mapas y sprites necesitan Pillow)
python3 tools/compare_with_disassembly.py <carpeta del desensamblado>
python3 tools/compare_maps_with_disassembly.py <carpeta del desensamblado>
python3 tools/compare_sprites_with_disassembly.py <carpeta del desensamblado>
python3 tools/compare_chapters_with_disassembly.py <carpeta del desensamblado>
python3 tools/compare_terrain_with_disassembly.py <carpeta del desensamblado>
```

### Controles

| Acción | Mouse | Teclado | Control |
| --- | --- | --- | --- |
| Mover el cursor | Apuntar | Flechas (Shift: más rápido) | Cruceta o palanca izquierda (X: más rápido) |
| Mover la cámara | Arrastrar, o llevar el mouse al borde | WASD | Palanca derecha |
| Acercar y alejar | Rueda | + y - | Gatillos |

### Carpetas

| Carpeta | Contenido |
| --- | --- |
| `src/Fe4.Core` | Datos y reglas del juego, sin dependencias de Godot |
| `src/Fe4.Extractor` | Convierte la ROM en archivos JSON y PNG |
| `game` | Proyecto de Godot |
| `tests` | Pruebas |
| `tools` | Chequeos |

## Referencias

- [Desensamblado de FE4](https://github.com/oliverwstein/FireEmblem4Disassembly):
  se consulta para saber qué hace el juego. No se copia su código.
- [Super Metroid: Rebirth](https://github.com/MrJackSpade/SuperMetroidDecomp):
  inspiración del proyecto.
