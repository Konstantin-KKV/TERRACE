extends "phase73_balance_route.gd"

# --capacity opens the pending council question. Without it, inspect the vote
# in a real delegated historian career. Both modes use an isolated copy.
func read_generation_sheet(state: Dictionary) -> Array:
    var owner: String = state.SelectedOrganizationId
    var sheets: Array = state.History.filter(func(h): return h.Type == "ServiceAcrossGenerations" and h.RestrictedTo == [owner])
    if not check(sheets.size() == 1 and state.FormatVersion >= 67,"Expected one private two-generation receipt"): return []
    var refs: Array = sheets[0].RelatedEntityIds
    var votes: Array = state.TriggeredEvents.filter(func(e): return e.TriggeringHistoryId == refs[1] and e.OrganizationId == owner)
    var older: Array = state.Characters.filter(func(c): return c.Id == refs[4])
    var younger: Array = state.Characters.filter(func(c): return c.Id == refs[5])
    if not check(votes.size() == 1 and older.size() == 1 and younger.size() == 1 and refs[4] != refs[5],
        "Missing named attendance or vote"): return []
    return [votes[0], older[0], younger[0]]

func verify_book(state: Dictionary, decision: String) -> bool:
    var sheet := read_generation_sheet(state)
    if sheet.is_empty(): return false
    if not check(sheet[0].SelectedChoiceId == decision, "Decision did not survive reloading"): return false
    if not await click("nav-records", true) or not await click("cashbook-archive-index", true): return false
    var field := node("archive-search") as LineEdit
    if not check(field != null and field.is_visible_in_tree(),"Missing archive search"): return false
    var term := choose("recorded 50 years of service","есть записи за 50 лет")
    if decision == "anniversary-print":
        term = choose("Printed anniversary booklet No. 50","Выпущен юбилейный сборник №50")
    elif decision == "pass-the-work":
        term = choose("learned cultural work","осваивает навык")
    field.grab_focus()
    field.text = term
    field.text_changed.emit(term)
    for frame in 4: await process_frame
    var detail := node("archive-selected-detail") as Label
    if not check(detail != null and term in detail.text and "2026" in detail.text and "2075" in detail.text
        and sheet[1].Name in detail.text and sheet[2].Name in detail.text
        and (decision != "leave-in-records" or choose("Kept in the archive at no extra cost","Запись оставили в архиве без дополнительных расходов") in detail.text),
        "Incomplete dates, witnesses or decision"): return false
    if not await capture_folio("02-archive.png",node("archive-desk")): return false
    print("GODOT MATCH CHRONICLE PASS ",choose("EN","RU"), " ",decision, " ",detail.text)
    return true

func capacity(before: Dictionary) -> bool:
    var sheet := read_generation_sheet(before)
    if sheet.is_empty(): return false
    var owner: String = before.SelectedOrganizationId
    var original: Dictionary = before.Organizations.filter(func(o): return o.Id == owner)[0]
    var printing := not OS.get_cmdline_user_args().has("--teach")
    if not await click("nav-group", true) or not await click("assembly-open-pending-agenda", true): return false
    var agenda := node("assembly-agenda-list") as ItemList
    if not check(agenda != null and agenda.item_count == 1 and agenda.get_item_text(0).contains(
        choose("Years on the terrace","Годы на трибуне")) and text_visible(sheet[1].Name) and text_visible(sheet[2].Name)
        and text_visible(choose("50 years","50 лет")) and text_visible(choose("Both · 0","Общих лет · 0")),
        "Expected an open question with two named witnesses and 50 paid years"): return false
    if not await capture_folio("01-agenda.png",agenda): return false
    var decision := "anniversary-print" if printing else "pass-the-work"
    if not await click("service-choice-" + decision,true) or not await click("campaign-save-command",true): return false
    if not await reload_career() or not await click("campaign-save-command",true): return false
    var state := read_slot()
    var outcomes: Array = state.History.filter(func(h): return h.Type in ["ServicePrinted","ServiceTaught"] and h.RelatedEntityIds[0] == sheet[0].Id)
    var learner: Array = state.Characters.filter(func(c): return c.Id == sheet[2].Id)
    var current: Dictionary = state.Organizations.filter(func(o): return o.Id == owner)[0]
    var payments: Array = state.Transactions.filter(func(t): return t.Category=="Anniversary print" and t.Source==owner and t.Date==before.CurrentDate)
    if not check(outcomes.size()==1 and outcomes[0].Type == ("ServicePrinted" if printing else "ServiceTaught")
        and learner.size()==1 and not sheet[2].Skills.has(0.0) and learner[0].Skills.has(0.0) != printing
        and payments.size()==int(printing) and current.Cash == original.Cash - 45 * int(printing)
        and (not printing or payments[0].Amount == -45 and payments[0].Id in outcomes[0].RelatedEntityIds),
        "Expected exactly one lasting consequence and a balanced account"): return false
    return await verify_book(state,decision)

func contribution(before: Dictionary) -> bool:
    var sheet := read_generation_sheet(before)
    if sheet.is_empty(): return false
    var private_request: Array = before.History.filter(func(h): return h.Type == "ArchiveReturnRequested")
    if not check(private_request.size() == 1 and sheet[0].EligibleCharacterIds.is_empty()
        and sheet[0].TriggeredOn == sheet[0].ResolvedOn and sheet[0].SelectedChoiceId == "leave-in-records",
        "Expected the personal return and a separate, settled reserve decision"): return false
    if not await click("campaign-career-mode", true) or not await click("campaign-save-command",true): return false
    if not await reload_career() or not await click("campaign-save-command",true): return false
    var state := read_slot()
    if not check(state.Transactions == before.Transactions and state.TriggeredEvents == before.TriggeredEvents
        and state.CurrentDate == before.CurrentDate and private_request[0] in state.History,
        "Opening an archived decision changed settlement or private invitation"): return false
    return await verify_book(state,"leave-in-records")
