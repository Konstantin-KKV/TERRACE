extends "career_path_route.gd"

# Fresh personal career, two real admissions against the same team, then a different away end.
func run() -> void:
    var dir := "terrace-other-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == dir and not FileAccess.file_exists(save_path), "Unsafe collection slot"): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "Missing main menu"): return
    await scene_changed
    await process_frame
    if not await career_open("Nikita Lebedev") or not await click("trip-HomeTicket", true): return
    var cancel := OS.get_cmdline_user_args().has("--return-ticket")
    for week in 2:
        if not await click("campaign-advance-week",true): return
    if not check(node("other-follow") == null,"One visit cannot grant a second club"): return
    if not await click("trip-AwayRail",true): return
    for week in 2:
        if not await click("campaign-advance-week",true): return
    if not await click("read-travel-book",true): return
    if not await capture_folio("01-ground.png",node("other-team")): return
    var before := await read_pointer_save()
    if not check(not before.PersonalCareer.has("OtherClubs") and before.PersonalCareer.Trips.size()==2,
        "An away ticket changed the player's allegiance"): return
    if not await click("other-follow",true): return
    if not await capture_folio("02-choice.png",node("other-team")): return
    var team := node("other-team") as Label
    if not check(team.size.x > 150 and team.get_line_count() <= 2,"Collapsed second-club title"): return
    var choice := await read_pointer_save()
    var entry: Dictionary = choice.PersonalCareer.OtherClubs[0]
    if not check(choice.FormatVersion >= 87 and choice.Transactions == before.Transactions and
        choice.PassportStamps == before.PassportStamps and entry.Home != entry.Away and entry.Primary != entry.Other and
        choice.History.any(func(h): return h.Id == entry.Record.Value and h.RestrictedTo == []),
        "Affiliation changed the budget, prior visits or private scope"): return
    if not await click("other-buy",true): return
    var booked := await read_pointer_save()
    var trip: Dictionary = booked.PersonalCareer.Trips[2]
    if not check(trip.OtherSide == entry.Record and trip.Cost == 75 and trip.Hours == 4 and booked.Transactions.back().Amount == -75
        and booked.Transactions.back().Id == trip.TransactionId and node("other-buy")==null,
        "Ticket was disconnected, duplicated or mispriced"): return
    if not await reload_career() or not await click("read-travel-book",true): return
    if not await capture_folio("03-ticket.png",node("other-team")): return
    if not check(node("other-paid")!=null and node("other-pause")==null,"Ticket lost after load"): return
    if cancel:
        if not await click("other-return",true) or not await click("other-return-confirm",true): return
        var returned := await read_pointer_save()
        if not check(returned.Transactions.back().Amount==60 and node("other-return")==null,"Missing refund"): return
        if not await capture_folio("04-return.png",node("other-team")): return
    if not await click("journal-back",true): return
    for week in 4:
        if not await click("campaign-advance-week",true): return
    if not await click("read-travel-book",true): return
    if not await capture_folio("05-visit.png",node("other-team")): return
    if not await click("other-pause",true): return
    var closed := await read_pointer_save()
    var career: Dictionary = closed.PersonalCareer
    var stamps: Array = closed.PassportStamps.filter(func(s):return s.CharacterId == career.CharacterId.Value)
    if not check(stamps.size()==(2 if cancel else 3) and career.Reputation==before.PersonalCareer.Reputation and
        career.Trips[2].Result==(5 if cancel else 0) and career.OtherClubs.size()==2 and
        career.OtherClubs[1].Prior == entry.Record and career.OtherClubs[1].Response == 1 and
        (cancel or stamps.back().PersonalTripId == trip.Id.Value), "Mismatch in attendance, influence or chronology"): return
    if not await reload_career() or not await click("read-travel-book",true): return
    if not await capture_folio("06-pause.png",node("other-team")): return
    if not await click("other-source",true): return
    if not check(current_record()==career.OtherClubs[1].Record.Value and closed==await read_pointer_save(),
        "Private record or restored data changed"): return
    if not await capture("07-proof.png"): return
    for i in 2:
        if not await click(["other-home","other-away"][i],true): return
        var target := root.gui_get_focus_owner()
        if not check(target!=null and target.get_meta("fixture_id","")==stamps[i].FixtureId,
            "The original stamp was replaced or the wrong source was selected"): return
        if not await return_to_entry(career.OtherClubs[1].Record.Value): return
    if not await click("other-prior",true) or not check(current_record()==entry.Record.Value,"Missing first declaration"): return
    print("GODOT SECOND CLUB PASS ",choose("EN","RU")," ",root.size," stamps=",stamps.size()," debit=75 refund=",60 if cancel else 0," diary=2")
    root.close_requested.emit()
