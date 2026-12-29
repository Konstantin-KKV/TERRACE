# Internal visual review • 24 pairs

Use the local file Local-TERRACE/p9/contact430/index.html or unpack TERRACE-Phase9-Review.zip and open index.html. All 48 full-resolution PNGs are the original bytes. Use the subject tabs, select an image and use space to compare its partner or arrows to move within the tab. The contact sheets work offline. Internal review only.

- [Frame list](PHASE_9_CONTACT.csv) includes per-frame SHA-256, native size, captions, QA report and the revision at which the source frame was registered. A revision describes that capture's evidence index. The selection spans multiple builds and campaigns. It is not a continuous playthrough.
- The four earlier trials 02a, 04a, 09a and 18a have no prior frame index. Their registered column remains empty. Their original local PNGs were hashed during selection. Pair 17 uses English for both outcomes. The other pairs use Russian. Panels marked before and after compare one defect. Other pairs describe different decisions or a sequence of actions.
- The packet is 40,263,306 bytes, SHA-256 a98a75ef9a5c256d7c064b4775b1456c2a0c36caf99b4b2af19ca35de252b966. A repeat ZIP may have different entry dates. The verifier compares each file to the input and validates the original evidence registers wherever available.
- The isolated WebKit test on this Mac opened all images, checked native dimensions, seven subject filters, the previous-frame wrap and two-frame switch, return to all subjects, and horizontal fit at widths 1380 and 410. 117 Python tests passed. No independent visual assessment.

## Reproduce from the private captures

Use a fresh output directory and binary path. The Python tool packages only listed files. The Swift test runs the generated local HTML inside an isolated WebKit view.

```sh
python3 -B tools/qa/phase9_contact.py Local-TERRACE/p9 "$DEST"
swiftc tools/qa/phase9_contact.swift -o "$CHECK"
"$CHECK" "$DEST" 1380
"$CHECK" "$DEST" 410
```

The [earlier continuous replay](PHASE_9_LIVE_TAKE.md) is a separate recording covering only a single match. A tour of the full playable route, recent comparisons outside these pairs and human review remain distinct work.
