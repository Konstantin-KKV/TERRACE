extends "veteran_career_route.gd"

# Use the untouched seed-99 press-1 for an editorial career or recovery-1 with --room/--near.
# Every run uses a private, randomly named copy, including the second fork of one lease.
func open_fold(key: String) -> bool:
    var fold := node(key) as FoldableContainer
    if not check(fold != null and fold.is_visible_in_tree(),"Missing section " + key): return false
    fold.folded = false
    for i in 4: await process_frame
    return true

func pin_goal(goal: int) -> bool:
    if not await click("read-career-path",true): return false
    var picker := node("career-direction-picker") as OptionButton
    if not check(picker != null,"Missing direction"): return false
    picker.select(goal)
    picker.item_selected.emit(goal)
    await process_frame
    if not await click("career-direction-save",true): return false
    if not await open_fold("career-recognition"): return false
    var note := node("career-direction-note") as Label
    var role := node("career-office-fact") as Label
    if not check(note != null and not note.text.is_empty() and role != null and
        role.text == choose("No leadership office.","Руководящих должностей нет."),"Unexpected office or empty direction"): return false
    return await capture_folio("01-direction.png",node("career-path"))

func edit_issue(before: Dictionary) -> bool:
    if not await click("read-duties",true): return false
    var picker := node("career-duty-kind") as OptionButton
    picker.select(1)
    picker.item_selected.emit(1)
    await process_frame
    if not check(node("career-duty-experience") != null,"Earlier issues did not shorten editing"): return false
    var title := node("career-duty-title") as LineEdit
    var copy := node("career-duty-copy") as TextEdit
    title.text = choose("After the last train","После последней электрички")
    title.text_changed.emit(title.text)
    copy.text = choose("The platform clock was slow. We printed the return timetable on the back of every ticket.",
        "Часы на платформе отставали. Расписание обратных поездов напечатали на обороте каждого билета.")
    copy.text_changed.emit()
    await process_frame
    if not await capture_folio("02-editing.png",node("duty-EditIssue")): return false
    if not await click("career-duty-print",true): return false
    if not await click("campaign-save-command",true) or not await reload_career(): return false
    if not await click("read-career-path",true) or not await click("career-path-Groups",true): return false
    if not await click("career-read-issue",true): return false
    if not await capture_folio("03-signed.png",node("career-issue-title")): return false
    var after := read_veteran()
    var c: Dictionary = after.PersonalCareer
    var group: Dictionary = after.Organizations.filter(func(g): return g.Id == after.SelectedOrganizationId)[0]
    var duty: Dictionary = c.Duties[-1]
    return check(c.Duties.size() == before.PersonalCareer.Duties.size()+1 and duty.Kind == 1 and duty.Hours == 2
        and after.FanzineIssues[-1].Id.Value == duty.Subject and group.LeaderId != c.CharacterId.Value
        and after.Transactions.size() == before.Transactions.size()+1 and c.Aims[-1].Aim == 5,
        "An issue needs one group payment, two hours and a distinct editor")

func try_housing(before: Dictionary, near: bool) -> bool:
    if not await click("read-day",true) or not await open_fold("career-lease"): return false
    if not await capture_folio("02-contract.png",node("career-work-register")): return false
    var label := "NearWork" if near else "SharedRoom"
    if not await click("career-lease-" + label,true): return false
    if not await click("campaign-save-command",true) or not await reload_career(): return false
    if not await click("campaign-advance-week",true) or not await click("campaign-save-command",true): return false
    if not await reload_career() or not await click("read-day",true): return false
    if not check(node("career-lease-receipt") != null and node("career-lease") == null,"Second lease offered"): return false
    if not await capture_folio("03-paid.png",node("career-work-register")): return false
    if not await click("read-career-path",true) or not await click("career-path-Life",true): return false
    var after := read_veteran()
    var c: Dictionary = after.PersonalCareer
    var bills: Array = after.Transactions.filter(func(t): return t.Date > before.CurrentDate and t.Category == "Personal: Household essentials")
    var notes: Array = after.History.filter(func(h): return h.Type == "PersonalRoomLease" and h.Date == before.CurrentDate)
    if not check(c.Leases.size() == before.PersonalCareer.Leases.size()+1 and c.Leases[-1].Kind == int(near)
        and bills.size() == 1 and notes.size() == 1 and notes[0].Id == c.Leases[-1].Record.Value
        and c.Aims[-1].Aim == 1,"Missing or duplicate lease or payment"): return false
    print("HOUSING CHARGE ",label," ",bills[0].Date," ",bills[0].Amount)
    return await capture_folio("04-history.png",node("career-path"))

func run() -> void:
    var source := OS.get_environment("TERRACE_QA_CAREER_SLOT")
    var dir := "terrace-standing-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(source.is_absolute_path() and FileAccess.file_exists(source)
        and save_path.get_base_dir().get_file() == dir and not FileAccess.file_exists(save_path),"Unsafe career source"): return
    var checksum := FileAccess.get_sha256(source)
    if not check(DirAccess.make_dir_recursive_absolute(save_path.get_base_dir()) == OK
        and DirAccess.copy_absolute(source,save_path) == OK,"Career copy failed"): return
    var before := read_veteran()
    var args := OS.get_cmdline_user_args()
    var housing := args.has("--room") or args.has("--near")
    russian = args.has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK,"Missing menu"): return
    await scene_changed
    await process_frame
    if not await click(choose("Continue campaign","Продолжить кампанию")): return
    var limit := Time.get_ticks_msec()+30000
    while node("read-membership") == null and Time.get_ticks_msec()<limit: await process_frame
    if not await pin_goal(1 if housing else 5): return
    if housing:
        if not await try_housing(before,args.has("--near")): return
    elif not await edit_issue(before): return
    if not check(FileAccess.get_sha256(source)==checksum,"Source changed"): return
    print("GODOT CAREER STANDING PASS ",choose("EN","RU")," ","housing" if housing else "editor")
    root.close_requested.emit()
