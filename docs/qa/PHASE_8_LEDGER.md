# V493 · Reconcile the production ledger with restored code

**P8-135**. Run `python3 -B tools/qa/phase8_ledger.py` from the repository. Add `--export PATH` for a new CSV with 790 IDs, dependencies, milestone, scenario, state, evidence links and full Git hashes. Add `--recovery Local-TERRACE/p8/release/2280e096` to validate the private package. Use the actual revision directory for each new recovery.

The two registers must be complete, ordered and agree on milestone, linked scenario and verdict. Seventy scenarios are assigned in both documents. Resolve every revision uniquely on the branch and require a checkpoint entry, an existing local link target and more than a baseline for accepted implementations. Detect report references newer than a recovered build using Git ancestry. A later report may only add tests. The count is a reason to compare the changes, never an assertion of a runtime defect.

The 790-row check at 2280e096 resolved 519 distinct commits. After 67762918 the same recovery correctly omitted one newer requirement reference, P8-580. Four negative-control tests cover order, missing links to the scenario, mismatched verdicts, unlogged or ambiguous references, duplicate test suites, aborts, omissions and inconsistent totals.

## Return to a known revision

The 2280e096 recovery after the anniversary fix verified 19 checksums, complete Git history, restored build and **433 simulation plus 2,757 persistence tests**, no skipped or failed tests. The earlier a4afc1c4 recovery had eight failures and remains superseded. The package includes previously recorded native examples with their own dates. Checksums prove retention. A separate export and player interaction check are still relevant to the next build.

## Resume

Read the last update of PHASE_8_CAMPAIGN_STATE, check the linked milestone in PHASE_8_MASTER_PLAN and take the next dependency-ready item. Keep the tests and evidence associated with their actual revision. Commit each verified implementation, record its checkpoint, update both registers, rerun the ledger and continue. A working directory can be ahead of the last verified recovery. Inspect the remaining issues and preserve each open ID. P8-420 still needs independent evidence. The checker neither approves a build nor contacts a distributor.
