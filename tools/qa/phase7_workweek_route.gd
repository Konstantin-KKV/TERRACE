extends "career_path_route.gd"

# Supply a press-50.json career-horizon checkpoint via TERRACE_QA_CAREER_SLOT.
# The fixture stays intact, including when it predates the working-week rules.
func run() -> void:
    var source := OS.get_environment("TERRACE_QA_CAREER_SLOT")
    var dir := "terrace-workweek-" + Crypto.new().generate_random_bytes(12).hex_encode()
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
    var cook := args.has("--cook")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "Missing menu"): return
    await scene_changed
    await process_frame
    if not await click(choose("Continue campaign", "Продолжить кампанию")): return
    var deadline := Time.get_ticks_msec() + 60000
    while node("read-day") == null and Time.get_ticks_msec() < deadline: await process_frame
    if not await click("read-day", true) or not await click("act-Volunteer", true): return
    var terms := (node("career-household") as Label).text
    if not check(choose("prepared meal", "готовый ужин") in (node("work-PartTime") as Button).tooltip_text
        and choose("extra work after a shift", "нагрузка после смены") in terms
        and node("work-PartTime").get_meta("health_delta") == -7, "Wrong late-career forecast " + terms): return
    if not await capture_folio("01-busy-week.png", node("career-work-register")): return
    if OS.get_cmdline_user_args().has("--film"):
        for frame in 76: await process_frame
    if cook:
        if not await click("campaign-advance-day", true): return
        if not await click("act-Housework", true) or not await click("act-Rest", true): return
        if not check(node("work-PartTime").get_meta("health_delta") == 1
            and choose("meal prepared at home", "ужин приготовлен дома") in (node("career-household") as Label).text,
            "Cooking or rest did not update the forecast"): return
        if not await capture_folio("02-rested.png", node("career-work-register")): return
        if OS.get_cmdline_user_args().has("--film"):
            for frame in 76: await process_frame
    if not await click("campaign-save-command", true) or not await reload_career(): return
    if not await click("campaign-advance-week", true): return
    if not await click("campaign-save-command", true): return
    var data := FileAccess.get_file_as_bytes(save_path)
    if data.size() > 2 and data[0] == 31 and data[1] == 139:
        data = data.decompress_dynamic(128 * 1024 * 1024, FileAccess.COMPRESSION_GZIP)
    var snapshot: Dictionary = JSON.parse_string(data.get_string_from_utf8())
    if not check(not snapshot.is_empty(), "Missing saved ledger"): return
    var bills: Array = snapshot.Transactions.filter(func(t): return t.Date == "2076-07-06" and t.Category == "Personal: Household essentials")
    if not check(bills.size() == 1 and bills[0].Amount == (-20 if cook else -30.5)
        and bills[0].Source == snapshot.PersonalCareer.CharacterId.Value and FileAccess.get_sha256(source) == checksum,
        "Unexpected receipt or changed source"): return
    if not await reload_career(): return
    print("GODOT PHASE7 WORKWEEK PASS ", choose("EN", "RU"), " 2076 meal and rest=", cook, " paid=", bills[0].Amount)
    root.close_requested.emit()
