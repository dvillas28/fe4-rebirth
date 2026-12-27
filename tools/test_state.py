import unittest

from mesen.orders import validate_orders
from mesen.state import first_difference, read_state


class StateTests(unittest.TestCase):
    def test_shared_route(self):
        validate_orders(["wait 61 12 61 13", "attack 60 13 51 13 0 51 14", "end"])
        for order in ("wait 1 2 3", "wait 64 0 0 0", "attack 0 0 0 0 0 1 32", "end extra"):
            with self.assertRaisesRegex(ValueError, "Order 2"):
                validate_orders(["end", order])

    def test_first_changed_order(self):
        original = read_state(["10 game position 7", "2 ally-1 hp 31"])
        replay = read_state(["2 ally-1 hp 30", "10 game position 8"])
        self.assertEqual(first_difference(original, replay),
                         "Order 2, unit ally-1, field hp: expected 31, got 30")

    def test_presence_in_both_directions(self):
        initial = read_state(["0 game turn 1"])
        more = read_state(["0 game turn 1", "0 enemy-1 x 0"])
        self.assertIsNone(first_difference(initial, initial.copy()))
        self.assertIn("expected 0, got missing", first_difference(more, initial))
        self.assertIn("expected missing, got 0", first_difference(initial, more))

    def test_invalid_logs(self):
        for lines in ([], ["0 game turn"], ["0 game turn 1"] * 2):
            with self.assertRaises(ValueError):
                read_state(lines)


if __name__ == "__main__":
    unittest.main()
