extends "phase8_two_coasts_route.gd"

func run() -> void:
    var isolated := "terrace-printguest-" + Crypto.new().generate_random_bytes(12).hex_encode()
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
    var twice:=not OS.get_cmdline_user_args().has("--leave")
    var terms := node("start-coasts") as OptionButton
    if not check(terms != null and terms.visible and terms.selected == 0,"No explicit opt-in"): return
    terms.select(1)
    terms.item_selected.emit(terms.selected)
    (node("start-seed") as LineEdit).text = "15"
    for frame in 4: await process_frame
    if not await capture("01-start.png") or not await click("start-new",true): return
    if not await exchanges() or not await click("coast-visit",true):return
    if not await click("exchange-lead-matchday",true):return
    if not await click("travel-preview-international-rail",true) or not await click("travel-focus-fare",true):return
    if not await click("matchday-book-in-details-international-rail",true):return
    for i in 3:
        if not await click("campaign-advance-week",true):return
    var met:=await read_pointer_save()
    var project:Dictionary=met.InternationalPrograms[0]
    if not check(project.Cost==60 and project.Outcome.Participants.size()==2,"Missing the two crossing participants"):return
    if not await exchanges() or not await capture_folio("02-offer.png",node("guest-grant")):return
    if not await click("guest-house",true):return
    var booked:=await read_pointer_save()
    if not check(booked.FormatVersion>=93 and booked.PrintStay.Crossing.Value==project.Outcome.HistoryId and
        booked.Transactions.back().Amount==-90 and booked.Transactions.back().Id==booked.PrintStay.Charge and
        booked.PrintStay.Decision==null,"Wrong charge, verdict or exchange"):return
    if not await reload_career() or not await exchanges():return
    if not check(node("guest-house")==null,"Lodging charged again"):return
    if not await click("guest-session",true) or not await capture_folio("03-first.png",node("guest-grant")):return
    if not check(node("guest-session")==null and node("guest-pending")!=null,"Duplicate programme available"):return
    for i in 6:
        if not await click("campaign-advance-week",true):return
        if i==0:
            if not await exchanges() or not await capture_folio("04-work.png",node("guest-grant")):return
            if not check((node("guest-count") as Label).text.ends_with("1 / 2"),"No work credit"):return
            if twice and not await click("guest-session",true):return
    var after:=await read_pointer_save()
    var artist:Dictionary=after.Characters.filter(func(c):return c.Name=="Erik Vale")[0]
    var sessions:Array=after.CommunityEvents.filter(func(e):return e.Outcome!=null and artist.Id in e.Outcome.Participants)
    var verdict:Array=after.History.filter(func(h):return h.Id==after.PrintStay.Decision.Value)
    var club:Dictionary=after.Clubs.filter(func(c):return c.Id==artist.ClubAffinityId)[0]
    var place:String=artist.Locality if artist.get("Locality")!=null else club.City
    print("Print stay ",after.PrintStay.Settled," ",place," evenings=",sessions.size()," verdict entries=",verdict.size())
    if not check(after.PrintStay.Settled==twice and place==("Moscow" if twice else "Northport") and
        club.Name=="Northport Athletic" and
        verdict.size()==1 and verdict[0].RelatedEntityIds.size()==(5 if twice else 4) and
        sessions.size()==(2 if twice else 1) and sessions.all(func(e):return e.Cost==35 and e.Outcome.Participants.size()==3) and
        after.Transactions.filter(func(t):return t.Category=="Northport print lodging").size()==1,
        "Residence, contacts or programme receipts disagree"):return
    if not await reload_career() or not await exchanges() or not await capture_folio("05-choice.png",node("guest-grant")):return
    if not check((node("guest-session")!=null)==twice,"No ongoing contribution or guest already gone"):return
    if not await click("guest-decision",true):return
    for frame in 8:await process_frame
    var paper:=node("archive-open-document")
    if not check(paper!=null and paper.get_meta("history_id","")==verdict[0].Id.replace("-",""),"Wrong guest verdict"):return
    if not await capture_folio("06-letter.png",paper) or not check(await read_pointer_save()==after,"Changed after resume"):return
    print("GODOT PRINT GUEST PASS ",choose("EN","RU")," ",root.size," nights=",sessions.size()," settled=",twice)
    root.close_requested.emit()
