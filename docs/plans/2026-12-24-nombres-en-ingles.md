# Plan de extracción de nombres en inglés

[DAN-56](https://linear.app/daniel-villasenor/issue/DAN-56) · [Spec aprobado](../specs/2026-12-24-nombres-en-ingles.md)

El trabajo se hace en `../FE4-dan-56`, en la rama `feat/dan-56-english-names` derivada de `dev`. Mantener las ROMs enlazadas, los datos y cualquier captura de referencia fuera de Git.

## 1. Comprobar de dónde sale cada nombre

- Examinar cómo Project Naga selecciona los nombres de personajes, clases e ítems. Seguir en Mesen la lectura de un jefe, un enemigo genérico, una clase y un ítem hasta el rótulo que aparece en el menú. Comparar también dos registros que compartan nombre. Usar FE4Builder como referencia de formato.
- Documentar en el [spec](../specs/2026-12-24-nombres-en-ingles.md) la tabla o dirección, el identificador que se usa, la codificación y el criterio de fin de cada grupo. Distinguir los identificadores del registro y del nombre. Para los 63 jugables, conservar la lectura de texto de `Names.cs`.
- **Verificación.** Enumerar las referencias de 569 personajes, 72 clases y 138 ítems. Contar por separado registros, nombres compartidos y entradas sin rótulo demostrable. Si falta un rótulo, mostrar el caso al autor antes de decidir cómo representarlo. Una traducción manual queda fuera del plan.

## 2. Leer el texto y los rótulos de menú

- Crear `src/Fe4.Extractor/EnglishNameExtractor.cs` para resolver referencias por grupo. Reutilizar `Names.cs` donde coincida el alfabeto. Leer por desplazamiento de archivo los datos que estén más allá de 4 MB.
- Si se confirman rótulos gráficos, aislar la lectura en `src/Fe4.Extractor/MenuLabelReader.cs`. Determinar la disposición de los píxeles y la separación de letras desde la ROM. Comprobar el formato antes de reutilizar el lector de gráficos de cuatro planos. Reconstruir el rótulo con los glifos identificados y exigir coincidencia exacta y lectura inequívoca.
- Ante una referencia, código o letra desconocidos, lanzar `RomException` con el grupo, el identificador y la posición afectada. No sustituir por el japonés cuando la ROM inglesa está presente.
- **Verificación.** En `tests/Fe4.Extractor.Tests/EnglishNameExtractorTests.cs`, comprobar cada formato observado, los límites de tablas, el espaciado y la puntuación. Forzar datos truncados y códigos desconocidos con datos sintéticos. Para imágenes, probar también una lectura ambigua.

## 3. Incorporar los nombres a los datos existentes

- En `src/Fe4.Core/Data/Records.cs`, agregar `EnglishName` opcional a `ClassData` e `ItemData`. Conservar la propiedad existente de `CharacterData`. En `src/Fe4.Extractor/TableExtractor.cs`, usar el lector nuevo solo cuando se entregue la ROM inglesa. Mantener la interfaz de línea de comandos y los archivos JSON actuales.
- **Verificación sin ROM.** En `tests/Fe4.Core.Tests/EnglishNameTests.cs`, guardar y cargar registros sintéticos con y sin el campo opcional. Comprobar que los archivos anteriores siguen siendo legibles.
- **Verificación con ROM.** En `tests/Fe4.Extractor.Tests/TableExtractorTests.cs` y `ExtractedDataFixture.cs`, comparar una extracción japonesa con una bilingüe. Al excluir solo `englishName`, los datos deben ser idénticos. Verificar los 63 nombres previos por identificador y revisar usos de `Single` por nombre que podrían dejar de ser únicos.

## 4. Validar la cobertura y el resultado visible

- Crear `tools/compare_english_names.py` para cotejar por identificador el JSON con una lectura independiente de la ROM inglesa. Para gráficos, comparar el rótulo original con la representación del nombre extraído usando la fuente de la ROM. Identificar cada diferencia y detectar referencias omitidas, duplicadas o intercambiadas. Documentar su uso en `README.md`.
- Ejecutar `tools/compare_with_disassembly.py` para verificar que los datos japoneses se conservan. Informar los totales de ambos controles por separado. Alterar una copia temporal de un nombre y comprobar que el comparador falla en el identificador correcto.
- Registrar en `docs/PRUEBAS.md` los ejemplos verificados en Mesen. Si DAN-65 ya está en la base, comprobar el panel con ambas ROMs y con solo la japonesa. Evitar cambios en la interfaz del mapa.
- Regenerar los datos bilingües y ejecutar `tools/check.sh` sin pruebas omitidas. Revisar el diff preparado e incluir a Codex como coautor de los commits. Con autorización, abrir el PR a `dev` con la evidencia y `Fixes DAN-56`. Registrar el resultado en Linear tras la integración autorizada.
