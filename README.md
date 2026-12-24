# FE4

Remake de *Fire Emblem: Genealogy of the Holy War* (SNES, 1996) en Godot con C#.
Proyecto de fans, sin afiliación con Nintendo ni Intelligent Systems.

**Estado:** inicio del proyecto. Todavía no hay nada jugable.

## Objetivos

- Reglas fieles al original por defecto. Todo cambio de balance o comodidad es opcional.
- Widescreen, iluminación dinámica y efectos 3D.
- Controles clásicos y modernos (mouse y táctil).
- Windows, Linux y Android.

La primera meta es el prólogo, jugable de principio a fin.

## ROMs

El repositorio no incluye ROMs ni assets del juego: cada persona usa los suyos.
Los hashes se calculan sin el header de 512 bytes, si lo hay.

| ROM | Uso previsto | SHA-1 |
| --- | --- | --- |
| Japonesa 1.0 | Datos, gráficos y audio | `90f0bdeaf0151899f96281258fcb30899fbd0d44` |
| Inglesa (Project Naga) | Texto en inglés | `2b6eb74646a527ba293b0e004db3e0134a28dc6c` |

## Commits

Se usa [Conventional Commits](https://www.conventionalcommits.org/es/v1.0.0/), en inglés:
`type(scope): description`, por ejemplo `feat(extractor): read character table`.

## Referencias

- [Desensamblado de FE4](https://github.com/oliverwstein/FireEmblem4Disassembly):
  se consulta para saber qué hace el juego. No se copia su código.
- [Super Metroid: Rebirth](https://github.com/MrJackSpade/SuperMetroidDecomp):
  inspiración del proyecto.
