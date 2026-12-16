extends "career_path_route.gd"

# Isolated live career. Only the two start selectors use scripted selection.
# Every time, activity, contract, save and reload button receives native input.
func hold_view(file: String) -> bool:
    if not await capture(file + ".png"): return false
    print("OPENING CUE ", Engine.get_process_frames(), " ", file)
    if OS.get_cmdline_user_args().has("--film"):
        for i in 84: await process_frame
    return true

func run() -> void:
    var dir := "terrace-opening-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == dir and not FileAccess.file_exists(save_path), "Isolated slot required"): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    var stress := OS.get_cmdline_user_args().has("--carer")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "Missing menu"): return
    await scene_changed
    await process_frame
    if not await click(choose("New campaign", "Новая кампания")) or not await click("campaign-career-mode", true): return
    var candidates := node("career-candidate") as OptionButton
    for i in candidates.item_count:
        if candidates.get_item_text(i).begins_with("Nikita Lebedev"):
            candidates.select(i)
            candidates.item_selected.emit(i)
            break
    for i in 5: await process_frame
    var options := node("career-opening") as OptionButton
    if not check(options != null and options.item_count == 3, "Missing career paths"): return
    var selected := 2 if stress else 1
    options.select(selected)
    options.item_selected.emit(selected)
    for i in 6: await process_frame
    for row in node("campaign-game-date").get_children():
        if row is Label and row.visible:
            var text: String = row.text.to_upper() if row.uppercase else row.text
            var required: float = row.get_theme_font("font").get_string_size(text, HORIZONTAL_ALIGNMENT_LEFT, -1, row.get_theme_font_size("font_size")).x
            print("DATE FIT ", text, " width=",row.size.x, " needs=",required)
            if not check(row.size.x + 1 >= required, "Calendar year or day clipped on career entry"): return
    if not await hold_view("01-terms"): return
    if not await click(choose("Begin as ", "Начать за: ") + "Nikita Lebedev"): return
    var first := await read_pointer_save()
    if not check(first.FormatVersion == 39 and first.PersonalCareer.Opening == selected, "Opening not recorded"): return
    var actor: String = first.PersonalCareer.CharacterId.Value
    var deposits: Array = first.Transactions.filter(func(t): return t.Category == "Personal: Starting savings")
    if not check(deposits.size() == 1 and deposits[0].Amount == (130 if stress else 48) and deposits[0].Destination == actor, "Wrong opening balance"): return
    if OS.get_cmdline_user_args().has("--keep-opening"):
        var destination := OS.get_environment("TERRACE_CAPTURE_DIR").path_join("trainee.json")
        if not check(destination.is_absolute_path() and not FileAccess.file_exists(destination)
            and DirAccess.copy_absolute(save_path,destination)==OK,"Expected a fresh playtest slot"):return
    if not await hold_view("02-week"): return
    if stress:
        if not await click("work-Unemployed",true): return
        if not await hold_view("03-no-shifts"): return
        for i in 8:
            if not await click("campaign-advance-week",true): return
        var failure := await read_pointer_save()
        var bills: Array = failure.Transactions.filter(func(t): return t.Category == "Personal: Household essentials")
        if not check(bills.size() == 4 and bills[-1].Amount == -25 and bills[-1].Source == actor and node("career-household-warning") != null, "Missing real household shortage"): return
        if not await hold_view("04-shortfall"): return
        if not await reload_career() or not await click("work-FullTime",true) or not await click("act-Housework",true): return
        if not await hold_view("05-recovery-plan"): return
        if not await click("campaign-advance-week",true): return
        if not check(node("career-household-warning") == null, "Recovery did not clear shortfall"): return
    else:
        for i in 3:
            if i > 0 and not await click("campaign-advance-day",true): return
            if not await click("act-Study",true): return
        if not await hold_view("03-qualified"): return
        if not await click("campaign-advance-week",true): return
        var enrolled := await read_pointer_save()
        if not check(enrolled.PersonalCareer.EducationSessions == 3, "Course incomplete"): return
        if not await reload_career(): return
        for i in 8:
            if not await click("campaign-advance-week",true): return
        if not check(node("work-PartTime").get_meta("pay_cents") == 3600, "Post-placement wage missing"): return
    var after := await read_pointer_save()
    var pay: Array = after.Transactions.filter(func(t): return t.Category == "Personal: Weekly pay" and t.Destination == actor)
    if not check(not pay.is_empty() and pay[-1].Amount == (31.2 if stress else 30.4), "Wrong first mixed pay period"): return
    if not await reload_career() or not await hold_view("06-reopened"): return
    var final := await read_pointer_save()
    if not check(final.Transactions == after.Transactions and final.PersonalCareer == after.PersonalCareer, "Reload mutated personal state"): return
    print("GODOT OPENING PASS ",choose("EN","RU"), " profile=",selected," week=",pay[-1].Amount)
    root.close_requested.emit()
