# Production Kit 1.0 audit

The outer kit and all ten nested archive digests, member counts and CRCs passed. The audit indexed 2,915 files and identified 56 exact-content duplicates. The count includes composition references and metadata. One Art Direction entry is a directory, so its five archive members contain four files.

| Format | Files |
|---|---:|
| PNG | 1,959 |
| SVG | 791 |
| WAV | 54 |
| JPEG | 3 |
| JSON and GeoJSON | 65 |
| Markdown and CSV | 43 |

The PNG index reports an explicit alpha channel on 682 files. All indexed image headers, SVG XML, structured JSON and WAV container checks passed. The 16-bit PCM scan found no full-scale samples in the files it checked. Structural checks do not establish artwork quality, correct metadata, audio perceptual loop quality, facial uniqueness or rights.

All 54 PCM files match their audio registry sample rate, channel count and stated duration. The 26 files marked as loops measure −18.24 to −15.81 dBFS RMS. The single-sample wrap discontinuity ranges from 71 to 3,371 steps in 16-bit PCM. The inventory records both loudness and the wrap measurement by file. Listening tests and any crossfade or level decisions remain open.

The full source-level inventory is a local audit artifact. Reproduce it from the supplied kit with `python3 tools/qa/audit_production_kit.py KIT.zip ASSET_MANIFEST.json`. The output is append-safe and excludes approved runtime paths for every supplied item. To verify the nested deliveries separately run `python3 tools/qa/kit_receipt.py KIT.zip`. [Packaging gate](RUNTIME_EXPORT_ALLOWLIST.json) · [Rights status](LEGAL_REVIEW_STATUS.md)
