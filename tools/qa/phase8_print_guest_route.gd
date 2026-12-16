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
    if OS.get_cmdline_user_args().has("--next-year"):
        await publish_edition(OS.get_cmdline_user_args().has("--local"),artist.Id)
        return
    print("GODOT PRINT GUEST PASS ",choose("EN","RU")," ",root.size," nights=",sessions.size()," settled=",twice)
    root.close_requested.emit()

func publish_edition(local:bool,artist:String) -> void:
    if not await exchanges():return
    for i in 52:
        if not await click("campaign-advance-week",true):return
    if not await exchanges():return
    var annual:=await read_pointer_save()
    print("New intake ",annual.CurrentDate," offer=",node("guest-teach")!=null)
    if not check(annual.CurrentDate=="2027-09-01" and node("guest-teach")!=null and node("guest-session")!=null,
        "Expected two uses of an annual place"):return
    if not await capture_folio("07-editor.png",node("guest-proposal")):return
    if not await click("guest-session" if local else "guest-teach",true):return
    var paid:=await read_pointer_save()
    var booked:Dictionary=paid.CommunityEvents.back()
    var cost:=35.0 if local else 52.5
    if not check(booked.Cost==cost and booked.Outcome==null and not paid.has("PrintLessons") and
        paid.Transactions.back().Id==booked.TransactionId and paid.Transactions.back().Amount==-cost and
        node("guest-teach")==null,"Paid twice, credited early or wrong amount"):return
    if not await reload_career() or not await click("campaign-advance-week",true) or not await exchanges():return
    var met:=await read_pointer_save()
    var work:Dictionary=met.CommunityEvents.filter(func(e):return e.Id==booked.Id)[0]
    var people:Array=work.Outcome.Participants
    if not check(artist in people and people.size()==(3 if local else 4) and node("guest-teach")==null,
        "Incorrect attendance or slot still available"):return
    if local:
        if not check(not met.has("PrintLessons") and node("guest-editor")==null and node("guest-session")==null,
            "An absent pupil received credit"):return
        if not await capture_folio("08-local.png",node("guest-grant")):return
    else:
        if not check(met.FormatVersion>=94 and met.get("PrintLessons",[]).size()==1,"No earned credit"):return
        var item:Dictionary=met.PrintLessons[0]
        var junior:String=item.Pupil.Value
        var student:Dictionary=met.Characters.filter(func(c):return c.Id==junior)[0]
        var team:Dictionary=met.Clubs.filter(func(c):return c.Id==student.ClubAffinityId)[0]
        var record:Dictionary=met.History.filter(func(h):return h.Id==item.Credit.Value)[0]
        if not check(team.Name=="Red Stars" and item.Teacher.Value==artist and junior in people and
            item.Session.Value==work.Id and work.Outcome.HistoryId in record.RelatedEntityIds and
            item.Intake.Value in record.RelatedEntityIds and record.Type=="PrintTableCredit" and
            node("guest-editor")!=null,"Printed edition does not match the two contributors"):return
        print("Pupil ",student.Name," parallel=",item.Captions," skills=",student.Skills)
        if not await capture_folio("08-credit.png",node("guest-editor")):return
        if not await click("guest-credit-2027",true):return
        for frame in 8:await process_frame
        var paper:=node("archive-open-document")
        if not check(paper!=null and paper.get_meta("history_id","")==record.Id.replace("-",""),"Wrong printed credit"):return
        if not await capture_folio("09-programme.png",paper):return
        if not await reload_career() or not await exchanges() or not await click("guest-session",true):return
        for i in 2:
            if not await click("campaign-advance-week",true):return
        var later:=await read_pointer_save()
        var evenings:Array=later.CommunityEvents.filter(func(e):return e.Outcome!=null and junior in e.Outcome.Participants)
        if not check(evenings.size()==2 and not artist in evenings[1].Outcome.Participants and evenings[1].Cost==35 and
            later.PrintLessons==met.PrintLessons,"Independent evening was lost or double credited"):return
        if not await reload_career() or not await exchanges() or not await capture_folio("10-return.png",node("guest-editor")):return
        if not check(await read_pointer_save()==later,"Changed across load"):return
    print("GODOT PRINT EDITION PASS ",choose("EN","RU")," ",root.size," open=",not local," people=",people.size())
    root.close_requested.emit()
