# Asset review status

The Production Kit 1.0 labels every library and composition reference as pending or unavailable for distribution. Its originals live outside the repository and the Godot project. The upstream release gate requires rights evidence for recognizable people, trademarks, supplied photographs, symbols and derivative artwork. No such release evidence has been recorded here.

The private QA export path and the Windows CI job check the Godot project against [the runtime allowlist](RUNTIME_EXPORT_ALLOWLIST.json). It approves only existing authored scenes and bundled PT fonts with their SIL Open Font License notices. The gate rejects unlisted assets and hash changes. Godot-generated import caches and managed build outputs are separate from source asset review. Developer scenes and code still require ordinary review for embedded data.

A hash confirms identity. It supplies neither rights evidence nor a visual review.
