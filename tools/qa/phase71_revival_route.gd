extends "career_path_route.gd"

func read_slot() -> Dictionary:
    var data := FileAccess.get_file_as_bytes(save_path)
    if data.size() >= 2 and data[0] == 31 and data[1] == 139:
        data = data.decompress_dynamic(128 * 1024 * 1024, FileAccess.COMPRESSION_GZIP)
    return JSON.parse_string(data.get_string_from_utf8())

func run() -> void:
    var source := OS.get_environment("TERRACE_QA_CAREER_SLOT")
    var dir := "terrace-revival-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(source.is_absolute_path() and FileAccess.file_exists(source)
        and save_path.get_base_dir().get_file() == dir and not FileAccess.file_exists(save_path), "Unsafe revival slot"): return
    var checksum := FileAccess.get_sha256(source)
    if not check(DirAccess.make_dir_recursive_absolute(save_path.get_base_dir()) == OK
        and DirAccess.copy_absolute(source, save_path) == OK, "Could not isolate closed association"): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "Missing menu"): return
    await scene_changed
    await process_frame
    if not await click(choose("Continue campaign", "Продолжить кампанию")): return
    var limit := Time.get_ticks_msec() + 60000
    while node("nav-overview") == null and Time.get_ticks_msec() < limit: await process_frame
    var archived := read_slot()
    var owner: String = archived.SelectedOrganizationId
    var prior: Array = archived.History.filter(func(h): return h.Type == "OrganizationDissolved" and h.RelatedEntityIds[0] == owner)
    if not check(prior.size() == 1, "Use the rebuild-5.json checkpoint"): return
    var cash: float = archived.Organizations.filter(func(o): return o.Id == owner)[0].Cash
    if not await click("nav-overview", true): return
    var label := choose("Reconvene the association", "Созвать группу")
    if not await capture("01-closed.png"): return
    for week in 3:
        if find_button(label,false,true) != null: break
        if not await click("campaign-advance-week", true): return
    var offer := find_button(label,false,true)
    if not check(offer != null, "Missing reconvene action after intake"): return
    if not await capture_folio("02-meeting.png",offer) or not await click(label,false,true): return
    if not await click("campaign-save-command",true) or not await reload_career(): return
    if not await click("campaign-save-command",true): return
    var state := read_slot()
    var receipts: Array = state.History.filter(func(h): return h.Type == "OrganizationRevived" and h.RelatedEntityIds[0] == owner)
    var selected: Dictionary = state.Organizations.filter(func(o): return o.Id == owner)[0]
    if not check(receipts.size()==1 and receipts[0].RelatedEntityIds[1] == prior[0].Id
        and receipts[0].RelatedEntityIds.size() >= 6 and selected.Cash == cash and selected.LeaderId != null
        and owner == state.SelectedOrganizationId and checksum == FileAccess.get_sha256(source),
        "Reopening changed treasury, selection or evidence"): return
    if not await capture("03-revived.png"): return
    print("GODOT REVIVAL PASS ", choose("EN","RU"), " ", state.CurrentDate, " ", selected.Name, " ", selected.Cash)
    root.close_requested.emit()
