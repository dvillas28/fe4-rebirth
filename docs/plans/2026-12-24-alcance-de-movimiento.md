# Plan del alcance y las rutas de movimiento

[DAN-60](https://linear.app/daniel-villasenor/issue/DAN-60) · [Spec aprobado](../specs/2026-12-24-alcance-de-movimiento.md) · Aprobado el 24 de diciembre de 2026.

El trabajo se hace en `../FE4-dan-60`, en la rama `feat/dan-60-movement-range` derivada de `dev`. No hay datos nuevos que extraer.

## 1. Guardar las zonas del mapa

- `src/Fe4.Core/Battle/BattleMap.cs`: recibir las zonas de cada casilla, además del terreno, y responder cuáles tiene una. Rechaza un tamaño distinto al del terreno y valores fuera de rango. `From(MapData)` las toma de `Areas`.
- `src/Fe4.Core/Battle/BattleState.cs`: guardar qué zonas están abiertas, ninguna al comenzar. `With` las conserva.
- **Verificación, sin ROM.** Cada rechazo, y que reemplazar una unidad no cambie las zonas abiertas.

## 2. Calcular el alcance

- Crear `src/Fe4.Core/Rules/MovementRange.cs`, con dos entradas: el alcance normal y el de `Canto`, que recibe el movimiento restante. El resultado no cambia después de creado.
- Recorrer las casillas de mayor a menor movimiento restante, con el costo de `TerrainData.MoveCostOf` y el movimiento de `UnitStats.Movement`.
- **Verificación, sin ROM.** Un caso por regla:
  - gasto exacto del movimiento, y una décima menos que no alcanza;
  - un rodeo por camino que sale más barato que la línea recta;
  - terreno intransitable y partida desde terreno prohibido;
  - paso entre unidades propias y aliadas, sin detenerse;
  - bloqueo por enemigas y neutrales;
  - bordes del mapa;
  - zona cerrada, zona abierta, casilla con dos zonas y una sola abierta, y unidad que no es del jugador;
  - Leg Ring;
  - unidad sin salida, y rodeada solo de aliados.

## 3. Calcular el ataque

- En el mismo archivo, marcar las casillas de ataque con las armas que acepta `Equipment.CanEquip`, y aplicar la regla de las armas de 10 casillas.
- **Verificación, sin ROM.** Alcances 1, 2, 1–2, 1–10 y 3–10; dos armas que se complementan; un arma que la unidad no puede usar; un bastón; ningún ataque desde la casilla de un aliado ni hacia el borde; y `Canto` sin ataque, también con un arma de 10 casillas.

## 4. Calcular la ruta

- En el resultado, entregar la ruta hasta un destino. Los empates se resuelven hacia arriba, abajo, izquierda y derecha, en ese orden.
- **Verificación, sin ROM.** Ruta recta, rodeo, paso por un aliado, empate, ruta vacía y destino inválido, cuyo error nombra la unidad y la casilla. En un mapa variado, la ruta a cada destino parte junto a la unidad, avanza de a una casilla y su costo coincide con el movimiento gastado.

## 5. Comparar con el juego original

- En Mesen 2.1.1, con la ROM japonesa y un script temporal, tomar a Sigurd y a Arden en el primer turno y leer la tabla de movimiento del juego. Los scripts permanentes son de DAN-80.
- Comparar las 2048 casillas del mapa para cada uno: movimiento restante, ataque o fuera de alcance.
- Agregar a `tests/Fe4.Extractor.Tests/PrologueBattleTests.cs` una prueba con ROM que fije esos dos resultados con unos pocos valores.
- Anotar el caso en `docs/PRUEBAS.md`. No se suben capturas ni volcados de memoria.
- **Verificación.** Ninguna diferencia. Al alterar un costo en una copia temporal, la comparación debe fallar. Si algo difiere, se corrige la regla y se avisa si cambia el spec.

## 6. Cerrar la tarea

- Ejecutar `tools/check.sh` sin pruebas omitidas.
- Revisar `git diff --cached` y excluir ROMs, volcados y archivos de `extracted/`.
- Con autorización, hacer push y abrir el PR a `dev`, con la evidencia y `Fixes DAN-60`. Tras la integración autorizada, comentar en Linear.
