"""Contract tests for the inherited evidence report. Synthetic XML is never production proof."""
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest

from phase91_trace import passed_tests, test_names as attributed_methods


class InheritedTrace(unittest.TestCase):
    def write_run(self, folder, module, outcome="Passed", total=2):
        data = f"""<TestRun xmlns="urn:trace">
<TestDefinitions>
<UnitTest id="a"><TestMethod className="Terrace.{module}.Tests.SampleTests" name="One"/></UnitTest>
<UnitTest id="b"><TestMethod className="Terrace.{module}.Tests.SampleTests" name="One"/></UnitTest>
</TestDefinitions>
<Results>
<UnitTestResult testId="a" outcome="Passed"/>
<UnitTestResult testId="b" outcome="{outcome}"/>
</Results>
<ResultSummary><Counters total="{total}"/></ResultSummary>
</TestRun>"""
        (folder / (module + ".trx")).write_text(data, encoding="utf-8")

    def test_namespace_and_attributed_methods_only(self):
        with TemporaryDirectory() as d:
            f = Path(d) / "Sample.cs"
            f.write_text("""namespace Terrace.Persistence.Tests;
public sealed partial class SampleTests
{
    [Fact]
    public void Start() { }
    public void Helper() { }
}
public class SecondTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task Load(int i) { }
}""", encoding="utf-8")
            self.assertEqual(attributed_methods(f),
                             {"Terrace.Persistence.Tests.SampleTests.Start",
                              "Terrace.Persistence.Tests.SecondTests.Load"})

    def test_two_projects_required_and_theory_cases_grouped(self):
        with TemporaryDirectory() as d:
            folder = Path(d)
            self.write_run(folder, "Simulation")
            with self.assertRaises(ValueError):
                passed_tests(folder)
            self.write_run(folder, "Persistence")
            cases, projects = passed_tests(folder)
            self.assertEqual(len(cases), 2)
            self.assertEqual(cases["Terrace.Persistence.Tests.SampleTests.One"], 2)
            self.assertEqual(sum(projects.values()), 4)

    def test_duplicate_run_or_missing_theory_case_rejected(self):
        for copy_run in (True, False):
            with self.subTest(copy_run=copy_run), TemporaryDirectory() as d:
                folder = Path(d)
                self.write_run(folder, "Simulation")
                self.write_run(folder, "Persistence")
                source = folder / "Simulation.trx"
                if copy_run:
                    (folder / "copy.trx").write_bytes(source.read_bytes())
                else:
                    source.write_text(source.read_text().replace('testId="b"', 'testId="a"'))
                with self.assertRaises(ValueError):
                    passed_tests(folder)

    def test_partial_or_unsuccessful_runs_rejected(self):
        with TemporaryDirectory() as d:
            folder = Path(d)
            self.write_run(folder, "Simulation")
            for outcome, count in (("Failed", 2), ("NotExecuted", 2), ("Passed", 3)):
                with self.subTest(outcome=outcome, count=count):
                    self.write_run(folder, "Persistence", outcome, count)
                    with self.assertRaises(ValueError):
                        passed_tests(folder)
