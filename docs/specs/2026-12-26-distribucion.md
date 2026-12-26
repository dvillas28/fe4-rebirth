# Distribución para Linux y Windows (DAN-95)

El original se ejecuta en cartucho. Para PC se entregan dos ZIP x86-64 con Godot, .NET, la biblioteca de audio reemplazable y los avisos de licencia. El jugador aporta sus ROMs en el primer arranque.

Una acción al subir el tag permitiría compilar en un entorno limpio, pero el tag precede a la creación manual de la release. Habría que coordinar ambos pasos y probar los archivos después de etiquetar. Elegimos un comando local reproducible desde los archivos versionados del commit, con salidas aisladas que se pueden probar antes de publicar. El autor aprobó cambiar el paso 4 de Versiones. No se publica al integrar en main.

La distribución falla si falta un componente, Godot informa errores o el ZIP contiene rutas personales o material del jugador. Se inspeccionan también el índice y contenido del PCK y las bibliotecas. No se usan las partidas del jugador.
