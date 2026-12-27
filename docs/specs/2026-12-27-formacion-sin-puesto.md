# DAN-146 · Destino de un enemigo sin puesto de formación

Al iniciar la fase enemiga del turno 10 de DAN-145, tras tomar Yngvi, las
primeras nueve acciones coinciden. El miembro del grupo 4 que empezó en
(24,21) está en (32,26). Con índice 34, Mesen lo mueve a (35,22) y Core lo
deja quieto. Esto cambia la casilla del atacante siguiente y el daño a Midir.

El desensamblado 6d88911 (engine/ai/engine.asm y groups.asm, $86:9E0C,
$87:DA52 y $87:DAB8) distingue el grupo sin camino, la guardia de castillo y
el miembro que recibe un destino. En el último caso usa cinco bits de puesto.
El $FF del grupo, representado por null en los datos extraídos, deja 31.
Con el patrón inicial, $87:DCF6 + 2 × 31 cae fuera de sus 18 entradas, en
$87:DD34. La ROM japonesa da (0, −3). La suma se hace en un byte por eje.

Corregir solo la unidad 69 perdería otros casos. Aplicar el desplazamiento a
todo null movería también a Arvis, que llega por evento individual. Se conserva
el puesto efectivo del grupo al formar el ejército inicial y se aplica la
regla al calcular el destino, sin cambiar el objetivo común ni la guardia.

Las llegadas de grupo usan los mismos cinco bits. Las filas recordadas por la
IA son bytes, incluso cuando quedan fuera del mapa. Una fila 2 desplazada
tres lugares queda en 255 y debe sobrevivir al guardado y a la carga.
