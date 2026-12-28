import struct
import tempfile
import unittest
import zlib
from pathlib import Path

import phase8_regions as regions


class RegionProofTests(unittest.TestCase):
    def test_region_and_language_cannot_be_substituted(self):
        rows = [{"case": case, "language": lang} for case in regions.ROUTES.values() for lang in ("ru", "en")]
        self.assertEqual(32, len(regions.index(rows)))
        for bad in [rows[:-1], [*rows[:-1], rows[0]], [*rows, {"case": "new", "language": "en"}]]:
            with self.assertRaises(ValueError):
                regions.index(bad)

    def test_reject_damaged_chunk_despite_intact_trailer(self):
        def chunk(name, data=b""):
            return struct.pack(">I", len(data)) + name + data + struct.pack(">I", zlib.crc32(name + data))
        raw = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", 1, 1, 8, 0, 0, 0, 0))
        data = chunk(b"IDAT", zlib.compress(b"\0\xff"))
        end = chunk(b"IEND")
        with tempfile.TemporaryDirectory() as folder:
            p = Path(folder) / "probe.png"
            p.write_bytes(raw + data + end)
            regions.verify_png(p)
            for middle in [b"", data[:-1], data[:9] + bytes([data[9] ^ 4]) + data[10:]]:
                p.write_bytes(raw + middle + end)
                with self.assertRaises(ValueError):
                    regions.verify_png(p)
