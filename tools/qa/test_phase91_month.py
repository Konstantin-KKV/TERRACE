import json
from pathlib import Path
import tempfile
import unittest
import wave

from phase91_month import clock


class MasterCaptureTests(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        self.folder = Path(temporary.name)
        record = {"wall_us": 6300000, "rate": 8000, "duration": 6}
        (self.folder / "run.log").write_text("MATCH AUDIO " + json.dumps(record))
        self.rows = [(i*105000, i*800) for i in range(61)]
        self.write_capture()

    def write_capture(self, silence=False):
        with wave.open(str(self.folder / "native.wav"), "wb") as stream:
            stream.setparams((2, 2, 8000, 0, "NONE", "not compressed"))
            stream.writeframes((bytes(4) if silence else bytes([1, 0, 0, 0]))*48000)
        (self.folder / "mix-clock.csv").write_text(
            "us,samples\n" + "".join(f"{t},{n}\n" for t, n in self.rows))

    def test_device_rate_is_separate_from_elapsed_time(self):
        _, intervals = clock(self.folder)
        self.assertEqual([x for x, _ in intervals], [0, 2, 4])
        for _, speed in intervals:
            self.assertAlmostEqual(speed, 6/6.3)

    def test_jump_back_inside_recording(self):
        self.rows[29] = self.rows[20]
        self.write_capture()
        with self.assertRaisesRegex(ValueError, "reversed"):
            clock(self.folder)

    def test_missing_tail(self):
        self.rows.pop()
        self.write_capture()
        with self.assertRaisesRegex(ValueError, "mismatch"):
            clock(self.folder)

    def test_no_sound_cannot_pass(self):
        self.write_capture(silence=True)
        with self.assertRaisesRegex(ValueError, "silent"):
            clock(self.folder)
