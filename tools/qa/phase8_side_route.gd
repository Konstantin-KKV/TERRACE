extends "career_path_route.gd"

func run()->void:
    var dir:="terrace-side-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",dir)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==dir and not FileAccess.file_exists(save_path),"Private slot missing"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    var side:="away" if OS.get_cmdline_user_args().has("--away") else "neutral" if OS.get_cmdline_user_args().has("--neutral") else "home"
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"Missing menu"):return
    await scene_changed
    await process_frame
    if not await career_open("Aida Karimova") or not await click("campaign-career-mode",true):return
    if not await click("nav-world",true) or not await click("world-open-exchange",true):return
    var friendly:Button
    for button in current_scene.find_children("*","Button",true,false):
        if button.is_visible_in_tree() and str(button.get_meta("program_kind",""))=="NationalMatch":
            friendly=button
            break
    if not check(friendly!=null and not friendly.disabled,"National fixture unavailable") or not await click_button(friendly):return
    if not await click("exchange-national-matchday",true) or not await click("matchday-book-on-ticket-national-stand",true):return
    if not await click("campaign-career-mode",true):return
    var before:=await read_pointer_save()
    var booked:Dictionary=before.InternationalPrograms[0]
    var fixture:Dictionary=before.Fixtures.filter(func(f):return f.Id==booked.FixtureId)[0]
    if node("fixture-side")==null and not await click("post-"+str(fixture.Id),true):return
    if not await capture_folio("01-sides.png",node("fixture-side")):return
    if not await click("fixture-side-"+side,true):return
    var signed:=await read_pointer_save()
    var note:Dictionary=signed.PersonalCareer.National
    var team=note.Team.Value if note.Team!=null else null
    if not check(signed.FormatVersion==114 and note.Fixture.Value==fixture.Id and signed.Transactions==before.Transactions and
        team==(fixture.AwayClubId if side=="away" else fixture.HomeClubId if side=="home" else null) and
        signed.History.any(func(h):return h.Id==note.Note.Value and h.RestrictedTo==[]),"Wrong private side or automatic fee"):return
    if not await capture_folio("02-signed.png",node("fixture-side")):return
    if side=="away" and not await click("trip-HomeTicket",true):return
    var paid:=await read_pointer_save()
    if not check(paid.PersonalCareer.Trips.size()==int(side=="away") and (side!="away" or paid.Transactions.back().Amount==-22),"Unexpected fare"):return
    if not await reload_career() or not await click("campaign-advance-week",true):return
    var played:=await read_pointer_save()
    if not await reload_career() or not await click("read-personal-profile",true):return
    var final:=await read_pointer_save()
    var group:Array=final.InternationalPrograms[0].Outcome.Participants
    var roster:Dictionary=final.MatchdayPlans[0].Outcome
    if not check(roster.EligibleRoster==group.size() and roster.LeftBehindIds.is_empty(),"Independent supporter counted as refused"):return
    var stamps:Array=final.PassportStamps.filter(func(s):return s.FixtureId==fixture.Id and s.CharacterId==final.PersonalCareer.CharacterId.Value)
    if not check(final.PersonalCareer.National==note and played.PassportStamps==final.PassportStamps and group.size()==(2 if side=="home" else 1) and
        group.has(final.PersonalCareer.CharacterId.Value)==(side=="home") and stamps.size()==int(side!="neutral") and
        (side!="away" or stamps[0].get("PersonalTripId","")==paid.PersonalCareer.Trips[0].Id.Value) and
        (node("campaign-allegiance") as Label).text.to_lower().contains("red stars"),"Wrong personal attendance or change of club"):return
    if not await capture_folio("03-profile.png",node("profile-side")) or not await click("profile-side-source",true):return
    if not check(current_record()==note.Note.Value,"Wrong journal entry"):return
    if not await capture_folio("04-record.png",node("national-proof")):return
    if side=="away":
        if not await click("national-fare",true) or not check(current_record()==paid.PersonalCareer.Trips[0].BookedId.Value,"Wrong personal ticket"):return
        if not await capture_folio("05-ticket.png",node("career-path-detail")):return
    print("GODOT NATIONAL CHOICE PASS ",root.size," ",choose("EN","RU")," side=",side," group=",group.size()," stamps=",stamps.size()," reload=2 club=1")
    root.close_requested.emit()
