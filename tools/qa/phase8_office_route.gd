extends "phase73_balance_route.gd"

# Use --capacity and the untouched seed 99, year 25 "travel" slot. The inherited
# route copies it to private storage, verifies the source hash and opens it.
func capacity(before: Dictionary) -> bool:
    var owner: String = before.SelectedOrganizationId
    var switch_lead := OS.get_cmdline_user_args().has("--switch")
    var pending: Dictionary = before.MatchdayPlans.filter(func(p): return p.OrganizationId == owner and p.get("Outcome") == null and p.get("Cancellation") == null).back()
    var old_lead: String = before.History.filter(func(h): return h.Type == "RotaDelivered" and h.RelatedEntityIds[0] == owner).back().RelatedEntityIds[1]
    if not await click("nav-group", true): return false
    var register := node("group-register") as FoldableContainer
    if not check(register != null, "Missing register"): return false
    register.folded = false
    for frame in 4: await process_frame
    if not await click("group-register-page-1", true): return false
    for frame in 3: await process_frame
    var preview := node("office-forecast") as Label
    var calls := node("office-callbacks") as Label
    if not check(preview != null and calls != null and calls.is_visible_in_tree()
            and int(calls.get_meta("waiting")) == 6 and int(calls.get_meta("reserved")) == 4
            and choose("Coordinator workload", "Нагрузка координатора") in calls.text and int(preview.get_meta("confirmed")) == 16,
            "The named coordinator's previous paid list should occupy all four calls"): return false
    var expected := int(preview.get_meta("confirmed"))
    var held := mini(int(pending.Capacity), int(preview.get_meta("eligible")))
    if not await capture_folio("01-calls.png",node("office-composition")): return false
    if switch_lead:
        if not await click("office-appoint", true): return false
        for frame in 3: await process_frame
        preview = node("office-forecast")
        if not check(preview != null and node("office-callbacks") == null and int(preview.get_meta("confirmed")) == 24,
                "Alternative coordinator has no free desk"): return false
        expected = int(preview.get_meta("confirmed"))
        if not await capture_folio("02-handover.png",node("office-composition")): return false
    if not await click("campaign-save-command", true) or not await reload_career(): return false
    var orders := read_slot()
    if not check(orders.Transactions == before.Transactions and orders.MatchdayPlans == before.MatchdayPlans,
            "Roster choice changed purchased terms"): return false
    if not await click("nav-matchday", true): return false
    for frame in 4: await process_frame
    var party := node("travel-party") as Label
    if not check(party != null and str(expected) in party.text, "Passenger forecast did not survive load"): return false
    if not await capture_folio("03-manifest.png",party): return false
    if not await click("campaign-advance-week",true) or not await click("campaign-save-command",true): return false
    if not await reload_career() or not await click("campaign-save-command",true): return false
    var after := read_slot()
    var visit: Dictionary = after.MatchdayPlans.filter(func(p): return p.Id == pending.Id)[0].Outcome
    var evidence: Array = after.History.filter(func(h): return visit.HistoryId in h.RelatedEntityIds)
    var missing: Array = evidence.filter(func(h): return h.Type == "RotaUncovered")
    var filed: Array = evidence.filter(func(h): return h.Type in ["RotaDelivered", "RotaFollowUp"])
    if not check(visit.AttendeeIds.size() == expected and missing.size() == 1
            and missing[0].RelatedEntityIds.size() - 2 == held - expected and filed.size() == 1
            and filed[0].Type == ("RotaDelivered" if switch_lead else "RotaFollowUp")
            and (filed[0].RelatedEntityIds[1] != old_lead) == switch_lead
            and after.Transactions == before.Transactions, "Invalid follow-up, settlement or duplicate payment"): return false
    if not switch_lead:
        if not await click("nav-records", true) or not await click("cashbook-archive-index", true): return false
        var search := node("archive-search") as LineEdit
        var term := choose("following up on unconfirmed", "Связывается с теми")
        search.text = term
        search.text_changed.emit(term)
        for frame in 5: await process_frame
        var detail := node("archive-selected-detail") as Label
        if not check(detail != null and term in detail.text, "Missing callback evidence in archive"): return false
        if not await capture_folio("04-evidence.png",node("archive-desk")): return false
    print("OFFICE CALLS ", filed[0].Type, " ",expected," of ",held)
    return true
