extends "career_path_route.gd"

# Only the pre-game selectors are set directly. Crossings, withdrawals, dates and archive reads use native controls.
func exchanges() -> bool:
    var offer := node("exchange-coasts")
    if offer != null and offer.is_visible_in_tree(): return true
    if not await click("nav-world",true): return false
    return await click("world-open-exchange",true)

func reserve() -> bool:
    if not await click("coast-visit",true): return false
    var agreed := await read_pointer_save()
    if not check(agreed.InternationalPrograms.size() == 1 and agreed.InternationalPrograms[0].Cost == 78,
        "Expected one club invitation with the visitor charge"): return false
    if not await click("exchange-lead-matchday",true): return false
    if not await click("travel-preview-international-rail",true) or not await click("travel-focus-fare",true): return false
    return await click("matchday-book-in-details-international-rail",true)

func run() -> void:
    var isolated := "terrace-coasts-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",isolated)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == isolated and not FileAccess.file_exists(save_path),"Unsafe civic slot"): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK,"Missing menu"): return
    await scene_changed
    (node("start-setup") as FoldableContainer).folded = false
    var selector := node("start-format") as OptionButton
    var civic := -1
    for i in selector.item_count:
        if selector.get_item_text(i) == choose("Pilot · civic life","Пилот · жизнь страны"): civic = i
    if not check(civic >= 0 and not node("start-civic-pace").visible,"Unexpected civic defaults"): return
    selector.select(civic)
    selector.item_selected.emit(civic)
    var honour := OS.get_cmdline_user_args().has("--honour")
    var terms := node("start-coasts") as OptionButton
    if not check(terms != null and terms.visible and terms.selected == 0,"No explicit opt-in"): return
    terms.select(2 if honour else 3)
    terms.item_selected.emit(terms.selected)
    (node("start-seed") as LineEdit).text = "15" if honour else "56"
    for frame in 4: await process_frame
    if not await capture("01-start.png") or not await click("start-new",true): return
    if not await click("nav-world",true) or not await click("world-open-chronicle",true): return
    if not await click("civic-coasts",true) or not await capture("02-opening.png"): return
    if not await click("coast-offers",true): return
    if not check((node("coast-visit") as Button).disabled != honour,"Opening did not change exchange access"): return
    if not honour and not check(node("coast-visit-hold")!=null and node("coast-host-hold")!=null and
        node("coast-visit-reopen")==null and node("visit-place")==null,
        "An unavailable trip showed a fixture or a prediction"):return
    if OS.get_cmdline_user_args().has("--letters"):
        await letter_readings()
        return
    for i in (12 if honour else 14):
        if not await click("campaign-advance-week",true): return
    if honour:
        for i in 2:
            if not await click("campaign-advance-day",true): return
        if not await exchanges() or not await reserve(): return
        if not await click("campaign-advance-week",true): return
    if not await exchanges(): return
    if honour:
        var paid := node("coast-honoured")
        if not check(paid != null and paid.is_visible_in_tree(),"Existing booking omitted"): return
        if not await capture_folio("03-right.png",paid): return
    if not await click("campaign-save-command",true):return
    var upcoming:=await read_pointer_save()
    var next:String=upcoming.CoastAgreements.back().Record.Value
    var source:=node("coast-visit-decision")
    var restart:=node("coast-visit-reopen")
    if not check(source!=null and (node("coast-visit") as Button).disabled and node("visit-place")==null and
        source.get_meta("source")==str(upcoming.CoastAgreements[-1 if honour else 0].Record.Value).replace("-","") and
        ((honour and restart==null) or (not honour and restart!=null and restart.get_meta("source")==next.replace("-",""))),
        "The effective suspension and next notice were mixed up"):return
    if not await capture_folio("03-restricted.png",node("coast-visit-hold")):return
    if not await click("exchange-coasts",true): return
    if not check(node("coast-pending") != null and node("coast-pending").is_visible_in_tree(),"No pending notice"): return
    if not await capture("04-notice.png"): return
    var receipt := str(node("coast-governments").get_meta("source"))
    if not await click("coast-archive",true): return
    var document := node("archive-open-document")
    if not check(document != null and document.is_visible_in_tree() and
        str(document.get_meta("history_id","")) == receipt.replace("-",""),"Wrong published bilateral decision"): return
    if not await capture_folio("05-archive.png",document): return
    var before := await read_pointer_save()
    if not check(before.FormatVersion >= 83 and before.CoastAgreements.size() == 2 and
        before.CoastAgreements[1].Record.Value == receipt,"Missing archive link"): return
    if not await reload_career() or not await exchanges(): return
    if honour:
        if not check(node("coast-honoured") != null,"Booking lost after load"): return
    else:
        if not check((node("coast-visit") as Button).disabled,"Early admission"): return
        if not await click("campaign-advance-day",true) or not await exchanges(): return
        if not check(node("coast-visit-hold")==null and node("visit-place")!=null and
            not (node("coast-visit") as Button).disabled,"Valid offer not restored"):return
        if not await capture_folio("06-reopening.png",node("coast-visit")) or not await reserve(): return
    if not await click("campaign-advance-fixture",true): return
    var after := await read_pointer_save()
    var project: Dictionary = after.InternationalPrograms[0]
    var tickets: Array = after.MatchdayPlans.filter(func(p):return p.FixtureId == project.FixtureId and p.OrganizationId == project.OrganizerId)
    if not check(project.Outcome != null and project.Outcome.Participants.size() == 2 and tickets.size() == 1 and
        tickets[0].Cost == 200 and project.Cost == 78,"Expected paid trip with two attending"): return
    if not await reload_career() or not await exchanges() or not await capture("07-after.png"): return
    print("GODOT TWO COASTS PASS ",choose("EN","RU")," ",root.size," honoured=",honour," 78+200 two present, notice, archive and reload")
    root.close_requested.emit()

func letters_open()->bool:
    if not await exchanges():return false
    if node("readings-bond")==null:
        if not await click("readings-open",true):return false
    return check(node("readings-bond")!=null,"Missing paired publication")

func letter_readings()->void:
    if not await letters_open():return
    if not check(node("readings-Shared")==null and "1" in node("readings-views").text and
        "2" in node("readings-views").text,"First letter ignored dissent"):return
    if not await capture_folio("03-letter.png",node("readings-open")):return
    if not await click("readings-Separate",true):return
    var booked:=await read_pointer_save()
    if not check(booked.FormatVersion==135 and booked.TwinEditions.size()==1 and
        booked.CommunityEvents.size()==2 and booked.TwinEditions[0].Result==0 and
        booked.InternationalPrograms.size()==0,"Expected two paid readings and no travel"):return
    if not await reload_career() or not await letters_open():return
    if not await capture_folio("04-booked.png",node("readings-open")):return
    if not await click("campaign-advance-week",true) or not await letters_open():return
    if not check(node("readings-receipt")!=null and "1" in node("readings-bond").text and
        choose("Both texts read","Оба текста прочитаны") in node("readings-receipt").text,"No confirmed delivery"):return
    if not await capture_folio("05-read.png",node("readings-open")):return
    for i in 4:
        if not await click("campaign-advance-week",true):return
    if not await letters_open():return
    if not check(node("readings-Shared")!=null and (node("coast-visit") as Button).disabled,
        "Expected an editorial compromise while visits remain paused"):return
    if not await capture_folio("06-shared.png",node("readings-open")):return
    if not await click("readings-Shared",true) or not await click("campaign-advance-week",true):return
    var written:=await read_pointer_save()
    if not check(written.TwinEditions.size()==2 and written.TwinEditions[1].Result==1,"Second delivery missing before save"):return
    if not await reload_career() or not await letters_open():return
    var copy:=await read_pointer_save()
    print("READING OUTCOME ",copy.CurrentDate," ",copy.TwinEditions.size()," ",copy.TwinEditions[-1].On," ",copy.TwinEditions[-1].Result," ",copy.InternationalPrograms.size()," ",node("readings-bond").text)
    if not check(written.TwinEditions==copy.TwinEditions and copy.TwinEditions.size()==2 and copy.TwinEditions[1].Credit==1 and
        copy.TwinEditions[1].Result==1 and copy.TwinEditions[1].Previous.Value==copy.TwinEditions[0].Receipt.Value and
        copy.InternationalPrograms.size()==0 and choose("Friends","Друзья") in node("readings-bond").text,
        "Shared credits, friendship or earlier letter lost"):return
    if not await capture_folio("07-friends.png",node("readings-open")):return
    if not await click("readings-contacts",true) or not await capture("08-contacts.png"):return
    print("GODOT LETTERS PASS ",choose("EN","RU")," ",root.size," nights=4 trips=0 credits=2 reload=2")
    root.close_requested.emit()
