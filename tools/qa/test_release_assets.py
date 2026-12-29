import hashlib
import json
from pathlib import Path
import tempfile
import unittest

from check_release_assets import check, symbol_register, chant_register, runtime_register


class PlateInventoryTests(unittest.TestCase):
    def setUp(self):
        src = Path(__file__).resolve().parents[2] / "src"
        self.core = src / "Terrace.Core"
        self.project = src / "Terrace.Client"

    def test_studio_cues_are_internal_only(self):
        self.assertEqual(chant_register(self.project, self.core), [])
        blocks = chant_register(self.project, self.core, True)
        self.assertEqual(len(blocks), 2)
        self.assertTrue(all("Distribution blocked" in message for message in blocks))

    def test_studio_rejects_forged_rights_credits_duplicates_and_mixer_drift(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            (root / "Content").mkdir()
            filename = "Content/chant-library-v1.json"
            original = (self.core / filename).read_text(encoding="utf-8")
            for key, value in (("Author", ""), ("Language", "en"), ("Uses", ["Release"]),
                               ("Source", "External"), ("Commercial", "Cleared"), ("Edition", 2),
                               ("Id", "two-ends-echo"), ("Parts", "Answer"), ("Access", "Public")):
                data = json.loads(original)
                data["Cues"][0][key] = value
                (root / filename).write_text(json.dumps(data), encoding="utf-8")
                self.assertTrue(chant_register(self.project, root), key)
            (root / filename).write_text(original, encoding="utf-8")
            mixer = "PresentationAudio.Stand.cs"
            score = "MainScene.Chants.cs"
            (root / score).write_bytes((self.project / score).read_bytes())
            (root / mixer).write_text("changed", encoding="utf-8")
            self.assertTrue(chant_register(root, root))
            (root / mixer).write_bytes((self.project / mixer).read_bytes())
            self.assertFalse(chant_register(root, root))
            text = (root / score).read_text(encoding="utf-8").replace("ChantAccents(bool", "ChantAccents( bool")
            (root / score).write_text(text, encoding="utf-8")
            self.assertTrue(chant_register(root, root))

    def test_internal_register_does_not_authorize_distribution(self):
        self.assertEqual(symbol_register(self.project, self.core), [])
        errors = symbol_register(self.project, self.core, distribution=True)
        self.assertEqual(len(errors), 19)
        self.assertTrue(all("Distribution blocked" in message for message in errors))

    def test_reject_mismatch_missing_review_duplicate_or_self_clearance(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            (root / "Content").mkdir()
            filename = "Content/symbol-review-v1.json"
            original = (self.core / filename).read_text(encoding="utf-8")
            (root / "SymbolRegistry.cs").write_bytes((self.core / "SymbolRegistry.cs").read_bytes())
            for case in ("missing", "duplicate", "rights", "source", "date", "render"):
                data = json.loads(original)
                if case == "missing":
                    data["Plates"].pop()
                if case == "duplicate":
                    data["Plates"][1] = data["Plates"][0]
                if case == "rights":
                    data["Plates"][0]["Distribution"] = "Allowed"
                if case == "source":
                    data["Plates"][0]["Source"] = ""
                if case == "date":
                    data["Plates"][0]["SourceChecked"] = "2099-12-01"
                if case == "render":
                    data["SourceDigests"]["MainScene.Symbols.cs"] = "0"*64
                (root / filename).write_text(json.dumps(data),encoding="utf-8")
                self.assertTrue(symbol_register(self.project, root), case)


class RuntimeRegisterTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        assets = Path(__file__).resolve().parents[2] / "docs" / "assets"
        self.policy = Path(self.temp.name) / "RUNTIME_EXPORT_ALLOWLIST.json"
        self.master = self.policy.with_name("ASSET_MANIFEST.json")
        self.allowed = json.loads((assets / self.policy.name).read_text(encoding="utf-8"))
        self.library = json.loads((assets / self.master.name).read_text(encoding="utf-8"))

    def verify(self, distribution=False):
        self.policy.write_text(json.dumps(self.allowed), encoding="utf-8")
        self.master.write_text(json.dumps(self.library), encoding="utf-8")
        return runtime_register(self.policy, distribution)

    def test_internal_inventory_and_external_holds(self):
        self.assertEqual(self.verify(), [])
        self.assertEqual(len(self.allowed["files"]), 14)
        self.assertEqual(self.verify(True), [
            "Distribution blocked for internal artwork: art/" + file
            for file in ("room-informal.jpg", "room-rented.jpg", "supporter-register.jpg")])

    def test_map_requires_a_source_entry_and_digest(self):
        records = self.library["approved_files"]
        outline = next(x for x in records if x["runtime_path"] == "art/world-land.svg")
        records.remove(outline)
        self.assertIn("Unpaired runtime record: art/world-land.svg", self.verify())
        records.append(dict(outline, sha256="0" * 64))
        self.assertIn("Missing or inconsistent source: art/world-land.svg", self.verify())

    def test_neither_exact_nor_case_variant_duplicates_are_admitted(self):
        first = self.allowed["files"][0]
        self.allowed["files"].append(dict(first))
        self.assertTrue(any("Duplicate" in text for text in self.verify()))
        self.allowed["files"][-1]["path"] = first["path"].upper()
        self.assertTrue(any("Duplicate" in text for text in self.verify()))

    def test_font_must_reference_its_own_notice(self):
        entry = next(r for r in self.library["approved_files"] if r["runtime_path"] == "fonts/IBMPlexSans.ttf")
        entry["review_source"] = "fonts/RobotoCondensed-OFL.txt"
        self.assertTrue(any("font notice" in error for error in self.verify()))
        entry["credit"] = " "
        self.assertTrue(any("inconsistent source" in error for error in self.verify()))

    def test_two_matching_self_approvals_do_not_clear_a_held_image(self):
        path = "art/room-informal.jpg"
        next(r for r in self.allowed["files"] if r["path"] == path).update(review="approved", release_allowed=True)
        record = next(r for r in self.library["approved_files"] if r["runtime_path"] == path)
        record["review"] = "approved_for_release"
        self.assertTrue(any("self-clear" in text for text in self.verify()))
        record["review_source"] = "src/Terrace.Client/" + path
        self.assertTrue(any("Missing review reference" in text for text in self.verify()))

    def test_kit_default_and_missing_inventory_fail_closed(self):
        self.library["pending_production_kit"]["release_allowed"] = True
        self.assertTrue(self.verify())
        self.library["pending_production_kit"]["release_allowed"] = False
        self.library["approved_files"] = []
        self.assertTrue(self.verify())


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

    def test_private_work_never_exports_even_with_an_approved_digest(self):
        manifest = json.loads(self.manifest.read_text())
        paths = ["goods-templates/brand.png", "art/Goods-Import/sticker.svg", "goods-drafts/carrier.bmp",
                 "queued/crest.terrace-goods.json", "art/X.terrace-proof.png", "campaign-save.json", "copy/CAMPAIGN-SAVE-3.JSON.bak", "workshop-import/private.png",
                 "nested/workshop-v1/older.json", "first-banner-v1.json", "practice-v1/club/picture.png",
                 "campaign-save-2.json.week-a", "copy/campaign-save.json.week-b", "campaign-save-3.json.before-format",
                 "copy/.terrace-save-0123456789abcdef0123456789abcdef.tmp", "worlds/local-import.json",
                 "stored/LOCAL-0123456789AB.JSON", "copy/league-3-0123456789ab.json", "copy/archive-tabs.cfg",
                 "settings/interface.cfg", "presentation.cfg", "hq-walk-v1.cfg", "circuit-portraits-v1.cfg"]
        for relative in paths:
            candidate = self.project / relative
            candidate.parent.mkdir(exist_ok=True, parents=True)
            candidate.write_bytes(self.asset.read_bytes())
            manifest["files"].append(dict(manifest["files"][0], path=relative))
        self.manifest.write_text(json.dumps(manifest))
        problems = check(self.project, self.manifest)
        self.assertEqual(len(problems), len(paths))
        for relative in paths:
            self.assertTrue(any(relative in p and "no distribution rights" in p for p in problems))

    def test_a_player_folder_outside_the_packaged_project_is_untouched(self):
        drop = self.project.parent / "workshop-import"
        drop.mkdir()
        (drop / "art.png").write_bytes(b"local")
        self.assertEqual(check(self.project, self.manifest), [])
        self.assertEqual((drop / "art.png").read_bytes(), b"local")

    def test_exact_hash_is_insufficient_without_review_and_release_status(self):
        for review, permission in [("pending", True), ("approved", False)]:
            manifest = json.loads(self.manifest.read_text())
            manifest["files"][0].update(review=review, release_allowed=permission)
            self.manifest.write_text(json.dumps(manifest))
            self.assertEqual(check(self.project, self.manifest), ["Not approved for export: existing.png"])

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
