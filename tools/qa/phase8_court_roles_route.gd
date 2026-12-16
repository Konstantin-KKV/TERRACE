extends "phase8_sport_route.gd"

# Native voluntary work path, starting outside all supporter organizations.
func date_button(day: String) -> bool:
    var key := "sport-date-202607" + day
    if find_button(key, true) == null:
        if not await click("sport-roles", true): return false
    return await click(key, true)

func roster_text() -> String:
    var roster := node("sport-attendance") as Label
    return roster.text if roster != null and roster.is_visible_in_tree() else ""

func check_shift(saved: Dictionary, cost: float, title: String) -> bool:
    var shift: Dictionary = saved.PersonalCareer.Sport.back()
    if not check(shift.Result == COMPLETED and shift.Shift.Grade == 1, "Missing first shift in " + title): return false
    var transfers: Array = saved.Transactions.filter(func(t): return t.Id == shift.Charge)
    if not check(transfers.size() == 1 and transfers[0].Amount == -cost, "Incorrect personal contribution"): return false
    if not await click("read-sport", true) or not await click("sport-history", true): return false
    if not check(current_record() == shift.Record.Value and roster_text().contains(choose("Attended", "Пришли")),
        "Wrong attendance receipt for " + title): return false
    if not await capture(title + ".png"): return false
    return await source_payment(str(shift.Record.Value), str(shift.Charge), title + "-cost")

func run() -> void:
    var dir := "terrace-court-roles-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == dir and not FileAccess.file_exists(save_path), "Unsafe court slot"): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "Missing menu"): return
    await scene_changed
    await process_frame
    if not await career_open("Nikita Lebedev") or not await click("read-sport", true): return
    if not await date_button("07"): return
    if not check((node("sport-register") as Button).disabled and roster_text().is_empty(), "Unqualified organizer admitted"): return
    if not await date_button("09"): return
    if not check((node("sport-register") as Button).disabled and text_visible(choose("Attend two football", "Пройдите два занятия")),
        "Missing assistant prerequisites"): return
    if not await capture("01-prerequisite.png"): return
    if not await date_button("01") or not await click("sport-register", true): return
    if not await date_button("07") or not await click("sport-register", true) or not await click("sport-withdraw", true): return
    var cancelled := await read_pointer_save()
    var first: Array = cancelled.PersonalCareer.Sport
    if not check(first.size() == 2 and first[1].Result == WITHDRAWN and first[1].get("Charge") == null, "Withdrawal charged"): return
    if not await date_button("08") or not await click("sport-register", true) or not await click("campaign-advance-week", true): return
    if not await click("read-sport", true) or not await date_button("14"): return
    var original := roster_text()
    if not await click("sport-next-group", true): return
    var picked := roster_text()
    if not check(original != picked and picked.contains("(2)"), "Organizer could not choose another consenting cohort"): return
    if not await capture("02-organizer.png") or not await click("sport-register", true): return
    if not await click("campaign-save-command", true) or not await reload_career(): return
    if not await click("read-sport", true) or not await date_button("14"): return
    if not check(roster_text() == picked, "Organizer roster changed after reload"): return
    if not await click("campaign-advance-week", true): return
    var hosted := await read_pointer_save()
    if not await check_shift(hosted, 6, "03-hosted"): return
    if not await click("career-source-sport", true) or not await date_button("16"): return
    if not await click("sport-next-group", true): return
    if not check(roster_text().contains("(1)"), "Missing confirmed trainee"): return
    if not await capture("04-assistant.png") or not await click("sport-register", true): return
    if not await click("campaign-advance-day", true): return
    var coached := await read_pointer_save()
    if not await check_shift(coached, 3, "05-coached"): return
    if not await reload_career(): return
    var final := await read_pointer_save()
    if not check(final.PersonalCareer.Sport == coached.PersonalCareer.Sport and final.Transactions == coached.Transactions,
        "Role or venue receipts changed after loading"): return
    print("GODOT COURT ROLES PASS ", choose("EN", "RU"), " ", root.size, " refused, withdrew, hosted, assisted, saved")
    root.close_requested.emit()
