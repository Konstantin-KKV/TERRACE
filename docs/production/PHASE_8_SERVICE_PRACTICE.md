# Phase 8 · Learning from a teammate's record

## Scope and evidence

P8-449 gains a route to recognition through sustained work in one group. P8-448 and P8-459 gain a contributor timeline in the internal honours book, links back to settled projects and a consequence in personal careers. This covers team contributors. City and club chronologies, reputation outside the group and broader archive indexing remain separate work.

- For each specialty, the internal book requires three distinct days spanning at least 365 days. The source must be an unrestricted, dated simulation result for the correct group and project. Only coordinated voices, crews of completed displays and participants in completed gatherings or placed tournaments count. Current membership cannot rewrite a former participant's credit. The selected edition cuts off later records.
- Career practice needs two shared project days, an earlier meeting at least seven days ago, mutual positive known trust, two active adult voting members in the same locality, an actual instructor skill and a learner missing it. Current guest invitations take priority. Neither private involvement nor the list of participants appears in public award scopes.
- The player chooses whether to invest two hours. Rechecking the offer prevents a stale choice from spending time. A teacher can give one such lesson to this character. Both participants remember it. Trust and affinity change in both directions. The player's new skill persists and removes further offers for that skill.
- Existing commitments, private history, memories and skills hold the outcome. Loading rechecks the teacher, prior meeting, project span, shared work, two memories and acquired skill. The native scenario used the existing format 16. No format increase or inferred pre-campaign fame.

## Reproduced on the isolated 1ab4041 worktree plus this change

The live pilot with seed 99 confirmed and performed three two-voice chants on 10 and 24 July 2026 and 10 July 2027. Mikhail Orlov met Aida Karimova on 10 July 2027. On 17 July, he could learn cultural work from her. Both native runs accepted, saved and reloaded. Each retained one private lesson, one two-hour commitment, the skill and the original transactions. No second lesson was offered. The members' timeline reopened the first performance, history ID `944ef1db-6186-74a8-b3ba-58a3858b13c4`. Public scope showed no such personal timeline. The Russian source view now localizes the recorded motif and performance while preserving the original wording.

The serial .NET suite passed 406 simulation and 537 persistence tests. Four focused cases cover replay and forged evidence, hidden work and stale choices, retirement and historical cutoff, withdrawn trust and a day with only one free hour. Native evidence uses Godot 4.7.2 .NET, Russian 1280×720 and English 1440×900, compatibility rendering, dummy audio. The live scenario covers culture. Charity and tournament teaching have no separate native run here.

Use a fresh output directory and a Godot .NET executable.

```sh
dotnet test Terrace.sln --no-restore -m:1
dotnet build src/Terrace.Client --no-restore -m:1
dotnet run --project tools/Terrace.SimulationHarness -- --practice-slot "$OUT/start.json"
for lang in ru en
do
  size=1280x720
  if [ "$lang" = en ]; then size=1440x900; fi
  mkdir -p "$OUT/$lang"
  TERRACE_CAPTURE_DIR="$OUT/$lang" TERRACE_QA_CAREER_SLOT="$OUT/start.json" \
    TERRACE_QA_DRAIN_MANAGED_SCENES=1 "$GODOT_BIN" --path src/Terrace.Client --windowed \
    --max-fps 75 --rendering-method gl_compatibility --resolution "$size" --audio-driver Dummy \
    --script "$PWD/tools/qa/phase8_practice_route.gd" --quit-after 2600 -- --language="$lang" --qa-draw
done
```
