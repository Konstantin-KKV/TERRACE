extends "career_path_route.gd"

# A real failed admission, testimony, reload and independent dated response. All saves use a private profile.
func notice() -> bool:
    if node("access-inquiry") != null and node("access-inquiry").is_visible_in_tree(): return true
    if not await click("nav-world", true): return false
    return await click("world-open-rules", true)

func run() -> void:
    var isolated := "terrace-access-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", isolated)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == isolated and not FileAccess.file_exists(save_path), "Save isolation failed"): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "Startup failed"): return
    await scene_changed
    await process_frame
    if not await click("start-new", true) or not await click("nav-matchday", true): return
    if not await click("matchday-book-on-ticket-home-banner", true) or not await notice(): return
    var style := node("access-climate") as OptionButton
    if not check(style != null and style.selected == 1, "Missing consultation frequency"): return
    if not await click("ownership-follow", true): return
    if not check(node("access-inquiry") != null and node("access-submit") == null, "Premature evidence"): return
    if not await capture("01-notice.png"): return
    if not await click("campaign-advance-fixture", true) or not await notice(): return
    if not await capture("02-report.png") or not await click("access-submit", true): return
    if not check(node("access-submit") == null and node("access-evidence-receipt") != null, "Missing dated report"): return
    for frame in 5: await process_frame
    var first := await read_pointer_save()
    if first.is_empty(): return
    if not check(first.FormatVersion >= 41 and first.ClubTransitions[0].AccessReviews[0].Submissions.size() == 1,
            "Missing saved evidence"): return
    if not await reload_career() or not await notice(): return
    if not check(node("access-submit") == null and node("access-evidence-receipt") != null, "Reload offered duplicate testimony"): return
    for i in 2:
        if not await click("campaign-advance-week", true): return
    if not await notice(): return
    var ruling := find_button("access-ruling", true)
    if not check(ruling != null and not ruling.get_meta("effective"), "Missing transitional period"): return
    var record := str(ruling.get_meta("source"))
    if not await capture("03-decision.png"): return
    for i in 2:
        if not await click("campaign-advance-week", true): return
    if not await notice(): return
    var final := await read_pointer_save()
    if final.is_empty(): return
    var resolved: Dictionary = final.ClubTransitions[0].AccessReviews[0].Decision
    if not check(resolved.Record.Value == record and resolved.Implemented != null and resolved.Indicators.Unserved == 2,
            "Ruling or paid report changed"): return
    if not await reload_career() or not await notice(): return
    ruling = find_button("access-ruling", true)
    if not check(ruling != null and ruling.get_meta("effective") and str(ruling.get_meta("source")) == record, "Missing binding decision"): return
    if not await capture("04-effective.png") or not await click("access-ruling", true): return
    for frame in 5: await process_frame
    if not check(node("archive-open-document").get_meta("history_id","") == record.replace("-",""), "Wrong archived ruling"): return
    if not await capture("05-archive.png"): return
    print("GODOT ACCESS PASS ", choose("EN","RU"), " ",root.size," effective=",resolved.EffectiveOn," record=",record)
    root.close_requested.emit()
