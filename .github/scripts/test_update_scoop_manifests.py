import hashlib
import json
import tempfile
import unittest
from pathlib import Path

from update_scoop_manifests import update_manifests


SAMPLE_STANDALONE_MANIFEST = r'''{
  "version": "2026.12.4",
  "description": "Desktop media library and file tagger for Windows.",
  "homepage": "https://github.com/Vraxo/Tagium",
  "architecture": {
    "64bit": {
      "url": "https://github.com/Vraxo/Tagium/releases/download/v2026.12.4/tagium-2026.12.4-win-x64.zip",
      "hash": "8a069bb8b1b38eebdefab81b4998f8968d4ef085838a35a9a3d9dc9d466719ae"
    }
  },
  "bin": [["cli\\tagium.exe", "tagium"]],
  "shortcuts": [["Tagium.exe", "Tagium"]],
  "notes": "Library data is kept on uninstall.",
  "checkver": "github",
  "autoupdate": {
    "url": "https://github.com/Vraxo/Tagium/releases/download/v$version/tagium-$version-win-x64.zip",
    "hash": {
      "url": "https://github.com/Vraxo/Tagium/releases/download/v$version/tagium-$version-win-x64.zip.sha256"
    }
  }
}
'''


def digest(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


class UpdateScoopManifestsTests(unittest.TestCase):
    def setUp(self) -> None:
        self.temp_dir = tempfile.TemporaryDirectory()
        self.bucket_dir = Path(self.temp_dir.name) / "bucket"
        self.bucket_dir.mkdir()
        (self.bucket_dir / "tagium.json").write_text(
            SAMPLE_STANDALONE_MANIFEST, encoding="utf-8"
        )
        self.standalone_hash = digest(b"sample standalone release ZIP")
        self.framework_dependent_hash = digest(b"sample framework-dependent release ZIP")

    def tearDown(self) -> None:
        self.temp_dir.cleanup()

    def test_updates_standalone_and_creates_framework_dependent_manifest(self) -> None:
        changed = update_manifests(
            self.bucket_dir,
            "2026.12.5",
            self.standalone_hash,
            include_cli=True,
            framework_dependent_hash=self.framework_dependent_hash,
        )

        self.assertTrue(changed)
        standalone = json.loads((self.bucket_dir / "tagium.json").read_text())
        self.assertEqual(standalone["version"], "2026.12.5")
        self.assertEqual(
            standalone["architecture"]["64bit"]["url"],
            "https://github.com/Vraxo/Tagium/releases/download/v2026.12.5/"
            "tagium-2026.12.5-win-x64.zip",
        )
        self.assertEqual(standalone["architecture"]["64bit"]["hash"], self.standalone_hash)
        self.assertEqual(standalone["bin"], [[r"tagium-cli.exe", "tagium"]])
        self.assertIn("tagium-$version-win-x64.zip", standalone["autoupdate"]["url"])

        framework_dependent = json.loads(
            (self.bucket_dir / "tagium-fdd.json").read_text()
        )
        self.assertEqual(framework_dependent["version"], "2026.12.5")
        self.assertEqual(
            framework_dependent["architecture"]["64bit"]["url"],
            "https://github.com/Vraxo/Tagium/releases/download/v2026.12.5/"
            "tagium-2026.12.5-win-x64-framework-dependent.zip",
        )
        self.assertEqual(
            framework_dependent["architecture"]["64bit"]["hash"],
            self.framework_dependent_hash,
        )
        self.assertEqual(framework_dependent["bin"], [[r"tagium-cli.exe", "tagium-fdd"]])
        self.assertEqual(
            framework_dependent["shortcuts"],
            [["Tagium.exe", "Tagium (Framework Dependent)"],],
        )
        self.assertIn(".NET 11 runtime", framework_dependent["notes"])
        self.assertIn(
            "tagium-$version-win-x64-framework-dependent.zip",
            framework_dependent["autoupdate"]["url"],
        )

    def test_same_version_is_idempotent(self) -> None:
        args = (
            self.bucket_dir,
            "2026.12.5",
            self.standalone_hash,
            True,
            self.framework_dependent_hash,
        )
        self.assertTrue(update_manifests(*args))
        before = {
            path.name: path.read_bytes()
            for path in self.bucket_dir.glob("*.json")
        }

        self.assertFalse(update_manifests(*args))
        after = {
            path.name: path.read_bytes()
            for path in self.bucket_dir.glob("*.json")
        }
        self.assertEqual(after, before)

    def test_older_release_does_not_roll_back_or_create_fdd_manifest(self) -> None:
        original = (self.bucket_dir / "tagium.json").read_bytes()
        changed = update_manifests(
            self.bucket_dir,
            "2026.12.3",
            self.standalone_hash,
            include_cli=True,
            framework_dependent_hash=self.framework_dependent_hash,
        )

        self.assertFalse(changed)
        self.assertEqual((self.bucket_dir / "tagium.json").read_bytes(), original)
        self.assertFalse((self.bucket_dir / "tagium-fdd.json").exists())

    def test_without_fdd_hash_only_updates_standalone(self) -> None:
        changed = update_manifests(
            self.bucket_dir,
            "2026.12.5",
            self.standalone_hash,
            include_cli=True,
        )

        self.assertTrue(changed)
        self.assertFalse((self.bucket_dir / "tagium-fdd.json").exists())

    def test_rejects_invalid_hash(self) -> None:
        with self.assertRaisesRegex(ValueError, "SHA-256"):
            update_manifests(
                self.bucket_dir,
                "2026.12.5",
                "not-a-hash",
                include_cli=True,
            )

    def test_invalid_fdd_hash_does_not_partially_update_standalone_manifest(self) -> None:
        path = self.bucket_dir / "tagium.json"
        original = path.read_bytes()

        with self.assertRaisesRegex(ValueError, "framework-dependent hash"):
            update_manifests(
                self.bucket_dir,
                "2026.12.5",
                self.standalone_hash,
                include_cli=True,
                framework_dependent_hash="not-a-hash",
            )

        self.assertEqual(path.read_bytes(), original)
        self.assertFalse((self.bucket_dir / "tagium-fdd.json").exists())

    def test_updates_existing_framework_dependent_manifest(self) -> None:
        update_manifests(
            self.bucket_dir,
            "2026.12.5",
            self.standalone_hash,
            include_cli=True,
            framework_dependent_hash=self.framework_dependent_hash,
        )
        next_standalone_hash = digest(b"next standalone release ZIP")
        next_fdd_hash = digest(b"next framework-dependent release ZIP")

        changed = update_manifests(
            self.bucket_dir,
            "2026.12.6",
            next_standalone_hash,
            include_cli=True,
            framework_dependent_hash=next_fdd_hash,
        )

        self.assertTrue(changed)
        manifest = json.loads((self.bucket_dir / "tagium-fdd.json").read_text())
        self.assertEqual(manifest["version"], "2026.12.6")
        self.assertEqual(manifest["architecture"]["64bit"]["hash"], next_fdd_hash)
        self.assertIn("v2026.12.6/", manifest["architecture"]["64bit"]["url"])


if __name__ == "__main__":
    unittest.main()
