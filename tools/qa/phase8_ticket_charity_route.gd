extends "career_path_route.gd"

# A local campaign, no supplied save. --high asks more than the highest offer in this round.
func run() -> void:
    var dir := "terrace-court-charity-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == dir and not FileAccess.file_exists(save_path), "Unsafe charity slot"): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    var high := OS.get_cmdline_user_args().has("--high")
    var use := 1 if OS.get_cmdline_user_args().has("--football") else 2 if OS.get_cmdline_user_args().has("--fitness") else 0
    var which := ["AnyClass","Football","Fitness"]
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "Missing main menu"): return
    await scene_changed
    await process_frame
    if not await career_open("Nikita Lebedev") or not await click("trip-HomeTicket", true): return
    if not check(node("read-ticket-box") == null, "A booking is not a used ticket"): return
    for week in 2:
        if not await click("campaign-advance-week", true): return
    if high and not await click("campaign-advance-day", true): return
    var first := await read_pointer_save()
    if not await click("read-travel-book", true) or not await click("passport-auction", true): return
    if not check(node("stub-offer") != null and text_visible(choose("Condition","Сохранность")), "Missing ticket evidence"): return
    if not check(node("stub-heading").size.y < 60, "Collapsed stub title"): return
    if not await capture("01-stub.png") or not await click("stub-order", true): return
    var origin: Dictionary = first.PersonalCareer.Trips[0]
    if not check(current_record() == origin.BookedId.Value, "Another order was opened"): return
    if not await click("read-ticket-box", true): return
    if use and not await click("stub-use-"+str(which[use]),true):return
    if high and not await click("stub-rule-Collector", true): return
    if not check((node("stub-use-"+str(which[use])) as Button).button_pressed,"Reserve changed beneficiary"):return
    if use and not await capture_folio("01-terms.png",node("stub-offer")): return
    if not await click("stub-offer", true) or not await capture("02-open.png"): return
    var listed := await read_pointer_save()
    var opened: Dictionary = listed.PersonalCareer.Charity.Auctions[0]
    if not check(int(opened.get("Purpose",0)) == use and (use==0 or listed.FormatVersion == 258)
        and node("stub-purpose") != null,"Lost restriction at the desk"):return
    if not check(first.FormatVersion < 59 and listed.FormatVersion >= 59 and listed.Transactions == first.Transactions
        and opened.Stub.Purchase == origin.TransactionId and opened.Stub.Stamp.Value == origin.OutcomeId.Value
        and opened.Reserve == (2 if high else 0), "Wrong stub, charge, reserve or version"): return
    if not await click("read-career-path",true) or not await click("career-path-Life",true): return
    if not check(current_record() == opened.Registration.Value, "Missing time or private auction receipt"): return
    if not await click("career-source-ticket-box",true) or not await return_to_entry(opened.Registration.Value): return
    if not await reload_career() or not await click("read-ticket-box",true): return
    if not check(node("stub-offer") == null and node("stub-lot") != null, "Ticket in escrow was offered twice"): return
    if not await click("campaign-advance-week", true) or not await click("read-ticket-box", true): return
    if not await capture("03-closed.png"): return
    var closed := await read_pointer_save()
    var outcome: Dictionary = closed.PersonalCareer.Charity.Auctions[0].Result
    var credits: Array = closed.Transactions.filter(func(t): return t.Category == "Court charity proceeds")
    if high:
        if not check(credits.is_empty() and outcome.Amount == 0 and node("stub-owner") == null and
            text_visible(choose("Unsold","Не продан")), "Unmet reserve transferred the ticket"): return
        if not await click("campaign-advance-week", true) or not await click("read-ticket-box", true): return
        if not check(node("stub-offer") != null,"The unsold owner could not relist"): return
    else:
        if not check(credits.size() == 1 and credits[0].Amount == outcome.Amount and outcome.Amount > 0
            and node("stub-owner") != null and node("stub-offer") == null, "Invalid ownership or credit"): return
        for week in 3:
            if not await click("campaign-advance-week", true): return
        if not await click("read-ticket-box", true) or not await capture("04-grant.png"): return
        var final := await read_pointer_save()
        var grants: Array = final.PersonalCareer.Charity.Grants
        var spent: Array = final.Transactions.filter(func(t): return t.Category == "Court charity seat")
        if use:
            if not check(node("stub-accounts") != null and credits[0].Destination.ends_with("/"+str(which[use]).to_lower())
                and grants.all(func(g): return g.Purpose == use) and spent.all(func(t): return t.Source == credits[0].Destination),
                "Another purpose paid for the class"): return
            print("RESTRICTED ",which[use]," ",outcome.Amount," ",grants.size()," ",grants[0].Day)
        if not check(node("stub-places") != null and grants.size() > 0 and grants.size() == spent.size() and
            credits[0].Destination == spent[0].Source, "Restricted contribution did not reach a class"): return
        if not await reload_career() or not await click("read-ticket-box", true): return
        var restored := await read_pointer_save()
        if not check(restored.PersonalCareer.Charity == final.PersonalCareer.Charity and
            restored.Transactions == final.Transactions and node("stub-offer") == null, "Repeated transfer after reload"): return
        if not await click("stub-passport", true): return
        if not check(root.gui_get_focus_owner() == node("career-passport-stamp-0"), "Donor lost their original stamp"): return
    print("GODOT TICKET CHARITY PASS ", choose("EN", "RU"), " ", root.size, " ", "unsold" if high else "funded")
    root.close_requested.emit()
