extends "phase73_balance_route.gd"

# Start from a real year-50 personal career. The base route clones the slot into
# a unique Godot profile and checks the original file's hash again on exit.
func contribution(before: Dictionary) -> bool:
    var owner: String = before.SelectedOrganizationId
    var votes: Array = before.TriggeredEvents.filter(func(e): return e.OrganizationId == owner and e.DefinitionId == "group-service-v1")
    if not check(votes.size() == 4, "Expected four proven service milestones"): return false
    var vote: Dictionary = votes.back()
    var paid := str(vote.SelectedChoiceId) == "anniversary-print"
    if not check(vote.TriggeredOn == vote.ResolvedOn and (paid or vote.SelectedChoiceId == "leave-in-records"),
        "Expected a settled council expense or reserve decision"): return false
    var receipts: Array = before.History.filter(func(h): return h.Type == "ServicePrinted" and h.RelatedEntityIds[0] == vote.Id)
    var debits: Array = before.Transactions.filter(func(t): return t.Source == owner and t.Category == "Anniversary print" and t.Date == vote.ResolvedOn)
    if not check(receipts.size() == int(paid) and debits.size() == int(paid) and (not paid or
        debits[0].Amount == -45 and debits[0].Id in receipts[0].RelatedEntityIds),
        "The council receipt and the ledger disagree"): return false
    if not await click("campaign-career-mode", true) or not await click("nav-records", true): return false
    if not await click("cashbook-archive-index", true): return false
    var search := node("archive-search") as LineEdit
    var term := choose("Printed anniversary booklet No. 50","Выпущен юбилейный сборник №50") if paid else \
        choose("recorded 50 years of service","есть записи за 50 лет")
    if not check(search != null, "Missing archive search"): return false
    search.grab_focus()
    search.text = term
    search.text_changed.emit(term)
    for frame in 4: await process_frame
    var detail := node("archive-selected-detail") as Label
    if not check(detail != null and term in detail.text and "2026" in detail.text and "2075" in detail.text
        and (paid or choose("Kept in the archive at no extra cost","Запись оставили в архиве без дополнительных расходов") in detail.text),
        "The dated service trail or the decision did not open"): return false
    if not await capture_folio("01-service.png",node("archive-desk")): return false
    if not await click("campaign-save-command", true) or not await reload_career(): return false
    if not await click("campaign-save-command", true): return false
    var after := read_slot()
    if not check(after.Transactions == before.Transactions and after.TriggeredEvents == before.TriggeredEvents and
        after.CurrentDate == before.CurrentDate, "Reopening an archived decision changed settlement"): return false
    print("GODOT PHASE8 SERVICE PASS ",choose("EN","RU"), " ",vote.TriggeredOn, " ",vote.SelectedChoiceId)
    return true
