import pathlib
import unittest
from concurrent.futures import ProcessPoolExecutor

import numpy as np
from PIL import Image

from tools.art import objects, portraits, props, raster, soldiers, terrain

SHIPPED = pathlib.Path("content/core/art")


def wrap_ratio(channel):
    """Mean |last-first| column difference relative to mean neighbouring column difference."""
    c = channel.astype(np.float64)
    seam = np.abs(c[:, -1] - c[:, 0]).mean()
    inner = np.abs(np.diff(c, axis=1)).mean()
    return seam / max(inner, 1e-9)


class RasterTests(unittest.TestCase):
    def test_periodic_noise_is_tileable_and_normalised(self):
        n = raster.periodic_noise(128, 4, seed=3)
        self.assertEqual(n.shape, (128, 128))
        self.assertGreaterEqual(n.min(), 0.0)
        self.assertLessEqual(n.max(), 1.0)
        self.assertLess(wrap_ratio(n * 255), 3.0)
        self.assertLess(wrap_ratio((n * 255).T), 3.0)

    def test_periodic_noise_is_deterministic(self):
        self.assertTrue(np.array_equal(raster.periodic_noise(64, 4, 9), raster.periodic_noise(64, 4, 9)))


class TerrainTests(unittest.TestCase):
    def test_textures_are_256_rgb_and_seamless(self):
        for name, make in terrain.TEXTURES.items():
            with self.subTest(name=name):
                img = make(7)
                self.assertEqual(img.size, (256, 256))
                self.assertEqual(img.mode, "RGB")
                arr = np.array(img).astype(np.float64).mean(axis=-1)
                self.assertLess(wrap_ratio(arr), 3.0)
                self.assertLess(wrap_ratio(arr.T), 3.0)

    def test_water_texture_exists_and_is_bluish(self):
        self.assertIn("water", terrain.TEXTURES)
        r, g, b = np.array(terrain.TEXTURES["water"](7)).astype(np.float64).mean(axis=(0, 1))
        self.assertGreater(b, r)

    def test_textures_differ_from_each_other(self):
        means = {name: np.array(make(7)).mean(axis=(0, 1)) for name, make in terrain.TEXTURES.items()}
        names = list(means)
        for i, a in enumerate(names):
            for b in names[i + 1:]:
                self.assertGreater(np.abs(means[a] - means[b]).sum(), 12, f"{a} vs {b}")


class ObjectTests(unittest.TestCase):
    def test_strips_have_declared_sizes_and_content(self):
        for name, (size, count, _) in objects.OBJECTS.items():
            with self.subTest(name=name):
                img = objects.strip(name)
                self.assertEqual(img.size, (size * count, size))
                arr = np.array(img)
                for i in range(count):
                    cell = arr[:, i * size:(i + 1) * size, 3]
                    self.assertGreater((cell > 0).sum(), size * size // 20)
                    self.assertEqual(cell[0, 0], 0)

    def test_forest_has_many_unlike_trees_snags_and_junipers(self):
        # A forest of many shapes (user 2026-10-11: the forest looked dull and all alike).
        for name, at_least in (("spruce", 6), ("pine", 5), ("birch", 5), ("snag", 3), ("juniper", 3)):
            with self.subTest(name=name):
                size, count, _ = objects.OBJECTS[name]
                self.assertGreaterEqual(count, at_least)
                arr = np.array(objects.strip(name))
                cells = [arr[:, i * size:(i + 1) * size] for i in range(count)]
                for i in range(count):
                    for j in range(i + 1, count):
                        differing = ((cells[i][..., 3] > 127) != (cells[j][..., 3] > 127)).mean()
                        self.assertGreater(differing, 0.03, f"{name} variants {i} and {j} look alike")

    def test_blood_strip_exists(self):
        img = objects.strip("blood")
        self.assertEqual(img.size, (256, 128))
        self.assertGreater((np.array(img)[..., 3] > 0).sum(), 400)

    def test_the_light_comes_from_the_north_west(self):
        size, _, _ = objects.OBJECTS["rock"]
        arr = np.array(objects.strip("rock"))[:, :size].astype(float)
        lit = arr[..., :3].mean(axis=-1)
        solid = arr[..., 3] > 200
        ys, xs = np.mgrid[:size, :size]
        ys, xs = ys - ys[solid].mean(), xs - xs[solid].mean()
        self.assertGreater(lit[solid & (xs + ys < 0)].mean(), lit[solid & (xs + ys > 0)].mean() * 1.15)


class PropTests(unittest.TestCase):
    def test_every_kind_faces_eight_ways_inside_its_cell_in_summer_and_snow(self):
        kinds = [(name, snow) for name in props.PROPS for snow in (False, True)]
        with ProcessPoolExecutor(4) as pool:
            for (name, snow), strip in zip(kinds, pool.map(props.strip, *zip(*kinds))):
                size = props.PROPS[name][0]
                with self.subTest(name=name, snow=snow):
                    arr = np.array(strip)
                    self.assertEqual(arr.shape, (size, size * props.HEADINGS, 4))
                    for i in range(props.HEADINGS):
                        cell = arr[:, i * size:(i + 1) * size, 3]
                        self.assertGreater((cell > 0).sum(), 400)
                        rim = np.concatenate([cell[0], cell[-1], cell[:, 0], cell[:, -1]])
                        self.assertEqual(rim.max(), 0, f"heading {i} is cut off")


class SoldierTests(unittest.TestCase):
    def test_meta_matches_spec_contract(self):
        meta = soldiers.sheet_meta()
        self.assertEqual(meta["cellSize"], 96)
        self.assertEqual(meta["pixelsPerMetre"], 48)
        self.assertEqual(meta["directions"], ["N", "NE", "E", "SE", "S", "SW", "W", "NW"])
        self.assertEqual(
            {k: (v["row"], v["frames"], v["strideCm"]) for k, v in meta["animations"].items()},
            {"idle": (0, 1, 0), "walk": (8, 6, 120), "run": (16, 6, 180),
             "crouch": (24, 1, 0), "prone": (32, 1, 0), "crawl": (40, 4, 60), "dead": (48, 1, 0)})

    def test_sheets_fill_exactly_the_declared_frames(self):
        meta = soldiers.sheet_meta()
        for faction in soldiers.FACTIONS:
            with self.subTest(faction=faction):
                arr = np.array(soldiers.sheet(faction))
                self.assertEqual(arr.shape, (5376, 576, 4))
                for anim in meta["animations"].values():
                    for d in range(8):
                        for f in range(6):
                            y, x = (anim["row"] + d) * 96, f * 96
                            opaque = (arr[y:y + 96, x:x + 96, 3] > 0).sum()
                            if f < anim["frames"]:
                                self.assertGreater(opaque, 120)
                                self.assertEqual(arr[y, x, 3], 0)
                            else:
                                self.assertEqual(opaque, 0)

    def test_factions_look_different(self):
        a = np.array(soldiers.sheet("finnish"))[:96, :96, :3].astype(int)
        b = np.array(soldiers.sheet("soviet"))[:96, :96, :3].astype(int)
        self.assertGreater(np.abs(a - b).sum(), 10_000)

    def test_every_outfit_differs_from_the_grey_and_from_the_enemy(self):
        def middle(look):  # his mean colour
            arr = np.array(soldiers.frame(look, "idle", 4, 0)).astype(float)
            return arr[arr[..., 3] > 250][:, :3].mean(axis=0)
        enemy, grey = middle("soviet"), middle("finnish")
        for outfit in soldiers.OUTFITS:
            self.assertGreater(np.abs(middle(outfit) - enemy).max(), 20, outfit)
            self.assertGreater(np.abs(middle(outfit) - grey).max(), 8, outfit)
            shipped = np.array(Image.open(SHIPPED / "soldiers" / f"{outfit}.png"))[4 * 96:5 * 96, :96]
            self.assertTrue(np.array_equal(shipped, np.array(soldiers.frame(outfit, "idle", 4, 0))), outfit)

    def test_generation_is_deterministic(self):
        self.assertEqual(soldiers.sheet("soviet").tobytes(), soldiers.sheet("soviet").tobytes())


class PortraitTests(unittest.TestCase):
    """Drawing them needs Chrome, which a build machine may lack: the drawing is checked as drawn, the pictures as shipped."""

    def test_eight_unlike_faces_for_each_side(self):
        for faction in soldiers.FACTIONS:
            faces = [portraits._face(faction, i, 0) for i in range(portraits.COUNT)]
            self.assertEqual(len(set(faces)), 8)
            self.assertEqual(portraits.svg(faction), portraits.svg(faction))
            arr = np.array(Image.open(SHIPPED / "portraits" / f"{faction}.png"))
            self.assertEqual(arr.shape, (128, 1024, 4))
            shipped = [arr[:, i * 128:(i + 1) * 128, :3].astype(int) for i in range(8)]
            for i in range(7):
                self.assertGreater(np.abs(shipped[i] - shipped[i + 1]).sum(), 20_000)


class AssembleSheetTests(unittest.TestCase):
    def test_assembles_frames_mirrors_west_and_downsamples(self):
        import tempfile
        from tools.art import assemble_sheet
        with tempfile.TemporaryDirectory() as tmp:
            folder = pathlib.Path(tmp)
            east = soldiers.frame("finnish", "idle", 2, 0).resize((192, 192), Image.NEAREST)
            east.save(folder / "idle_E_0.png")
            soldiers.frame("finnish", "idle", 0, 0).save(folder / "idle_N_0.png")
            sheet, missing = assemble_sheet.assemble(folder)
            arr = np.array(sheet)
            self.assertEqual(arr.shape, (5376, 576, 4))
            north = arr[0:96, 0:96]
            east_cell = arr[2 * 96:3 * 96, 0:96]
            west_cell = arr[6 * 96:7 * 96, 0:96]
            self.assertGreater((north[..., 3] > 0).sum(), 120)
            self.assertTrue(np.array_equal(west_cell[..., 3], east_cell[..., 3][:, ::-1]))
            self.assertIn("walk_N_0.png", missing)
            self.assertNotIn("idle_W_0.png", missing)

    def test_rejects_frames_that_are_not_multiples_of_the_cell(self):
        import tempfile
        from tools.art import assemble_sheet
        with tempfile.TemporaryDirectory() as tmp:
            Image.new("RGBA", (50, 50)).save(pathlib.Path(tmp) / "idle_N_0.png")
            with self.assertRaises(ValueError):
                assemble_sheet.assemble(tmp)


class AssembleFallbackTests(unittest.TestCase):
    def _folder(self, tmp, frames):
        folder = pathlib.Path(tmp)
        for name, img in frames.items():
            img.save(folder / name)
        return folder

    def test_missing_animations_fall_back_so_no_cell_is_empty(self):
        import tempfile
        from tools.art import assemble_sheet
        with tempfile.TemporaryDirectory() as tmp:
            folder = self._folder(tmp, {"idle_N_0.png": soldiers.frame("finnish", "idle", 0, 0)})
            sheet, missing = assemble_sheet.assemble(folder)
            arr = np.array(sheet)
            meta = soldiers.sheet_meta()
            for anim in meta["animations"].values():
                for f in range(anim["frames"]):
                    cell = arr[anim["row"] * 96:(anim["row"] + 1) * 96, f * 96:(f + 1) * 96, 3]
                    self.assertGreater((cell > 0).sum(), 100)
            self.assertIn("run_N_2.png", missing)

    def test_opaque_background_is_rejected(self):
        import tempfile
        from tools.art import assemble_sheet
        with tempfile.TemporaryDirectory() as tmp:
            folder = self._folder(tmp, {"idle_N_0.png": Image.new("RGBA", (96, 96), (255, 255, 255, 255))})
            with self.assertRaises(ValueError):
                assemble_sheet.load_frame(folder, "idle", "N", 0)

    def test_portraits_are_joined_into_a_strip(self):
        import tempfile
        from tools.art import assemble_sheet
        with tempfile.TemporaryDirectory() as tmp:
            folder = pathlib.Path(tmp)
            for i in range(8):
                Image.new("RGBA", (256, 256), (20 * i, 90, 60, 255)).save(folder / f"portrait_finnish_{i}.png")
            strip = assemble_sheet.assemble_portraits(folder, "finnish")
        self.assertEqual(strip.size, (1024, 128))
        self.assertEqual(np.array(strip)[..., 3].min(), 255)


if __name__ == "__main__":
    unittest.main()
