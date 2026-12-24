# Plan del estado del campo de batalla

[DAN-54](https://linear.app/daniel-villasenor/issue/DAN-54) · [Spec aprobado](../specs/2026-12-24-estado-del-campo-de-batalla.md) · Aprobado el 24 de diciembre de 2026.

El trabajo se hace en `../FE4-dan-54`, en la rama `feat/dan-54-battle-state` derivada de `dev`.

## 1. Extraer la tabla de sangre sagrada

- Crear `src/Fe4.Core/Data/HolyBloodData.cs`: 13 filas con linaje, tipo de arma, ID del arma sagrada, bonos de crecimiento y bonos del arma. Se guarda y carga como `holy-blood.json`. Rechaza linajes repetidos o ausentes.
- Crear `src/Fe4.Extractor/HolyBloodExtractor.cs`. Lee con `OffsetTable` los 13 registros de 16 bytes desde `$8389C9`. Los crecimientos llevan signo. Un tipo de arma o un ítem desconocido detiene la extracción e indica la dirección y el valor.
- Conectarlo en `Program.cs` y en `ExtractedDataFixture.cs`. Basta la ROM japonesa.
- Crear `tools/compare_holy_blood_with_disassembly.py` y agregarlo a `README.md` y a la skill `extract-rom-data`.
- **Verificación.** Pruebas del formato sin ROM y de Baldr con ROM. El comparador revisa los 208 valores (13 × 16) contra `HolyBloodData.csv` en `2bf7b75`. Al alterar un valor en una copia temporal, debe fallar y decir cuál.

## 2. Definir la unidad y su inventario

- Crear en `src/Fe4.Core/Battle/`, como registros inmutables:
  - `InventoryItem.cs`: el ítem y los usos que le quedan, nulo si no se rompe.
  - `BattleUnit.cs`: los campos del spec.
- Los datos que no cambian se consultan por referencia a `CharacterData`, `ClassData` e `ItemData`, sin copiarlos.
- **Verificación.** Cambiar el HP o la casilla de una unidad devuelve otra y deja igual la original.

## 3. Calcular rangos, equipo y estadísticas

- Crear `src/Fe4.Core/Rules/WeaponRanks.cs`: rango según clase y sangre, en el orden del original.
- Crear `src/Fe4.Core/Rules/Equipment.cs`: si una unidad puede usar un arma y cuál equipa al comenzar. Considera rango, armas solo para mujeres y armas sagradas, que exigen sangre mayor de su linaje.
- Ampliar `src/Fe4.Core/Rules/UnitStats.cs`: base, bono y total de cada estadística, suerte y movimiento. `MaxHp` conserva su firma, porque la usa `game`.
- **Verificación, sin ROM.** Un caso por regla:
  - 30 y 31 en el tope, y un bono que lo supera;
  - redondeo hacia abajo y ausencia de tope en enemigos;
  - los siete anillos, y dos iguales que no se acumulan;
  - arma sagrada equipada y sin equipar, Barrier Sword y Shield Sword;
  - sangre menor, dos menores, mayor, clase sin ese tipo de arma y el caso que da A en vez de ★;
  - una primera arma que no se puede usar y se salta.

## 4. Armar el campo de batalla

- Crear `src/Fe4.Core/Battle/BattleMap.cs`: tamaño y terreno por casilla. Rechaza filas incompletas y terrenos fuera de rango.
- Crear `src/Fe4.Core/Battle/BattleState.cs`: mapa, ejércitos y unidades. Consulta la unidad de una casilla y la relación entre ejércitos, y reemplaza una unidad devolviendo un estado nuevo.
- Crear `src/Fe4.Core/Battle/BattleSetup.cs`: arma el estado inicial desde las tablas, el capítulo y el mapa. Un hijo de la segunda generación da un error que remite a M5.
- **Verificación.** Sin ROM, un caso por cada rechazo. Con ROM, se cargan las 37 unidades del prólogo sobre un terreno armado a mano, y Sigurd, Gandolf y el Barbarian de nivel 1 dan los valores del spec.

## 5. Comparar con el juego original

- En Mesen 2.1.1, con la ROM japonesa y un script temporal, llegar al primer turno y capturar las fichas de Sigurd, Gandolf y un Barbarian de nivel 1. Los scripts permanentes son de DAN-80.
- Anotar el caso en `docs/PRUEBAS.md`. Las capturas no se suben.
- **Verificación.** Cada número de las tres fichas coincide, con base y bono separados en Gandolf. Si algo difiere, se corrige la regla, no el valor esperado, y se avisa si cambia el spec.

## 6. Cerrar la tarea

- Regenerar los datos y ejecutar `tools/check.sh` sin pruebas omitidas.
- Revisar `git diff --cached` y excluir ROMs, capturas y archivos de `extracted/`.
- Con autorización, hacer push y abrir el PR a `dev`, con la evidencia y `Fixes DAN-54`. Tras la integración autorizada, comentar en Linear.
