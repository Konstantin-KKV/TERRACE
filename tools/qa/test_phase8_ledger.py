import unittest

import phase8_ledger as ledger


class LedgerTests(unittest.TestCase):
    def test_exact_coverage(self):
        lines = ["| " + key + " | one |" for key in ledger.IDS]
        self.assertEqual(len(ledger.rows("\n".join(lines), 2)), 790)
        for bad in [lines[:-1], [lines[0], *lines], lines[::-1], [*lines[1:], lines[0]], [*lines[:-1], "| P8-790 |  |"]]:
            with self.assertRaises(ValueError):
                ledger.rows("\n".join(bad), 2)

    def test_reference_must_be_unique_and_logged(self):
        first, second = "a" * 40, "a" * 7 + "b" * 33
        self.assertEqual(first, ledger.resolve(first[:8], [first, second], {first[:8]}))
        for ref, logged in ((first[:7], {first[:7]}), (first[:8], set()), ("1234567", {"1234567"})):
            with self.assertRaises(ValueError):
                ledger.resolve(ref, [first, second], logged)

    def test_unmatched_scenario_or_verdict(self):
        task = ["P8-001", "title", "01", "00", "World", "Implemented", "Local pass",
                "[V001](PHASE_8_MASTER_PLAN.md#v001) · Test", "0123456"]
        acceptance = [task[0], "01", "[V001](#v001)", "Text", "Local pass · Test"]
        self.assertEqual("V001", ledger.check_row(task, acceptance, ["V001"]))
        for column, value in ((1, "02"), (2, "[V002](#v002)"), (4, "Local passed")):
            other = acceptance.copy()
            other[column] = value
            with self.assertRaises(ValueError):
                ledger.check_row(task, other, ["V001"])
        with self.assertRaises(ValueError):
            ledger.check_row([*task[:-1], "e207e86"], acceptance, ["V001"])

    def test_recovery_requires_both_suites_without_omissions(self):
        line = "Passed!  - Failed: 0, Passed: 4, Skipped: 0, Total: 4, Duration: 4 s - Terrace.Simulation.Tests.dll (net8.0)"
        log = line + "\n" + line.replace("Simulation", "Persistence")
        self.assertEqual({"Simulation": 4, "Persistence": 4}, ledger.results(log))
        for bad in (line, log.replace("Skipped: 0", "Skipped: 1"), log.replace("Total: 4", "Total: 5"),
                    log + "\n" + line, "Failed!\n" + log, log + "\nTest Run Aborted"):
            with self.assertRaises(ValueError):
                ledger.results(bad)
