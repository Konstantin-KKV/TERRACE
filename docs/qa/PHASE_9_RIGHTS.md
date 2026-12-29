# Internal asset trace · e302f2f3

Reproduce the local inventory with a fresh CSV in the ignored QA workspace. Use the private reference folder, development library and the evidence directory from the [Mac gate](PHASE_9_MAC.md).

```sh
python3 -B tools/qa/phase9_rights.py "$references" "$library" "$evidence" "$new_report"
```

This is a source inventory. A row is a file, mapping or review item. Duplicates across stages are intentional. The asset SHA identifies the named source file, the containing source for a symbol, coordinate or cue definition, or the exact JSON payload. The archive identity is checked before matching any private source. A match with multiple original members preserves all candidates. For the assembly measurements the copy column includes both byte offsets. A byte match does not establish licensing, authorship, date, native execution or successful rendering. No modification of a review register.

| Source class | Records | Check |
| --- | ---: | --- |
| Production, Design, Expansion | 2,915 + 199 + 34 | Original kit pins, CRC, structure and member digests |
| Phase 5 handoff and Workshop prototype | 418 + 181 | Whole-file pins and individual hashes |
| Local library | 688 | 16 AI contact sheets with recorded dates, 3 index files, 669 member matches, separate eligibility check for 167 selections |
| Private workshop faces | 6 | Matched installed WOFF, code pin and unique member in the prototype for Latin and Cyrillic. No notice inside the prototype identified. Keep them private |
| Internal scenes, map, fonts, notices and art | 14 | Source and mapped pack hashes, full closure over 269 pack entries and every one of 387 archive and application files |
| Internal campaign data | 98 | Each raw JSON found exactly once inside its own assembly for both architectures, 196 matches |
| Source-defined and conceptual | 37 | 2 atlas references, 9 ground sources, 19 plates, 2 cues, 2 mixer sources, 3 reference concepts |

The full count is 4,590. At rights367/r368.csv and r369.csv two runs produced SHA-256 774822032c5c66b97b91c6447316e624d75514baf519add0df0890aa61406cdc. The inventory includes original and installed paths relative to their project or kit, source/provider when known, recorded creation date or unknown, review and license references, credit, alterations, usage, restrictions and fallback. An empty evidence trail stays unknown. No creation dates inferred from ZIP metadata or import dates. Source-only items have no direct imported resource path. The full register is local and excluded from exports and Git.

The independent distribution dry check refused three internal JPEGs, nineteen plates and two wordless cues. These 24 automated holds are a lower bound. Open rights on the kit, gameplay sources, derivative work and user creations still require separate review. The inventory keeps every release decision on hold even where the source allowlist permits inclusion. The Mac app uses the built-in fonts when private files are absent. RU/EN fresh starts, 12 saved careers and the launch with extra art are covered by [the relocation run](PHASE_9_REVIEW_RUN.md). 110 Phase 9 utility tests and 17 release tests passed.

## Acquisition and evidence requests

| Need | Evidence required before adding to a public build | Current fallback or exclusion |
| --- | --- | --- |
| Standing-end geometry and venue-specific entrances | Measured source including date, permission for drawings and a calibrated sightline for each section | Six labelled stadium studies, no claim of surveyed geometry |
| Crowd and banner contact | Cleared front, oblique and seated variants for each action with hands, occlusion references, silhouette and lighting tests | Existing internal sprites, bounded holder assignments and visible missing places |
| Portraits and historical imagery | Stable assignment, adult identity review, dated source, consent or documented generation, alteration history and permitted territories | Initials for unmatched people, retain real event text without inventing a photograph |
| Regional signs, club badges and flags | Original files, author, date range, local context, viewpoint, attribution, restrictions and a separate neutral variant | Hide the image and retain context. Keep all reviewed symbols on hold |
| Workshop type, interface marks and paper stocks | Typeface redistribution terms for each script and weight, icon sources, individual derivative credits | Packaged fonts with notices, text labels and native document drawing |
| Historical fixtures, land and place data | Source date, precision and scope per record, permission for redistributing selected extracts | Fictional or documented study label, directory without unverified positions |
| Rooms, travel and stand sound | Provenance, take permissions, original cue and loop records, attribution, headphone and loop review | Procedural beds or mute. No arbitrary substitution of external recordings |

This script verifies a specific internal source and asset boundary. It cannot certify every dependency, public rights, third-party notices, historical accuracy, independently supplied art or material outside the reviewed kits. Keep an authorized owner review separate.
