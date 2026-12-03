#!/usr/bin/env python3
"""Static icon contracts; no SDK required. Does not simulate an Android Auto host.

References:
https://developer.android.com/develop/ui/compose/system/icon_design_adaptive
https://developer.android.com/training/cars/media/configure-manifest

Run from any directory: python scripts/test-android-icons.py
"""
from pathlib import Path
import unittest
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1] / "android/app/src/main"
RES = ROOT / "res"
A = "{http://schemas.android.com/apk/res/android}"


def xml(relative):
    return ET.parse(ROOT / relative).getroot()


class AndroidIconTest(unittest.TestCase):
    def test_manifest_launcher_and_round_icons(self):
        app = xml("AndroidManifest.xml").find("application")
        self.assertEqual(app.get(A + "icon"), "@mipmap/ic_launcher")
        self.assertEqual(app.get(A + "roundIcon"), "@mipmap/ic_launcher_round")

    def test_adaptive_layers_and_api33_monochrome(self):
        for qualifier in ("mipmap-anydpi-v26", "mipmap-anydpi-v33"):
            for name in ("ic_launcher", "ic_launcher_round"):
                with self.subTest(qualifier=qualifier, name=name):
                    icon = xml(f"res/{qualifier}/{name}.xml")
                    self.assertEqual(icon.tag, "adaptive-icon")
                    self.assertEqual(icon.find("background").get(A + "drawable"),
                                     "@color/audio_icon_background")
                    self.assertEqual(icon.find("foreground").get(A + "drawable"),
                                     "@drawable/ic_audio_foreground")
                    if qualifier.endswith("v33"):
                        self.assertEqual(icon.find("monochrome").get(A + "drawable"),
                                         "@drawable/ic_audio_monochrome")
                    else:
                        self.assertIsNone(icon.find("monochrome"))

    def test_jar_is_centered_inside_adaptive_safe_circle(self):
        for name in ("ic_audio_foreground", "ic_audio_monochrome"):
            with self.subTest(name=name):
                vector = xml(f"res/drawable/{name}.xml")
                self.assertEqual(vector.tag, "vector")
                self.assertEqual(vector.get(A + "viewportWidth"), "108")
                self.assertEqual(vector.get(A + "viewportHeight"), "108")
                self.assertEqual(len(vector), 1)
                group = vector.find("group")
                assert group is not None
                sx, sy, tx, ty = (float(group.attrib[A + attr]) for attr in
                                   ("scaleX", "scaleY", "translateX", "translateY"))
                self.assertEqual(sx, sy)
                self.assertAlmostEqual(52 * sx + tx, 54)
                self.assertAlmostEqual(52 * sy + ty, 54)
                # Conservative bounding rectangle of the artwork on the 104-unit tile.
                for x in (25, 79):
                    for y in (20, 88):
                        self.assertLessEqual((x * sx + tx - 54) ** 2 + (y * sy + ty - 54) ** 2, 33 ** 2)

    def test_welcome_uses_the_same_full_color_jar(self):
        launcher = xml("res/drawable/ic_audio_foreground.xml").find("group")
        assert launcher is not None
        welcome = xml("res/drawable/ic_audio.xml")
        self.assertEqual(welcome[0].get(A + "fillColor"), "@color/audio_icon_background")
        self.assertEqual([p.attrib for p in welcome[1:]], [p.attrib for p in launcher])

    def test_dark_background_preserves_brand(self):
        colors = xml("res/values/icon_colors.xml")
        background = colors.find("color[@name='audio_icon_background']")
        assert background is not None
        self.assertEqual(background.text, "#762747")

    def test_car_attribution_uses_monochrome_notification_vector(self):
        app = xml("AndroidManifest.xml").find("application")
        entries = app.findall("meta-data[@" + A + "name='androidx.car.app.TintableAttributionIcon']")
        self.assertEqual(len(entries), 1, "Declare the documented app-level car attribution icon")
        self.assertEqual(entries[0].get(A + "resource"), "@drawable/ic_audio_notification")
        icon = xml("res/drawable/ic_audio_notification.xml")
        self.assertEqual(icon.tag, "vector")
        self.assertEqual(set(icon.attrib), {A + attr for attr in
                         ("width", "height", "viewportWidth", "viewportHeight")})
        for attr in ("width", "height"):
            self.assertEqual(icon.get(A + attr), "24dp")
        for attr in ("viewportWidth", "viewportHeight"):
            self.assertEqual(float(icon.attrib[A + attr]), 86)
        self.assertEqual(len(icon), 1, "Transparent background, no opaque tile")
        group = icon.find("group")
        assert group is not None
        self.assertEqual(len(group), 1)
        jar = group.find("path")
        themed = xml("res/drawable/ic_audio_monochrome.xml").find("group/path")
        assert jar is not None and themed is not None
        color_jar = xml("res/drawable/ic_audio_foreground.xml").findall("group/path")
        self.assertEqual(jar.attrib, themed.attrib)
        self.assertEqual(jar.get(A + "fillColor"), "#FFFFFF")
        self.assertEqual(jar.get(A + "fillType"), "evenOdd", "music note is cut out")
        self.assertTrue(jar.attrib[A + "pathData"].startswith("".join(p.attrib[A + "pathData"] for p in color_jar[:2])))


if __name__ == "__main__":
    unittest.main(verbosity=2)
