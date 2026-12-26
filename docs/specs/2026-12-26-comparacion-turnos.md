# Comparación por órdenes del prólogo

El original resuelve las órdenes entre cuadros de animación. Comparar cuadros
dependería de la velocidad de presentación. Se compara cada orden del jugador
cuando recupera el control. En «Fin de turno» se comprueba el resultado conjunto
de las fases enemigas y los eventos. Las acciones individuales de la IA y las
diferencias que desaparecen antes de volver al jugador quedan fuera de la prueba.

Mesen inicia una partida aislada con el arranque de DAN-80. Solo el estado
inicial del azar (tabla completa y posición) pasa a Core. Cada lado ejecuta
la misma secuencia y conserva su propio estado a partir de ahí. Se compara
también el inicio, antes de la primera orden.

Cada registro identifica orden, unidad y campo con un valor entero. Se usan
campos separados para coordenadas, HP, experiencia y usos de cada arma.
El azar y el turno pertenecen a la partida. La identidad distingue enemigos
repetidos. La primera diferencia incluye ambos valores, incluso si falta uno.
Los registros son temporales. Ampliar la secuencia para DAN-78 debe conservar
la misma comparación.
