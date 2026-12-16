# Phase 8 · A signed answer from the stand

## Route and scope

Open **Ledger & archive → Terrace paper** or **Касса и архив → Газета трибуны** in group mode. A public shortfall produces a question marked as opinion. Compare the work done with the stated requirement, inspect the source, switch topics or publish. A group can acknowledge a shortfall plainly or include a recent success. Positive outcomes and an actual leadership appointment can be confirmed separately. Publication is optional. Only one column is available in seven days, so publishing on one subject can cost the opportunity to address another.

| Requirement | Delivered here | Evidence or boundary |
|---|---|---|
| P8-318 | An eligible current leader can sign for the selected organization. Personal mode, dissolved groups, a vacant or contested office, a private event, a stale byline and duplicate publication cannot authorize this command. | P8-318 covers the local paper. Publication by autonomous NPC editors and wider organizations remains separate work. |
| P8-314, 315, 322, 324 | An opinion asks about an actual incomplete display, chant or gathering. Published outcomes, statements and signed replies retain separate dates and IDs. The archive exposes both the subject and optional supporting result. | A historical clipping shows its own article. It never acquires the current audience, a later response or later evidence. |
| P8-327–330 | A signed announcement or reply reaches a bounded set of actual witnesses. A relevant completed project can extend delivery. Repeated work sustains returning readers. | Delivery is the simulation measure of reach. It grants no friendship, money, attendance, membership, office, vote or confidence. The wider social network, editorial economy and follower preferences remain open. |
| P8-337 | An edition stores at most 32 private delivery IDs. Observer-facing history records only public links and a count. | A lifetime archive still grows with authored editions. No 50-year performance claim. |

## Publication rules

The desk uses completed simulation outcomes paired with a public history entry of the right type, organization, work ID and date. A purchase, unpublished draft or internal discussion is insufficient. New officeholders must sign future letters themselves. Each subject is eligible through day +14. The paper offers one distinct completed project belonging to the group within the last 90 days, preferring the same kind of work and then the latest record. The leader's name stays on the signed edition after succession.

The audience first includes witnesses of the source and then witnesses of the cited work. For each publication with a verified success during the prior 90 days, two returning recipients can receive the next column, up to eight in total. Recipients are deduplicated and the current signer is excluded. Reach counts deliveries, new readers exclude anyone reached within the current 90-day window and the readership figure counts unique recipients during that period. These are pilot balance choices.

The first publication opts the save into format 55 or a later applicable format. Previous campaigns need no records added. Loading checks the sequence of dated public receipts, official appointment where present, subject and citation against earlier events, byline, delivery IDs, counts and deterministic edition ID. The ID detects inconsistent data and supplies a stable link. It provides no cryptographic authentication.

## Verification

Run the focused tests and both native routes with the same production art library as the main project. The Godot script creates a fresh isolated profile for each run. Its preparation selects the actual card-stripes layout and chant tab through Godot controls. Booking, paying, rehearsal, the fixture, the newspaper, signing, archive traversal, saving and reloading use the native buttons.

```sh
dotnet test tests/Terrace.Persistence.Tests -m:1 --filter FullyQualifiedName~OfficialPress
dotnet build src/Terrace.Client -m:1
"$GODOT_BIN" --headless --path src/Terrace.Client --import
for lang in en ru; do
    size=1280x720
    set --
    if [ "$lang" = ru ]; then
        size=1600x900
        set -- --keyboard
    fi
    dest="$PWD/Local-TERRACE/native-$lang-$size-final"
    mkdir -p "$dest"
    TERRACE_CAPTURE_DIR="$dest" TERRACE_QA_DRAIN_MANAGED_SCENES=1 "$GODOT_BIN" \
      --path src/Terrace.Client --windowed --max-fps 75 --rendering-method gl_compatibility \
      --resolution "$size" --audio-driver Dummy --script "$PWD/tools/qa/phase8_official_route.gd" \
      --quit-after 3800 -- "--language=$lang" --qa-draw "$@"
done
```

The five focused tests include real succession, absence of repeated credit, 90-day eviction and ten malformed snapshots. In the pilot gathering case three readers received the first column. Two received the next announcement a week later. Active readership fell from three to two on day 90 and to zero on day 97 while public records remained available. A separate succession without established readership reached zero readers on its own and one with a verified chant attached.

At detached baseline `84d5186` plus this change, `dotnet test Terrace.sln --no-restore -m:1` passed 406 simulation and 562 persistence tests with zero failures or skips. The client build reported zero warnings or errors.

Godot 4.7.2 .NET passed the EN 1280×720 pointer and RU 1600×900 keyboard routes. Both used the same two-person display requiring four and a coordinated two-person chant. Both produced the same subject `09583a182666f2612c6209c563dd93e8`, proof `bce5d695a5d39ecfa8444602985c6a85` and signed reply `60148574f2f559592bb9f6abecdac5ed`. The first run exposed a stale history list after signing. The corrected route requires the exact new reply to open, follows the completed work, saves and reloads, rejects immediate republication and opens the original result and its isolated clipping. Local evidence in each capture directory is `01-offer.png`, `02-reply.png` and `03-reloaded.png`.
