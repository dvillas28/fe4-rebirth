import unittest

from mesen.orders import validate_orders
from mesen.state import first_difference, is_same_route, read_state, verify_answer, verify_checkpoints, verify_victory


class StateTests(unittest.TestCase):
    def test_order_format(self):
        validate_orders(["wait 61 12 61 13", "attack 60 13 51 13 0 51 14", "assault 13 15 5 15 2 5 13",
                         "heal 61 14 52 13 1 51 13", "wait 52 13 52 13 1", "enter 59 12 60 12", "store 2 0",
                         "visit 49 8 49 7", "talk 28 19 26 9 26 8", "seize 5 15 5 15", "end",
                         "equip 60 13 57 13 1", "guard 52 13 60 12 1", "sortie 60 10 60 14"])
        for order in ("wait 1 2 3", "wait 64 0 0 0", "attack 0 0 0 0 0 1 32", "attack 0 0 0 0 7 1 1", "end extra",
                      "equip 0 0 0 0", "equip 0 0 0 0 7", "guard 0 0 0 0", "sortie 0 0 0 32"):
            with self.assertRaisesRegex(ValueError, "Order 2"):
                validate_orders(["end", order])

    def test_checkpoints_require_a_full_table_and_count_changes(self):
        state = {(step, "game", f"rng-{i}"): i for step in range(2) for i in range(55)}
        state[0, "game", "turn"] = 1
        state[1, "game", "turn"] = 2
        self.assertEqual(verify_checkpoints(state, ["end"]), 0)
        state[1, "game", "rng-54"] = 0
        self.assertEqual(verify_checkpoints(state, ["end"]), 1)
        with self.assertRaisesRegex(ValueError, "checkpoints"):
            verify_checkpoints(state, ["end", "end"])
        with self.assertRaisesRegex(ValueError, "turn 1"):
            verify_checkpoints(state, ["wait 61 12 61 13"])
        del state[1, "game", "rng-54"]
        with self.assertRaisesRegex(ValueError, "incomplete"):
            verify_checkpoints(state, ["end"])

    def test_victory_only_at_the_last_order(self):
        state = {(step, "game", "won"): int(step == 2) for step in range(3)}
        verify_victory(state, 2)
        for changed in ({(2, "game", "won"): 0}, {(1, "game", "won"): 1}):
            with self.assertRaisesRegex(ValueError, "victory at order 2"):
                verify_victory(state | changed, 2)
        del state[2, "game", "won"]
        with self.assertRaisesRegex(ValueError, "victory at order 2"):
            verify_victory(state, 2)

    def test_answer_only_with_the_equipped_weapon(self):
        state = {(step, "1@60,13", f"uses-{slot}"): 50 for step in (1, 2) for slot in (0, 1)}
        verify_answer(state | {(2, "1@60,13", "uses-1"): 48}, ["wait", "end"])
        for changed in ({}, {(2, "1@60,13", "uses-0"): 49}, {(2, "1@60,13", "uses-0"): 49, (2, "1@60,13", "uses-1"): 49}):
            with self.assertRaisesRegex(ValueError, "Order 2"):
                verify_answer(state | changed, ["wait", "end"])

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

    def test_a_route_can_stay_less_in_a_place_but_not_skip_it_or_go_back(self):
        expected = [(0, 0), (1, 1), (1, 1), (1, 2), (1, 2), (4, 8)]
        self.assertTrue(is_same_route([(0, 0), (0, 0), (1, 1), (1, 2), (1, 2), (4, 8), (4, 8)], expected))
        for seen in ([(0, 0), (1, 1), (0, 0), (1, 2), (4, 8)], [(0, 0), (1, 1), (4, 8), (1, 2), (4, 8)],
                     [(0, 0), (1, 2), (1, 1), (4, 8)], [(0, 0), (1, 1), (4, 8)], [(1, 1), (1, 2), (4, 8)],
                     [(0, 0), (1, 1), (1, 2)], []):
            self.assertFalse(is_same_route(seen, expected), seen)


if __name__ == "__main__":
    unittest.main()
