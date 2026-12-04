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
