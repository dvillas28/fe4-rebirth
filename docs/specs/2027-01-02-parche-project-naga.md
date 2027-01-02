# Parche de Project Naga (DAN-148)

El cartucho japonés no instala traducciones. El juego y la terminal usan sus datos para las reglas y leen el inglés de una segunda imagen concreta. Se conserva el SHA-1 de cada imagen sin cabecera de copiador. El resultado de la extracción y la versión 14 de la instalación siguen iguales.

El [anuncio de la beta 7 de Project Naga](https://forums.serenesforest.net/topic/63676-fe4-translation-patch-open-beta-v7/) ofrece IPS y xdelta para ROMs con y sin cabecera. Pedir una ROM ya preparada obliga a usar otra herramienta. Invocar un programa externo para xdelta añade una dependencia en los tres sistemas y puede requerir archivos temporales. Elegimos leer los IPS del paquete en C# en la biblioteca compartida. La ROM inglesa ya preparada sigue siendo válida.

El autor aprobó conservar los dos campos de la pantalla. La primera entrada es la ROM japonesa 1.0, suelta o en un ZIP con una sola ROM. La segunda es opcional. Acepta el IPS suelto o la ROM traducida en los mismos formatos que la japonesa. En Android se reconoce el contenido sin depender del nombre o de una ruta persistente. No se distribuyen parches ni se guardan ROMs.

IPS da posiciones de archivo. La imagen japonesa se normaliza al leerla. La imagen inglesa admitida ocupa 8 MiB. Si el parche produce 512 bytes más, se reserva ese espacio antes de los datos originales y se quita al leer el resultado. Se validan los registros completos, los límites y el fin del parche. Solo el SHA-1 inglés ya admitido permite iniciar la extracción. Un error indica cómo elegir otra copia y deja intactos los datos anteriores.
