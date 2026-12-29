# TERRACE · Phase 9 visual direction

## Which references govern which decisions

- [Art bible](../design/ART_BIBLE.md), [design system](../design/DESIGN_SYSTEM.md), [component library](../design/COMPONENT_LIBRARY.md) and [atlas](../design/SCREEN_ATLAS.md) describe the people, places, hierarchy and route intent. A football group changes its premises, personnel and visible collection through play. A scene should make that specific history recognizable.
- Production Kit 1.0 provides source plates and material references. Design Kit 2.0 design_tokens.json supplies the 1920×1080 master, 1280×720 floor, spacing steps and bundled font roles. Expansion Kit 3.0 docs/DIRECTIVE_4.md distinguishes workspaces and actions. Treat a reference plate as an example of a composition. Use today's actual data, typography and available controls.
- The Workshop Prototype and Phase 3 Design Expansion, transferred Phase 3 FIGMA_SYNC and GODOT_HANDOFF describe the component structure, phase track, physical material and use of club colour. The Phase 5 production handoff includes 02_FIGMA_HANDOFF and 11_GODOT_CSHARP_HANDOFF. Its split canvas and sector preview remain the editing reference. Use the existing Godot implementation. The transferred design notes report constraints on earlier Figma edits. This review used local transfers and made no live Figma changes.
- For conflicts use the current runtime names and reviewed palettes below. Keep all source art, asset packs and reference work private. Technical availability does not establish commercial clearance.

## Page and type

Use Swiss editorial alignment and directional signs for navigation. Keep the date, speaker or owner, next decision and consequence together. A neutral dark frame holds the campaign together. Club fabric, pins, headings and route markers can take a club accent. Keep a second channel such as an underline, verb, date or selected marker. Reserve old paper, folds, toner, perforations and stamps for an actual physical object or record. Use documentary photographs of the correct place with restrained crops. Keep useful text in live nodes. No need for invented serial codes, universal grunge, bloom, floating pills or photographic banners repeated above every page.

| Job | Installed kit | Packaged fallback |
|---|---|---|
| Headings / wayfinding | Oswald SemiBold | Roboto Condensed |
| Controls and body | IBM Plex Sans SemiBold and regular | IBM Plex Sans |
| Numbers / short identifiers | IBM Plex Mono Medium | IBM Plex Sans with aligned columns |
| Editorial titles | PT Serif | PT Serif |
| Additional authored face | PT Sans | PT Sans |

TerraceKitArt verifies the Latin and Cyrillic pair together and falls back to the packaged fonts. Each of the four packaged TTFs has a corresponding OFL text in res://fonts. Review the separate prototype and ship manifests before redistributing any optional font. The actual selection and sample coverage are measured in [the native proof](../qa/PHASE_9_TYPE.md). Long Russian names and diacritics require shaped widths, word wrap and live retesting on scale changes. Keep the action reachable with keyboard focus. Use the short date with an expandable full value if necessary. Do not abbreviate a payment or hide who pays.

## Materials and layout

Use TerraceDesign and the registered campaign theme as the common source. In the runtime #101316 anchors the workspace, #191E22 is the main surface, #232A30 hover and #293138 pressed. Use #EEEAE2 for text and #AEB8BB for supporting text. #526066 separates, #E8AE43 focuses. Treat #EEEDE5 as the nominal light substrate. Aged ticket stock and charcoal have their own inks. Use TerraceState or TerracePaperState for the actual semantic ink. The core warning swatch and the readable foreground for a warning have separate roles. Remeasure against the final background whenever a photograph or transparency changes it.

Use the 4, 8, 12, 16, 24, 32, 48 logical-unit steps from Design Kit 2.0. Use 4–8 within a fact, 12–16 across a command and its consequence, 24–32 at page boundaries, 48 for a deliberate section break. Prefer a shared theme constant over repeated geometry. Test the narrowest layout first and use measured text and visible area when collapsing secondary tools. Keep existing optically adjusted print elements where they pass. TerraceDesign.Space installs the same row, stack and page edge variations on the campaign theme and the masthead frame. Use Flush only for physically joined strips, Fact for the inside of a document, Inline for adjacent controls, Action for working rows, Column for document edges, Page for the outer inset, Spread and Section for a deliberate break. Leave a custom value when a drawing, binding or alignment requires an optical adjustment. The [native spacing comparison](../qa/PHASE_9_SPACING.md) records remaining local values including those below the fold.

| Family | First visual read | Next action |
|---|---|---|
| HQ / council / museum / city | Real tenancy, named people, collection or meeting place | Act on an available person, meeting, vote or object |
| Workshop | Editable work and layers | Select material, inspect, undo and preview without losing the selection |
| Matchday | Stand and the active phase | See who is present and how the work deployed, then open a record |
| Personal | Person, current commitments, affordable time and money | Inspect a host, task or upcoming fixture and see what remains |
| Finance / official history | Ledger, minute or ticket with owner and date | Filter, reconcile a line and follow its source |
| World / relations | Geography or network with a stable selected entity | Compare connection and evidence, then return to the same selection |

Before accepting a change compare the same save, language, viewport and scale. The [clock](../qa/PHASE_9_CLOCK.md), [regional prints](../qa/PHASE_9_PRINTS.md) and [personal day](../qa/PHASE_9_DAY.md) provide examples and boundaries. Use a dark frame, focus sign and intentional space to set hierarchy. The existing journal remains paper-heavy in places. Preserve interactive and historical evidence while refining it.
