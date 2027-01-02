# Plan de investigación para las escenas de batalla del prólogo

[DAN-172](https://linear.app/daniel-villasenor/issue/DAN-172/hacer-el-inventario-de-las-animaciones-de-batalla-del-prologo) · [Inventario](../specs/2027-01-02-inventario-batallas-del-prologo.md)

## Enfoques

| Enfoque | Qué permite estimar | Límite |
| --- | --- | --- |
| Recorrer el catálogo global de la ROM | Variantes y grupos que el motor ofrece | Incluye clases, terrenos y tomos de otros capítulos |
| Jugar una partida y anotar lo visto | Casos observados, incluida la sincronización | Una sola partida pierde armas opcionales, cambios por eventos, críticos y roturas |
| Cruzar reparto, equipo, eventos y terreno con las tablas de presentación | Casos del prólogo, lo que comparten y las condiciones de cada variante | Deja para la implementación las reproducciones de casos raros y los tiempos cuadro a cuadro |

Se eligió el cruce estático. El inventario describe evidencia y límites en el spec. El plan agrupa trabajo por subsistema y propone casos de aceptación. El seguimiento y las decisiones del autor se registran en Linear.

## Comprobaciones de DAN-172

| Trabajo | Evidencia y comprobación |
| --- | --- |
| Reconstruir el reparto | Cruzar `chapters/prologue.json` y `chapters/prologue-events.json` con `characters.json`, `classes.json` e `items.json`. Incluir las llegadas por turno, el regreso de Midir, los refuerzos, la entrega de Arvis, la tienda de segunda mano y la condición de ascenso |
| Relacionar lo que se dibuja | Revisar las filas de clase, género y arma, las categorías, los programas de ronda y los efectos. Distinguir identidad de programa de identidad de gráficos o paleta |
| Clasificar habilidades y fondos | Cruzar `combat.json` y los datos de habilidades con el despacho de rondas y pancartas. Leer los tipos de casilla en `maps/prologue/map.json`, cambios de terreno en capítulos y eventos y costes en `terrain.json`. Atribuir fondo, primer plano y selección a sus tablas |
| Entregar una propuesta revisable | Enviar primer caso, alternativas y división al autor por el orquestador. Comprobar que cada grupo tiene un caso que se pueda aceptar, dependencias y una incertidumbre acotada |
| Verificar el cambio | Revisar enlaces y referencias de ROM, contrastar los recuentos y comprobar `git diff --check` y `tools/check.sh` en el worktree con las dos ROMs locales. La suite se apoya en los datos existentes. La prueba manual de cambios visibles corresponde a la implementación posterior |

## Primer caso propuesto

**Noish con Steel sword contra Barbarian con Iron axe, a una casilla, sobre llanura.** Ambas unidades y ambas armas están disponibles desde el comienzo. Critical de Noish permite comprobar la presentación del crítico sin esperar a Ethlyn. Sigurd contra el mismo rival también está disponible desde el principio y cubriría antes Knight Lord. Su crítico por parentesco necesita la llegada y la posición de Ethlyn, además del efecto previo en el mapa. Por eso se propone Noish para el primer caso.

Usar un combate legal para recorrer la entrada, el intercambio y el regreso al mapa. Para probar cada resultado, usar registros deterministas de una resolución válida o dirigir el azar en las pruebas. Contra el Barbarian inicial de nivel 1 en llanura, Noish tiene 100 % de acierto. Probar un golpe normal de Noish, un crítico suyo que derrota al rival y un fallo de la respuesta enemiga. Para el crítico sin derrota usar el Barbarian de nivel 5 con Iron axe y HP completo en llanura. Así se mantiene el mismo par de clases y armas. El fondo fijo del primer caso acota el trabajo. A igualdad de orden y azar, la opción Mapa y la escena completa deben terminar con el mismo HP, equipo, recompensas y fase. La decisión sobre los costados de la imagen queda con el autor.

## Alcance aprobado para estimar M4

El autor aprobó los siete bloques de la tabla. El primer caso sigue siendo una recomendación y la división en tickets se concretará tras probarlo. [Decisión del autor](https://linear.app/daniel-villasenor/issue/DAN-172/hacer-el-inventario-de-las-animaciones-de-batalla-del-prologo#comment-d82dcf04).

La complejidad es relativa dentro de este inventario. Se refiere a los caminos distintos de la presentación y a las comprobaciones que exigen. Conviene volver a estimar tras el primer caso, cuando se conozca el esfuerzo de preparar cada recurso y comprobar sincronización.

| Grupo | Alcance y criterio para aceptarlo | Esfuerzo, dependencia y riesgo |
| --- | --- | --- |
| Primer caso y opción Mapa | El caso propuesto completo, con entrada y salida, HP sincronizado y combate en el mapa al desactivar la escena | Alto. Punto de partida para los demás. Acordar composición widescreen y comprobar que la presentación consume el resultado de `Fe4.Core` sin volver a calcularlo |
| Armas físicas a una casilla | Resto de espadas, lanzas y hachas. Incluir variantes de clase, los dos sentidos del intercambio, arma rota que aún ataca y una ronda iniciada por Vantage | Medio después del primer caso. Mostrar un representante por programa compartido y comprobar diferencias de arma, hoja y paleta. Los asaltos se prueban con fondos |
| Físicos a distancia | Bow Knight y Hunter con Iron bow, Javelin y Hand axe a 1 y 2. Comprobar la categoría cuerpo a cuerpo y la arrojadiza, el proyectil, la falta de respuesta y dos unidades capaces de responder. Incluir el duelo guionado de Jungby con Warrior y Hand axe. Comprobar en el emulador con ambas opciones de animación si fuerza la escena, y comprobar la cita de Gandolf, el crítico que derrota a Midir, la cita de Midir y el regreso al evento | Alto. Depende del primero y de las variantes físicas. El duelo requiere el flujo de eventos. Riesgo de desfasar cámara, turno del atacante e impacto |
| Fire de Azel | Un mismo tomo a 1 y 2, con golpe, fallo y un rival sin respuesta a 2 | Alto. Depende del primero y comparte comprobaciones de distancia con proyectiles. Efecto, respuesta del blanco y momento del impacto requieren verificaciones propias |
| Fondos y asaltos | Camino, llanura, castillo y los demás fondos alcanzables. Probar el asalto al guardia y las citas generales de DiMaggio y Gerrard antes de la primera ronda. Para Gerrard, usar una partida en la que Sigurd pelee primero. Probar también un puente, una aldea dañada y el primer plano con y sin el equipo que lo oculta | Alto. Puede avanzar después del primer caso con sus mismas clases. El riesgo principal es demostrar qué combinaciones suceden y conservar la lectura en pantallas anchas |
| Críticos por apoyo y cierre de resultados | Probar el efecto previo de hermanos y el de pareja cuando sale un crítico, y su ausencia con apoyo adyacente y sin críticos. Comprobar que Ethlyn junto a Quan y Sigurd reciba solo el bono de pareja. Con Midir como primer rival de Gerrard, comprobar su diálogo propio y la supresión de la cita general. Comprobar cómo se encadenan cita de muerte, experiencia, subida de nivel, derrota y rotura. Los mensajes de objeto u oro por combate requieren un caso alcanzable en el alcance aprobado | Medio después del primero. Reusar los avisos y el resultado del combate que ya usa el mapa. Probar una secuencia de varios golpes con Accost o Pursuit |
| Heal | Curar a un aliado herido en el mapa y a una unidad en el patio, incluido el último uso en ambos modos de animación. En el patio comprobar los puestos en modo Mapa y el fondo Castle y el regreso al patio en la escena completa | Medio. Depende de la presentación base y va por el flujo de apoyo. DAN-177 aporta la comparación del último uso con las animaciones apagadas |

El desensamblado confirma que el duelo guionado de Jungby fuerza la escena completa incluso en Mapa. Se consultará al autor cómo aplicar esa excepción al juego antes de definir el comportamiento de la opción. Cualquier uso aliado de Valflame se estudiaría en la presentación del mapa. Los ascensos siguen como observación del inventario, fuera de los siete bloques aprobados. Las animaciones de otros capítulos corresponden a sus respectivos capítulos.
