# V486 · Place references and recovery

Country, city and venue IDs share a namespace when stored as untyped archive references. The loader now rejects null rows, zero or colliding IDs, missing parents and unknown provenance before attaching a place. A country in a circuit cannot double as its own city or association. Existing regional enrollment, dated transfers, moves, supporter records, association, competition and private symbol checks now report the affected section. The user sees the category and recovery advice without the original entered text or path.

The bound regional registers also check symbol subjects, campaign country, review records, cut dimensions and dates for the relevant plates. Unregistered stencils bearing the symbol prefix cannot silently skip validation. Personal nationality remains self-described. The Spain, Belarus and fictional circuit tests keep an unrecognised description with no official badge and reject a substituted private plate. No new save schema or guessed citizenship.

## Reproduction and corrections

The initial 14 mutations of unused geography produced 12 red tests. These included three null rows raising a null reference exception. The two missing parent cases were already rejected. Final run 1274 covers all 14 plus the three symbol cases. CircuitOriginTests also mutates a country to a city or association ID. The 433 simulation and 112 selected persistence tests passed. The broader 375-test run 1271 overlaps those 112. Counts are separate.

Studio 1274 ran three repairs in both languages in the native client. Supply isolated manual.json from register-open and previous.json from register-gap, and point TERRACE_QA_CAREER_SLOT at a damaged copy of the manual game. Append a null city, replace the first ground's city with a country ID, or use a country ID for NorthernFile.Association. Use tools/qa/phase8_place_repair.gd with --city, --venue or --association. An expected load warning appears in each log.

Check that the 2 October 2026 game remains active. Advance two weeks. Confirm the prior copy has not rotated. Open the 1 August autosave and explicitly confirm replacement of the damaged test slot. All source hashes must remain equal. Early harness attempts used window pixels instead of the scaled viewport and missed the replacement dialog. Final runs check both. Visual review also found 9 July appearing without a year in October. The desk now prints 09.07.2027 and the following season's fixtures show the year in the display and accessible names.
