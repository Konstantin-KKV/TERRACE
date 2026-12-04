# Performance report

The four-competition model was measured across two deterministic 25-year runs. It resolved 1,200 fixtures in about 7.6 seconds with a serialized save around 50 MB on the development Mac. These are baseline observations. [Measurements and limitations](LONG_RUN_SIMULATION.md)

The history workspace builds at most 80 rows per page and searches authorized history across pages. The slot screen can read an optional bounded summary for a current save. Neither change has a matched timing comparison. A 50-year extended-world profile, peak working set and all-screen interaction timings remain to verify.
