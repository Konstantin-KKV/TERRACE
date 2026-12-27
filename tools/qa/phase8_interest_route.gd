extends "phase8_programme_route.gd"

var collecting:=OS.get_cmdline_user_args().has("--collect")
func work() -> bool:
    if collecting:
        return await market() and await click("programme-buy",true) and await click("programme-confirm",true)
    return await click("read-day",true) and await click("act-Volunteer",true)

func run() -> void:
    var dir:="terrace-interest-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",dir)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==dir and not FileAccess.file_exists(save_path),"Unsafe slot"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"Missing main menu"):return
    await scene_changed
    await process_frame
    if not await career_open("Nikita Lebedev"):return
    if collecting:
        for i in 2:
            if not await click("campaign-advance-week",true):return
        for i in 3:
            if not await click("campaign-advance-day",true):return
    if not await work() or not await click("read-career-path",true):return
    var suggestion:=node("interest-suggestion")
    if not check(suggestion!=null and suggestion.get_meta("field","")==("Collecting" if collecting else "Community"),"Wrong personal suggestion"):return
    var before:=await read_pointer_save()
    if not await click("interest-suggestion",true) or not await capture_folio("01-suggestion.png",node("career-direction-picker")):return
    if not check(before==await read_pointer_save() and node("interest-meet")==null,"Preview decided for the player"):return
    if not await click("career-direction-save",true):return
    var pinned:=await read_pointer_save()
    if not check(pinned.FormatVersion>=187 and pinned.PersonalCareer.Aims[0].Aim==(10 if collecting else 11),"Wrong voluntary goal"):return
    if not await click("campaign-advance-week",true) or not await work():return
    if not await click("read-career-path",true) or not check(node("interest-meet")==null,"Same-day work received an invitation"):return
    if not await click("campaign-advance-day",true) or not await click("read-career-path",true):return
    var meet:=node("interest-meet")
    if not check(meet!=null,"Missing second-day contact"):return
    var first:=str(meet.get_meta("first",""))
    var last:=str(meet.get_meta("latest",""))
    if not check(first!="" and first!=last,"One source used twice"):return
    if not await capture_folio("02-invitation.png",meet):return
    var ready:=await read_pointer_save()
    if not await click("interest-meet",true):return
    var accepted:=await read_pointer_save()
    var c:Dictionary=accepted.PersonalCareer
    if not check(c.get("InterestSessions",[]).size()==1,"No appointment recorded"):return
    var session:Dictionary=c.InterestSessions[0]
    if not check(session.Work.First.Source.Value==first and session.Work.Latest.Source.Value==last and
        session.Plan==c.Aims[0].Record and c.Commitments.back().RecordId==session.Meeting and
        c.Commitments.back().Hours==2 and accepted.Transactions==ready.Transactions and c.Aims==pinned.PersonalCareer.Aims and
        accepted.History.any(func(h):return h.Id==session.Meeting.Value and h.RestrictedTo==[]),"Contact evidence changed or double charged"):return
    if not await click("interest-history",true) or not check(current_record()==session.Meeting.Value,"Wrong conversation"):return
    if not await capture_folio("03-meeting.png",node("interest-latest")):return
    if not await click("biography-toggle",true):return
    if not check(node("biography-moment").get_meta("source","")==session.Meeting.Value and node("biography-goal")!=null,
        "Meeting and the original goal became disconnected"):return
    if not await capture_folio("03b-biography.png",node("career-path")) or not await click("biography-toggle",true):return
    if not await click("interest-latest",true) or not check(current_record()==last,"Wrong latest example"):return
    if not await reload_career() or not await click("read-career-path",true):return
    if not check(node("interest-meet")==null and node("interest-suggestion")!=null,"Reused a meeting or missing follow-up"):return
    if not await click("interest-history",true) or not await click("interest-first",true) or not check(current_record()==first,"Original work lost on reload"):return
    if not await capture("04-source.png"):return
    if not check(accepted==await read_pointer_save(),"Looking back changed the campaign"):return
    if not await click("interest-suggestion",true) or not await click("career-direction-save",true):return
    var after:=await read_pointer_save()
    if not check(after.PersonalCareer.Aims.size()==2 and after.PersonalCareer.InterestSessions==c.InterestSessions and
        after.PersonalCareer.Aims.back().Aim==(5 if collecting else 1),"A new ambition erased past work"):return
    print("GODOT INTEREST PASS ",root.size," ",choose("EN","RU")," collecting=",collecting," hours=2 receipts=2")
    root.close_requested.emit()
