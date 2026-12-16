# Workshop projects and print proofs

P8-285 covers the two editable workshop sources. P8-275 and P8-288 govern the separation between artwork, signed orders and physical items here. P8-286 and P8-289 gain revision-specific evidence.

## Player route

- Open **Workshop → Sketch → Projects** or **Мастерская → Эскиз → Проекты**. The left side shows a saved revision, its parent, credited author and order counts. The right side identifies the current workbench. **Save as** takes live art into a new revision 1. **Duplicate** takes the selected published edition, including hidden layers, print format, original credit and private stencil provenance. It leaves the board alone. Open the copy to edit it.
- **Archive** files the current edition of the whole project and hides the drawing from the active editor list. Switch the archive filter on to inspect, copy or restore it. Existing published editions remain available for production and historical review. The register blocks switching away from unsaved changes and filing the edited project. Earlier editions open for editing via a copy.
- In **Club goods → Drafts** or **Атрибутика → Черновики**, save an adaptation, append a revision or make a separate branch. The proof holds exact source revision, product, size, colours, inscription, quantity, signer and any match or issue. Drafting works when the press is busy or cash is insufficient.
- Printing still needs explicit private-use permission, cost review and payment. Leaving the register resets permission. A run ordered from a saved edition identifies its exact draft in the receipt links and stock display. Changed, unsaved terms appear as a one-off order. A copy never transfers a signature, physical item, ledger entry or right to distribute.

## Persistence and bounds

The optional version 60 register contains private dated events. The loader replays their order within a day, checks revision and ownership history, and validates links to the original drawing, product proof and payment. Archived names stay reserved. Only orders explicitly tied to saved proofs carry a template ticket. A normal one-off order still round-trips as version 58 with both optional fields omitted in this baseline. Ordinary stand saves still use their previous formats.

The scope is the existing stand and private goods editors. Only explicit goods saves persist across closing the desk. A former maker's name survives in the original. New approvals require a current member. Banner artifacts, physical wear, independent restoration research, licensing, sharing and public distribution are outside this change.

## Verification

- A solution build and a Godot import generated the C# UID. Six new tests in `WorkshopProjectTests` cover same-day filing and restoration, a paid match through deployment, stock through editing, a departed artist's private mask, rejection of stale or tampered records, and optional legacy serialization. The focused run including existing local image, stand, second sector, goods, financial, career, fanzine, terrace culture and format checks passed 167 persistence and 18 simulation cases.
- `tools/qa/phase8_workshop_projects_route.gd` passed with a fresh profile in Godot 4.7.2 at 1280×720 RU and 1920×1080 EN. Keyboard and pointer actions saved a three-layer live branch, duplicated an older one-layer revision, filed and restored it across a reload, saved a patch proof, revised dimensions and quantity and copied its first edition. A separate payment of 40 made six 100 mm patches in three batches. Archiving the source while the job ran preserved the exact template ticket, six serials and debit through another reload. Captures include `01-board`, `03-filed`, `04-revise`, `05-template`, `06-order-filed` and `07-stock`.
- The existing RU goods route at 1280×720 retained its 28 charge, three items delivered before cancellation, 12 refund, one member purchase at 4 and two items remaining.
- The EN two-sector route at 1920×1080 passed with two copies purchased, one deployed and one retained. The RU local workbench recovery route passed at 1280×720.
