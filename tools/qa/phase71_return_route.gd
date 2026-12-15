extends "career_path_route.gd"

# Supply a fresh --return-slot via TERRACE_QA_RETURN_SLOT.
# Each run copies the open offer, preserving the original and the player's profile.
func run() -> void:
    var source := OS.get_environment("TERRACE_QA_RETURN_SLOT")
    var dir := "terrace-return-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(source.is_absolute_path() and FileAccess.file_exists(source)
        and save_path.get_base_dir().get_file() == dir and not FileAccess.file_exists(save_path), "Unsafe return slot"): return
    var checksum := FileAccess.get_sha256(source)
    if not check(DirAccess.make_dir_recursive_absolute(save_path.get_base_dir()) == OK
        and DirAccess.copy_absolute(source, save_path) == OK, "Could not isolate council offer"): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "Missing menu"): return
    await scene_changed
    await process_frame
    if not await click(choose("Continue campaign", "Продолжить кампанию")): return
    var limit := Time.get_ticks_msec() + 20000
    while node("nav-group") == null and Time.get_ticks_msec() < limit: await process_frame
    if not await click("nav-group", true) or not await click("assembly-open-pending-agenda", true): return
    var agenda := node("assembly-agenda-list") as ItemList
    if not check(agenda != null and agenda.item_count == 1 and agenda.get_item_text(0).contains(
        choose("Two on the road","Двое на выезде")) and text_visible("Aida Karimova") and text_visible("Mikhail Orlov"),
        "Missing invitation or participants"): return
    var practice := not OS.get_cmdline_user_args().has("--partners")
    var choice := "lead-route" if practice else "keep-pair"
    if not await capture_folio("01-invitation.png",agenda): return
    if not await click("return-choice-" + choice,true) or not await click("campaign-save-command",true): return
    if not await reload_career(): return
    for week in (6 if practice else 2):
        if not await click("campaign-advance-week",true): return
    if not await click("campaign-save-command",true) or not await reload_career(): return
    var state: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(save_path))
    var outcomes: Array = state.History.filter(func(h): return h.Type in ["StandPairTrained","StandPairCloser","StandPairMissed"])
    var trainee: Array = state.Characters.filter(func(c): return c.Name == "Aida Karimova")
    if not check(outcomes.size() == 1 and outcomes[0].Type == ("StandPairTrained" if practice else "StandPairCloser")
        and outcomes[0].Date == state.CurrentDate and trainee.size() == 1 and trainee[0].Skills.has(1.0) == practice
        and FileAccess.get_sha256(source) == checksum,"Receipt or skill inconsistent with the answer"): return
    if not await click("nav-records", true) or not await click("cashbook-archive-index", true): return
    var field := node("archive-search") as LineEdit
    if not check(field != null and field.is_visible_in_tree(),"Missing archive search"): return
    var term := choose("learnt logistics","Новый навык «логистика»") if practice else choose("agreed to work together again","решили работать вместе")
    field.grab_focus()
    field.text = term
    field.text_changed.emit(term)
    for frame in 3: await process_frame
    var detail := node("archive-selected-detail") as Label
    if not check(detail != null and term in detail.text and "Aida Karimova" in detail.text, "Wrong archive result"): return
    if not await capture_folio("02-result.png",node("archive-desk")): return
    print("GODOT RETURN PASS ", choose("EN","RU"), " ", choice, " ", state.CurrentDate, " ", detail.text)
    root.close_requested.emit()
