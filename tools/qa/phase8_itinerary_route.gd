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
    var posts := current_scene.find_children("post-*", "Button", true, false)
    if not check(posts.size() >= 2, "Two personal fixtures required"): return
    if not await click_button(posts[0]): return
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
    if not check(pending.FormatVersion >= 48 and pending.PersonalCareer.Trips.size() == 2, "Two receipts required"): return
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
    var owner: String = pending.PersonalCareer.CharacterId.Value
    if not await click("campaign-advance-fixture", true): return
    var halfway := await read_pointer_save()
    if not check(halfway.CurrentDate == "2026-07-18" and halfway.PersonalCareer.Trips[0].Result == 0
        and halfway.PersonalCareer.Trips[1].Result == null, "First fixture outcome missing on "+str(halfway.CurrentDate)): return
    if not await click("campaign-advance-day", true): return
    var stop := await read_pointer_save()
    if not check(stop.CurrentDate == "2026-07-19", "Failed to reach the stopover"): return
    if not await reload_career(): return
    var local_action := find_button(choose("Rest", "Отдохнуть"),false,true)
    if not check(local_action != null and local_action.disabled, "Overnight stop did not hold the day"): return
    if not await capture("04-stop.png"): return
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
    if not check(checksum == FileAccess.get_sha256(source), "Source changed"): return
    print("GODOT ITINERARY PASS ", choose("EN","RU"), " ", root.size, " total=",first.Cost+last.Cost)
    root.close_requested.emit()
