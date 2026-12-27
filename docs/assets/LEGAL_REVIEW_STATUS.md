# Asset review status

The Production Kit 1.0 labels every library and composition reference as pending or unavailable for distribution. Its originals live outside the repository and the Godot project. The upstream release gate requires rights evidence for recognizable people, trademarks, supplied photographs, symbols and derivative artwork. No such release evidence has been recorded here.

The private QA export path and the Windows CI job check the Godot project against [the runtime allowlist](RUNTIME_EXPORT_ALLOWLIST.json). It lists the authored scenes, three newly generated internal-review photographs (two rooms and a fictional portrait sheet), and the PT, IBM Plex Sans and Roboto Condensed fonts with their SIL Open Font License notices. The photographs were created specifically for TERRACE. Internal inclusion does not certify public distribution rights. The gate rejects unlisted assets and hash changes. Godot-generated import caches and managed build outputs are separate from source asset review. Developer scenes and code still require ordinary review for embedded data.

A hash confirms identity. It supplies neither rights evidence nor a visual review.

Use the [asset register](ASSET_MANIFEST.json) to locate runtime evidence and the local per-item Production Kit inventory. A decision about a kit file stays tied to its source identifier and SHA-256. Record development and release decisions independently. Debug builds can consult a separately installed local selection for example stadium outlines and fictional badges. Export builds use their own ground drawing and club accent. The selected kit files stay outside the Godot project.

The internal interface-art edition also reads a separately installed catalog verified against all three source archives. It is active in the editor and exports explicitly marked `terrace_local_art`. Private source PNGs and captures stay outside the repository and release packages. The [screen-to-source mapping and installation command](../design/ASSET_USAGE_MATRIX.md#playable-local-art-edition) document this local review path.

## Source-drawn marks · Phase 8

The [symbol register](../../src/Terrace.Core/Content/symbol-review-v1.json) inventories all 19 source-drawn plates. Fourteen are fictional, five are country, regional or historical references. The date on each source entry tracks the internal inventory or the project research record. It is independent of the dates in the campaign. No plate has commercial rights evidence. Workshop availability, public display at a particular fixture and a licence are separate decisions.

The standard internal asset check also validates the inventory against the plate declarations and both source digests. Review changes in the drawings and renderer before recording a new digest. Keep original substitutes distinct and preserve the contextual details when the player hides the sample. Run this additional read-only check before considering a distributable package.

```sh
python3 -B tools/qa/check_release_assets.py src/Terrace.Client docs/assets/RUNTIME_EXPORT_ALLOWLIST.json --distribution
```

This check currently refuses all 19 entries. Changing the status by hand cannot authorize them. Distribution would require an independently reviewed evidence process or exclusion of the affected content and checks of the resulting build. The internal export scripts only produce private QA builds.
