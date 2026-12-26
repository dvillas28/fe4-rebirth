# Datos extraídos incompletos

El original lee valores de la ROM. La ausencia de una propiedad JSON solo ocurre en la representación del remake. Un cero explícito sigue siendo válido donde lo permita el dominio.

DAN-97 exige que cada lector de datos extraídos rechace propiedades obligatorias ausentes e indique el archivo, el campo y cómo regenerarlo. Se permite omitir propiedades anulables, que el extractor no escribe cuando valen null. DAN-120 exige que un paso sin discriminador produzca un error de datos recuperable.

Marcar a mano cada propiedad duplicaría la información de nulabilidad. Exigir parámetros del constructor también obligaría a escribir valores anulables y dejaría fuera propiedades con valor predeterminado. Se usa la nulabilidad de las propiedades que admite el deserializador, solo al leer datos extraídos. Las partidas y la escritura conservan sus opciones.
