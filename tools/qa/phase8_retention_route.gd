extends "phase73_balance_route.gd"

# Seed 99 council expansion, year 25. The inherited --capacity entry point
# copies the source into its own user directory and checks its checksum.
func capacity(before: Dictionary) -> bool:
    var owner: String = before.SelectedOrganizationId
    var ledger: Array = before.History.filter(func(h): return h.RelatedEntityIds.size() > 0 and h.RelatedEntityIds[0] == owner)
    var latest := {}
    for minute in ledger:
        if minute.Type in ["RotaGrievance", "RotaRepaired", "RotaLeave", "RotaReturn", "RotaResigned", "RotaVolunteer", "RotaElder", "RotaRetired"]:
            latest[minute.RelatedEntityIds[1]] = minute
    if not await click("nav-group", true): return false
    var register := node("group-register") as FoldableContainer
    if not check(register != null, "Missing register"): return false
    register.folded = false
    for frame in 4: await process_frame
    if not await click("group-register-page-1", true): return false
    for frame in 3: await process_frame
    var toggle := node("office-request-filter") as Button
    var roster := node("group-register-members") as ItemList
    if not check(toggle != null and int(toggle.get_meta("requests")) == 6 and int(toggle.get_meta("paused")) == 3,
         "Six open requests and three supporters on leave expected"): return false
    var original_count := roster.item_count
    if not await click("office-request-filter", true): return false
    if not check(roster.item_count == 9, "Membership filter reports the wrong number of people"): return false
    if not await click("office-request-filter", true): return false
    if not check(roster.item_count == original_count, "Clear filter lost roster members"): return false
    if not await click("office-request-filter", true): return false
    var paused := OS.get_cmdline_user_args().has("--leave")
    var who := "Alina Lapina" if paused else "Alina Belyaeva"
    var search := node("group-register-search") as LineEdit
    search.text = who
    search.text_changed.emit(who)
    for frame in 4: await process_frame
    var proof := node("office-request-proof") as Button
    var help := node("office-request-help") as Label
    if not check(proof != null and help != null and roster.item_count == 1, "Missing request detail"): return false
    var member := str(proof.get_meta("member"))
    var minute: Dictionary = latest[member]
    var expected_kind := "RotaLeave" if paused else "RotaGrievance"
    var copy := choose("return", "возвращения") if paused else choose("season", "дежурных")
    if not check(minute.Type == expected_kind and copy in help.text and int(proof.get_meta("visits")) == 1
        and int(proof.get_meta("missed")) == 2 and int(proof.get_meta("seasons")) >= 3, "Wrong person or repeated shortage"): return false
    var season: Dictionary = before.Seasons.filter(func(s): return s.Id == minute.RelatedEntityIds[2])[0]
    var paid: Array = before.MatchdayPlans.filter(func(p): return p.OrganizationId == owner and p.FixtureId in season.FixtureIds and p.Venue == 1 and p.Cost > 0)
    var visits: Array = paid.map(func(p): return p.Outcome.HistoryId)
    var notes: Array = ledger.filter(func(h): return h.Type == "RotaUncovered" and h.RelatedEntityIds[1] in visits and member in h.RelatedEntityIds)
    if not check(notes.size() == 2 and paid.filter(func(p): return member in p.Outcome.AttendeeIds).size() == 1, "Receipts disagree with profile"): return false
    if not await capture_folio("01-requests.png", toggle): return false
    if not await click("office-request-proof", true): return false
    for frame in 8: await process_frame
    var opened := node("archive-open-document") as Control
    if not check(opened != null and opened.is_visible_in_tree() and str(opened.get_meta("history_id")) == str(notes.back().Id).replace("-", ""),
            "Archive did not open the actual missed journey"): return false
    if not await capture_folio("02-evidence.png",node("archive-desk")): return false
    if not await click("campaign-save-command", true) or not await reload_career(): return false
    var saved := read_slot()
    if not check(saved.History == before.History and saved.Transactions == before.Transactions and saved.Organizations == before.Organizations,
            "Looking up a file changed a role, payment or previous trip"): return false
    print("RETENTION ",expected_kind," ",who," confirmed 1 missed 2")
    return true
