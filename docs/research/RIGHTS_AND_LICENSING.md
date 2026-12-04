# Rights and Licensing Policy

- External assets require an asset registry entry before inclusion.
- Real organizations, people, trademarks, photographs, chants, and audio require commercial-rights review.
- Fictional pilot data must be visibly fictional.
- Generated events must never be presented as verified history.
- Unknown-license assets remain excluded from release builds.

The [asset registry](ASSET_REGISTRY.csv) starts with the existing bundled fonts and their notices. The supplied visual references and screenshot contact sheet are project research. The registry tracks a separate release decision before any reference-derived material ships.

The pilot atlas uses a regional crop of Natural Earth's physical land layer and coordinates for four real host cities. The screen credits the publisher. Club identities, fixtures and venues come from the fictional campaign. The game ships the derived coordinates and outlines. Recreate them with `python tools/generate_pilot_atlas.py <source-directory>` using Shapely 2.1.1 and the two checksum-pinned GeoJSON files from version 5.1.2. [Publisher terms](https://www.naturalearthdata.com/about/terms-of-use/) · [Pinned land layer](https://github.com/nvkelso/natural-earth-vector/blob/v5.1.2/geojson/ne_110m_land.geojson) · [Pinned cities layer](https://github.com/nvkelso/natural-earth-vector/blob/v5.1.2/geojson/ne_10m_populated_places_simple.geojson)


## Reference ground directory

The independent geographical directory identifies nine clubs by name, paired with a home ground and city. Each offline entry has a club-published source URL. The coordinate is the Natural Earth v5.1.2 populated-place point for the city. That layer's SHA-256 is `fd3fa867a320cbd5c5b6bb5bc550afeec2939fb2cef688e508007282a55ac42f`. Labels in the directory identify this level of precision. The generated world land layer is physical geography. No political border or supporter territory is assigned to it.

Club badges, club photographs, named supporter organizations, historical narratives and real ticket prices are outside the factual pack. Prices and supporter events in playable regions are identified as simulated. Ground naming rights can change. Each source row remains linked to its club ID so a data revision can be reviewed without changing a player's clubs or results. [Directory records and source links](../../src/Terrace.Application/Content/verified-ground-sources.json)
