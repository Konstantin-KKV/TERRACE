import hashlib
import json
from pathlib import Path
import tempfile
import unittest

from check_release_assets import check


class ReleaseAssetsTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        base = Path(self.temp.name)
        self.project = base / "client"
        self.project.mkdir()
        self.manifest = base / "allowlist.json"
        self.asset = self.project / "existing.png"
        self.asset.write_bytes(b"approved image")
        self.manifest.write_text(json.dumps({"files": [{
            "path": self.asset.name, "sha256": hashlib.sha256(self.asset.read_bytes()).hexdigest(),
            "review": "approved", "release_allowed": True,
        }]}))

    def test_existing_file_and_its_import_sidecar_are_allowed(self):
        self.asset.with_suffix(".png.import").touch()
        self.assertEqual(check(self.project, self.manifest), [])

    def test_pending_thumbnails_and_nested_archives_are_rejected(self):
        folder = self.project / "portraits"
        folder.mkdir()
        (folder / "pending.png").touch()
        (folder / "sources.zip").touch()
        self.assertEqual(check(self.project, self.manifest), [
            "Not approved for export: portraits/pending.png",
            "Not approved for export: portraits/sources.zip",
        ])

    def test_replacing_a_known_asset_preserves_its_name_but_fails_approval(self):
        self.asset.write_bytes(b"replacement")
        self.assertEqual(check(self.project, self.manifest), ["Hash mismatch: existing.png"])

    def test_packaged_qa_script_must_match_its_external_checked_source(self):
        source = self.project.parent / "scenario.gd"
        source.write_text("test")
        packaged = self.project / source.name
        packaged.write_bytes(source.read_bytes())
        uid = packaged.with_suffix(".gd.uid")
        uid.write_text("uid://db2d5a467\n")
        self.assertEqual(check(self.project, self.manifest, source), [])
        packaged.write_text("different")
        uid.write_text("invalid")
        self.assertEqual(len(check(self.project, self.manifest, source)), 2)


if __name__ == "__main__":
    unittest.main()
