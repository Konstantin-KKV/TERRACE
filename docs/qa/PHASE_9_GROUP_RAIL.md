# Group cloth on the front rail

On db330b25 the 3–1 replay in CHORUS showed the NSC bar over the grass. The small-group register is empty when there is a separate main display or more than 16 people. That made the renderer extrapolate a seat beyond the front row. Reuse the surveyed front bay in both situations. The fittings extend to 108% of the cloth width, so include both ends when fitting the span. Keep the diagram fallback, metres ratio for adjacent pieces, small-party scale, crew counts and saved deployments.

## Measurement

Build the client with -p:TerraceCrowdQa=1. Use phase9_group_rail.gd with --club-print --expanded-end --empty-plates --profile-stand --unfurl. The probe in PaintClothSupport records the actual metal bar centre. Compare its inverse projection to the independently marked front rectangles from FRONT and the first lens within 0.2 source pixels. The study cycles all six plates and five views for a two-person sheet and for 17, 200 and 1008 people without the sheet. The latter sizes are isolated visual studies.

| Run | Resolution | Outside or unstable | Observed Eastern Europe centre |
|---|---|---:|---|
| fit189, probe before correction | RU 1280×720 | 100 / 120 | 845.86, 696.57 |
| fit190 | RU 1280×720 | 0 / 120 | 839.34, 627.00 |
| fit190 | EN 1920×1080 | 0 / 120 | 839.34, 627.00 |

The bounds check covers the centre, not every edge or the order of every hand and textile during motion. See RAILS, PARTY_ROWS and HEM for adjacent checks.

## Ordinary client

Rebuilt without the probe. Compared Local-TERRACE/p9/studio188b/cloth-ru/02-voices.png and studio191/cloth-ru/02-voices.png. The bar is now attached at the barrier on the 3–1 replay. Four chorus and silent controls passed at both resolutions combined. Six more runs in fit191 covered two short cloths raised, one longer piece rolled, away travel, repaired flag, all 480 small-party sites and an independent spectator with one private note after three reviews. No changes to receipts or campaign data. All 447 simulation, 114 selected persistence and 61 Phase 9 Python checks passed.
