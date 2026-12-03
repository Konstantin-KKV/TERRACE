# Rights and Licensing Policy

- External assets require an asset registry entry before inclusion.
- Real organizations, people, trademarks, photographs, chants, and audio require commercial-rights review.
- Fictional pilot data must be visibly fictional.
- Generated events must never be presented as verified history.
- Unknown-license assets remain excluded from release builds.

The [asset registry](ASSET_REGISTRY.csv) starts with the existing bundled fonts and their notices. The supplied visual references and screenshot contact sheet are project research. The registry tracks a separate release decision before any reference-derived material ships.

The pilot atlas uses a regional crop of Natural Earth's physical land layer and coordinates for four real host cities. The screen credits the publisher. Club identities, fixtures and venues come from the fictional campaign. The game ships the derived coordinates and outlines. Recreate them with `python tools/generate_pilot_atlas.py <source-directory>` using Shapely 2.1.1 and the two checksum-pinned GeoJSON files from version 5.1.2. [Publisher terms](https://www.naturalearthdata.com/about/terms-of-use/) · [Pinned land layer](https://github.com/nvkelso/natural-earth-vector/blob/v5.1.2/geojson/ne_110m_land.geojson) · [Pinned cities layer](https://github.com/nvkelso/natural-earth-vector/blob/v5.1.2/geojson/ne_10m_populated_places_simple.geojson)
