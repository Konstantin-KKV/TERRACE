import tempfile
from pathlib import Path
import struct
import unittest

from phase8_profiles import validate


class ProfileGate(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        self.folder = Path(temporary.name)
        self.log = self.folder/"run.log"
        self.text = "\n".join([
            "GODOT PROFILE (1280, 720) RU scale=125 reduced=1 input=keys",
            "GODOT VISIBLE nations-authority",
            "GODOT VISIBLE stand-view-phase",
            "GODOT VISIBLE stand-camera-actions",
            "GODOT VISIBLE nations-table",
            "GODOT BALANCE PASS RU 2026-10-02 (1280, 720)",
        ])
        self.log.write_text(self.text)
        self.frames = [self.folder/name for name in ("01-notice.png","02-entry.png")]
        for frame in self.frames:
            frame.write_bytes(b"\x89PNG\r\n\x1a\n\x00\x00\x00\rIHDR"+struct.pack(">II",1280,720)+frame.name.encode())

    def result(self, status=0):
        return validate(self.folder,status,"admission","ru","1280x720",125,True)

    def test_requires_the_requested_scale_language_reduced_motion_and_input(self):
        self.assertEqual("pass",self.result())
        for wrong in ("scale=125","RU","reduced=1","input=keys","stand-view-phase","2026-10-02"):
            self.log.write_text(self.text.replace(wrong,"changed"))
            self.assertNotEqual("pass",self.result(),wrong)

    def test_passing_marker_does_not_hide_a_script_failure_or_partial_capture(self):
        self.assertNotEqual("pass",self.result(1))
        self.log.write_text(self.text+"\nSCRIPT ERROR: failed")
        self.assertNotEqual("pass",self.result())
        self.log.write_text(self.text)
        self.frames[1].write_bytes(self.frames[0].read_bytes())
        self.assertNotEqual("pass",self.result())
        self.frames[1].write_bytes(b"partial")
        self.assertNotEqual("pass",self.result())

    def test_wrong_window_despite_matching_log(self):
        self.frames[0].write_bytes(self.frames[0].read_bytes()[:16]+struct.pack(">II",1920,1080))
        self.assertEqual("invalid capture size",self.result())
