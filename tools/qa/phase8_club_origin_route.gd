extends "phase8_former_homes_route.gd"

# Fresh personal career, a home match and one family day at home.
func run() -> void:
    var dir := "terrace-origin-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == dir and not FileAccess.file_exists(save_path), "Unsafe collection slot"): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "Missing main menu"): return
    await scene_changed
    await process_frame
    var town:=OS.get_cmdline_user_args().has("--town")
    var city:=choose("Saint Petersburg","Санкт-Петербург")
    var reason := 3 if town else 0 if OS.get_cmdline_user_args().has("--hometown") else (1 if OS.get_cmdline_user_args().has("--choice") else 2)
    if not await career_open("Vera Antonova") or not await click("trip-HomeTicket",true):return
    if not check(node("origin-open")==null,"Advance payment is not an admission"):return
    for week in 2:
        if not await click("campaign-advance-week",true):return
    if not await click("read-travel-book",true) or not await click("origin-open",true):return
    if not check(node("origin-reason").item_count==3 and node("origin-save").disabled,
        "An unvisited family or default selection could determine allegiance"):return
    if town:
        if not await click("read-personal-profile",true) or not await click("profile-tab-1",true) or not await earlier():return
        if not await former(0,"2004","2008","Recife","Brazil") or not await former(1,"2011","2018",city,choose("Russia","Россия")):return
        if not await click("self-commit",true):return
    elif not await click("read-day",true) or not await click("act-Family",true):return
    var initial := await read_pointer_save()
    if not await click("read-travel-book",true) or not await click("origin-open",true):return
    var reasons := node("origin-reason") as OptionButton
    if not check(reasons.item_count==(5 if town else 4) and not initial.PersonalCareer.has("Origin"),"Family option absent or imposed"):return
    reasons.select(reason+1)
    reasons.item_selected.emit(reason+1)
    if not await capture_folio("01-memory.png",node("origin-open")):return
    if not await click("origin-save",true):return
    var signed := await read_pointer_save()
    var story: Dictionary=signed.PersonalCareer.Origin
    if not check(signed.FormatVersion>=89 and story.Reason==reason and (story.Visit!=null)==(reason==2) and
        signed.Transactions==initial.Transactions and node("origin-open")==null and
        signed.History.any(func(h):return h.Id==story.Record.Value and h.RestrictedTo==[]),"Unsigned or double-billed memory"):return
    if not await click("origin-source",true) or not check(current_record()==story.Record.Value,"Wrong memory"):return
    if town:
        if not check(signed.FormatVersion==218 and story.FormerTown.Index==1 and city in (node("origin-address") as Label).text,
            "Wrong former address in the signed memory"):return
    if not await capture("02-cities.png"):return
    if town:
        if not await click("origin-page",true) or not check(current_record()==story.FormerTown.Page.Value,"Wrong address page"):return
    if reason==2:
        if not await click("origin-family",true) or not check(current_record()==story.Visit.Value,"Wrong family meeting"):return
    if not await click("read-day",true) or not await click("away-day-AtHome",true):return
    if not await capture_folio("03-day.png",node("away-day-receipt")):return
    for week in 2:
        if not await click("campaign-advance-week",true):return
    if not await click("read-travel-book",true):return
    var home := await read_pointer_save()
    var at_home: Dictionary = home.PersonalCareer.AwayDays[0]
    var owned := func(s):return s.CharacterId==initial.PersonalCareer.CharacterId.Value
    print("Home evidence ",at_home.Result," initial=",initial.PassportStamps.size()," after=",home.PassportStamps.size()," held=",home.PassportStamps.filter(owned).size()," choice=",node("other-follow")!=null)
    if not check(at_home.Result==6 and home.PassportStamps.size()>initial.PassportStamps.size() and
        home.PassportStamps.filter(owned)==initial.PassportStamps.filter(owned) and not home.PersonalCareer.has("OtherClubs") and
        (node("other-follow")!=null)==(reason in [2,3]) and (node("other-town")!=null)==town,"Family day turned into attendance or involuntary support"):return
    if not await capture_folio("04-choice.png",node("origin-source")):return
    if reason in [2,3]:
        if not await click("other-follow",true) or not await click("other-buy",true):return
        var paid := await read_pointer_save()
        var team: Dictionary = paid.PersonalCareer.OtherClubs[0]
        if not check(team.Home==story.Home and team.FamilyStory==story.Record and team.Away==at_home.Outcome and
            paid.PassportStamps==home.PassportStamps and paid.PersonalCareer.Trips.size()==2 and
            paid.Transactions.back().Amount==-75,"Wrong source or fake family stamp"):return
        if not await reload_career() or not await click("read-travel-book",true) or not await click("other-source",true):return
        if not await capture("05-provenance.png") or not await click("other-day",true):return
        if not check(current_record()==at_home.Outcome.Value,"Lost the real day at home"):return
        for week in 4:
            if not await click("campaign-advance-week",true):return
    var closed := await read_pointer_save()
    var person: String=closed.PersonalCareer.CharacterId.Value
    var stamps: Array=closed.PassportStamps.filter(func(s):return s.CharacterId==person)
    if not check(stamps.size()==(2 if reason in [2,3] else 1) and not stamps.any(func(s):return s.FixtureId==at_home.Fixture.Value),
        "Household meeting created a stadium visit"):return
    if not await reload_career() or not await click("read-travel-book",true) or not await click("origin-source",true):return
    if not check(current_record()==story.Record.Value and closed==await read_pointer_save(),"Private origin changed after reload"):return
    if not await click("origin-stamp",true):return
    var focus := root.gui_get_focus_owner()
    if not check(focus!=null and focus.get_meta("fixture_id","")==stamps[0].FixtureId,"Wrong primary ground"):return
    if not await capture("06-stamp.png"):return
    print("GODOT CLUB ORIGIN PASS ",choose("EN","RU")," ",root.size," reason=",reason," stamps=",stamps.size()," at-home=1")
    root.close_requested.emit()
