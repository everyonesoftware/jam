"""SDK-free branding contracts; runtime behavior is covered by native tests."""
from pathlib import Path
import re
import unittest
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
MAIN = ROOT / "android/app/src/main"
ANDROID = "{http://schemas.android.com/apk/res/android}"


class AndroidBrandingTests(unittest.TestCase):
    def test_launcher_label_is_jam(self):
        app = ET.parse(MAIN / "AndroidManifest.xml").getroot().find("application")
        assert app is not None
        self.assertEqual("Jam", app.get(ANDROID + "label"))

    def test_car_browser_root_is_jam(self):
        source = (MAIN / "java/com/everyonesoftware/audio/playback/CarLibrary.kt").read_text(encoding="utf-8")
        self.assertIn('folder(CarMediaIds.ROOT, "Jam")', source)

    def test_welcome_and_update_copy_use_jam(self):
        ui = MAIN / "java/com/everyonesoftware/audio/ui"
        screens = (ui / "AudioScreens.kt").read_text(encoding="utf-8")
        self.assertIn('"WELCOME TO JAM"', screens)
        self.assertIn('painterResource(R.drawable.ic_audio)', screens)
        self.assertIn('create a Jam account.', screens)
        self.assertIn('"Jam ${state.updates.installedVersion}"', screens)
        updates = (ui / "UpdateScreens.kt").read_text(encoding="utf-8")
        self.assertIn('"Jam ${release.version}"', updates)
        self.assertIn('"Install Jam ${release.version}?"', updates)

    def test_no_old_brand_in_native_user_facing_strings(self):
        for path in (MAIN / "java").rglob("*.kt"):
            for value in re.findall(r'"([^"\n]*)"', path.read_text(encoding="utf-8")):
                with self.subTest(path=path.name, value=value):
                    self.assertNotRegex(value, r"\bAudio\b|\bAUDIO\b|EveryoneAudio")

    def test_existing_installation_identity_and_signing_names_are_preserved(self):
        build = (ROOT / "android/app/build.gradle.kts").read_text(encoding="utf-8")
        self.assertIn('applicationId = "com.everyonesoftware.audio"', build)
        self.assertIn('namespace = "com.everyonesoftware.audio"', build)
        for name in ("AUDIO_KEYSTORE_PATH", "AUDIO_KEYSTORE_PASSWORD", "AUDIO_KEY_ALIAS", "AUDIO_KEY_PASSWORD"):
            self.assertIn(f'environmentVariable("{name}")', build)
        store = (MAIN / "java/com/everyonesoftware/audio/data/AudioStore.kt").read_text(encoding="utf-8")
        self.assertIn('"audio.db"', store)
        client = (MAIN / "java/com/everyonesoftware/audio/data/NavidromeClient.kt").read_text(encoding="utf-8")
        self.assertIn('addQueryParameter("c", "EveryoneMusic")', client)


if __name__ == "__main__":
    unittest.main()
