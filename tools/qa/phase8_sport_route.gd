extends "career_path_route.gd"

# Numeric CourtResult discriminants in the saved career.
const COMPLETED := 0
const WITHDRAWN := 1

# A real private career from the menu, without group privileges or a supplied save.
func run() -> void:
    var dir := "terrace-court-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == dir and not FileAccess.file_exists(save_path), "Unsafe court slot"): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "Missing main menu"): return
    await scene_changed
    await process_frame
    if not await career_open("Nikita Lebedev") or not await click("read-sport", true): return
    if not await capture("01-calendar.png"): return
    if not check(text_visible(choose("Football skill", "Навык игры")), "Missing localized profile"): return
    if not await click("sport-register", true) or not await capture("02-attended.png"): return
    var first := await read_pointer_save()
    if not check(first.get("FormatVersion", 0) >= 54 and first.PersonalCareer.Sport.size() == 1, "Missing court state"): return
    var receipt: Dictionary = first.PersonalCareer.Sport[0]
    var event := str(receipt.Record.Value)
    if not check(receipt.Result == COMPLETED and first.PersonalCareer.Health == 75
        and text_visible(choose("Fatigue 18", "Усталость 18")), "Wrong football result, fatigue or health"): return
    if not await click("sport-history", true): return
    if not check(current_record() == event, "History opened another class"): return
    if not await source_payment(event, str(receipt.Charge), "03-payment"): return
    if not await click("career-source-sport", true) or not await return_to_entry(event): return
    if not await click("read-day", true): return
    if not check(text_visible(choose("Amateur football", "Любительский футбол")), "Missing hours on workday"): return
    if not await click("read-sport", true) or not await click("sport-date-20260706", true): return
    if not await click("sport-register", true) or not await capture("04-held.png"): return
    var held := await read_pointer_save()
    if not check(held.PersonalCareer.Sport.size() == 2 and held.Transactions == first.Transactions, "Precharged a place"): return
    if not await reload_career() or not await click("read-sport", true): return
    if not await click("sport-date-20260706", true) or not await click("sport-withdraw", true): return
    if not await capture("05-released.png"): return
    var cancelled := await read_pointer_save()
    if not check(cancelled.PersonalCareer.Sport[1].Result == WITHDRAWN and cancelled.Transactions == first.Transactions,
        "Cancellation did not release a place at zero cost"): return
    if not await click("sport-date-20260708", true) or not await click("sport-register", true): return
    if not await click("campaign-advance-week", true): return
    if not await click("read-sport", true) or not await capture("06-return.png"): return
    var settled := await read_pointer_save()
    if not await reload_career(): return
    var restored := await read_pointer_save()
    var charges: Array = restored.Transactions.filter(func(t): return t.Category == "Personal: Municipal court")
    if not check(restored.PersonalCareer.Sport == settled.PersonalCareer.Sport and restored.PersonalCareer.Sport.size() == 3
        and restored.PersonalCareer.Sport[2].Result == COMPLETED and charges.size() == 2 and charges[0].Amount == -8
        and charges[1].Amount == -8 and charges[0].Id != charges[1].Id, "Repeated fee or missing attendance after reload"): return
    print("GODOT COURT PASS ", choose("EN", "RU"), " ", root.size, " two attendance fees, free withdrawal, history, save/load")
    root.close_requested.emit()
