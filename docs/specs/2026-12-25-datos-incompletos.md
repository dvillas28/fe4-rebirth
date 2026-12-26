# Datos extraídos incompletos

El original lee valores de la ROM. La ausencia de una propiedad JSON solo ocurre en la representación del remake. Un cero explícito sigue siendo válido donde lo permita el dominio.

DAN-97 exige que cada lector de datos extraídos rechace propiedades obligatorias ausentes e indique el archivo, el campo y cómo regenerarlo. Se permite omitir propiedades anulables, que el extractor no escribe cuando valen null. DAN-120 exige que un paso sin discriminador produzca un error de datos recuperable.

Marcar a mano cada propiedad duplicaría la información de nulabilidad. Exigir parámetros del constructor también obligaría a escribir valores anulables y dejaría fuera propiedades con valor predeterminado. Se usa la nulabilidad de las propiedades que admite el deserializador, solo al leer datos extraídos. Las partidas y la escritura conservan sus opciones.

Por decisión del autor se resuelven ambos tickets en una rama y un PR porque comparten el contrato de lectura. GameData comprueba además las condiciones que conoce el extractor. Cada clase declara todos los rangos, incluso los que valen none. Armas y bastones incluyen los datos de arma y el objeto roto. El tipo de personaje determina sus campos propios y los dos identificadores de un objeto que deja al caer se guardan juntos.

El extractor escribe el daño de todos los lugares, el nombre y los servicios de cada castillo, el cambio al cerrar cada aldea y el plan de cada unidad ajena al jugador. El lector del capítulo exige esos campos.

El formato omite los nulos. Cuando la fila permite tanto un valor como un nulo, el lector no puede distinguir una eliminación accidental de una omisión válida. Por ejemplo, sin durabilidad el objeto es irrompible y sin turno o destinatario la condición de un evento puede admitir cualquier turno o personaje.
