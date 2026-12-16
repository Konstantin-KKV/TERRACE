extends "phase73_balance_route.gd"

# Inherited --capacity route checksums the supplied slot before and after the
# native session. Every action here uses the actual agenda controls.
func capacity(before: Dictionary) -> bool:
    var owner: String = before.SelectedOrganizationId
    var votes: Array = before.TriggeredEvents.filter(func(e): return e.OrganizationId == owner and not e.get("ResolvedOn"))
    if not check(votes.size() == 1, "Expected one pending invitation"): return false
    var vote: Dictionary = votes[0]
    var review: bool = vote.DefinitionId == "stand-apprentice-review-v1"
    var heading := choose("An apprentice returns", "Ученик вернулся") if review else choose("A lesson from the stand", "Урок у старших")
    var teacher: String = vote.EligibleCharacterIds[0]
    var guest: String = vote.EligibleCharacterIds[1]
    var name_of_guest: String = before.Characters.filter(func(c): return c.Id == guest)[0].Name
    var name_of_teacher: String = before.Characters.filter(func(c): return c.Id == teacher)[0].Name
    var original: Dictionary = before.Organizations.filter(func(o): return o.Id == owner)[0]
    if not await click("nav-group", true) or not await click("assembly-open-pending-agenda", true): return false
    var agenda := node("assembly-agenda-list") as ItemList
    if not check(agenda != null and agenda.item_count == 1 and agenda.get_item_text(0).contains(heading)
        and text_visible(name_of_guest) and text_visible(name_of_teacher), "Missing named pair or localized title"): return false
    var decline := OS.get_cmdline_user_args().has("--decline")
    var choice := "open-candidacy" if review else "teach-and-follow"
    if decline: choice = "stay-independent" if review else "keep-private"
    var action := node("handover-choice-" + choice) as Button
    if not check(action != null and action.is_visible_in_tree() and not action.disabled, "No available action"): return false
    if not await capture_folio("01-agenda.png", agenda): return false
    if not await click(str(action.name),true): return false
    if review and not decline:
        var register := node("assembly-recruitment-list") as ItemList
        if not check(register != null and register.get_selected_items().size() == 1
            and register.get_item_metadata(register.get_selected_items()[0]) == guest, "Did not select the actual apprentice"): return false
        if not await capture_folio("02-bid.png",register): return false
        if OS.get_cmdline_user_args().has("--admit"):
            if not await click(choose("Ask " + name_of_teacher + " to vouch", "Запросить поручительство · " + name_of_teacher),false,true): return false
            if not await click(choose("Admit", "Принять в группу")): return false
    if not await click("campaign-save-command",true): return false
    var first := read_slot()
    if not await reload_career() or not await click("campaign-save-command",true): return false
    var after := read_slot()
    var application: Array = after.MembershipCandidacies.filter(func(c): return c.OrganizationId == owner and c.CharacterId == guest)
    var trained: Array = after.History.filter(func(h): return h.Type == "HandoverTaught")
    var current: Dictionary = after.Organizations.filter(func(o): return o.Id == owner)[0]
    if not check(first.History == after.History and after.TriggeredEvents == first.TriggeredEvents
        and after.TriggeredEvents.filter(func(e): return e.Id == vote.Id and e.SelectedChoiceId == choice).size() == 1
        and after.Transactions == before.Transactions and after.PassportStamps == before.PassportStamps
        and current.LeaderId == original.LeaderId and application.size() == int(review and not decline)
        and trained.size() == int(review or not decline) and current.Members.has(guest) == (review and not decline),
        "Bad vote, repeated lesson, invented attendance or wrong application"): return false
    if OS.get_cmdline_user_args().has("--admit"):
        if not check(current.Members[guest] > 0 and application[0].Recommendation.CharacterId == teacher,
            "The named mentor must support the explicit admission"): return false
    if not await click("nav-records", true) or not await click("cashbook-archive-index",true): return false
    var search := node("archive-search") as LineEdit
    if not check(search != null and search.is_visible_in_tree(), "Missing archive search"): return false
    var term := heading if decline else (choose("opened a bid", "Открыта заявка") if review else choose("taught", "Передан навык"))
    search.text = term
    search.text_changed.emit(term)
    for frame in 8: await process_frame
    var detail := node("archive-selected-detail") as Label
    if not check(detail != null and (decline or name_of_guest in detail.text) and term in detail.text,
        "Missing named decision in the archive"): return false
    if not await capture_folio("03-receipt.png",node("archive-desk")): return false
    print("GODOT HANDOVER PASS ", vote.TriggeredOn, " ", choice, " ", name_of_guest)
    return true
