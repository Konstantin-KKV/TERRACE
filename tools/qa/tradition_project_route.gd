extends "career_path_route.gd"

# Supply a fresh --tradition-project-slot via TERRACE_QA_TRADITION_SLOT.
# Each run copies the open offer, preserving the original and the player's profile.
func run() -> void:
    var source := OS.get_environment("TERRACE_QA_TRADITION_SLOT")
    var dir := "terrace-project-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(source.is_absolute_path() and FileAccess.file_exists(source)
        and save_path.get_base_dir().get_file() == dir and not FileAccess.file_exists(save_path), "Unsafe project slot"): return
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
        choose("After the second story evening","После второго вечера историй"))
        and text_visible(choose("No refund","деньги не вернутся")) and text_visible("Aida Karimova")
        and text_visible("Mikhail Orlov"), "Missing proposal, participants or risk"): return
    var window := node("campaign-scroll").get_global_rect()
    for action in ["keep-reserve","depot-drive","five-a-side"]:
        var target := node("project-choice-" + action)
        if not check(target != null and window.encloses(target.get_global_rect()),
            "The agenda did not reveal the choice " + action): return
    if not await capture("01-project.png"): return
    var choice := "five-a-side" if OS.get_cmdline_user_args().has("--cup") else "depot-drive"
    if not await click("project-choice-" + choice,true) or not await click("campaign-save-command",true): return
    var charged: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(save_path))
    var events: Array = charged.CommunityEvents
    var booked: Dictionary = events.back()
    if not check(events.size() == 3 and booked.EventDate == "2026-07-19" and booked.Outcome == null
        and booked.Cost == (65 if choice == "five-a-side" else 60), "Wrong booking terms"): return
    if not await reload_career(): return
    for week in 2:
        if not await click("campaign-advance-week",true): return
    if not await click("campaign-save-command",true) or not await reload_career(): return
    var final: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(save_path))
    var receipt: Dictionary = final.CommunityEvents.back()
    if not check(receipt.Id == booked.Id and receipt.Outcome.Result == 1
        and final.Transactions.filter(func(t): return t.Id == booked.TransactionId).size() == 1
        and final.Collectibles.filter(func(c): return c.SourceEventId == booked.Id).size() == 1
        and final.TriggeredEvents.filter(func(e): return e.DefinitionId == "tradition-project-v1" and e.SelectedChoiceId == choice).size() == 1
        and FileAccess.get_sha256(source) == checksum, "Missing outcome, duplicated payment or changed source"): return
    print("GODOT TRADITION PROJECT PASS ", choose("EN", "RU"), " ", choice, " ", booked.Cost, " impact ", receipt.Outcome.Impact)
    root.close_requested.emit()
