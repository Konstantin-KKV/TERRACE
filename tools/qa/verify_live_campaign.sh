#!/usr/bin/env bash
# Verify the live pilot from the repo root.
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd -P)"
cd "$root"
godot="${GODOT_BIN:-godot}"
log_dir="$(mktemp -d "${TMPDIR:-/tmp}/terrace-live-qa.XXXXXX")"
printf 'Verification logs at %s\n' "$log_dir"

"$godot" --headless --path src/Terrace.Client --editor --import 2>&1 | tee "$log_dir/import.log"
dotnet build Terrace.sln
dotnet test Terrace.sln --no-build
python3 tools/qa/test_release_assets.py
python3 tools/qa/check_release_assets.py src/Terrace.Client docs/assets/RUNTIME_EXPORT_ALLOWLIST.json

run_godot() {
    local route="$1" marker="$2" log="$3"
    shift 3
    "$godot" --headless --path src/Terrace.Client \
        --script "$root/tools/qa/$route.gd" --quit-after 950 -- "$@" 2>&1 | tee "$log"
    grep -Fq "$marker" "$log"
    if grep -Eq '^(SCRIPT )?ERROR:|Missing interface key:' "$log"; then return 1; fi
}

run_godot campaign_display_route 'NATIVE DESIGN PASS' "$log_dir/cards.log"
run_godot campaign_display_route 'NATIVE DESIGN PASS' "$log_dir/flags.log" flags
run_godot campaign_display_route 'NATIVE DESIGN PASS' "$log_dir/cards-ru.log" russian
run_godot campaign_display_route 'NATIVE DESIGN PASS' "$log_dir/flags-ru.log" flags russian
run_godot season_continuation_route 'GODOT CONTINUATION PASS' "$log_dir/seasons.log"
run_godot season_continuation_route 'GODOT CONTINUATION PASS' "$log_dir/seasons-ru.log" --language=ru
run_godot npc_cohort_route 'GODOT NPC COHORT PASS' "$log_dir/npc-cohort.log"
run_godot npc_cohort_route 'GODOT NPC COHORT PASS' "$log_dir/npc-cohort-ru.log" --language=ru
run_godot club_departments_route 'GODOT CLUB DEPARTMENTS PASS' "$log_dir/departments-ru.log" --language=ru
run_godot club_departments_route 'GODOT CLUB DEPARTMENTS PASS' "$log_dir/departments-en.log" --language=en --large-ui --without-local-kit
run_godot world_atlas_route 'GODOT ATLAS PASS' "$log_dir/atlas-en.log"
run_godot world_atlas_route 'GODOT ATLAS PASS' "$log_dir/atlas-ru.log" --language=ru
run_godot relationship_iceberg_route 'GODOT ICEBERG PASS' "$log_dir/iceberg-en.log"
run_godot relationship_iceberg_route 'GODOT ICEBERG PASS' "$log_dir/iceberg-ru.log" --language=ru
run_godot community_archive_route 'GODOT COMMUNITY PASS' "$log_dir/community-en.log"
run_godot community_archive_route 'GODOT COMMUNITY PASS' "$log_dir/community-ru.log" --language=ru
run_godot workshop_museum_route 'GODOT WORKSHOP PASS' "$log_dir/workshop-en.log"
run_godot workshop_museum_route 'GODOT WORKSHOP PASS' "$log_dir/workshop-ru.log" --language=ru
run_godot start_menu_route 'GODOT START PASS' "$log_dir/start-en.log"
run_godot start_menu_route 'GODOT START PASS' "$log_dir/start-ru.log" --language=ru
run_godot save_slots_route 'GODOT SLOTS PASS' "$log_dir/slots-en.log"
run_godot save_slots_route 'GODOT SLOTS PASS' "$log_dir/slots-ru.log" --language=ru
run_godot two_division_route 'GODOT DIVISIONS PASS' "$log_dir/divisions-en.log"
run_godot two_division_route 'GODOT DIVISIONS PASS' "$log_dir/divisions-ru.log" --language=ru
run_godot operating_costs_route 'GODOT OPERATIONS PASS' "$log_dir/operations-en.log"
run_godot operating_costs_route 'GODOT OPERATIONS PASS' "$log_dir/operations-ru.log" --language=ru
run_godot international_exchange_route 'GODOT EXCHANGE PASS' "$log_dir/exchange-en.log"
run_godot international_exchange_route 'GODOT EXCHANGE PASS' "$log_dir/exchange-ru.log" --language=ru
run_godot international_exchange_route 'GODOT EXCHANGE CANCELLATION PASS' "$log_dir/exchange-cancel-en.log" --cancel-trip
run_godot international_exchange_route 'GODOT EXCHANGE CANCELLATION PASS' "$log_dir/exchange-cancel-ru.log" --cancel-trip --language=ru
run_godot matchday_pointer_route 'GODOT MATCHDAY POINTER PASS' "$log_dir/matchday-pointer-en.log"
run_godot matchday_pointer_route 'GODOT MATCHDAY POINTER PASS' "$log_dir/matchday-pointer-ru.log" --language=ru
run_godot matchday_pointer_route 'GODOT LOW BUDGET PASS' "$log_dir/brow-end-en.log" --low-budget
run_godot matchday_pointer_route 'GODOT LOW BUDGET PASS' "$log_dir/brow-end-ru.log" --low-budget --language=ru
run_godot matchday_pointer_route 'GODOT ASSEMBLY POINTER PASS' "$log_dir/assembly-en.log" --assembly
run_godot matchday_pointer_route 'GODOT ASSEMBLY POINTER PASS' "$log_dir/assembly-ru.log" --assembly --language=ru
run_godot veyland_campaign_route 'GODOT VEYLAND PASS' "$log_dir/veyland-en.log"
run_godot veyland_campaign_route 'GODOT VEYLAND PASS' "$log_dir/veyland-ru.log" --language=ru
run_godot veyland_campaign_route 'GODOT NORTHERN CIRCUIT PASS' "$log_dir/norhaven-en.log" --northern-circuit
run_godot veyland_campaign_route 'GODOT NORTHERN CIRCUIT PASS' "$log_dir/norhaven-ru.log" --northern-circuit --language=ru
run_godot veyland_campaign_route 'GODOT REGIONAL CIRCUIT PASS' "$log_dir/regional-en.log" --regional-circuit
run_godot veyland_campaign_route 'GODOT REGIONAL CIRCUIT PASS' "$log_dir/regional-ru.log" --regional-circuit --language=ru
run_godot matchday_pointer_route 'GODOT CAREER BIOGRAPHY PASS' "$log_dir/career-en.log" --career-check
run_godot matchday_pointer_route 'GODOT CAREER BIOGRAPHY PASS' "$log_dir/career-ru.log" --career-check --language=ru
run_godot matchday_pointer_route 'GODOT CAREER RETURN PASS' "$log_dir/career-return-en.log" --career-return-check
run_godot matchday_pointer_route 'GODOT CAREER RETURN PASS' "$log_dir/career-return-ru.log" --career-return-check --language=ru
run_godot matchday_pointer_route 'GODOT ARCHIVE PAGE PASS' "$log_dir/archive-pages-en.log" --archive-check
run_godot matchday_pointer_route 'GODOT ARCHIVE PAGE PASS' "$log_dir/archive-pages-ru.log" --archive-check --language=ru
run_godot component_laboratory 'GODOT COMPONENT LAB PASS' "$log_dir/component-lab.log"
run_godot workshop_transforms_route 'GODOT WORKSHOP TRANSFORM PASS' "$log_dir/workshop-transform.log"
run_godot hq_front_route 'GODOT HQ FRONT PASS' "$log_dir/hq-compare.log" --hq-compare
run_godot hq_front_route 'GODOT HQ FRONT PASS' "$log_dir/hq-front-ru.log" --language=ru
run_godot hq_front_route 'GODOT HQ FRONT PASS' "$log_dir/hq-front-en.log" --without-local-kit --large-ui
run_godot room_environment_route 'GODOT ROOM ENVIRONMENT PASS' "$log_dir/room-environment.log" --hq-shipped-art
run_godot campaign_folios_route 'GODOT GROUP FOLIOS PASS' "$log_dir/folios-en.log"
run_godot campaign_folios_route 'GODOT GROUP FOLIOS PASS' "$log_dir/folios-ru.log" --language=ru
run_godot scrapbook_chapters_route 'GODOT SCRAPBOOK CHAPTERS PASS RU' "$log_dir/album-ru.log" --language=ru
run_godot scrapbook_chapters_route 'GODOT SCRAPBOOK CHAPTERS PASS EN' "$log_dir/album-en.log" --language=en --large-ui --without-local-kit
run_godot matchday_pointer_route 'GODOT MATCH JOURNEY PASS' "$log_dir/journey-en.log" --match-journey --fare-sheet --language=en --large-ui --keyboard --without-local-kit
run_godot matchday_pointer_route 'GODOT MATCH JOURNEY PASS' "$log_dir/journey-ru.log" --match-journey --fare-sheet --language=ru
run_godot matchday_pointer_route 'GODOT DESK POINTER PASS' "$log_dir/desk-pointer-en.log" --desk-pointer --language=en --large-ui --without-local-kit
run_godot matchday_pointer_route 'GODOT DESK POINTER PASS' "$log_dir/desk-pointer-ru.log" --desk-pointer --language=ru
run_godot matchday_pointer_route 'GODOT WEEK AND PAPER PASS' "$log_dir/week-paper-en.log" --week-paper
run_godot matchday_pointer_route 'GODOT WEEK AND PAPER PASS' "$log_dir/week-paper-ru.log" --week-paper --language=ru
run_godot matchday_pointer_route 'GODOT AUDIO ACCESS PASS' "$log_dir/audio-en.log" --audio-accessibility-check
run_godot matchday_pointer_route 'GODOT AUDIO ACCESS PASS' "$log_dir/audio-ru.log" --audio-accessibility-check --language=ru
run_godot matchday_pointer_route 'GODOT SETTINGS PASS' "$log_dir/settings-en.log" --settings-check
run_godot matchday_pointer_route 'GODOT SETTINGS PASS' "$log_dir/settings-ru.log" --settings-check --language=ru
run_godot matchday_pointer_route 'GODOT FANZINE PASS' "$log_dir/fanzine-en.log" --fanzine-check
run_godot matchday_pointer_route 'GODOT FANZINE PASS' "$log_dir/fanzine-ru.log" --fanzine-check --language=ru
run_godot matchday_pointer_route 'GODOT HEADQUARTERS FIT-OUT PASS' "$log_dir/headquarters-fit-out-en.log" --headquarters-fit-out-check
run_godot matchday_pointer_route 'GODOT HEADQUARTERS FIT-OUT PASS' "$log_dir/headquarters-fit-out-ru.log" --headquarters-fit-out-check --language=ru
run_godot matchday_pointer_route 'GODOT HEADQUARTERS PASS' "$log_dir/headquarters-en.log" --headquarters-check
run_godot matchday_pointer_route 'GODOT HEADQUARTERS PASS' "$log_dir/headquarters-ru.log" --headquarters-check --language=ru

run_godot season_desk_route 'SEASON DESK PASS' "$log_dir/club-season.log" --language=en --without-local-kit
run_godot dated_receipt_route 'GODOT DATED RECEIPTS PASS' "$log_dir/fare-and-refund.log" --language=ru --without-local-kit
TERRACE_QA_CHOICE_SLOT="$log_dir/priorities.json" run_godot hq_priorities_route 'HQ BASELINE PASS' "$log_dir/priority-start.log" --prepare
for priority in home travel rent; do
    TERRACE_QA_CHOICE_SLOT="$log_dir/priorities.json" run_godot hq_priorities_route 'GODOT HQ PRIORITY PASS' "$log_dir/priority-$priority.log" "--$priority" --language=ru --without-local-kit
done
run_godot audio_window_close 'AUDIO WINDOW CLOSE: active room playback' "$log_dir/close-with-voices.log" --without-local-kit
if grep -E 'ObjectDB instances were leaked|Leaked instance: AudioStream' "$log_dir/close-with-voices.log"; then exit 1; fi
run_godot campaign_months_walk 'MONTH WALK PASS' "$log_dir/first-month.log" --without-local-kit
run_godot campaign_months_walk 'HISTORY WALK PASS' "$log_dir/old-season.log" --language=ru --history-walk --without-local-kit
run_godot supporters_week_route 'SUPPORTERS WEEK PASS' "$log_dir/supporters-week.log" --without-local-kit
run_godot document_reading_route 'GODOT DOCUMENT READING PASS' "$log_dir/document-reading.log" --language=ru --without-local-kit

run_godot document_reading_route 'GODOT DOCUMENT READING PASS RU' "$log_dir/inner-ru.log" --inner --language=ru --without-local-kit
run_godot document_reading_route 'GODOT DOCUMENT READING PASS EN' "$log_dir/inner-en.log" --inner --language=en --without-local-kit --large-ui

run_godot document_reading_route 'GODOT DOCUMENT READING PASS RU' "$log_dir/pages-ru.log" --pages --language=ru --without-local-kit
run_godot document_reading_route 'GODOT DOCUMENT READING PASS EN' "$log_dir/pages-en.log" --pages --language=en --large-ui --without-local-kit

run_godot resolution_minutes_route 'GODOT RESOLUTION MINUTES PASS' "$log_dir/resolution-minutes.log" --language=ru --without-local-kit
run_godot assembly_table_route 'GODOT ASSEMBLY TABLE PASS' "$log_dir/assembly-table.log" --without-local-kit --nonvoter
run_godot terrace_display_chain_route 'TERRACE DISPLAY CHAIN PASS' "$log_dir/stand-to-result.log" --without-local-kit
run_godot terrace_display_chain_route 'GODOT WAVE EIGHT DISPLAY PASS' "$log_dir/home-first-revision.log" --wave-eight --language=ru --without-local-kit
run_godot terrace_display_chain_route 'GODOT WAVE EIGHT DISPLAY PASS' "$log_dir/home-shortfall.log" --wave-eight --shortfall --language=en --without-local-kit
run_godot home_order_tradeoff_route 'GODOT HOME ORDER TRADEOFF PASS' "$log_dir/home-three-orders.log" --language=en --without-local-kit
run_godot phase7_openings_route 'GODOT OPENING PASS' "$log_dir/trainee-opening-en.log" --language=en --keyboard
run_godot phase7_openings_route 'GODOT OPENING PASS' "$log_dir/carer-opening-ru.log" --language=ru --carer
run_godot phase7_decision_route 'GODOT PHASE7 DECISIONS PASS' "$log_dir/decisions-en.log" --language=en --keyboard --shift
run_godot phase7_decision_route 'GODOT PHASE7 DECISIONS PASS' "$log_dir/decisions-ru.log" --language=ru
run_godot phase7_decision_route 'GODOT PHASE7 DECISIONS PASS' "$log_dir/decisions-reference.log" --language=ru --manual
run_godot phase7_decision_route 'GODOT PHASE7 DECISIONS PASS' "$log_dir/decisions-group.log" --language=ru --group
run_godot career_duties_route 'GODOT EDITION WALK PASS' "$log_dir/edition-walk.log" --edition-walk

for language in en ru; do
    run_godot cashbook_museum_route 'GODOT CASHBOOK MUSEUM PASS' "$log_dir/intake-$language.log" "--language=$language"
    run_godot cashbook_museum_route 'GODOT CASHBOOK MUSEUM PASS' "$log_dir/intake-low-$language.log" "--language=$language" --low-cash
    run_godot cashbook_museum_route 'GODOT CASHBOOK MUSEUM PASS' "$log_dir/intake-event-$language.log" "--language=$language" --pending-event
    run_godot home_materials_route 'GODOT HOME MATERIALS PASS' "$log_dir/materials-$language.log" "--language=$language"
    run_godot phase7_away_day_route 'GODOT PERSONAL AWAY PASS' "$log_dir/away-shift-$language.log" "--language=$language" --shift
    run_godot phase7_away_day_route 'GODOT PERSONAL AWAY PASS' "$log_dir/away-home-$language.log" "--language=$language" --family
    run_godot phase7_away_day_route 'GODOT PERSONAL AWAY PASS' "$log_dir/away-join-$language.log" "--language=$language" --keyboard
    run_godot phase7_pacing_route 'GODOT PHASE7 PACING PASS' "$log_dir/phase7-fares-$language.log" "--language=$language"
    run_godot personal_work_route 'GODOT PERSONAL PAY PASS' "$log_dir/shifts-$language.log" "--language=$language"
    run_godot personal_work_route 'GODOT HOUSEHOLD PASS' "$log_dir/budget-$language.log" "--language=$language" --household
    run_godot matchday_pointer_route 'GODOT AUDIO ACCESS PASS' "$log_dir/chorus-$language.log" "--language=$language" --audio-accessibility-check --pair-practice
    run_godot career_duties_route 'GODOT CAREER DUTIES PASS' "$log_dir/duties-$language.log" "--language=$language"
    run_godot veyland_campaign_route 'SERRANDIA_PYRAMID_ROUTE_PASS' "$log_dir/serrandia-$language.log" "--language=$language" --serrandia-pyramid
done

harness=tools/Terrace.SimulationHarness/bin/Debug/net8.0/Terrace.SimulationHarness.dll
dotnet "$harness" --tradition-project-slot "$log_dir/tradition.json"
TERRACE_QA_TRADITION_SLOT="$log_dir/tradition.json" run_godot tradition_project_route 'GODOT TRADITION PROJECT PASS' "$log_dir/tradition-ru.log" --cup --language=ru
TERRACE_QA_TRADITION_SLOT="$log_dir/tradition.json" run_godot tradition_project_route 'GODOT TRADITION PROJECT PASS' "$log_dir/tradition-en.log" --language=en
dotnet "$harness" --trainee-slot "$log_dir/learner.json"
for language in en ru; do
    TERRACE_QA_CAREER_SLOT="$log_dir/learner.json" run_godot trainee_route 'GODOT DEBRIEF PASS' "$log_dir/learner-$language.log" "--language=$language" --debrief
done
dotnet "$harness" --career-comparison 3 2026 --save-council-career "$log_dir/council-history.json" > "$log_dir/career-comparison.txt"
grep -Fq 'CAREER COMPARISON PASS' "$log_dir/career-comparison.txt"
TERRACE_QA_CAREER_SLOT="$log_dir/council-history.json" run_godot career_duties_route 'GODOT ANNUAL MINUTES PASS' "$log_dir/annual-minutes.log" --annual-minutes --without-local-kit
dotnet "$harness" --regional-benchmark 2 1403 > "$log_dir/regional-benchmark.txt"
grep -Fq 'Full save after independent checkpoint replay · identical' "$log_dir/regional-benchmark.txt"

run_godot campaign_months_walk 'GODOT 90 DAYS PASS' "$log_dir/quarter.log" --quarter --language=ru --without-local-kit
run_godot document_reading_route 'GODOT PRESS AND PAPER PASS' "$log_dir/printing-ru.log" --press-and-paper --language=ru
run_godot document_reading_route 'GODOT PRESS AND PAPER PASS' "$log_dir/printing-en.log" --press-and-paper --language=en --without-local-kit
run_godot cashbook_decisions_route 'GODOT CASHBOOK DECISIONS PASS' "$log_dir/decisions-ru.log" --language=ru
run_godot cashbook_decisions_route 'GODOT CASHBOOK DECISIONS PASS' "$log_dir/decisions-en.log" --language=en --large-ui --without-local-kit

dotnet "$harness" --strategy-season > "$log_dir/strategies-domestic.txt"
dotnet "$harness" --strategy-season --veyland > "$log_dir/strategies-veyland.txt"
dotnet "$harness" --strategy-season --northern-circuit > "$log_dir/strategies-northern-circuit.txt"
dotnet "$harness" --strategy-years 3 --northern-circuit > "$log_dir/strategies-three-seasons.txt"
for seed in 2026 99; do
    dotnet "$harness" --years 50 --seed "$seed" --recurring --metrics > "$log_dir/recurring-$seed.txt" 2> "$log_dir/recurring-$seed.metrics"
    dotnet "$harness" --years 50 --seed "$seed" --recurring > "$log_dir/recurring-$seed.repeat"
    cmp "$log_dir/recurring-$seed.txt" "$log_dir/recurring-$seed.repeat"
    grep -q '^Final .*fixtures=600; seasonsCompleted=50;' "$log_dir/recurring-$seed.txt"
    grep -q '^NPC matchday commitments: paid=[1-9]' "$log_dir/recurring-$seed.txt"
    grep -q '^Supporter intake: arrivals=196;' "$log_dir/recurring-$seed.txt"
    grep -q '^NPC recruitment: admitted=[1-9]' "$log_dir/recurring-$seed.txt"
    grep -q '^NPC supporter progression: duties=[1-9][0-9]*; roles=[1-9]' "$log_dir/recurring-$seed.txt"
    grep -q '^NPC succession: steppedBack=[1-9]' "$log_dir/recurring-$seed.txt"
    grep -q '^NPC community: events=[1-9][0-9]*; completed=[1-9][0-9]*; artifacts=[1-9]' "$log_dir/recurring-$seed.txt"
    grep -q 'saveBytes=[1-9]' "$log_dir/recurring-$seed.metrics"
    dotnet "$harness" --years 5 --seed "$seed" --two-divisions --metrics > "$log_dir/divisions-$seed.txt" 2> "$log_dir/divisions-$seed.metrics"
    dotnet "$harness" --years 5 --seed "$seed" --two-divisions > "$log_dir/divisions-$seed.repeat"
    cmp "$log_dir/divisions-$seed.txt" "$log_dir/divisions-$seed.repeat"
    grep -q '^Final .*fixtures=120; seasonsCompleted=10;' "$log_dir/divisions-$seed.txt"
    grep -q '^Divisions: final competitions=2; boundaries=5$' "$log_dir/divisions-$seed.txt"
    dotnet "$harness" --years 5 --seed "$seed" --veyland --metrics > "$log_dir/veyland-$seed.txt" 2> "$log_dir/veyland-$seed.metrics"
    grep -q '^Final .*fixtures=180; seasonsCompleted=15;' "$log_dir/veyland-$seed.txt"
    grep -q '^Veyland: completed seasons=5; scheduled seasons=6$' "$log_dir/veyland-$seed.txt"
done
printf 'Live pilot checks passed.\n'
