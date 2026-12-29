# Format changes and recovery

Manual saves now keep the most recent pre-transition file for that slot in .before-format. This is separate from the two weekly copies and optional presentation sidecars. The minimum format required by the actual data can change as a campaign advances. Comparing every file with the engine's maximum supported version would rotate healthy saves too often.

LoadForPlay captures version from the validated snapshot and checks file size and modification time across load. The client remembers this receipt only for the manual source. A manual write flushes a staged file in the same directory, checks the source again and uses File.Replace with a backup if the format differs. The backup retains compressed or plain source bytes. Its optional preview uses the date, owner and location recorded at read time. Subsequent same-format saves leave it alone. The receipt is device-local. A changed path, length or timestamp blocks a stale write. The [manual-save follow-up](PHASE_9_WRITERS.md) adds a stored-byte check for a same-length edit with a preserved timestamp. This is still an optimistic guard without a multiwriter lock.

Name & copies can open that earlier format. Automatic writes remain suspended on a recovered copy and replacing the manual slot needs explicit confirmation. Cancel and return to the manual campaign are safe. Deliberate new-game replacements and recovered-copy replacements still use the separate overwrite confirmation. The new copy protects an active campaign through a format transition. It does not keep a version chain.

## Verification

Step6 built with no warnings or errors. 30 persistence checks passed under FormatCopies, WeeklyCopies, JsonCampaignStoreTests, CompactSave and SaveSummary. Reconstructed v11 compressed and plain inputs retain bytes, ledger and date, plus valid old and new previews. An obstructed backup destination or changed source leaves the manual bytes intact. A compressed future version fails without publishing a copy.

Actual earlier input Local-TERRACE/p8/charter1235/prior-applied.json, v16. Set TERRACE_QA_CAREER_SLOT to this private fixture and run phase9_format_recovery.gd with normal native flags. Both RU 1280×720 and EN 1920×1080 with keyboard activation passed. A real decision changed the required format to 293. No debit or premature write. The original, backup and repeated-save hashes were checked. Opening the earlier record, cancelling overwrite and retrying the newer record restored the correct pending authority in each case.

Evidence Local-TERRACE/p9/format6 under ru and en, 01-upgrade through 04-manual. The initial format5 screen had no old preview. The final 02-recover distinguishes both dates and formats. Native phase8_slot_copies_route.gd passed weekly rotation in RU and damaged-copy fallback with --damage in EN at 1280×720. The engine used unique QA profiles. Intel Mac only. Windows behavior and independent device recovery remain H01 checks.
