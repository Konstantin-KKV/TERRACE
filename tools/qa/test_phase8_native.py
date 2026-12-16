"""Log and viewport gates against false-positive native passes."""
from pathlib import Path
import tempfile
import unittest
from phase8_native import CASES, PROOFS, SIZES, SLOT_OPTIONS, verdict


class TestPhase8Gate(unittest.TestCase):
    def check_run(self, text="GODOT PHASE8 PEER PASS RU\nGODOT BALANCE PASS RU", size=(1280,720), code=0, case="peer"):
        with tempfile.TemporaryDirectory() as output:
            file = Path(output)/"test.png"
            # Header and terminal bytes only. No artwork is captured in this unit test.
            file.write_bytes(b"\x89PNG\r\n\x1a\n" + bytes(8) + b"\x00\x00\x05\x00\x00\x00\x02\xd0IEND" + bytes(4))
            return verdict(code,text,case,"ru",size,[file])

    def check_proof(self, case, log, lang="ru", omit=None):
        with tempfile.TemporaryDirectory() as output:
            captures = []
            size = SIZES[lang]
            for name in PROOFS[case][1]:
                if name == omit:
                    continue
                image = Path(output)/(name+".png")
                dimensions = b"".join(n.to_bytes(4,"big") for n in size)
                image.write_bytes(b"\x89PNG\r\n\x1a\n" + bytes(8) + dimensions + b"IEND" + bytes(4))
                captures.append(image)
            return verdict(0, log, case, lang, size, captures)

    def test_recent_observers_require_their_own_ordered_outcomes_and_evidence(self):
        names = {"sandbox", "localportrait", "symbols", "artcredit", "cupcredit", "favourites",
                 "jointcover", "society", "shift", "newjob", "pledge", "rail"}
        self.assertEqual(set(PROOFS), names)
        for case in sorted(names):
            lines, stages = PROOFS[case]
            for lang, size in SIZES.items():
                with self.subTest(case=case, lang=lang):
                    expected = ["GODOT "+marker.format(lang=lang.upper(), size=size) for marker in lines]
                    log = "\n".join(expected)
                    self.assertEqual(self.check_proof(case,log,lang), "pass")
                    self.assertNotEqual(self.check_proof(case,log+" incomplete",lang), "pass")
                    self.assertNotEqual(self.check_proof(case,log+"\n"+expected[-1],lang), "pass")
                    self.assertNotEqual(self.check_proof(case,log.replace(str(size),"(1, 1)"),lang), "pass")
                    self.assertEqual(self.check_proof(case,log,lang,stages[-1]), "missing capture "+stages[-1]+".png")
                    if len(lines)>1:
                        for fragment in expected:
                            self.assertNotEqual(self.check_proof(case,fragment,lang), "pass")
                        self.assertNotEqual(self.check_proof(case,"\n".join(reversed(expected)),lang), "pass")

    def test_two_different_branches_cannot_share_a_pass(self):
        self.assertEqual(CASES["newjob"][2], ["--new-job", "--keyboard"])
        self.assertEqual(CASES["pledge"][2], ["--league", "--keyboard"])
        self.assertEqual(CASES["rail"][2], ["--league", "--personal"])
        for case in ("shift","newjob","pledge","rail"):
            self.assertEqual(CASES[case][0],"away_shift")
            self.assertEqual(SLOT_OPTIONS[case],"shift" if case in ("shift","newjob") else "league")
        first = "GODOT AWAY SHIFT PASS RU personal=true day=2027-01-13 stamps=1"
        last = "GODOT BALANCE PASS RU 2027-01-06 (1280, 720)"
        proof = first+"\n"+last
        self.assertEqual(self.check_proof("rail",proof),"pass")
        self.assertNotEqual(self.check_proof("pledge",proof),"pass")
        for changed in [proof.replace("stamps=1","stamps=0"),proof.replace("2027-01-06","2026-07-15"),
                        first+"\n"+last.replace(" RU "," EN ")]:
            self.assertEqual(self.check_proof("rail",changed),"incorrect scenario results")

    def test_commission_success_alone_does_not_prove_a_cover(self):
        artist = "GODOT ART CAREER PASS (1280, 720) RU work=3h artist=12 contributor=4 displays=1"
        cover = "GODOT JOINT COVER PASS RU (1280, 720) gross=24 partner=6 owner=18"
        self.assertEqual(self.check_proof("jointcover",artist+"\n"+cover),"pass")
        self.assertNotEqual(self.check_proof("jointcover",artist),"pass")
        self.assertNotEqual(self.check_proof("jointcover",artist+"\n"+cover.replace("partner=6","partner=0")),"pass")
        crossed = artist.replace("artist=12","artist=0")+"\n"+artist.replace(" RU "," EN ")
        self.assertEqual(self.check_run(crossed,case="artist"),"incorrect career outcome")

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
