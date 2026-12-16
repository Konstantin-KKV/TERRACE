extends "phase73_balance_route.gd"

# A copy of the real --linked year-5 checkpoint, switched to the last affected
# group by --peer-slot. The parent route isolates saves and checks the source.
func capacity(before: Dictionary) -> bool:
    var owner: String = before.SelectedOrganizationId
    var turns: Array = before.History.filter(func(h): return h.Type == "NpcAwayPeerTurn" and h.RestrictedTo == [owner])
    if not check(not turns.is_empty(), "Expected an actual private allocation"): return false
    var latest: Dictionary = turns.back()
    var ids: Array = latest.RelatedEntityIds
    var plans: Array = before.MatchdayPlans.filter(func(p): return p.OrganizationId == owner and p.get("Outcome") != null and p.Outcome.HistoryId == ids[1])
    if not check(plans.size() == 1 and plans[0].Outcome.AttendeeIds.size() == plans[0].Capacity
        and ids[2] in plans[0].Outcome.AttendeeIds and ids[3] in plans[0].Outcome.LeftBehindIds, "Private seats disagree with the actual journey"): return false
    var rider: String = before.Characters.filter(func(c): return c.Id == ids[2])[0].Name
    var waiting: String = before.Characters.filter(func(c): return c.Id == ids[3])[0].Name
    if not await click("nav-records", true) or not await click("cashbook-archive-index", true): return false
    var search := node("archive-search") as LineEdit
    var term := choose("After twice missing a seat", "После двух отказов")
    if not check(search != null, "Missing archive search"): return false
    search.grab_focus()
    search.text = term
    search.text_changed.emit(term)
    for frame in 4: await process_frame
    var detail := node("archive-selected-detail") as Label
    if not check(detail != null and term in detail.text and rider in detail.text and waiting in detail.text, "Wrong allocation or missing localization"): return false
    if not check(choose("Earlier trips without a seat", "Выезды без свободных мест") in detail.text
        and node("archive-open-document").get_meta("history_id","") == latest.Id.replace("-", ""), "Lost the two earlier dates or selected the wrong receipt"): return false
    if not await capture_folio("01-peer.png", node("archive-desk")): return false
    if not await click("archive-open-fixture", true): return false
    if not check(node("fixture-binding") != null, "Could not open the filed fixture"): return false
    if not await capture_folio("02-match.png", node("fixture-binding")): return false
    if not await click("campaign-save-command", true) or not await reload_career(): return false
    if not await click("campaign-save-command", true): return false
    var after := read_slot()
    if not check(after.Transactions == before.Transactions and after.MatchdayPlans == before.MatchdayPlans
        and after.History == before.History and after.CurrentDate == before.CurrentDate, "Opening the receipt changed settlement"): return false
    print("GODOT PHASE8 PEER PASS ", choose("EN","RU"), " ", latest.Date, " ", rider, " / ", waiting)
    return true
