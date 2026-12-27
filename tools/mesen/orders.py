"""Validate the shared prologue route before either game starts."""


def validate_orders(orders):
    if not orders:
        raise ValueError("Empty route. Provide at least one player order.")
    for step, line in enumerate(orders, 1):
        match line.split(" "):
            case ["end"] | ["store", "2", "0"]:
                continue
            case ["wait" | "enter" | "visit" | "seize", x, y, dx, dy] | ["wait", x, y, dx, dy, "1"]:
                tiles = [(x, y), (dx, dy)]
            case ["sortie", x, y, dx, dy] | ["equip" | "guard", x, y, dx, dy, "0" | "1" | "2" | "3" | "4" | "5" | "6"]:
                tiles = [(x, y), (dx, dy)]
            case ["talk", x, y, dx, dy, tx, ty]:
                tiles = [(x, y), (dx, dy), (tx, ty)]
            case ["attack" | "assault", x, y, dx, dy, "0" | "1" | "2" | "3" | "4" | "5" | "6", tx, ty] | ["heal", x, y, dx, dy, "1", tx, ty]:
                tiles = [(x, y), (dx, dy), (tx, ty)]
            case _:
                raise ValueError(f"Order {step}: check action, slot and arguments in {line!r}.")
        for tile in tiles:
            if not all(n.isascii() and n.isdecimal() and int(n) < limit
                       for n, limit in zip(tile, (64, 32))):
                raise ValueError(f"Order {step}: {tile} must be on the 64x32 map.")
