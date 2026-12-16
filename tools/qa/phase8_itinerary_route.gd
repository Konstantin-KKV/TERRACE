extends "career_path_route.gd"

func run() -> void:
    var source := OS.get_environment("TERRACE_DISTANCE_FIXTURE")
    var dir := "terrace-private-circuit-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(source.is_absolute_path() and FileAccess.file_exists(source)
        and save_path.get_base_dir().get_file() == dir and not FileAccess.file_exists(save_path), "Isolated slot required"): return
    var checksum := FileAccess.get_sha256(source)
    if not check(DirAccess.make_dir_recursive_absolute(save_path.get_base_dir()) == OK
        and DirAccess.copy_absolute(source, save_path) == OK, "Could not isolate checkpoint"): return
    var args := OS.get_cmdline_user_args()
    russian = args.has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "Missing menu"): return
    await scene_changed
    await process_frame
    if not await click("start-continue", true): return
    var deadline := Time.get_ticks_msec() + 60000
    while node("read-day") == null and Time.get_ticks_msec() < deadline: await process_frame
    for frame in 5: await process_frame
    if not check(node("read-day") != null, "Missing career after load"): return
    if args.has("--city-witness"):
        if not await click("read-city-life",true):return
        var hosts := node("city-group") as OptionButton
        for i in hosts.item_count:
            if hosts.get_item_text(i) == "Test party 3":
                hosts.select(i)
                hosts.item_selected.emit(i)
                break
        for frame in 6:await process_frame
        var place := choose("an informal meeting place in München","Место встреч · Мюнхен")
        var places := current_scene.find_children("*","Label",true,false)
        if not await capture("01-midweek.png"):return
        if not check(places.any(func(n): return n.is_visible_in_tree() and n.text == place),"City translation missing "+place):return
        if not await click("city-attend",true):return
        var attended := await read_pointer_save()
        var fees: Array = attended.Transactions.filter(func(t):return t.Category == "Personal: City session")
        var guests: Array = attended.History.filter(func(r):return r.Type == "PrivateGuestConversation")
        if not check(attended.PersonalCareer.CityVisits.size() == 1 and fees.size() == 1 and guests.is_empty(),
            "Print session consumed guest topic or double charged"):return
        if not await capture("02-print.png") or not await click(choose("Load","Загрузить")):return
        if not await click("read-city-life",true):return
        var resumed := await read_pointer_save()
        if not check(resumed.PersonalCareer.CityVisits == attended.PersonalCareer.CityVisits and
            FileAccess.get_sha256(source) == checksum,"Lost the city visit or changed the source"):return
        print("GODOT LOCAL WITNESS PASS ", choose("EN","RU"), " ", root.size, " fee=",fees[0].Amount)
        root.close_requested.emit()
        return
    if args.has("--desk"):
        if not await click("campaign-career-mode", true): return
        if not select_group("Test party 8"): return
        if not await click("nav-matchday", true): return
        for frame in 6: await process_frame
        var seats := node("guest-group-places") as Label
        if seats == null: await capture("desk-failure.png")
        if not check(seats != null and seats.text.contains(choose("group holds 2","у группы 2")) and
            seats.text.contains(choose("waiting 6","в очереди 6")), "Missing group queue or quota"): return
        if not await capture("00-party.png"): return
        if not check(checksum == FileAccess.get_sha256(source), "Source changed"): return
        print("GODOT ITINERARY PASS ", choose("EN","RU"), " group receipt ", root.size)
        root.close_requested.emit()
        return
    var posts := current_scene.find_children("post-*", "Button", true, false)
    if not check(posts.size() >= 2, "Two personal fixtures required"): return
    if not await click_button(posts[0]): return
    var guest := args.has("--guest")
    if guest:
        var inventory := node("guest-individual-places") as Label
        var paired := current_scene.find_child("itinerary-open-*",true,false) as Label
        if not check(inventory != null and paired != null and paired.text.contains("1/6") and paired.text.contains("8/8"), "Guest quote is stale"): return
        if not await capture_folio("00-guest.png",node("career-fixture-page")): return
        var waiting := find_button("away-day-WithGroup", true, true)
        if not check(waiting != null and waiting.disabled, "A waiting party cannot claim the independent ticket"): return
        if args.has("--release"):
            for day in 3:
                if not await click("campaign-advance-day", true): return
            var closed := await read_pointer_save()
            if not check(closed.CurrentDate == "2026-07-16" and closed.PersonalCareer.Trips.is_empty(), "Release charged a private buyer"): return
            if not await reload_career(): return
            var after := current_scene.find_children("post-*", "Button", true, false)
            if not await click_button(after[0]): return
            if not check(node("trip-AwayRail").disabled and node("trip-AwayExpress").disabled, "Sold-out sale is still open"): return
            if not await capture_folio("01-sold.png",node("career-fixture-page")): return
            if not await click("campaign-advance-fixture", true): return
            var result := await read_pointer_save()
            var teams: Array = result.PassportStamps.filter(func(s): return s.Date == "2026-07-18")
            if not check(teams.size() == 6 and result.PersonalCareer.Trips.is_empty() and checksum == FileAccess.get_sha256(source),
                "Released capacity did not reach the waiting parties"): return
            print("GODOT ITINERARY PASS ", choose("EN","RU"), " release to queue ", root.size)
            root.close_requested.emit()
            return
    var pair := find_button("itinerary-", true, true)
    if not check(pair != null, "Missing two-match quote"): return
    var terms := current_scene.find_child("itinerary-terms-*", true, false) as Label
    if not check(terms != null, "Missing route and terms"): return
    var panel := terms.get_parent()
    while panel != null and not panel is ScrollContainer:
        panel = panel.get_parent()
    if not check(panel is ScrollContainer, "Missing ticket scroll"): return
    var scroll := panel as ScrollContainer
    scroll.scroll_vertical += roundi(terms.global_position.y - scroll.global_position.y - scroll.size.y * 0.60)
    await process_frame
    if not await capture("01-terms.png"): return
    if not await click("itinerary-",true,true): return
    for frame in 6: await process_frame
    var pending := await read_pointer_save()
    if pending.is_empty(): return
    if not check(pending.FormatVersion >= 51 and pending.PersonalCareer.Trips.size() == 2, "Two receipts required"): return
    if guest:
        var pools: Array = pending.GuestSectors.filter(func(pool): return pool.Capacity == 6)
        if not check(pools.size() == 1 and pools[0].Orders.size() == 3 and pools[0].Orders[2].Guaranteed == 1,
            "The protected seat was not issued"): return
    var first: Dictionary = pending.PersonalCareer.Trips[0]
    var last: Dictionary = pending.PersonalCareer.Trips[1]
    if not check(first.TransactionId != last.TransactionId and first.Cost + last.Cost <= 167.20 and
        first.Hours == 5 and last.Hours == 9 and first.Result == null and last.Result == null, "Invalid payments or schedule"): return
    if not await reload_career(): return
    var again := current_scene.find_children("post-*", "Button", true, false)
    for index in 2:
        if index == 1: again = current_scene.find_children("post-*", "Button", true, false)
        if not await click_button(again[index]): return
        var receipt := node("itinerary-receipt") as Label
        if not check(receipt != null and receipt.text.contains("→") and find_button("trip-",true,true) == null, "Journey lost after reload"): return
        if not await capture_folio("0%d-receipt.png" % (index+2),node("career-fixture-page")): return
    if args.has("--refund"):
        if not await return_tickets(pending, false): return
        if not check(checksum == FileAccess.get_sha256(source), "Source changed"): return
        print("GODOT ITINERARY PASS ", choose("EN","RU"), " both tickets returned ", root.size)
        root.close_requested.emit()
        return
    var owner: String = pending.PersonalCareer.CharacterId.Value
    if not await click("campaign-advance-fixture", true): return
    var halfway := await read_pointer_save()
    if not check(halfway.CurrentDate == "2026-07-18" and halfway.PersonalCareer.Trips[0].Result == 0
        and halfway.PersonalCareer.Trips[1].Result == null, "First fixture outcome missing on "+str(halfway.CurrentDate)): return
    if guest:
        var all_seats: Array = halfway.PassportStamps.filter(func(s): return s.FixtureId == first.FixtureId.Value)
        if not check(all_seats.size() == 6, "The guest block should admit exactly six"): return
    if not await click("campaign-advance-day", true): return
    var stop := await read_pointer_save()
    if not check(stop.CurrentDate == "2026-07-19", "Failed to reach the stopover"): return
    if not await reload_career(): return
    var local_action := find_button(choose("Rest", "Отдохнуть"),false,true)
    if not check(local_action != null and local_action.disabled, "Overnight stop did not hold the day"): return
    if not await capture("04-stop.png"): return
    if args.has("--partial"):
        var future := current_scene.find_children("post-*", "Button", true, false)
        if not await click_button(future[0]) or not await return_tickets(stop, true): return
        if not check(checksum == FileAccess.get_sha256(source), "Source changed"): return
        print("GODOT ITINERARY PASS ", choose("EN","RU"), " partial return ", root.size)
        root.close_requested.emit()
        return
    # The control world also has a different club playing on 24 July.
    if not await click("campaign-advance-fixture", true): return
    var settled := await read_pointer_save()
    if settled.CurrentDate == "2026-07-24":
        if not await click("campaign-advance-fixture", true): return
        settled = await read_pointer_save()
    var marks: Array = settled.PassportStamps.filter(func(s): return s.CharacterId == owner)
    var debits: Array = settled.Transactions.filter(func(t): return t.Id == first.TransactionId or t.Id == last.TransactionId)
    print("GODOT ITINERARY CHECK ",settled.CurrentDate," result=",settled.PersonalCareer.Trips[1].Result," marks=",marks.size()," debits=",debits.size())
    if not check(settled.CurrentDate == "2026-07-25" and settled.PersonalCareer.Trips[1].Result == 0
        and marks.size() == 2 and debits.size() == 2, "Two visits and two debits required"): return
    if not await reload_career() or not await click("read-career-path",true): return
    if not await click("career-path-Matches",true): return
    if not await capture_folio("05-history.png",node("career-path-detail")): return
    if args.has("--introductions") and not await meet_traveller(): return
    if not check(checksum == FileAccess.get_sha256(source), "Source changed"): return
    print("GODOT ITINERARY PASS ", choose("EN","RU"), " ", root.size, " total=",first.Cost+last.Cost)
    root.close_requested.emit()

func meet_traveller() -> bool:
    if not await click("campaign-advance-day", true): return false
    var before := await read_pointer_save()
    if not check(before.CurrentDate == "2026-07-26" and before.PersonalCareer.Commitments.is_empty(),
        "Travelling should not force an introduction"): return false
    if not await click("read-membership",true): return false
    var selector := node("career-group") as OptionButton
    if not check(selector != null, "Missing group selector"): return false
    for option in selector.item_count:
        if selector.get_item_text(option) == "Test party 3":
            selector.select(option)
            selector.item_selected.emit(option)
            break
    for frame in 6: await process_frame
    var invite: Button
    for action in current_scene.find_children("person-MeetSupporter-*","Button",true,false):
        if action.has_meta("guest_invite") and not action.disabled and action.is_visible_in_tree():
            invite = action
            break
    if invite == null: await capture("no-guest-invite.png")
    if not check(invite != null,"Missing guest invitation"): return false
    var key := str(invite.name)
    if not await capture_folio("06-before.png",invite): return false
    if not await click(key,true): return false
    var after := await read_pointer_save()
    if not check(after.PersonalCareer.Commitments.size() == 1 and after.Transactions.size() == before.Transactions.size(),
        "Meeting was not recorded or resulted in an unexpected debit"): return false
    var meeting: Dictionary = after.PersonalCareer.Commitments[0]
    if not check(meeting.Hours == 2 and meeting.Subject != null and key.ends_with(meeting.Counterpart.Value),
        "The invitation lost its witness, fixture or time"): return false
    var receipt: Array = after.History.filter(func(r): return r.Type == "PrivateGuestConversation")
    if not check(receipt.size() == 1 and receipt[0].RelatedEntityIds.size() == 6, "Missing private receipt"): return false
    if not await capture_folio("07-after.png",node(key)): return false
    if not await reload_career(): return false
    var resumed := await read_pointer_save()
    if not check(resumed.PersonalCareer.Commitments == after.PersonalCareer.Commitments, "Private meeting changed on reload"): return false
    if not await click("read-career-path",true) or not await click("career-path-Groups",true): return false
    if not check(current_record() == receipt[0].Id and node("career-guest-visit") != null, "Guest visit is missing from this meeting"): return false
    if not await capture_folio("08-meeting.png",node("career-path-detail")): return false
    if not await click("career-source-travel-book", true): return false
    var stamp := root.gui_get_focus_owner()
    if not check(stamp != null and stamp.get_meta("fixture_id","") == meeting.Subject, "Wrong personal stamp for the introduction"): return false
    if not await capture("09-stamp.png"): return false
    var names := current_scene.find_children("*","Label",true,false)
    if not check(names.any(func(n): return n.is_visible_in_tree() and n.text.contains(choose("Germany","Германия"))),
        "Passport country not localized"):return false
    return await return_to_entry(receipt[0].Id)

func return_tickets(before: Dictionary, partial: bool) -> bool:
    var owner: String = before.PersonalCareer.CharacterId.Value
    if not check(node("ticket-return-terms") != null, "Missing refund quote"): return false
    if not await capture_folio("10-return.png", node("career-fixture-page")): return false
    if not await click("ticket-return", true) or not await click("ticket-return-keep", true): return false
    var kept := await read_pointer_save()
    if not check(kept.PersonalCareer.Trips == before.PersonalCareer.Trips and kept.Transactions == before.Transactions,
        "Backing out of a return changed the booking"): return false
    if not await click("ticket-return", true) or not await click("ticket-return-confirm", true): return false
    var paid := await read_pointer_save()
    var credits: Array = paid.Transactions.filter(func(t): return t.Category == "Personal: Ticket refund")
    if not check(paid.FormatVersion >= 52 and credits.size() == (1 if partial else 2) and
        paid.PersonalCareer.Trips[0].Result == (0 if partial else 5) and paid.PersonalCareer.Trips[1].Result == 5,
        "Ticket closure or payment count is incorrect"): return false
    if not check(node("ticket-returned") != null, "Missing credit on the closed ticket"): return false
    if not await capture_folio("11-returned.png", node("career-fixture-page")): return false
    var local := OS.get_cmdline_user_args().has("--local")
    if partial:
        if not check(node("away-day-choices") == null, "A day away cannot be spent back home"): return false
    elif local:
        if not check(find_button("away-day-WithGroup", true, true) == null, "A returned ticket cannot become a group place"): return false
        if not await click("away-day-AtHome", true): return false
        if not check(node("ticket-returned") != null and node("away-day-receipt") != null,
            "The local decision hid a previous receipt"): return false
        var fixtures := current_scene.find_children("post-*", "Button", true, false)
        if not await click_button(fixtures[0]) or not await click("away-day-StationShift", true): return false
        if not await capture_folio("12-local.png", node("career-fixture-page")): return false
        var scheduled := await read_pointer_save()
        if not check(scheduled.PersonalCareer.get("AwayDays",[]).size() == 2, "Missing local choices before loading"): return false
    if not await reload_career(): return false
    var after := await read_pointer_save()
    if not check(after.Transactions == paid.Transactions and after.PersonalCareer.Trips == paid.PersonalCareer.Trips,
        "Returns changed after loading"): return false
    if local and not check(after.PersonalCareer.get("AwayDays",[]).size() == 2, "Two local decisions must survive reload"): return false
    for step in 3:
        if after.CurrentDate == "2026-07-25": break
        if not await click("campaign-advance-fixture", true): return false
        after = await read_pointer_save()
    if local:
        var dates: Array = after.PersonalCareer.AwayDays
        var wages: Array = after.Transactions.filter(func(t): return t.Category == "Personal: Station shift")
        if not check(dates[0].Result == 6 and dates[1].Result == 5 and wages.size() == 1 and wages[0].Date == "2026-07-18",
            "Wrong post-return local outcome or duplicate wage"): return false
        if not await reload_career(): return false
    var stamps: Array = after.PassportStamps.filter(func(s): return s.CharacterId == owner)
    var first: Array = after.PassportStamps.filter(func(s): return s.Date == "2026-07-18")
    return check(after.CurrentDate == "2026-07-25" and stamps.size() == (1 if partial else 0)
        and first.size() == 6, "Wrong attendance after releasing visitor places")
