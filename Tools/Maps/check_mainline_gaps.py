"""Offline checks for express train geometry and import coverage limits."""
import unittest

import numpy as np

from live_trains import check_coverage, join_corridor


class RailTests(unittest.TestCase):
    def setUp(self):
        self.tracks = {
            ("A", "B"): np.array([[0, 0], [500, 10]]),
            ("B", "C"): np.array([[500, 10], [800, 30]]),
            ("C", "D"): np.array([[800, 30], [1000, 0]]),
        }
        self.counts = {(mode, inbound): 1500 for mode in range(5, 9) for inbound in (True, False)}
        self.daily = np.tile([90, 70, 3, 30], (61, 1))
        self.lost = np.zeros_like(self.daily)

    def test_express_both_directions(self):
        join_corridor(self.tracks, "ABCD")
        path = [[0, 0], [500, 10], [800, 30], [1000, 0]]
        np.testing.assert_equal(self.tracks["A", "D"], path)
        np.testing.assert_equal(self.tracks["D", "A"], path[::-1])

    def test_keep_direct_survey(self):
        direct = self.tracks["A", "D"] = np.array([[0, 0], [450, 20], [1000, 0]])
        join_corridor(self.tracks, "ABCD")
        self.assertIs(self.tracks["A", "D"], direct)

    def test_no_bridge_across_gaps(self):
        self.tracks["B", "C"][0, 0] += 321
        join_corridor(self.tracks, "ABCD")
        self.assertNotIn(("A", "D"), self.tracks)
        del self.tracks["B", "C"]
        join_corridor(self.tracks, "ABCD")
        self.assertNotIn(("A", "D"), self.tracks)

    def test_bound_losses_globally_and_by_day(self):
        missing = {i: ("A", "D") for i in range(3)}
        self.lost[1, 1] = 3
        check_coverage(self.counts, self.daily, self.lost, missing)
        with self.assertRaises(ValueError):
            check_coverage(self.counts, self.daily, self.lost, {i: ("A", "D") for i in range(11)})
        self.lost[2, 2] = 2
        with self.assertRaises(ValueError):
            check_coverage(self.counts, self.daily, self.lost, missing)


if __name__ == "__main__":
    unittest.main()
