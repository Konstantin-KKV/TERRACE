import csv
import datetime as dt
import gzip
import hashlib
import json
from pathlib import Path
import tempfile
import unittest

from phase9_cadence import gap_stats, inspect


class CadenceTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name) / "check"
        self.root.mkdir()
        start = dt.date(2026, 7, 1)
        fields = "date day tick visit nearby retired available preferred selection ticketMin blocks".split()
        with (self.root / "days.csv").open("w") as f:
            w = csv.writer(f)
            w.writerow(fields)
            for i in range(365):
                w.writerow([start+dt.timedelta(days=i),i,(i+13)//14,int(i%14==0),int(i==3),0,
                            "Ticket" if i==3 else "Study","Ticket" if i==3 else "",
                            "Ticket" if i==3 else "","10" if i==3 else "",""])
        data = {"CurrentDate":"2027-07-01","FormatVersion":16,"RandomSeed":99,"TriggeredEvents":[],
                "PersonalCareer":{"Trips":[]}}
        slot = gzip.compress(json.dumps(data).encode())
        (self.root / "travel-1.json").write_bytes(slot)
        check = {"seed":99,"route":"travel","cadence":"fortnight","years":1,"days":365,"visits":27,
                 "bytes":len(slot),"sha256":hashlib.sha256(slot).hexdigest(),"format":16,
                 "peakBytes":0,"elapsedMs":200,"saveMs":10,"loadMs":12}
        with (self.root / "checks.csv").open("w") as f:
            w = csv.DictWriter(f, fieldnames=check)
            w.writeheader()
            w.writerow(check)
        self.root.with_suffix(".log").write_text(
            "travel Y1-1 | samples=27 noPrimary=0\ntravel Y1-1 | noPreferred=27 longestRun=27\nCAREER HORIZON PASS\n")

    def test_available_between_visits(self):
        result, = inspect(self.root)
        self.assertEqual((27,27,1,1,0),tuple(result[k] for k in ("miss","missFar","ticketDays","preferredDays","empty")))
        self.assertEqual((2,361),(result["gaps"],result["longestGap"]))

    def test_one_boundary_gap(self):
        self.assertEqual((1,2,2), gap_stats([{"preferred":""}]*2))
        self.assertEqual((0,0,0), gap_stats([{"preferred":"Ticket"}]))

    def test_missing_observation(self):
        days = self.root / "days.csv"
        lines = days.read_text().splitlines(keepends=True)
        days.write_text("".join(lines[:99]+lines[100:]))
        with self.assertRaisesRegex(ValueError,"discontinuous"):
            list(inspect(self.root))

    def test_missing_control_match(self):
        control = self.root / "other"
        control.mkdir()
        (control / "travel-1.json").write_bytes(b"other")
        with self.assertRaisesRegex(ValueError,"drift"):
            list(inspect(self.root,control))

    def test_truncated_slot(self):
        (self.root / "travel-1.json").write_bytes(b"")
        with self.assertRaisesRegex(ValueError,"damaged"):
            list(inspect(self.root))


if __name__ == "__main__":
    unittest.main()
