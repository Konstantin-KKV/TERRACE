# Missing approved assets

| Need | Current implementation | Release dependency |
|---|---|---|
| HQ interiors and landmarks | Live stand plan and actual links to people and Assembly | Clearance and high-resolution artwork with neutral signage |
| Supporter portraits | Names, biographies and functional role labels | Reviewed candidate portraits and a neutral author-owned fallback |
| Club identities | Fictional names and presentation accents | Approved individual marks, provenance and accessible contrast |
| Boundary and flag coverage | Existing pinned domestic atlas and labelled Veyland city directory | Licensed geographic data and explicit treatment of omissions |
| Stadium and exhibition artwork | Native stand diagrams and item provenance | Cleared images with verified asset placement and descriptions |
| HQ ambience | Existing chants and gameplay audio | Listening review and cleared loop sources |

## Phase 7 · 15 December 2026

The internal runs used the local development library and the built-in fallback. The commercial registry remains unchanged. The following gaps carry forward independently of the gameplay checks.

| Surface | Evidence and gap | Acceptance needed |
|---|---|---|
| New career and late generations | The eight pilot portraits and names remain recognizable at entry. A fifty-year diary does not establish age or appearance continuity across generated cohorts. | Review character-to-portrait assignments, missing age bands, repeated faces, source ownership and fallback consistency |
| Matchday | The native journey covered a paid two-holder display, later archive and restart. Zero attendance has a separate route. | Inspect sparse stands, repeated poses, contact points, material weight, occlusion and distant rows across grounds |
| Archive and community | Dated programmes, charity and competition receipts can share visual treatments. Repeated programmes need distinguishable provenance. | Review source-linked historic variants, captions and archive readability without inventing match images |
| Travel and regional expansion | Pilot and fictional regional tests do not establish coverage outside their data | Verify every new map layer, ground, emblem, transit photo, flag and translation before inclusion |
| Recording and audio | The QA recording is silent. The app smoke check runs with the dummy audio driver. | Independent listening and rights review of recordings, loops and chants |

### Follow-up visual evidence · b54935c through 2c11fb7

* Sparse stands use row-aware placement and contact shadows. The largest cutout sheet supplies 36 poses, with 12 on the smaller sheet. Hand anchors follow the projected hem, ties or poles. Illustrative spectators and synthetic grip studies do not establish paid attendance. Check repeated silhouettes, grip occlusion and material weight on other terraces. This projection does not simulate full cloth dynamics.
* Larger portraits can mark a decade-old photograph with its intake year or a file label. The source face stays fixed. Age progression and distinct portraits for later cohorts remain open.
* Custody records now lead to the original programme by accession ID. The link proves provenance. Additional period artwork, source permissions and independent listening still require separate review.

### Stand artwork · 9ae6e53 through d3df976

* Eight clothing recolours reuse existing silhouettes. The expanded preview showed 23 of 36 source poses. Repeated faces, side views and obscured hands in dense rows still need review. The commercial rights inventory is unchanged.
* Native studies covered 31 pieces each for foil and flags and 64 each for cloth and heavy fabric. Cords, clips, pole sockets and hems show projected contact. Cloth weight and collisions remain approximations. At 96, 97, 200 and 1,008 simulated supporters, the detailed renderer reported 14 gripping hands for seven holders and restored four hands for the recorded two. The English fallback at 1280 × 720 has no detailed hand overlays. Counts cannot establish visible contact at every angle. See `Local-TERRACE/p7-stand-native/{final,fabric,fallback}`.
