# Qué estamos construyendo

Un remake de *Fire Emblem: Genealogy of the Holy War* en Godot con C#, con las reglas del original. Alcance y decisiones en [SPEC.md](SPEC.md); instalación en [README.md](README.md) y comandos en [docs/guide](docs/guide/development.md).

# Stack y estructura

.NET 10, Godot 4.8 (versión .NET) y xUnit.

- `src/Fe4.Core`: datos y reglas. No depende de Godot.
- `src/Fe4.Extractor`: convierte la ROM en archivos abiertos, en `extracted/`.
- `game`: proyecto de Godot. Muestra el estado y envía órdenes; no calcula reglas.
- `tests`: pruebas.
- `tools`: chequeos.
- `docs/specs`, `docs/plans`: un spec y un plan por funcionalidad, `AAAA-MM-DD-tema.md`.
- `docs/PRUEBAS.md`: pruebas hechas a mano en el juego.
- `docs/guide`: cómo jugar, desarrollar, comparar con el original y publicar. El README solo presenta el proyecto y enlaza aquí.
- `docs/images`: capturas del README. Solo pantallas completas del juego, aprobadas por el usuario.

# Ciclo de una tarea

El usuario ya autorizó este ciclo completo, incluidos push, PR e integración en `dev`. No se le pide aprobación en cada paso, solo en los casos de [Cuándo preguntar](#cuándo-preguntar).

1. Tomar en Linear un ticket sin bloqueos, asignárselo y pasarlo a *In Progress*.
2. Comparar 2 o 3 enfoques y elegir uno.
3. Escribir el spec y el plan: qué hace el original, qué se eligió y por qué, tareas, archivos y cómo se verifica cada una.
4. Crear rama y worktree, implementar y correr `tools/check.sh`.
5. Si cambió algo visible, probarlo en el juego y anotarlo en `docs/PRUEBAS.md`: caso, pasos, esperado y obtenido.
6. Abrir un PR a `dev` con el resultado de `tools/check.sh`, que GitHub no puede correr completo porque no tiene las ROMs.
7. Pasar el ticket a *In Review*, pedir la [revisión](#revisión) y resolver lo que encuentre. Si obliga a rehacer una parte grande, el ticket vuelve a *In Progress*.
8. Integrar en `dev` solo si el último commit cumple todo esto:
   - `tools/check.sh` pasó sin pruebas omitidas, igual que las comprobaciones del plan;
   - la CI pasó;
   - el informe de la revisión llegó, lo cubre y no deja hallazgos graves sin resolver.
9. Comentar la evidencia en el ticket y pasarlo de *In Review* a *Done*.
10. Resumir al usuario qué se hizo, qué se decidió sin consultarle y qué no se pudo comprobar.

En un cambio pequeño, los pasos 2 y 3 caben en la descripción del PR, sin archivos.

## Cuándo preguntar

Antes de seguir, consultar al usuario con una recomendación si:

- cambia una decisión de `SPEC.md`, o el resultado se aparta del original;
- es cuestión de gusto: cómo se ve, se siente o se controla el juego;
- hay que instalar algo o descargar un paquete grande;
- la acción es difícil de deshacer, como borrar o sobrescribir algo sin respaldo, o reescribir una rama compartida;
- hay que publicar o integrar en `main`;
- cambian las reglas de este archivo;
- el revisor y el autor del cambio no se ponen de acuerdo en un hallazgo grave o en si lo es, o la cuarta revisión, o una posterior, deja hallazgos graves, aunque ya estén corregidos;
- una comparación con el original falla y no se sabe por qué.

## Revisión

Revisa un agente nuevo, que no participó en el cambio. De preferencia, un modelo de otro proveedor; si no hay, otra instancia de Claude. Si nadie puede revisar, el PR espera: solo el usuario puede decidir integrarlo así.

- **Recibe** el ticket, el spec y el plan, el PR y cómo consultar el desensamblado. No recibe la conversación ni qué conclusión se espera.
- **Busca** errores, diferencias con el original, reglas de este archivo que no se cumplen, pruebas que no prueban lo que dicen y afirmaciones sin evidencia.
- **Entrega** cada hallazgo con archivo, línea, un caso que falla y si es grave o menor. No cambia archivos ni integra.

Un hallazgo es grave si da un resultado incorrecto, pierde datos, no cumple el ticket o afirma algo que no se comprobó. Un problema que solo ocurre con una ROM alterada es menor, porque el juego solo acepta las dos ROMs conocidas; la extracción igual tiene que detenerse ante un valor desconocido. Un hallazgo menor se corrige o se descarta con el motivo.

Todo commit posterior al informe se revisa antes de integrar. Basta con revisar lo que cambió desde el último commit revisado. El informe y lo que se hizo con cada hallazgo se comentan en el PR.

# Reglas de código

- Código, comentarios, commits, `README.md`, `docs/guide` y plantillas de issues en inglés. El resto de la documentación y los tickets, en español.
- Las advertencias del compilador son errores.
- Las pruebas de `Fe4.Core` arman sus propios datos y corren sin ROM.
- El azar se recibe como dependencia. Nada usa `System.Random` ni estado global.
- Cada formato de datos y cada extractor nuevo va en su propio archivo, para chocar menos con otras ramas.
- Un error dice qué falta y cómo seguir.

# Datos y dominio

- Los valores salen de la ROM, nunca de la memoria ni de una wiki.
- Un valor desconocido en la ROM detiene la extracción. No se adivina ni se omite.
- El [desensamblado](https://github.com/oliverwstein/FireEmblem4Disassembly) dice qué hace el original y dónde está cada dato. No tiene licencia: se consulta, pero no se copian su código ni sus textos. Lo mismo vale para Super Metroid: Rebirth.

# Git

- `main`: versiones que se pueden mostrar. Entra solo desde `dev`, con merge commit y cuando el usuario lo pide.
- `dev`: integración. Las tareas entran con squash: una tarea, un commit.
- `tipo/dan-51-nombre-en-ingles`: una sola tarea, sale de `dev`. Tipos: feat, fix, docs, refactor, test, chore.
- Mensajes con [Conventional Commits](https://www.conventionalcommits.org/es/v1.0.0/) en inglés. El título del PR se vuelve el mensaje del squash, y su descripción termina en `Fixes DAN-51`.
- Cada agente se incluye como coautor en todos sus commits y en el mensaje del squash: `Co-authored-by: Codex <noreply@openai.com>` o `Co-authored-by: Claude Code <noreply@anthropic.com>`. Si participaron los dos, van las dos líneas.
- Nunca `git add .`: agregar archivos específicos y revisar `git diff --cached`.
- Push, PR e integración en `dev`, según el [ciclo de una tarea](#ciclo-de-una-tarea). Integrar en `main` y publicar, solo cuando el usuario lo pide.

El equipo no tiene memoria para dos tareas pesadas a la vez. `tools/check.sh` y las comparaciones con Mesen esperan su turno solas, y puede tomar varios minutos: no se cancelan ni se saltan. Todo lo demás que sea pesado, como exportar, correr todas las pruebas o abrir el juego o un emulador, se corre con `tools/heavy.py <comando>`.

Cada tarea usa su propio worktree. Git no copia las ROMs, así que hay que enlazarlas:

```sh
git worktree add ../FE4-dan-51 -b feat/dan-51-prologue-map dev
cd ../FE4-dan-51
ln -s ../FE4/*.smc ../FE4/*.zip .
dotnet run --project src/Fe4.Extractor -- *.zip extracted fe4_english.smc
```

## Versiones

Cada hito de Linear termina en una versión: M3 es `v0.3.0`, M4 es `v0.4.0`, y el juego completo será `v1.0.0`. Un arreglo o un avance entre hitos sube el último número: `v0.3.1`. M4.5 no reserva un número: Android ocupa la última versión disponible en `main` cuando esté listo.

Cuando el usuario pide publicar una:

1. En un PR a `dev`, poner el número en `config/version` de `game/project.godot`, escribir el resumen en español en `docs/releases/v0.4.0.md` y actualizar en el README lo que ya se puede hacer. El resumen lleva la línea `<!-- pre-release -->` solo si la versión no se puede jugar.
2. Abrir un PR de `dev` a `main` titulado `chore: release v0.4.0` e integrarlo con merge commit cuando pasen la CI y *Release*, que arma los dos ZIP y los abre en Linux y en Windows. No necesita otra revisión, porque solo trae tareas ya revisadas. Después de `git fetch origin`, `git diff origin/dev origin/main` no debe mostrar nada.
3. Esperar a que *Release* termine en `main`. Vuelve a armar y a probar los ZIP, y solo entonces crea el tag en el merge commit y publica la versión con el resumen, el aviso de .NET, la lista de PRs y los ZIP. Si falla antes de publicar, no queda ningún tag: se corrige la causa y se vuelve a ejecutar. Si GitHub publica pero no lo confirma, el error lo dice, y volver a ejecutar no publica dos veces. Los detalles están en [docs/guide/releases.md](docs/guide/releases.md).

Si el número ya tiene tag, *Release* no publica nada y lo dice. Así se puede llevar solo documentación a `main`.

Un tag publicado no se mueve: si algo salió mal, se publica otra versión. Nunca se adjuntan ROMs, datos extraídos ni exportaciones de prueba, que incluyen rutas de la máquina.

# Seguimiento

El avance vive solo en el proyecto [FE4 Rebirth](https://linear.app/daniel-villasenor/project/fe4-rebirth-88971e5811d0) de Linear. En el repositorio no hay listas de pendientes ni estados.

- Lo que aparece fuera del alcance de un ticket va en un ticket nuevo.
- Lo que se descarta pasa a *Canceled* con el motivo. No se borra.
- Una decisión del usuario se anota en el ticket como **Decisión del autor**. Si cambia el producto, también en `SPEC.md`.

Comentario de cierre:

```md
**Evidencia**
- PR #NN integrado en dev (squash abc1234).
- tools/check.sh sin errores, N pruebas.
- Comparación o prueba manual: qué se comparó y el resultado.

**Queda pendiente:** nada, o el ticket que lo cubre.
```

# Está prohibido

- Subir a Git o a Linear ROMs, parches, partidas, capturas de memoria o archivos de `extracted/`.
- Dar por verificado algo que no se ejecutó, o contar como aprobadas pruebas que se saltaron.
- Cambiar decisiones de `SPEC.md` sin preguntar.
- Instalar programas o descargar paquetes grandes sin preguntar.

# Tareas y skills

Las skills del repositorio están en `.agents/skills/`. Las marcadas con * son personales del usuario: si no están disponibles, seguir las reglas de este archivo.

| Tarea | Skill |
| --- | --- |
| Extraer un dato nuevo de la ROM | `extract-rom-data` |
| Commits | `autocommit`* |
| Descripción de un PR | `pr-description`* |
