extends "career_path_route.gd"

func run() -> void:
    var source := OS.get_environment("TERRACE_DISTANCE_FIXTURE")
    var dir := "terrace-private-fare-" + Crypto.new().generate_random_bytes(12).hex_encode()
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
    if not await capture_folio("01-regional.png", node("career-fixture-page")): return
    if not check(node("trip-AwayRail") != null and not node("trip-AwayRail").disabled, "Short rail route not eligible"): return
    posts = current_scene.find_children("post-*", "Button", true, false)
    if not await click_button(posts[1]): return
    if not await capture_folio("02-far.png",node("career-fixture-page")): return
    var practice := node("career-away-practice") as Label
    if not check(practice != null and practice.text.contains("615") and node("trip-AwayRail").disabled, "Long route failed to consume time"): return
    var signup := find_button("away-day-WithGroup", true, true)
    if not check(signup != null and signup.text.contains("21"), "Full journey time missing"): return
    var group := args.has("--group")
    if group:
        if not await click("away-day-WithGroup", true, true): return
    elif not await click("trip-AwayExpress", true): return
    for frame in 6: await process_frame
    var pending := await read_pointer_save()
    if pending.is_empty(): return
    if group:
        var entry: Dictionary = pending.PersonalCareer.AwayDays[0]
        var hours: Dictionary = entry.Journey
        if not check(pending.FormatVersion >= 46 and hours.Outward == 7 and hours.Matchday == 10 and hours.Return == 4
            and pending.PersonalCareer.Trips.is_empty(), "Incorrect group hours or personal charge"): return
    else:
        var booked: Dictionary = pending.PersonalCareer.Trips[0]
        if not check(booked.Hours == 9 and booked.Cost > 120 and booked.Result == null, "Wrong expense or hours"): return
    if not await reload_career(): return
    var again := current_scene.find_children("post-*", "Button", true, false)
    if not await click_button(again[1]): return
    if group and not check(node("away-day-hours") != null, "Missing travel breakdown"): return
    if not await capture_folio("03-receipt.png", node("career-fixture-page")): return
    if not check(checksum == FileAccess.get_sha256(source), "Source changed"): return
    print("GODOT CITY PASS ", choose("EN","RU"), " ", root.size, " group=", group)
    root.close_requested.emit()
