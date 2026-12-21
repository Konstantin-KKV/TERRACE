
# V214 · Layer specimen and physical print

The layer list used one fixed stamp face for all words. Text thumbnails now rasterize the chosen bundled typeface with the campaign glyph fallback. The mask cache includes the font resource instance and is bounded. Pinned layers expose read-only fields. A full board with no selection prompts for an existing layer. Keyboard selection restores editing. Hidden and pinned state appear beside the layer information.

With --qa-draw the two drawing surfaces record the actual composed colour rows plus per-cell glyph values, positions and face IDs. The font journey compares the artboard, enlarged preview, paid matchday and both surfaces after reopening the exact saved revision. It also checks thumbnail bytes on a face change and both history operations, the printed typeface bits on the stand, the archived text, the saved payload and the unchanged quote. This is cell equivalence, not identity of the lit stadium image.

## Native results

Clean build. Local-TERRACE/p8/studio404/font-{ru,en}, studio405/{compare-revisions,lettering}-{ru,en} and studio406/{lettering,layers,draft}-{ru,en} passed at 1280×720 RU and 1920×1080 EN. The first RU keyboard run selected the wrong sector. The test now waits for the popup to take focus and navigates from the menu's focused row. It still sends key events and checks the final value.

## Prototype comparison

Compared the staged production6/proof/prototype-live-workshop-1280-ru-now.webp and [art bible](../design/ART_BIBLE.md) with studio405/compare-revisions-ru/workshop-transforms-ru.png and studio397/set_turn-ru/02-turn.png. At 720p the centre remains the largest working surface. Layer order and tools sit left, material and live ground right, with names and measurements directly under the selected work. The native layout follows whole-seat geometry. Unlike the prototype the detailed staffing and finance row falls below the initial viewport. The top strip carries the immediate quote. Keep P8-235 open for a compact production check and avoid adding more scrolling.

Recovery evidence for the earlier 83ff525 checkpoint includes a verified Git bundle, fsck, matching tree, restored build, all 423 simulation and 1569 persistence tests, 1328 gallery entries and checksums. The Mac export passed save/reload in two private profiles. This evidence predates V212–214.
