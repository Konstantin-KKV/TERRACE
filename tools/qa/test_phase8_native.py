"""Log and viewport gates against false-positive native passes."""
from pathlib import Path
import tempfile
import unittest
from phase8_native import verdict


class TestPhase8Gate(unittest.TestCase):
    def check_run(self, text="GODOT PHASE8 PEER PASS RU\nGODOT BALANCE PASS RU", size=(1280,720), code=0, case="peer"):
        with tempfile.TemporaryDirectory() as output:
            file = Path(output)/"test.png"
            # Header and terminal bytes only. No artwork is captured in this unit test.
            file.write_bytes(b"\x89PNG\r\n\x1a\n" + bytes(8) + b"\x00\x00\x05\x00\x00\x00\x02\xd0IEND" + bytes(4))
            return verdict(code,text,case,"ru",size,[file])

    def test_requires_final_result(self):
        self.assertEqual(self.check_run("GODOT PHASE8 PEER PASS RU"),"missing final result")
        self.assertEqual(self.check_run("GODOT BALANCE PASS RU"),"incorrect peer path")

    def test_checks_language_and_viewport(self):
        self.assertEqual(self.check_run("GODOT PHASE8 PEER PASS RU\nGODOT BALANCE PASS EN"),"wrong language")
        self.assertTrue(self.check_run(size=(1920,1080)).startswith("wrong viewport"))

    def test_checks_the_actual_ending(self):
        for case, marker, error in [
            ("reserve", "TICKET CHARITY PASS RU funded", "wrong auction outcome"),
            ("sold", "TICKET CHARITY PASS RU unsold", "wrong auction outcome"),
            ("initials", "CIRCUIT ART PASS RU 7 illustrations", "wrong fallback art"),
            ("overstock", "INDEPENDENT PRINT PASS RU recycled 0 ", "wrong print outcome"),
            ("regional", "REGIONAL PASS RU", "missing source integrity check")
        ]:
            with self.subTest(case=case):
                self.assertEqual(self.check_run("GODOT "+marker,case=case), error)

    def test_godot_formats_whole_units_as_floats(self):
        for case, totals in [("overstock","sold 3 · recycled 37.0 "),("pressrun","sold 8 · recycled 0.0 ")]:
            self.assertEqual(self.check_run("GODOT INDEPENDENT PRINT PASS RU "+totals,case=case),"pass")

    def test_supplier_and_receipt_must_match(self):
        line = "GODOT INDEPENDENT PRINT PASS RU (1280, 720) · supplier Кооператив · sold 6 · recycled 2.0 · expense 16.0 · revenue 18.0 · transfers 2"
        self.assertEqual(self.check_run(line,case="coop"),"pass")
        for changed in ("Копицентр у дома","Срочная печать"):
            self.assertEqual(self.check_run(line.replace("Кооператив",changed),case="coop"),"incorrect printer receipt")
        self.assertEqual(self.check_run(line.replace("16.0","15.0"),case="coop"),"incorrect printer receipt")

    def test_late_career_requires_unchanged_source_and_correct_choice(self):
        line = "GODOT ARCHIVE RETURN PASS RU 2071-07-15 sign=true"
        self.assertEqual(self.check_run(line,case="witness"),"missing source integrity check")
        line += "\nGODOT BALANCE PASS RU"
        self.assertEqual(self.check_run(line,case="private"),"incorrect career outcome")
        self.assertEqual(self.check_run(line,case="witness"),"pass")

    def test_engine_error_and_timeout(self):
        self.assertEqual(self.check_run(code=124),"engine failure")
        self.assertEqual(self.check_run("GODOT BALANCE PASS RU\nSCRIPT ERROR: failure"),"engine failure")
        self.assertEqual(self.check_run(),"pass")


if __name__ == "__main__":
    unittest.main()
