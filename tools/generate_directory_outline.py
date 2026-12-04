"""Generate the equirectangular directory outline from the same public-domain source as the pilot atlas."""

import argparse
import hashlib
import json
from pathlib import Path


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("land_geojson", type=Path)
    parser.add_argument("output_svg", type=Path)
    args = parser.parse_args()
    payload = args.land_geojson.read_bytes()
    if hashlib.sha256(payload).hexdigest() != "9e0729ee253ca7d7a5c4ae9395fb1902264c5377c52e224d13dd85010e2835d9":
        raise ValueError("Expected Natural Earth v5.1.2 ne_110m_land.geojson")
    paths = []
    for feature in json.loads(payload)["features"]:
        geometry = feature["geometry"]
        polygons = geometry["coordinates"] if geometry["type"] == "MultiPolygon" else [geometry["coordinates"]]
        for polygon in polygons:
            for ring in polygon:
                points = " ".join(f"{180 + lon:.2f},{90 - lat:.2f}" for lon, lat in ring[:-1])
                paths.append(f"M{points}Z")
    svg = ('<svg xmlns="http://www.w3.org/2000/svg" width="1440" height="720" viewBox="0 0 360 180">\n'
           '<path fill="#b9bb9f" fill-rule="evenodd" d="' + "\n".join(paths) + '"/>\n</svg>\n')
    args.output_svg.write_text(svg, encoding="utf-8")


if __name__ == "__main__":
    main()
