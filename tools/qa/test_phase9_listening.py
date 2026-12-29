import csv
import hashlib
import io
import tempfile
import unittest
import wave
from pathlib import Path
from unittest.mock import patch
from types import SimpleNamespace
from zipfile import ZipFile

import phase9_listening as packet


class ListeningKit(unittest.TestCase):
    def setUp(self):
        cache = tempfile.TemporaryDirectory()
        self.addCleanup(cache.cleanup)
        self.root = Path(cache.name)
        self.args = SimpleNamespace(language="ru", commit="a"*40)
        self.paths = []
        # PCM test data, never included with the actual recordings.
        for n in range(11):
            channels = 1 if n==10 else 2
            hz = 22050 if n>=9 else 44100
            path = self.root / (str(n)+".wav")
            with wave.open(str(path),"wb") as w:
                w.setnchannels(channels)
                w.setframerate(hz)
                w.setsampwidth(2)
                w.writeframes((bytes((100+n,1,100,2))[:channels*2]) * (hz*(12 if n>=9 else 5)))
            self.paths.append(path)

    def test_exact_recording_hashes_and_empty_observation_sheet(self):
        with patch.object(packet,"sources",return_value=self.paths):
            data = packet.assemble(self.args)
        rows = list(csv.DictReader(io.StringIO(data["after-listening.csv"].decode("utf-8-sig"))))
        self.assertEqual(len(rows),11)
        for i,row in enumerate(rows):
            self.assertEqual(hashlib.sha256(self.paths[i].read_bytes()).hexdigest(),row["sha256"])
        notes = list(csv.reader(io.StringIO(data["notes.csv"].decode("utf-8-sig"))))
        self.assertEqual(len(notes),12)
        self.assertTrue(all(not any(row[1:]) for row in notes[1:]))
        path = self.root/"packet.zip"
        packet.save(data,path)
        with ZipFile(path) as z:
            self.assertEqual(len(z.namelist()),14)
            self.assertTrue(all(Path(n).suffix in (".md",".wav",".csv") for n in z.namelist()))
        with self.assertRaises(FileExistsError):
            packet.save(data,path)

    def test_no_engineering_probes_recorded_beds_or_failed_routes(self):
        for line in ("AUDIO Stadium kit source","ERROR: missed", "GODOT PHASE73 REACTION PROBE PASS"):
            (self.root/"run.log").write_text("PASS\n"+line)
            with self.assertRaises(ValueError):
                packet.pick(self.root, self.paths[0].name, ["PASS"])

    def test_no_log_or_save_in_place_of_track(self):
        (self.root/"run.log").write_text("PASS")
        with self.assertRaises(ValueError):
            packet.pick(self.root, "unknown.wav", ["PASS"])
        with self.assertRaises(ValueError):
            packet.pick(self.root, "0.wav", ["other run"])

    def test_no_duplicate_or_missing_take(self):
        for paths in (self.paths[:-1], [self.paths[1], *self.paths[1:]]):
            with patch.object(packet,"sources",return_value=paths), self.assertRaises(ValueError):
                packet.assemble(self.args)


if __name__ == "__main__":
    unittest.main()
