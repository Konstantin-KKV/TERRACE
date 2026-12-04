# Performance report

The four-competition model was measured across two deterministic 25-year runs. It resolved 1,200 fixtures in about 7.6 seconds with a serialized save around 50 MB on the development Mac. These are baseline observations. [Measurements and limitations](LONG_RUN_SIMULATION.md)

The history workspace builds at most 80 rows per page and searches authorized history across pages. The slot screen can read an optional bounded summary for a current save. Neither change has a matched timing comparison. The 50-year Northern Circuit produced reproducible 169 MB plain saves and resolved 2,400 fixtures per seed. Peak working set and all-screen interaction timings remain to verify.
