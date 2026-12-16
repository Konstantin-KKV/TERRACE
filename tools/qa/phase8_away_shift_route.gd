extends "phase73_balance_route.gd"

# A controlled Wednesday departure, seven days' notice and a single full-time supporter.
func contribution(before: Dictionary) -> bool:
    if OS.get_cmdline_user_args().has("--league"):
        return await league_departure(before)
    var owner: String = before.SelectedOrganizationId
    var person: String = before.PersonalCareer.CharacterId.Value
    var change := OS.get_cmdline_user_args().has("--new-job")
    var posts := current_scene.find_children("post-*", "Button", true, false)
    if not check(posts.size() >= 1,"Missing personal fixture"): return false
    if not await click_button(posts[0]): return false
    var original := find_button("away-day-WithGroup-",true,true)
    var alternative := find_button("away-shift-",true,true)
    if not check(original != null and original.disabled and "6" in original.text and alternative != null
        and not alternative.disabled and "2" in alternative.text and text_visible(choose("same pay","ту же зарплату")),
        "Expected a blocked trip plus an explicit two-hour exchange"): return false
    if not await capture_folio("01-terms.png",node("away-day-choices")): return false
    if not await click_button(alternative): return false
    if not await click("campaign-save-command",true) or not await reload_career(): return false
    posts = current_scene.find_children("post-*", "Button", true, false)
    if not await click_button(posts[0]): return false
    var receipt := node("away-shift-receipt") as Label
    if not check(receipt != null and "21" in receipt.text and "2" in receipt.text,
        "Missing dated agreement"): return false
    if not await capture_folio("02-signed.png",receipt): return false
    if not await click("campaign-save-command",true): return false
    var signed_state := read_slot()
    var agreements: Array = signed_state.History.filter(func(h):return h.Type == "PersonalAwayShiftMoved")
    if not check(signed_state.FormatVersion >= 70 and signed_state.Transactions == before.Transactions and
        agreements.size() == 1 and agreements[0].RestrictedTo == [] and signed_state.PersonalCareer.AwayDays.size() == 1 and
        signed_state.PersonalCareer.AwayDays[0].Shift.WorkOn == "2026-07-21" and signed_state.PersonalCareer.AwayDays[0].Shift.Hours == 2,
        "Agreement changed the ledger, lost privacy or altered work hours"): return false
    if change:
        if not await click("read-day",true) or not await click("work-PartTime",true): return false
        if not await click("campaign-advance-day",true) or not await click("work-FullTime",true): return false
        posts = current_scene.find_children("post-*", "Button", true, false)
        if not await click_button(posts[0]): return false
        receipt = node("away-shift-receipt") as Label
        if not check(receipt != null and choose("no longer applies","больше не действует") in receipt.text,
            "An old agreement was restored after changing contracts"): return false
        if not await capture_folio("03-replaced.png",receipt): return false
    else:
        for i in 6:
            if not await click("campaign-advance-day",true): return false
        if not await click("read-day",true): return false
        var part := find_button("work-PartTime",true)
        if not check(part != null and part.disabled and text_visible(choose("Work moved from","Работа за")),
            "Missing longer workday or contract lock"): return false
        if not await capture_folio("03-worked.png",node("career-work-register")): return false
    if not await click("campaign-advance-week" if change else "campaign-advance-day",true): return false
    if not await click("campaign-save-command",true) or not await reload_career(): return false
    if not await click("campaign-save-command",true): return false
    var after := read_slot()
    var plans: Array = after.MatchdayPlans.filter(func(p):return p.OrganizationId == owner)
    var debits: Array = after.Transactions.filter(func(t):return t.Source == owner and t.Category == "Away travel")
    var stamps: Array = after.PassportStamps.filter(func(s):return s.CharacterId == person)
    if not check(after.PersonalCareer.AwayDays[0].Result == (3 if change else 0)
        and plans.size() == int(not change) and debits.size() == plans.size() and stamps.size() == plans.size()
        and (change or (person in plans[0].Outcome.AttendeeIds and plans[0].TransactionId == debits[0].Id
        and plans[0].Cost == -debits[0].Amount)), "Inconsistent attended list, stamp or payment"): return false
    print("GODOT AWAY SHIFT PASS ",choose("EN","RU"), " changed=",change, " day=",after.CurrentDate," debits=",debits.size()," stamps=",stamps.size())
    return true

# Both branches start from the same simulated 6 January. A cash-poor
# organization can decline a pledge, while a paid ticket remains independent.
func league_departure(before: Dictionary) -> bool:
    var owner: String = before.SelectedOrganizationId
    var person: String = before.PersonalCareer.CharacterId.Value
    var target := "8d000000-0001-0002-07ea-000000000089"
    var personal := OS.get_cmdline_user_args().has("--personal")
    if not await click("post-" + target,true): return false
    if not check(text_visible(choose("current travel budget","не хватает средств группы")) and
        find_button("away-shift-",true,true) != null and find_button("shift-ticket-AwayRail",true) != null,
        "Expected an unfunded group trip and personal payment option"): return false
    if not await capture_folio("01-terms.png",node("away-day-choices")): return false
    if personal:
        if not await click("shift-ticket-AwayRail",true): return false
    elif not await click("away-shift-",true,true): return false
    if not await click("campaign-save-command",true) or not await reload_career(): return false
    if not await click("post-" + target,true): return false
    var receipt := node("away-shift-receipt") as Label
    if not check(receipt != null and "3" in receipt.text, "Three-hour transfer missing"): return false
    if not await capture_folio("02-confirmed.png",receipt): return false
    if not await click("campaign-save-command",true): return false
    var pending := read_slot()
    if not check(pending.PersonalCareer.Trips.size() == int(personal) and
        pending.Transactions.size() == before.Transactions.size()+int(personal) and
        (personal or text_visible(choose("No booking yet","Брони пока нет"))), "Pledge and purchase confused"): return false
    for i in 7:
        if not await click("campaign-advance-day",true): return false
    if not await click("campaign-save-command",true) or not await reload_career(): return false
    if not await click("campaign-save-command",true): return false
    var after := read_slot()
    var plans: Array = after.MatchdayPlans.filter(func(p):return p.OrganizationId == owner and p.FixtureId == target)
    var marks: Array = after.PassportStamps.filter(func(s):return s.CharacterId == person and s.FixtureId == target)
    if not check(after.CurrentDate == "2027-01-13" and plans.is_empty() and marks.size() == int(personal),
        "A missing coach produced group travel, or the actor lacks a paid stamp"): return false
    if personal:
        var trip: Dictionary = after.PersonalCareer.Trips[0]
        var debits: Array = after.Transactions.filter(func(t):return t.Source == person and t.Id == trip.TransactionId)
        if not check(trip.Result == 0 and trip.Cost == 43.90 and trip.Hours == 7 and
            trip.Shift.Hours == 3 and debits.size() == 1 and debits[0].Amount == -trip.Cost,
            "Expected one private rail debit and seven hours of actual travel"): return false
    elif not check(after.PersonalCareer.AwayDays[0].Result == 1,"Missing no-transport outcome"): return false
    print("GODOT AWAY SHIFT PASS ",choose("EN","RU"), " personal=",personal, " day=",after.CurrentDate," stamps=",marks.size())
    return true
