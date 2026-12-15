extends "phase72_office_route.gd"

var intervals: Array[int] = []
var stamp := 0

func sample_frame() -> void:
    var now := Time.get_ticks_usec()
    if stamp > 0: intervals.append(now - stamp)
    stamp = now

# Native keyboard journey on an isolated copy of the ten-year growth campaign.
# Run with --keyboard --qa-draw --language=ru (or en).
func run() -> void:
    if not check(OS.get_cmdline_user_args().has("--keyboard") and DisplayServer.get_name() != "headless", "Use a native keyboard window"): return
    var source := OS.get_environment("TERRACE_QA_CAREER_SLOT")
    var dir := "terrace-recall-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(source.is_absolute_path() and FileAccess.file_exists(source)
        and save_path.get_base_dir().get_file() == dir and not FileAccess.file_exists(save_path), "Unsafe rehearsal slot"): return
    var checksum := FileAccess.get_sha256(source)
    if not check(DirAccess.make_dir_recursive_absolute(save_path.get_base_dir()) == OK
        and DirAccess.copy_absolute(source, save_path) == OK, "Could not isolate rehearsal"): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "Missing menu"): return
    await scene_changed
    await process_frame
    if not await click(choose("Continue campaign", "Продолжить кампанию")): return
    var deadline := Time.get_ticks_msec() + 60000
    while node("nav-overview") == null and Time.get_ticks_msec() < deadline: await process_frame
    for frame in 15: await process_frame
    var before := read_slot()
    var owner: String = before.SelectedOrganizationId
    if not await click("nav-group", true): return
    var book := node("group-register") as FoldableContainer
    if not check(book != null, "Missing register"): return
    if book.folded:
        book.grab_focus()
        await step(KEY_ENTER)
    if not check(not book.folded, "Enter did not open the register"): return
    for frame in 4: await process_frame
    if not await click("group-register-page-1", true): return
    for frame in 3: await process_frame
    if not await click("office-appoint", true): return
    if not check("Nikita Lebedev" in node("office-contact").text, "Wrong first coordinator"): return
    node("office-appoint").grab_focus()
    await step(KEY_TAB)
    if not check(root.gui_get_focus_owner() == node("office-recall"), "Tab did not reach return to council"): return
    if not await click("office-recall", true): return
    if not check(node("office-recall") == null and choose("Council","Совет") in node("office-contact").text
        and "12" in node("office-forecast").text, "Withdrawal did not restore the council"): return
    if not await show_person("Nikita Lebedev", "01-council.png"): return
    var candidates := node("office-candidates") as OptionButton
    if not check(candidates != null and candidates.item_count == 2, "Expected two eligible coordinators"): return
    candidates.grab_focus()
    await step(KEY_SPACE)
    var popup := candidates.get_popup()
    if not check(popup.visible, "Space did not open the roster"): return
    for pass_no in candidates.item_count:
        if popup.get_focused_item() == 1: break
        await step(KEY_DOWN)
    if not check(popup.get_focused_item() == 1, "Down did not focus the second candidate"): return
    await step(KEY_ENTER)
    await create_timer(0.35).timeout
    if not check("Irina Belova" in candidates.text, "Keyboard did not select the replacement"): return
    if not await click("office-appoint", true): return
    if not check("Irina Belova" in node("office-contact").text
        and choose("Can confirm 13 of 13", "Можно подтвердить 13 из 13") in node("office-forecast").text,
        "Wrong replacement forecast"): return
    if not await show_person("Irina Belova", "02-replacement.png"): return
    if not await click("campaign-save-command", true) or not await reload_career(): return
    var saved := read_slot()
    if not check(before.Transactions == saved.Transactions and before.MatchdayPlans == saved.MatchdayPlans, "Reassignment changed a payment or booking"): return
    if not await click("campaign-advance-week", true): return
    if not await click("campaign-save-command", true) or not await reload_career(): return
    if not await click("campaign-save-command", true): return
    var after := read_slot()
    var logbook: Array = after.History.slice(before.History.size()).filter(func(n): return owner in n.RelatedEntityIds and n.Type in ["RotaAppointed", "RotaWithdrawn", "RotaDelivered"])
    var old := "30000000-0000-0000-0000-000000000005"
    var replacement := "30000000-0000-0000-0000-000000000008"
    if not check(logbook.map(func(n): return n.Type) == ["RotaAppointed","RotaWithdrawn","RotaAppointed","RotaDelivered"]
        and logbook.map(func(n): return n.RelatedEntityIds[1]) == [old,old,replacement,replacement]
        and logbook.all(func(n): return n.RestrictedTo == [owner]) and logbook[3].RelatedEntityIds[3] == logbook[2].Id,
        "An earlier minute changed identity, privacy, or source"): return
    var trip: Dictionary = after.MatchdayPlans.filter(func(p): return p.OrganizationId == owner and p.Outcome != null).back()
    var earlier: Dictionary = before.Organizations.filter(func(o): return o.Id == owner)[0]
    var later: Dictionary = after.Organizations.filter(func(o): return o.Id == owner)[0]
    if not check(trip.Outcome.AttendeeIds.size() == 13 and trip.Outcome.HistoryId == logbook[3].RelatedEntityIds[2]
        and earlier.Cash == later.Cash and trip.Cost == 500
        and FileAccess.get_sha256(source) == checksum, "Wrong journey or source modified"): return
    if not await click("nav-records", true) or not await click("cashbook-archive-index", true): return
    var search := node("archive-search") as LineEdit
    search.text = "no-such-officer-1712"
    search.text_changed.emit(search.text)
    for frame in 4: await process_frame
    var empty := node("archive-records") as ItemList
    if not check(empty.item_count == 1 and not empty.is_item_selectable(0)
        and empty.get_item_text(0) == choose("No records match.", "Ничего не найдено.")
        and not node("archive-open-document").is_visible_in_tree(), "Stale document after a missed search"): return
    if not await capture_folio("03-empty.png", node("archive-desk")): return
    if not await inspect_minute(logbook[1], "Nikita Lebedev", choose("handed the away list", "Список поездки снова"), "04-recall.png"): return
    if not await inspect_minute(logbook[3], "Irina Belova", choose("confirmed the passenger list", "Координатор подтвердил"), "05-delivery.png"): return
    intervals.sort()
    print("OFFICE FRAME n=", intervals.size(), " p50_us=", intervals[ceili(0.5*intervals.size())-1],
        " p95_us=", intervals[ceili(0.95*intervals.size())-1], " max_us=", intervals.back())
    print("GODOT RECALL PASS ", choose("EN", "RU"), " ", after.CurrentDate, " Nikita Lebedev -> Irina Belova")
    root.close_requested.emit()

func show_person(person: String, filename: String) -> bool:
    var roster := node("group-register-members") as ItemList
    roster.grab_focus()
    await step(KEY_HOME)
    for row in roster.item_count:
        if row > 0: await step(KEY_DOWN)
        if roster.get_item_text(row) != person: continue
        for frame in 3: await process_frame
        var labels := node("group-register-profile").find_children("*", "Label", true, false)
        if not check(roster.is_selected(row) and labels.any(func(label): return label.text == person),
            "The record did not follow keyboard selection"): return false
        return await capture_folio(filename, node("group-register-page-1"))
    return check(false, "Missing roster entry " + person)

func inspect_minute(note: Dictionary, person: String, query: String, filename: String) -> bool:
    var field := node("archive-search") as LineEdit
    var rows := node("archive-records") as ItemList
    var page := node("archive-open-document")
    field.grab_focus()
    field.text = query
    field.text_changed.emit(query)
    for frame in 4: await process_frame
    var detail := node("archive-selected-detail") as Label
    if not check(person in detail.text and page.get_meta("history_id") == note.Id.replace("-", ""), "Archive points at another person"): return false
    var timings: Array[float] = []
    stamp = Time.get_ticks_usec()
    process_frame.connect(sample_frame)
    var tick := Time.get_ticks_usec()
    for cycle in 5:
        for target in [rows, page, rows, field]:
            await step(KEY_ESCAPE if target == field or root.gui_get_focus_owner() == page else KEY_ENTER)
            var now := Time.get_ticks_usec()
            timings.append((now - tick) / 1000.0)
            tick = now
            if not check(root.gui_get_focus_owner() == target, "Archive keyboard focus failed at " + target.name): return false
    process_frame.disconnect(sample_frame)
    timings.sort()
    print("OFFICE KEY ",person," n=",timings.size()," p50_ms=",timings[9]," p95_ms=",timings[18]," max_ms=",timings.back())
    return await capture_folio(filename, node("archive-desk"))
