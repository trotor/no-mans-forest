import unittest

import numpy as np

from tools.audio import foley


class FoleyTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.sounds = dict(foley.sounds())

    def test_the_same_sounds_every_time(self):
        rng = [np.random.default_rng(3) for _ in range(2)]
        np.testing.assert_array_equal(foley.footstep("forest", rng[0]), foley.footstep("forest", rng[1]))

    def test_every_sound_is_heard_and_dies_away(self):
        for name, clip in self.sounds.items():
            self.assertTrue(np.isfinite(clip).all(), name)
            self.assertGreater(np.max(np.abs(clip)), 0.05, name)
            if not name.startswith("ambience."):
                self.assertLess(np.max(np.abs(clip[-200:])), 0.12 * np.max(np.abs(clip)), name)

    def test_versions_differ(self):
        self.assertFalse(np.array_equal(self.sounds["footstep.forest.1"], self.sounds["footstep.forest.2"]))

    def test_the_forest_goes_round_without_a_seam(self):
        clip = self.sounds["ambience.wind.1"]
        jump = np.abs(clip[0] - clip[-1])
        self.assertLess(np.max(jump), 4 * np.max(np.std(np.diff(clip, axis=0), axis=0)) + 0.02)


if __name__ == "__main__":
    unittest.main()
