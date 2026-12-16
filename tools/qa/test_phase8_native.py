"""Log and viewport gates against false-positive native passes."""
from pathlib import Path
import tempfile
import unittest
from phase8_native import verdict


class TestPhase8Gate(unittest.TestCase):
    def check_run(self, text="GODOT PHASE8 PEER PASS RU\nGODOT BALANCE PASS RU", size=(1280,720), code=0):
        with tempfile.TemporaryDirectory() as output:
            file = Path(output)/"test.png"
            # Header and terminal bytes only. No artwork is captured in this unit test.
            file.write_bytes(b"\x89PNG\r\n\x1a\n" + bytes(8) + b"\x00\x00\x05\x00\x00\x00\x02\xd0IEND" + bytes(4))
            return verdict(code,text,"peer","ru",size,[file])

    def test_requires_final_result(self):
        self.assertEqual(self.check_run("GODOT PHASE8 PEER PASS RU"),"missing final result")
        self.assertEqual(self.check_run("GODOT BALANCE PASS RU"),"incorrect peer path")

    def test_checks_language_and_viewport(self):
        self.assertEqual(self.check_run("GODOT PHASE8 PEER PASS RU\nGODOT BALANCE PASS EN"),"wrong language")
        self.assertTrue(self.check_run(size=(1920,1080)).startswith("wrong viewport"))

    def test_engine_error_and_timeout(self):
        self.assertEqual(self.check_run(code=124),"engine failure")
        self.assertEqual(self.check_run("GODOT BALANCE PASS RU\nSCRIPT ERROR: failure"),"engine failure")
        self.assertEqual(self.check_run(),"pass")


if __name__ == "__main__":
    unittest.main()
