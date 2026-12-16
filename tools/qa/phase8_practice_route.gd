extends "phase73_balance_route.gd"

# --practice-slot builds an ordinary save. The inherited launcher isolates it.
func contribution(before: Dictionary) -> bool:
    if not await click("read-annual",true): return false
    var offer := node("practice-accept") as Button
    if not check(offer != null and not offer.disabled and "Aida Karimova" in offer.text and
        node("honours-Members") == null, "Missing practice or private credits leaked"): return false
    var teacher := str(offer.get_meta("teacher"))
    if not await capture_folio("01-offer.png",offer) or not await click("practice-accept",true): return false
    if not await click("campaign-save-command",true) or not await reload_career(): return false
    if not await click("read-annual",true) or not await click("campaign-save-command",true): return false
    var after := read_slot()
    var earned: Array = after.History.filter(func(h): return h.Type == "ServicePractice")
    var who: String = before.PersonalCareer.CharacterId.Value
    var learned: Dictionary = after.Characters.filter(func(c): return c.Id == who)[0]
    var meeting: Dictionary = after.PersonalCareer.Commitments.back()
    if not check(earned.size() == 1 and earned[0].RestrictedTo == [] and learned.Skills.has(0.0) and
        meeting.Counterpart.Value == teacher and meeting.RecordId.Value == earned[0].RelatedEntityIds[3] and
        meeting.Hours == 2 and after.Transactions == before.Transactions and node("practice-accept") == null and
        node("practice-completed") != null,"The private lesson, hours, skill or budget did not survive reload"): return false
    if not await capture_folio("02-receipt.png",node("practice-completed")): return false
    if not await click("campaign-career-mode", true) or not await click("nav-records", true): return false
    if not await click("read-honours",true): return false
    if not check(node("service-timeline") == null, "Personal timeline exposed on the public page"): return false
    if not await click("honours-Members",true): return false
    var list := node("honours-index") as ItemList
    for i in list.item_count:
        if "Aida Karimova" in list.get_item_text(i):
            list.select(i)
            list.item_selected.emit(i)
            break
    for frame in 3: await process_frame
    var dates := node("service-timeline") as OptionButton
    if not check(dates != null and dates.item_count == 3 and "Aida Karimova" in node("service-profile").text,
        "Expected three actual dated projects"): return false
    dates.select(2)
    dates.item_selected.emit(2)
    if not await capture_folio("03-service.png",dates): return false
    if not await click("service-open",true): return false
    var doc := node("archive-open-document")
    var original: String = before.ChantPlans[0].Outcome.HistoryId
    if not check(doc != null and doc.get_meta("history_id") == original.replace("-",""),"Incorrect project"): return false
    if not check(choose("North Bank pulse","Ритм северного сектора") in node("archive-selected-detail").text,
        "Expected the localized source motif"): return false
    if not await capture_folio("04-original.png",doc): return false
    print("GODOT PHASE8 PRACTICE PASS ",choose("EN","RU"), " ",teacher," ",original)
    return true
