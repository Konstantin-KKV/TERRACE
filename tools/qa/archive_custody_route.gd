extends "career_path_route.gd"

# --archive-custody-slot enters a booked gathering in an existing 25-year career.
# Optional --oral checks the free apprenticeship. --film holds key frames.
func hold() -> void:
    if OS.get_cmdline_user_args().has("--film"):
        for frame in 64: await process_frame

func slot() -> Dictionary:
    var data := FileAccess.get_file_as_bytes(save_path)
    if data.size() >= 2 and data[0] == 31 and data[1] == 139:
        data = data.decompress_dynamic(128 * 1024 * 1024, FileAccess.COMPRESSION_GZIP)
    return JSON.parse_string(data.get_string_from_utf8())

func result_journal() -> bool:
    if not await click("campaign-decision-journal", true): return false
    var menu := (node("campaign-decision-journal") as MenuButton).get_popup()
    for i in menu.item_count:
        var index := menu.get_focused_item()
        if index >= 0 and choose("Programme handover", "Передача программки") in menu.get_item_text(index):
            await hold()
            await step(KEY_ENTER)
            await create_timer(0.35).timeout
            return true
        await step(KEY_DOWN)
    return check(false, "Missing programme in the decision journal")

func run() -> void:
    var source := OS.get_environment("TERRACE_CUSTODY_SLOT")
    var dir := "terrace-custody-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(source.is_absolute_path() and FileAccess.file_exists(source)
        and save_path.get_base_dir().get_file() == dir and not FileAccess.file_exists(save_path), "Unsafe custody slot"): return
    var checksum := FileAccess.get_sha256(source)
    if not check(DirAccess.make_dir_recursive_absolute(save_path.get_base_dir()) == OK
        and DirAccess.copy_absolute(source, save_path) == OK, "Could not isolate council offer"): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    var oral := OS.get_cmdline_user_args().has("--oral")
    var choice := "oral-apprenticeship" if oral else "make-facsimile"
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "Missing menu"): return
    await scene_changed
    await process_frame
    if not await click(choose("Continue campaign", "Продолжить кампанию")): return
    var limit := Time.get_ticks_msec() + 45000
    while Time.get_ticks_msec() < limit:
        var status := node("campaign-status") as Label
        if status != null and status.text == choose("Campaign loaded.", "Кампания загружена."): break
        await process_frame
    await hold()
    if not await click("nav-group", true) or not await click("assembly-open-pending-agenda", true): return
    var agenda := node("assembly-agenda-list") as ItemList
    if not check(agenda != null and agenda.item_count == 1 and choose("old programme", "программку") in agenda.get_item_text(0)
        and text_visible(choose("Printing is non-refundable","Деньги за печать")), "Missing archive choice or risk"): return
    for option in ["keep-filed","make-facsimile","oral-apprenticeship"]:
        var button := find_button("custody-choice-" + option, true)
        if not check(button != null and not button.disabled and node("campaign-scroll").get_global_rect().encloses(button.get_global_rect()),
            "Unavailable or hidden transfer " + option): return
    if not await capture("01-programme.png"): return
    await hold()
    if not await click("custody-choice-" + choice,true) or not await click("campaign-save-command",true): return
    var paid := slot()
    var offers: Array = paid.TriggeredEvents.filter(func(e): return e.DefinitionId == "archive-custody-v1")
    if not check(offers.size() == 1 and offers[0].SelectedChoiceId == choice
        and paid.Transactions.filter(func(t): return t.Category == "Programme facsimile" and t.Amount == -35).size() == (0 if oral else 1),
        "Incorrect answer or charge"): return
    if not await reload_career(): return
    for week in 3:
        if not await click("campaign-advance-week",true): return
    if not await result_journal(): return
    var detail := node("archive-open-document")
    if not check(detail != null and detail.is_visible_in_tree(), "Missing outcome in archive"): return
    var archive_id := str(detail.get_meta("history_id", ""))
    var target := node("archive-selected-detail").get_global_rect()
    if not check(node("campaign-scroll").get_global_rect().encloses(target), "Outcome offscreen " + str(target)): return
    if not await capture("02-handover.png"): return
    await hold()
    var original := node("archive-open-original")
    var discovery: Array = paid.History.filter(func(h): return h.Type == "ArchiveWitnessFound" and h.Id == offers[0].TriggeringHistoryId)
    if not check(original != null and discovery.size() == 1 and original.get_meta("object_id") == discovery[0].RelatedEntityIds[1],
        "The archive does not link to the original programme"): return
    if not await click("archive-open-original",true): return
    var items := node("museum-list") as ItemList
    if not check(items != null and items.get_selected_items().size() == 1
        and items.get_item_metadata(items.get_selected_items()[0]) == discovery[0].RelatedEntityIds[1],
        "A different accession was selected"): return
    for frame in 6: await process_frame
    var viewport := node("campaign-scroll").get_global_rect()
    if not check(viewport.encloses(node("museum-title").get_global_rect())
        and viewport.encloses(node("museum-accessioned").get_global_rect())
        and viewport.encloses(node("museum-provenance").get_global_rect()),
        "Original source is below the fold"): return
    if not await capture("03-original.png"): return
    print("GODOT ARCHIVE ORIGINAL PASS ",discovery[0].RelatedEntityIds[1])
    await hold()
    if not await click("campaign-save-command",true) or not await reload_career(): return
    var state := slot()
    var result: Array = state.History.filter(func(h): return h.Type == "ArchiveSkillPassed" and h.RelatedEntityIds[0] == offers[0].Id)
    var learner: Array = state.Characters.filter(func(c): return c.Id == offers[0].EligibleCharacterIds[1])
    if not check(result.size() == 1 and result[0].Id.replace("-", "") == archive_id
        and learner.size() == 1 and (5.0 if oral else 0.0) in learner[0].Skills
        and FileAccess.get_sha256(source) == checksum, "Journal did not open the skill transfer, or save changed"): return
    print("GODOT ARCHIVE CUSTODY PASS ", choose("EN", "RU"), " ", choice, " ", result[0].Date, " ", learner[0].Name)
    root.close_requested.emit()
