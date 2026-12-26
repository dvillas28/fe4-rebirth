"""Compare integer state observations keyed by order, unit and field."""


def read_state(lines):
    state = {}
    for number, line in enumerate(lines, 1):
        try:
            order, unit, field, value = line.split()
            key = int(order), unit, field
            value = int(value)
        except ValueError as error:
            raise ValueError(f"Expected order unit field integer on line {number}.") from error
        if key in state:
            raise ValueError(f"Duplicate observation {key} on line {number}. Check the recorder.")
        state[key] = value
    if not state:
        raise ValueError("Empty state log. Check that the recorder reached the map.")
    return state


def first_difference(expected, actual):
    for key in sorted(expected.keys() | actual.keys()):
        left = expected.get(key, "missing")
        right = actual.get(key, "missing")
        if left != right:
            order, unit, field = key
            return f"Order {order}, unit {unit}, field {field}: expected {left}, got {right}"
    return None
