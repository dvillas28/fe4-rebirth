"""Compare integer state observations keyed by order, unit and field."""

import itertools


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


def verify_checkpoints(state, orders):
    """Reject missing observations even when both drivers stopped at the same step."""
    turns = 1
    tables = []
    steps = {step for step, _, _ in state}
    if steps != set(range(len(orders) + 1)):
        raise ValueError(f"Expected checkpoints 0 through {len(orders)}. Check both replay drivers.")
    for step in range(len(orders) + 1):
        if step and orders[step - 1] == "end":
            turns += 1
        if state.get((step, "game", "turn")) != turns:
            raise ValueError(f"Order {step}: expected turn {turns}. Check when control returned.")
        table = tuple(state.get((step, "game", f"rng-{i}")) for i in range(55))
        if None in table:
            raise ValueError(f"Order {step}: incomplete random table. Check both recorders.")
        tables.append(table)
    return sum(before != after for before, after in zip(tables, tables[1:]))


def verify_victory(state, last):
    """The battle must be won by the last order, and not before."""
    won = [state.get((step, "game", "won")) for step in range(last + 1)]
    if won != [0] * last + [1]:
        raise ValueError(f"Expected the victory at order {last}, got {won}. Check that the route takes Evans.")


def verify_answer(state, orders):
    """The first enemy phase must wear out the weapon that Sigurd equipped after attacking, and not the other."""
    step = orders.index("end") + 1
    sword, lance = ([state.get((at, "1@60,13", f"uses-{slot}")) for at in (step - 1, step)] for slot in (0, 1))
    if None in sword + lance or sword[0] != sword[1] or lance[0] <= lance[1]:
        raise ValueError(f"Order {step}: Sigurd should only use the lance, got sword {sword} and lance {lance}. Check the route.")


def is_same_route(seen, expected):
    """Whether both go through the same places in the same order, however long they stay in each one."""
    return [place for place, _ in itertools.groupby(seen)] == [place for place, _ in itertools.groupby(expected)]
