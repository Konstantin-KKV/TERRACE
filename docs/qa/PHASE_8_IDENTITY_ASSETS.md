# V487 · Geography and identity art

The export check now reconciles the established production registry with the seven portrait books. It checks the source edition, assignment and internal review status before export even when a developer has no private production archive installed. The optional local check reads bytes and rejects missing, additional or mismatched illustrations. The private report lists file, content revision, source volume or sheet, catalog key, context, attribution state, licence state and hold. It contains no local absolute paths, player saves or image data.

Run python3 -B tools/qa/check_release_assets.py src/Terrace.Client docs/assets/RUNTIME_EXPORT_ALLOWLIST.json with --check-library pointing to the installed development library and --identity-report pointing to a fresh CSV outside the export. Omitting the library checks registers only and sets installed_checked to false. No report can be written over an existing document.

## Evidence

- 183 previous development records and 494 private portraits reconciled with 677 actual library files, including 48 retakes. The internal report is Local-TERRACE/p8/identity487.csv. Portrait volumes retain the supplier's source key, with individual credit unverified. Unknown authors stay unresolved. The 16 original study sheets also matched repository hashes. The 14 runtime entries, including the Natural Earth outline, and 19 symbol plates retain their separate registers.
- 21 Python asset tests passed. Negative cases include missing credit, private path escape, tampering, duplicate assignment, newly approved rights without review, additional art and changed contact sheet bytes.
- The internal preflight passed. The distribution dry check refused three JPGs, 19 plates and two cues. No approval was issued. P8-417 and any outstanding independent listening or platform checks remain external.
- Runtime verification belongs to d74e3ae4, built before the new preflight. The private universal mac.zzPJHg passed two native save/reload runs on Intel. The gate includes no change to rendering or simulation. Godot's two newly assigned script UIDs are retained. The next clean export exercises the changed packaging command.
