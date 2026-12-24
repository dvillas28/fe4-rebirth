# Guía para agentes

Remake de *Fire Emblem: Genealogy of the Holy War* en Godot con C#. El [README](README.md) explica qué es, cómo se extraen los datos y qué hay en cada carpeta.

## Tickets

El trabajo se organiza en el proyecto [FE4 Remake](https://linear.app/daniel-villasenor/project/fe4-remake-88971e5811d0) de Linear.

- Tomar solo tickets sin bloqueos pendientes. Asignárselo y pasarlo a *In Progress* antes de empezar, para que nadie más lo tome.
- Respetar el alcance del ticket. Lo que aparezca fuera de él va en un ticket nuevo.
- Al terminar, comentar en el ticket qué se hizo, cómo se verificó y qué quedó pendiente. Pasa a *Done* cuando está integrado en `main`.

## Trabajo en paralelo

Cada ticket se trabaja en su propia rama y su propio worktree:

```sh
git worktree add ../FE4-dan-51 -b dan-51-prologue-map
```

Git no copia las ROMs al worktree nuevo. Sin ellas, las pruebas que leen datos se saltan y no verifican nada. Enlazarlas y extraer los datos ahí:

```sh
cd ../FE4-dan-51
ln -s ../FE4/*.smc ../FE4/*.zip .
dotnet run --project src/Fe4.Extractor -- *.zip extracted fe4_english.smc
```

Para chocar menos con otras ramas, cada formato de datos y cada extractor nuevo va en su propio archivo.

## Reglas del proyecto

- **Fidelidad:** las reglas son las del juego original. Un cambio de balance o comodidad es siempre una opción, apagada por defecto.
- **Capas:** `Fe4.Core` tiene datos y reglas, y no depende de Godot. `game` muestra el estado y envía órdenes, sin calcular reglas.
- **Nada del juego original en Git ni en Linear:** ni ROMs, ni parches, ni partidas, ni archivos de `extracted/`.
- **Referencias sin licencia:** el [desensamblado](https://github.com/oliverwstein/FireEmblem4Disassembly) y Super Metroid: Rebirth se consultan para entender, pero no se copia su código ni sus textos.
- **Errores explícitos:** un valor desconocido en la ROM detiene la extracción. No se adivina ni se omite.

## Código

- Código y comentarios en inglés; documentación y tickets en español.
- Commits con [Conventional Commits](https://www.conventionalcommits.org/es/v1.0.0/), en inglés, con el ticket al final del mensaje: `Refs DAN-51`.
- Las advertencias del compilador son errores.

## Antes de dar algo por terminado

```sh
dotnet build
dotnet test                                      # sin pruebas saltadas
godot --headless --path game --quit-after 5      # sin errores
```

Los datos extraídos se comparan además con las tablas del desensamblado. Lo que no se pudo probar se dice en el ticket.
