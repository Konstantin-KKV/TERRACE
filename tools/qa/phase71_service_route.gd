extends "career_path_route.gd"

func read_slot() -> Dictionary:
    var data := FileAccess.get_file_as_bytes(save_path)
    if data.size() >= 2 and data[0] == 31 and data[1] == 139:
        data = data.decompress_dynamic(128 * 1024 * 1024, FileAccess.COMPRESSION_GZIP)
    return JSON.parse_string(data.get_string_from_utf8())

func run() -> void:
    var source := OS.get_environment("TERRACE_QA_CAREER_SLOT")
    var dir := "terrace-service-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(source.is_absolute_path() and FileAccess.file_exists(source)
        and save_path.get_base_dir().get_file() == dir and not FileAccess.file_exists(save_path), "Unsafe service slot"): return
    var checksum := FileAccess.get_sha256(source)
    if not check(DirAccess.make_dir_recursive_absolute(save_path.get_base_dir()) == OK
        and DirAccess.copy_absolute(source, save_path) == OK, "Could not isolate service invitation"): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "Missing menu"): return
    await scene_changed
    await process_frame
    if not await click(choose("Continue campaign", "Продолжить кампанию")): return
    var limit := Time.get_ticks_msec() + 60000
    while node("nav-overview") == null and Time.get_ticks_msec() < limit: await process_frame
    var before := read_slot()
    var owner: String = before.SelectedOrganizationId
    var original: Dictionary = before.Organizations.filter(func(o): return o.Id == owner)[0]
    var printing := OS.get_cmdline_user_args().has("--print-booklet")
    if not await click("nav-group", true) or not await click("assembly-open-pending-agenda", true): return
    var agenda := node("assembly-agenda-list") as ItemList
    if not check(agenda != null and agenda.item_count == 1 and agenda.get_item_text(0).contains(
        choose("Years on the terrace","Годы на трибуне")) and text_visible("Matvei Yegorov")
        and text_visible(choose("10 years","10 лет")), "Expected the tenth season of home support"): return
    if not await capture_folio("01-milestone.png",agenda): return
    var choice := "anniversary-print" if printing else "pass-the-work"
    if not await click("service-choice-" + choice,true) or not await click("campaign-save-command",true): return
    if not await reload_career() or not await click("campaign-save-command",true): return
    var state := read_slot()
    var outcomes: Array = state.History.filter(func(h): return h.Type in ["ServicePrinted","ServiceTaught"])
    var trainee: Array = state.Characters.filter(func(c): return c.Name == "Matvei Yegorov")
    var current: Dictionary = state.Organizations.filter(func(o): return o.Id == owner)[0]
    var payments: Array = state.Transactions.filter(func(t): return t.Category=="Anniversary print" and t.Source==owner)
    if not check(outcomes.size()==1 and outcomes[0].Type == ("ServicePrinted" if printing else "ServiceTaught")
        and trainee.size()==1 and trainee[0].Skills.has(0.0) != printing
        and payments.size()==int(printing) and current.Cash == original.Cash - 45 * int(printing)
        and current.LeadershipConfidence<=100 and FileAccess.get_sha256(source)==checksum,
        "Expected exactly one lasting consequence and a balanced account"): return
    if not await click("nav-records", true) or not await click("cashbook-archive-index", true): return
    var field := node("archive-search") as LineEdit
    if not check(field != null and field.is_visible_in_tree(),"Missing archive search"): return
    var term := choose("Printed anniversary booklet","Выпущен юбилейный сборник") if printing else choose("learned CulturalWork","осваивает навык")
    field.grab_focus()
    field.text = term
    field.text_changed.emit(term)
    for frame in 3: await process_frame
    var detail := node("archive-selected-detail") as Label
    if not check(detail != null and term in detail.text, "Wrong archive result"): return
    if not await capture_folio("02-consequence.png",node("archive-desk")): return
    print("GODOT SERVICE PASS ", choose("EN","RU"), " ", choice, " ", state.CurrentDate, " ", detail.text)
    root.close_requested.emit()
