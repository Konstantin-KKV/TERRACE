# Directive 4 asset usage and review

| Original archive | Verified inventory | Runtime use and disposition |
|---|---|---|
| Production 1.0, digest `6fd648c8176b5ead7e2978e9a822ac9306d3845f719e8cfaa4209d2aa833ec8e` | All ten embedded archive digests, declared entry counts and CRCs match. | The development loader accepts privately staged sector polygons and a small set of preview images. Use the reviewed supporter portrait sheet in distributed builds. The 832 portrait thumbnails and 76 room fragments cannot serve as full-room paintings. Review individual images before distribution. The 54 WAVs require their own audio review. |
| Design 2.0, digest `741baed8c73e7e7a3c2bc394769aa5c11f88384c993fc20ca506fdb6b6e2e335` | 63 declared SVG/PNG pairs match their PNG dimensions and scalable margins. Twenty layout specifications have matching previews; twenty supplied reference plates. | Use the room, council, stadium, workshop, iceberg and map specifications for the size and position of their main objects. Populate labels from campaign state. Review the small frames at native scale and longer Russian button widths. |
| Expansion 3.0, digest `540fbb14d1e5460265ccc33b749511d9c7fd37fb85598f43e1cb5e18013e0f6c` | All 33 declared file digests match. Eleven Godot component scenes, six palettes, six material studies, 17 QA states, one 1672 × 941 environment. | Private room artwork is eligible for a development preview. The authoritative reference file marks all 33 entries release-unapproved. The public source can carry original implementation, neutral fallbacks and integrity receipts. |

The Production inventory records technical metadata per member. Design receipts validate manifest pairing, bounded normalized zones and preview availability. Expansion receipts check each member's SHA-256 and list every scene and state. Full receipts stay alongside the private QA bundle.

```sh
python3 tools/qa/kit_receipt.py "$PRODUCTION_KIT"
python3 tools/qa/audit_interface_kits.py "$DESIGN_KIT" "$EXPANSION_KIT"
```

[Export allowlist](../assets/RUNTIME_EXPORT_ALLOWLIST.json) · [Individual review categories](../assets/ASSET_AUDIT.md)

| Asset family | What the player sees and what was withheld |
|---|---|
| Premises and people | A rented room has clickable physical objects. The local staged Expansion environment is 1672 × 941. The bundled room and portrait sheet are separately reviewed TERRACE images. An available sheet face has stable assignment and a missing face uses initials. Tiny room fragments and unreviewed portrait sets stay outside the package. |
| Stand layouts and tifo artwork | A stadium sector opens its own editable supporter grid. Selection, freehand drawing, lettering, rotation, opacity, layer order, material use and outcome are derived from game state. Sector geometry can be staged privately. Flattened lettering in decorative templates is unsuitable for editable bilingual text. |
| Paper, museum, ticket and printed issue | The receipt, newspaper masthead, provenance note, archive index and ticket use native controls and actual dates, amounts and authors. Baked dates, illegible microtype and unsupported ownership claims are omitted. |
| Cartography | The world reference layer uses the checked Natural Earth outline. Real cities have sourced coordinates and linked club references. Domestic map elements and regional competition records use simulation data. The land SVG is allowlisted by hash with LF normalization across platforms. |
| Sound and motion | Reviewed internal preview material stays local. Bundled audio has independently configurable buses and procedural fallback. Reduced motion is persisted. The manifest does not authorize distribution of the 54 WAVs. |
| Type and frames | The game bundles IBM Plex Sans, Roboto Condensed and PT Serif with license notices. Native frame margins can accommodate real Russian and English strings. Club trim stays distinct from semantic action and warning colors. |

The local receipts directory contains one member-level Production inventory (2,915 records), and Design and Expansion inventories with member hashes, sizes and PNG dimensions. These reports can be regenerated against the three original ZIPs using the repository QA tools. [Runtime allowlist](../assets/RUNTIME_EXPORT_ALLOWLIST.json) · [Rights status](../assets/LEGAL_REVIEW_STATUS.md)

## Playable local art edition

The three owner-supplied kits are installed outside the project. The Godot editor and an internal export with the custom feature `terrace_local_art` can read that installation. The standard export presets use their bundled artwork. To install on macOS, run the following command using Python 3.11 or later at the repository root.

```sh
python3 tools/qa/stage_terrace_art.py \
  --production "$HOME/Downloads/TERRACE_Production_Kit_1.0 (2).zip" \
  --design "$HOME/Downloads/TERRACE_Design_Kit_2.0.zip" \
  --expansion "$HOME/Downloads/TERRACE_Expansion_Kit_3.0.zip" \
  --destination "$HOME/Library/Application Support/TERRACE Design Library/interface-v2"
```

| Playable screen | Source graphics in the local edition | Controlled by the campaign |
|---|---|---|
| Start and navigation | Design plate 02 flare photograph and distressed wordmark, Expansion graphite, Production navigation icons and Design button states | Language, format, seed, save slots, navigation |
| Headquarters and assembly | Design plate 12 meeting table for the informal group, Expansion room for rented premises, plate 05 meeting photograph | Rent, agenda, accessible hotspots, membership and votes |
| Workshop and matchday | Plate 13 stand photograph under the editable sector, Production matchday image and the Design ticket stock | Layers, lettering, bookings, actual fares, payments and fixture |
| Treasury and museum | Desk detail from plate 03, Production museum cabinet, original receipt, frame and label skins | Due dates, balance, source documents, owned items and provenance |
| Career, fanzine and relationships | Supporter photographs used as prints, issue proof stock, ice sampled from plate 08 | Selected person, published text and signed issue, observer-visible relations |
| World and Serrandia | Production mountain-ground print and Expansion surface materials | Club locations, eight selectable campaign stations, journey and division result |

With the local library installed, the design review route accepts `--design-review --require-kit-visuals --hq-room=environment`. Separate career, treasury, museum and Serrandia routes exercise the individual documents, their source artwork and the game actions. Pass `--without-local-kit` to exercise the bundled interface-art fallback.

The version 2 catalogue adds three unlabelled city plates from the Production world library. The station platform, station hall and ground gate are environmental illustrations for the travel dispatch. The loader also accepts the independently pinned previous 107-image catalogue.
