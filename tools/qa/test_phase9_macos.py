import hashlib
import json
import tempfile
import unittest
from pathlib import Path

from phase9_macos import earlier_app, inventory, pack_index, validate_pack, REQUIRED, DATA


def sha(value):
    return hashlib.sha256(value).hexdigest()


class PackTests(unittest.TestCase):
    def setUp(self):
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.root = Path(directory.name)

    def test_wrong_earlier_build_rejected_before_launch(self):
        (self.root / "app.json").write_text("{}")
        with self.assertRaisesRegex(ValueError, "Wrong prior manifest"):
            earlier_app(self.root)

    def test_only_unique_virtual_paths(self):
        record = "EXPORTED PACK " + sha(b"art") + " res://"
        self.assertEqual(pack_index(record + "art"), {"art": sha(b"art")})
        for bad in ["../secret", "/full", "a//b", "a/../b", "dir\\file", "art\n" + record + "art"]:
            with self.assertRaises(ValueError):
                pack_index(record + bad)

    def test_app_rejects_unexpected_files_and_debug_symbols(self):
        for key in REQUIRED:
            path = self.root / key
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_bytes(b"app")
        self.assertEqual(set(inventory(self.root)), REQUIRED)
        (self.root / (DATA + "arm64/Terrace.Client.pdb")).write_bytes(b"symbols")
        with self.assertRaisesRegex(ValueError, "Unexpected runtime"):
            inventory(self.root)

    def test_missing_runtime_rejected(self):
        with self.assertRaisesRegex(ValueError, "Incomplete"):
            inventory(self.root)

    def test_no_links_even_to_empty_directories(self):
        (self.root / "alias").symlink_to(self.root)
        with self.assertRaisesRegex(ValueError, "link"):
            inventory(self.root)

    def test_transformed_asset_and_stubs(self):
        font = "test.ttf"
        cache = ".godot/imported/test.ttf-" + "0"*32 + ".fontdata"
        scene = ".godot/exported/123/export-" + "0"*32 + "-Start.scn"
        (self.root / cache).parent.mkdir(parents=True)
        (self.root / cache).write_bytes(b"fontdata")
        (self.root / (font + ".import")).write_text(f'path="res://{cache}"\n')
        (self.root / "Player.cs").write_text("class Player {}")
        register = self.root / "assets.json"
        files = []
        for path in (font, "Start.tscn", "OFL.txt"):
            (self.root / path).write_bytes(path.encode())
            files.append(dict(path=path, sha256=sha(path.encode()), release_allowed=True, review="approved"))
        register.write_text(json.dumps({"files": files}))
        pack = {key: sha(b"compiled") for key in ("project.binary", ".godot/uid_cache.bin",
                ".godot/global_script_class_cache.cfg", "Start.tscn.remap", scene, font + ".import")}
        pack.update({cache: sha(b"fontdata"), "OFL.txt": sha(b"OFL.txt"), "Player.cs": sha(b"\n")})
        result = validate_pack(pack, self.root, register)
        self.assertEqual(result[font]["packed_sha256"], pack[cache])
        for path in (cache, "OFL.txt", "Player.cs", "campaign-save.json", "art/private.png"):
            with self.assertRaises(ValueError):
                validate_pack({**pack, path: sha(b"unapproved")}, self.root, register)
        (self.root / font).write_bytes(b"changed")
        with self.assertRaisesRegex(ValueError, "Unregistered source"):
            validate_pack(pack, self.root, register)
