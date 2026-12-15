extends "career_path_route.gd"

# A real private decision before the NPC ticket deadline. Do not write to a player slot.
func run() -> void:
    var isolated := "terrace-private-away-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", isolated)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == isolated and not FileAccess.file_exists(save_path), "Save isolation failed"): return
    var args := OS.get_cmdline_user_args()
    russian = args.has("--language=ru")
    var shift := args.has("--shift")
    var family := args.has("--family")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "Startup failed"): return
    await scene_changed
    await process_frame
    if not await career_open("Aida Karimova"): return
    for i in 4: await process_frame
    var posts := current_scene.find_children("post-*", "Button", true, false)
    if not check(posts.size() >= 2, "Two personal fixtures required"): return
    if not await click_button(posts[1]): return
    if not await capture_folio("01-options.png",node("career-fixture-page")): return
    var key := "StationShift" if shift else ("AtHome" if family else "WithGroup")
    if not await click("away-day-" + key, true, true): return
    var pending := await read_pointer_save()
    var who: String = pending.PersonalCareer.CharacterId.Value
    if not check(pending.FormatVersion == 38 and pending.PersonalCareer.AwayDays.size() == 1
        and pending.PersonalCareer.AwayDays[0].Day == "2026-07-24" and pending.PersonalCareer.AwayDays[0].Result == null
        and pending.PersonalCareer.Trips.is_empty() and pending.MatchdayPlans.is_empty(), "Personal choice paid or booked too early"): return
    if not await reload_career(): return
    posts = current_scene.find_children("post-*", "Button", true, false)
    if not await click_button(posts[1]): return
    if not check(node("away-day-receipt") != null and find_button("trip-AwayRail",true) == null, "Duplicate booking possible"): return
    if not await capture_folio("02-reload.png", node("career-fixture-page")): return
    for i in 2:
        if not await click("campaign-advance-fixture", true): return
    var status := node("campaign-status") as Label
    var notice := choose("Station shift completed", "Смена на вокзале отработана") if shift else (
        choose("Spent the day with family", "День с семьёй") if family else choose("Travelled with the group", "Выезд с группой состоялся"))
    if not check(status != null and notice in status.text and (not shift or "+10" in status.text), "Missing settlement feedback"): return
    var settled := await read_pointer_save()
    var day: Dictionary = settled.PersonalCareer.AwayDays[0]
    var expected := 5 if shift else (6 if family else 0)
    if not check(settled.CurrentDate == "2026-07-24" and day.Result == expected and day.Outcome != null,
        "Expected settlement on 24 July. Got " + str(settled.CurrentDate) + " outcome " + str(day.Result)): return
    var wages: Array = settled.Transactions.filter(func(t): return t.Category == "Personal: Station shift")
    var stamps: Array = settled.PassportStamps.filter(func(s): return s.CharacterId == who and s.FixtureId == day.Fixture.Value)
    if not check((not shift and wages.is_empty()) or (shift and wages.size() == 1 and wages[0].Amount == 10
        and wages[0].Destination == who and wages[0].Id == day.Wage), "Unexpected shift payment"): return
    if not check(stamps.size() == (1 if expected == 0 else 0), "Unexpected group attendance"): return
    if not await reload_career() or not await click("read-career-path",true): return
    if not await click("career-path-" + ("Matches" if expected == 0 else "Life"), true): return
    var list := node("career-path-events") as ItemList
    list.grab_focus()
    await step(KEY_HOME)
    for i in mini(list.item_count, 8):
        if current_record() == day.Outcome.Value: break
        await step(KEY_DOWN)
    if not check(current_record() == day.Outcome.Value, "Missing dated outcome in My story"): return
    if not await capture_folio("03-journal.png",node("career-path-detail")): return
    if shift and not await source_payment(day.Outcome.Value, day.Wage, "04-wage"): return
    var after := await read_pointer_save()
    if not check(after.Transactions == settled.Transactions and after.PersonalCareer.AwayDays == settled.PersonalCareer.AwayDays,
        "Reload or navigation changed the payment or outcome"): return
    print("GODOT PERSONAL AWAY PASS ", choose("EN","RU"), " ", key, " stamps=", stamps.size(), " shifts=", wages.size())
    root.close_requested.emit()
