extends "phase72_office_route.gd"

# --capacity uses a paid full-party booking with a skilled coordinator already serving.
func run() -> void:
    var source := OS.get_environment("TERRACE_QA_CAREER_SLOT")
    var dir := "terrace-balance-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(source.is_absolute_path() and FileAccess.file_exists(source)
        and save_path.get_base_dir().get_file() == dir and not FileAccess.file_exists(save_path), "Unsafe decision slot"): return
    var checksum := FileAccess.get_sha256(source)
    if not check(DirAccess.make_dir_recursive_absolute(save_path.get_base_dir()) == OK
        and DirAccess.copy_absolute(source, save_path) == OK, "Could not isolate decision"): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "Missing menu"): return
    await scene_changed
    await process_frame
    if not await click(choose("Continue campaign", "Продолжить кампанию")): return
    var limit := Time.get_ticks_msec() + 60000
    while node("nav-overview") == null and Time.get_ticks_msec() < limit: await process_frame
    var before := read_slot()
    if not await capacity(before): return
    if not check(FileAccess.get_sha256(source) == checksum,"Source slot changed"): return
    print("GODOT BALANCE PASS ",choose("EN","RU"), " ",before.CurrentDate, " ",root.size)
    root.close_requested.emit()

func capacity(before: Dictionary) -> bool:
    var owner: String = before.SelectedOrganizationId
    var original: Dictionary = before.Organizations.filter(func(o): return o.Id == owner)[0]
    var pending: Dictionary = before.MatchdayPlans.filter(func(p): return p.OrganizationId == owner and p.get("Outcome") == null and p.get("Cancellation") == null).back()
    if not await click("nav-group", true): return false
    var register := node("group-register") as FoldableContainer
    if not check(register != null,"Missing register"): return false
    register.folded = false
    for frame in 4: await process_frame
    if not await click("group-register-page-1",true): return false
    for frame in 3: await process_frame
    var preview := node("office-forecast") as Label
    if not check(preview != null and node("office-work") != null and node("office-receipt") != null,
        "Missing crew forecast or paid receipt"): return false
    var confirmed := int(preview.get_meta("confirmed"))
    var held := mini(int(pending.Capacity),int(preview.get_meta("eligible")))
    var council := int(preview.get_meta("council"))
    if not check(council < confirmed and confirmed < held, "Need a real staffed but unresolved trip"): return false
    if not await capture_folio("01-register.png",node("office-composition")): return false
    if not await click("nav-matchday",true): return false
    for frame in 4: await process_frame
    var party := node("travel-party") as Label
    if not check(party != null and party.is_visible_in_tree() and str(confirmed) in party.text, "No passenger preview"): return false
    if not await capture_folio("02-booking.png",party): return false
    if not await click("campaign-advance-week",true) or not await click("campaign-save-command",true): return false
    if not await reload_career() or not await click("campaign-save-command",true): return false
    var after := read_slot()
    var group: Dictionary = after.Organizations.filter(func(o): return o.Id == owner)[0]
    var visit: Dictionary = after.MatchdayPlans.filter(func(p): return p.Id == pending.Id)[0].Outcome
    var evidence: Array = after.History.filter(func(h): return visit.HistoryId in h.RelatedEntityIds)
    var miss: Array = evidence.filter(func(h): return h.Type == "RotaUncovered")
    var worked: Array = evidence.filter(func(h): return h.Type == "RotaDelivered")
    if not check(group.Cash == original.Cash and worked.size() == 1 and miss.size() == 1
        and visit.AttendeeIds.size() == confirmed and worked[0].RelatedEntityIds[1] in visit.AttendeeIds
        and miss[0].RelatedEntityIds.size() - 2 == held - confirmed, "Delivered work, shortage or payment mismatch"): return false
    if not await click("nav-records", true) or not await click("cashbook-archive-index", true): return false
    var search := node("archive-search") as LineEdit
    var term := choose("Paid places went unused","Не удалось подтвердить")
    search.text = term
    search.text_changed.emit(term)
    for frame in 5: await process_frame
    var detail := node("archive-selected-detail") as Label
    if not check(detail != null and term in detail.text, "Missing shortage in archive"): return false
    print("CAPACITY ", council," -> ",confirmed," of ",held," cash ",group.Cash," ",detail.text)
    return await capture_folio("03-shortfall.png",node("archive-desk"))
