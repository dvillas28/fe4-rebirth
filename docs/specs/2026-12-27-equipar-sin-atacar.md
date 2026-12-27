# DAN-153 · Equipar otra arma sin atacar

## Qué hace el original

Desensamblado `6d88911`: `docs/guide/10-menus-over-the-map.md`, `engine/menus/unit_menu.asm`,
`unit_menu_slots.asm` e `item_list.asm`, `engine/items/inventory.asm` y `engine/map/unit_movement.asm`.

- **Cuándo aparece.** そうび está en el menú si la unidad puede equipar dos o más armas en ese momento
  (`rsUnitMenuCheckEquip`, `$85:E539`). La comprobación no mira el modo del menú ni el lugar, y su lista es
  la única que se arma durante `Canto` (`rlBuildUnitMenuSlotLists`, `$84:F786`). Por eso también aparece en la
  puerta del castillo propio, en el puesto de guardia y en el menú que se abre al elegir guardar.
- **Qué armas ofrece.** Las que pasan `rlCheckWeaponEquippable` (`$84:F60C`): rango, sangre, género y tomos
  con usos. Una unidad silenciada no puede equipar magia. La equipada va primero y el resto sigue el
  orden del inventario.
- **En qué lugar.** Después de esperar y dar oro, y antes de la animación. Volver al castillo, que solo
  tiene quien lo guarda, va al final.
- **Qué hace.** Equipa el arma y vuelve a abrir el menú (`$85:9668`). No gasta la acción.
- **Qué pasa al deshacer.** `rlUndoUnitMove` (`$88:ADE9`) solo devuelve la unidad a su casilla. No guarda ni
  repone el arma, así que la elegida se conserva.
- **Guardar.** El menú quita *Guardar* cuando una unidad termina su acción. Equipar no la termina.

## Enfoques

1. **Una orden propia de `Fe4.Core`, sin casilla (elegida).** Cambia el arma al momento. Que se conserve al
   deshacer, que se guarde y que el aviso al salir la tome en cuenta salen sin código extra, porque el
   movimiento sin confirmar vive solo en `game`.
2. **Un arma opcional en cada orden.** Agrega un dato a todas y pierde el arma al deshacer, que no es lo que
   hace el original.
3. **Recordar el arma en `BattleControl` hasta actuar.** Pone una regla en la interfaz y repite el problema
   del 2.

## Diseño

- `Equipment.ChoicesOf` devuelve las armas entre las que se puede elegir, o ninguna si hay menos de dos.
- `EquipOrder(UnitId, Slot)` solo vale para una unidad del jugador que puede actuar, con un arma de esa lista.
  Se acepta durante `Canto` y en la puerta del castillo propio. No produce eventos: no hay nada que mostrar.
- Elegir el arma que ya tiene deja la misma partida, así que no aparece el aviso al salir.
- Dentro del castillo se acepta si la unidad puede salir o guardar. El original la ofrece después de uno de esos
  pasos. Como se pueden deshacer y el arma se conserva, el resultado es el mismo.
- El menú de la unidad y el que confirma la guardia agregan *Equip*. Usa la misma lista que atacar, con ataque,
  acierto y evasión comparados con el arma equipada.

La IA no usa la orden. Sus unidades siguen eligiendo arma al atacar.
