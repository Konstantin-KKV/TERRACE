# Phase 8 · Credited performances in the yearbook

## Scope and controls

P8-400, 401 and 461–470 extend the [existing annual review](../production/PHASE_8_YEARBOOK.md). In a personal career choose **Yearbook / Ежегодник**. The private **My contributions / Мой вклад** list links to the original approved drawing or the exact journal receipt. In organization mode use **Cash & archive → Yearbook**. Select a city, country, international edition or the private group register. Pick a year, candidate and source. The prior calendar year closes on January 1. Identical results share a distinction, and an empty category has no winner.

| Recognition | Evidence and criterion | Scope |
| --- | --- | --- |
| Designed display | Complete choreography with recorded performance quality. Each entrant's best shown design in the year counts. A small production requires one or two holders. A larger production requires at least three. These are the hands required at booking. A 100-member group and a two-person group producing the same cut compete on the same terms. | Public group. Both partners require actual participants. The award follows the highest-quality work only. |
| Songs brought back | A coordinated performance with a public revival receipt tied to the same group, motif, fixture and original tradition. The founding date appears with the return. | Public group. The additional category counts distinct performance days and leaves public project totals unchanged. |
| Exchanges attended | The organizing group carried through a settled exchange with a named partner and a real delegation. A paid empty visit does not qualify. | Public group. Distinct days, with an international award requiring eligible projects in at least two countries per category. |
| Paid creative work | The artist and the contributor who supplied the stripe share credit for the first approved drawing when physically performed. The reviewer has a separate role. Editing the drawing does not transfer a commission to subsequent revisions. | Named credits in the private group register and the independent artist's annual record. The original drawing and its reviews reopen from that entry. |
| Local cup and service | Placing game with resolved semifinal, or a completed organizing or coaching shift. Semifinal-only players get a separate mention if the placing lineup changes. | The career owner's page links to the actual placing game or shift. No organization acquires a result by affiliation. |
| Preservation | A dated individual ticket donation matched to a corresponding museum accession. | The donor's own journal. No identity disclosure to the museum, public standings or other groups. |

This extends the immutable evidence projection. It adds no save fields, charges, random draws, governance power or permanently accumulating points. The personal review lists factual contributions, including a cup placing that did not win. Only an actual winning design receives that label. Recognition is scoped to fictional or simulated recipients. Existing visual stock illustrates a display at its ground. A dated performance and its archived design are the evidence.

## Reproduction

Build the solution after restore, then run the managed suite. The two native routes start new isolated campaigns and take screenshots in fresh directories. Supply the Godot .NET executable as `GODOT_BIN`.

```sh
dotnet build Terrace.sln --no-restore
dotnet test Terrace.sln --no-build
dotnet test tests/Terrace.Persistence.Tests --no-build --filter 'FullyQualifiedName~Annual_|FullyQualifiedName~Yearbook_'
export TERRACE_QA_DRAIN_MANAGED_SCENES=1
for route in yearbook_art yearbook_cup
do
  for lang in ru en
  do
    size=1280x720
    if test "$lang" = en
    then size=1920x1080
    fi
    export TERRACE_CAPTURE_DIR="$PWD/Local-TERRACE/awards/$route-$lang"
    mkdir -p "$TERRACE_CAPTURE_DIR"
    "$GODOT_BIN" --path src/Terrace.Client --windowed --max-fps 75 --resolution "$size" \
      --rendering-method gl_compatibility --audio-driver Dummy --quit-after 6200 \
      --script "$PWD/tools/qa/phase8_${route}_route.gd" -- "--language=$lang" --qa-draw "--window-size=$size"
  done
done
```

Check for `GODOT ART AWARDS PASS` and `GODOT CUP CREDIT PASS` in the respective logs. The design commission route produces an earlier marker before crossing New Year, which on its own does not verify annual credit.

## Remaining scope

A city edition is not evidence for every subnational geography. Wider jurisdictions, host budgets, an optional live ceremony and historical changes of territorial registration require separate evidence. Award recognition for shared museum catalogues beyond personal donations and for additional independent client types remains open. This block does not certify every P8-461–470 requirement.

## Test evidence

The clean build from this implementation tree reported zero warnings or errors. The test run passed 411 simulation and 669 persistence checks, including 15 focused yearbook tests. The controlled two-organization case books the same card pattern, sector, date and minimum number of holders. The smaller organization pays for foil while the larger uses paper. Both receive nominations and the smaller organization's higher settled quality wins. Other controls cover an empty paid exchange, a completed exchange, a 2029 revival sourced in 2026, conflicting access to a museum receipt, a completed court rota and a real change of teammates between rounds.

The first cup assertion expected the semifinal pair to finish together. The underlying simulation replaces unavailable players. Both team lists now come from the respective settled outcomes. The first design observer compared two GUID formats and subsequently reloaded before explicitly saving January. The current observer normalizes the GUIDs and saves the January state before reloading. A separate repeat stopped at the workshop's keyboard revision selector before opening the book. This intermittent popup issue remains a risk for unattended input runs. The artwork entry, candidate selector and annual comparison use native Godot controls, including OptionButton and ItemList selection signals. Each route uses dummy sound.

The bilingual native checks ran on Godot .NET 4.7.2, Intel macOS OpenGL compatibility rendering, using local review artwork. The 2026 placing game received fourth place, with one semifinal-only contributor. Opening the private link brought up that exact game. A commission outside the membership register earned a joint design credit after the July display and the original archived job opened. After the year closed, the completed two-holder design scored 44/100 on its 2026 record. January had no inherited project. These are isolated pilot cases.

### Annual artwork proof

The commissioning group or its credited independent artist can see the performed pattern beside the score. The source is the completed choreography, with lettering taken from the specific revision purchased. A later workbench edit cannot update the archived pattern. The personal artist opens the original commission through the annual contribution link. Other groups can read the public outcome without acquiring the workshop proof.

The native art observer now waits for the workshop keyboard popup before navigating its items. The additional year-end assertion compares the actual completed display's event ID and saved pattern with the native grid after reload, and checks all 48 positions of the pilot lower stand. The new build passed the complete 411 + 669 test suite.

Both updated art routes passed in RU 1280×720 and EN 1920×1080 with the matching brief and measured quality 44. These runs verified the keyboard selection through the additional wait in this observer. Other workshop observers were unchanged.
