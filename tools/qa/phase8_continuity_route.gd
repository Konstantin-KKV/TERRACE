extends "phase8_club_trust_route.gd"

func run()->void:
    var dir:="terrace-continuity-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",dir)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==dir and not FileAccess.file_exists(save_path),"Unsafe new profile"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    var attend:=OS.get_cmdline_user_args().has("--attend")
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"Missing menu"):return
    await scene_changed
    await process_frame
    if not await career_open("Mikhail Orlov") or not await click("trip-HomeTicket",true):return
    for i in 2:
        if not await click("campaign-advance-week",true):return
    if not await click("campaign-career-mode",true) or not await club_desk() or not await click("ownership-follow",true):return
    for i in 3:
        if not await click("campaign-advance-day",true):return
    if not await club_desk() or not await click("trust-credentials",true):return
    if not await click("campaign-career-mode",true) or not await click("read-travel-book",true):return
    var before:=await read_pointer_save()
    if not check(node("continuity-archive")!=null and node("continuity-back")!=null and
        not before.PersonalCareer.has("Continuity"),"Missing or automatic choice"):return
    if not await capture_folio("01-choice.png",node("continuity-club")):return
    if not await click("continuity-back" if attend else "continuity-archive",true):return
    var after:=await read_pointer_save()
    var choice:Dictionary=after.PersonalCareer.Continuity
    if not check(after.FormatVersion==102 and after.PersonalCareer.Trips.size()==(2 if attend else 1) and
        (choice.Ticket!=null)==attend and node("continuity-back")==null and
        (after.Transactions.back().Amount==-22 if attend else after.Transactions==before.Transactions) and
        after.History.any(func(h):return h.Id==choice.Record.Value and h.RestrictedTo==[]),"Wrong cost, evidence or scope"):return
    if not await reload_career() or not await click("read-travel-book",true) or not await click("continuity-source",true):return
    if not check(current_record()==choice.Record.Value and node("continuity-words")!=null,"Missing first home story"):return
    if not await capture_folio("02-story.png",node("continuity-words")):return
    if attend:
        if not await click("continuity-ticket",true):return
        if not check(current_record()==choice.Ticket.Value,"Wrong ticket"):return
    else:
        if not await click("continuity-stamp",true):return
        var focus:=root.gui_get_focus_owner()
        if not check(focus!=null and focus.get_meta("fixture_id","")==after.PersonalCareer.Trips[0].FixtureId.Value,"Wrong ground"):return
    if not await capture("03-proof.png"):return
    for i in 6:
        if not await click("campaign-advance-week",true):return
        var state:=await read_pointer_save()
        print("Week ended ",state.CurrentDate)
        if str(state.CurrentDate)>="2026-08-08":break
    if not await reload_career() or not await click("read-travel-book",true):return
    var saved:=await read_pointer_save()
    var me:String=saved.PersonalCareer.CharacterId.Value
    var stamps:Array=saved.PassportStamps.filter(func(s):return s.CharacterId==me)
    print("Transfer follow-up ",saved.CurrentDate," stamps=",stamps.size()," target=",stamps.any(func(s):return s.FixtureId==choice.Next.Value),
        " resolved=",saved.PersonalCareer.Trips.back().Result," diary=",node("continuity-source")!=null)
    if not check(str(saved.CurrentDate)>="2026-08-08" and saved.PersonalCareer.Continuity==choice and stamps.size()==(2 if attend else 1) and
        stamps.any(func(s):return s.FixtureId==choice.Next.Value)==attend and node("continuity-source")!=null,
        "An absence received a stamp or the ticket was never honoured"):return
    if not await capture("04-after.png"):return
    print("GODOT CONTINUITY PASS ",root.size," ",choose("EN","RU")," attend=",attend," stamps=",stamps.size()," reload=2")
    root.close_requested.emit()
