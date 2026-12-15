extends "career_path_route.gd"

func read_slot() -> Dictionary:
    var data := FileAccess.get_file_as_bytes(save_path)
    if data.size() >= 2 and data[0] == 31 and data[1] == 139:
        data = data.decompress_dynamic(128 * 1024 * 1024, FileAccess.COMPRESSION_GZIP)
    return JSON.parse_string(data.get_string_from_utf8())

func run() -> void:
    var source := OS.get_environment("TERRACE_QA_CAREER_SLOT")
    var dir := "terrace-office-" + Crypto.new().generate_random_bytes(12).hex_encode()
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
    var owner: String = before.SelectedOrganizationId
    var original: Dictionary = before.Organizations.filter(func(o): return o.Id == owner)[0]
    var election := OS.get_cmdline_user_args().has("--handover")
    var unstaffed := OS.get_cmdline_user_args().has("--unstaffed")
    var previous := count_type(before,owner,"LeadershipSuccession" if election else "RotaUncovered" if unstaffed else "RotaDelivered")
    if OS.get_cmdline_user_args().has("--passengers"):
        if not await click("nav-matchday", true): return
        for frame in 4: await process_frame
        var party := node("travel-party") as Label
        if not check(party != null and party.is_visible_in_tree() and choose("12 of 13", "12 из 13") in party.text,
            "The paid passenger forecast must exclude an unconfirmed seat"): return
        if not await capture_folio("00-passengers.png",party): return
    if not await click("nav-group", true): return
    var summary := node("assembly-group-summary") as Label
    var people: int = original.Members.values().filter(func(role): return role < 7).size()
    if not check(summary != null and (choose("Members: ", "Участников: ") + str(people) + " ·") in summary.text,
        "Council membership includes past members"): return
    if election:
        if not await click("assembly-open-pending-agenda", true): return
        var agenda := node("assembly-agenda-list") as ItemList
        if not check(original.LeaderId == null and agenda != null and agenda.item_count >= 1, "Missing office vacancy"): return
        if not await capture_folio("01-vacancy.png",agenda): return
        if not await click("leadership-choice-elect-successor", true): return
    else:
        var register := node("group-register") as FoldableContainer
        if not check(register != null,"Missing register"): return
        register.folded = false
        for frame in 4: await process_frame
        if not await click("group-register-page-1",true): return
        for frame in 3: await process_frame
        var button := node("office-appoint")
        if not check(button != null and button.size.y < 80 and node("office-forecast").text.contains("12"), "Control height or initial estimate"): return
        if not await capture_folio("01-workload.png",node("office-composition")): return
        if not unstaffed:
            if not await click("office-appoint",true): return
            if not await capture_folio("02-appointed.png",node("office-composition")): return
            if not check(node("office-recall").size.y < 80 and node("office-forecast").text.contains("13") and "Nikita" in node("office-contact").text, "Active assignment or seat projection changed"): return
        if not await click("campaign-save-command",true) or not await reload_career(): return
        var assigned := read_slot()
        var then: Dictionary = assigned.Organizations.filter(func(o): return o.Id == owner)[0]
        if not check(assigned.Transactions == before.Transactions and original.Cash == then.Cash and
            count_type(assigned,owner,"RotaAppointed") == count_type(before,owner,"RotaAppointed") + int(not unstaffed),
            "A work order must leave bookings, dues and treasury alone"): return
        if not await click("campaign-advance-week",true): return
    if not await click("campaign-save-command",true) or not await reload_career(): return
    if not await click("campaign-save-command",true): return
    var state := read_slot()
    var current: Dictionary = state.Organizations.filter(func(o): return o.Id == owner)[0]
    var kind := "LeadershipSuccession" if election else "RotaUncovered" if unstaffed else "RotaDelivered"
    if not check(count_type(state,owner,kind) == previous + 1 and FileAccess.get_sha256(source) == checksum,
        "Expected exactly one more " + kind + " at " + state.CurrentDate): return
    if election:
        if not check(current.LeaderId != null, "Vote did not fill vacancy"): return
    else:
        var plan: Dictionary = state.MatchdayPlans.filter(func(p): return p.OrganizationId==owner and p.Outcome!=null).back()
        print("OFFICE TRIP ",plan.Outcome.AttendeeIds.size()," paid ",plan.Cost," remaining ",current.Cash)
        if not check(plan.Outcome.AttendeeIds.size() == (12 if unstaffed else 13) and original.Cash == current.Cash, "Wrong passengers or duplicate charge"): return
    if not await click("nav-records", true) or not await click("cashbook-archive-index", true): return
    var field := node("archive-search") as LineEdit
    if not check(field != null and field.is_visible_in_tree(),"Missing archive search"): return
    var term := choose("succeeded to leadership","Новый руководитель") if election else choose("Paid places went unused","Не удалось подтвердить") if unstaffed else choose("confirmed the passenger list","Координатор подтвердил")
    field.grab_focus()
    field.text = term
    field.text_changed.emit(term)
    for frame in 4: await process_frame
    var detail := node("archive-selected-detail") as Label
    if not check(detail != null and term in detail.text, "Wrong archive result for " + term + " · " + str(detail.text if detail!=null else "")): return
    if not await capture_folio("03-consequence.png",node("archive-desk")): return
    print("GODOT OFFICE PASS ",choose("EN","RU"), " ",kind," ",state.CurrentDate, " ",detail.text)
    root.close_requested.emit()

func count_type(state: Dictionary, owner: String, kind: String) -> int:
    return state.History.filter(func(h): return h.Type == kind and owner in h.RelatedEntityIds).size()
