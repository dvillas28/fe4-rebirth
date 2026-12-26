# Verificación de los lectores

1. Aplicar en JsonFormat y los lectores de Fe4.Core/Data el contrato de presencia. Comprobar DAN-97 con datos sintéticos en las pruebas de cada lector. Cubrir las tres tablas de GameData, los diez formatos restantes, incluidos los bonos de combate ya probados, y las omisiones permitidas en las pruebas de ida y vuelta.
2. Convertir errores de discriminador en errores de datos. Para DAN-120 quitar step de una pausa en ChapterEventsTests y exigir la ruta y la instrucción de volver a extraer sin usar ROM.
3. Ejecutar tools/check.sh con ambas ROM para comprobar también la compatibilidad con archivos reales y el arranque en Godot.
4. En GameDataTests quitar rangos y campos condicionales de armas, bastones y personajes. Probar los discriminadores de planes, diálogos y eventos, incluida la ruta JSON de los pasos y condiciones de evento.
5. En ChapterDataTests retirar por separado los campos propios de castillos, aldeas y unidades de otros ejércitos. En GameDataTests cubrir los cuatro tipos de personaje y el objeto roto de armas y bastones.
