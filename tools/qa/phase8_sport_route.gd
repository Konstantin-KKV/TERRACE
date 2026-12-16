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
    if not await click("sport-date-20260712", true): return
    if not check((node("sport-register") as Button).disabled and text_visible(choose("Complete two", "Пройдите два")),
        "Unqualified entrant could enter the cup"): return
    if not await click("sport-date-20260701", true): return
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
    if not await play_cup(): return
    print("GODOT COURT PASS ", choose("EN", "RU"), " ", root.size, " classes, withdrawal, semifinal, placement, history, save/load")
    root.close_requested.emit()

func play_cup() -> bool:
    if not await click("read-sport", true) or not await click("sport-date-20260712", true): return false
    if not check(node("sport-squad") != null and text_visible("Nikita Lebedev"), "Missing local entrants"): return false
    if not await capture("07-entry.png") or not await click("sport-register", true): return false
    if not await click("campaign-advance-week", true) or not await click("read-sport", true): return false
    if not await click("sport-history", true): return false
    if not check(node("sport-result") != null and node("sport-result").get_meta("cup_place") == 0,
        "Expected semifinals without a premature trophy"): return false
    if not await capture("08-semifinal.png"): return false
    var started := await read_pointer_save()
    var first: Dictionary = started.PersonalCareer.Sport[3]
    if not check(first.Result == COMPLETED and first.Round.Place == 0 and current_record() == first.Record.Value,
        "Wrong semifinal receipt"): return false
    if not await reload_career() or not await click("read-sport", true) or not await click("sport-date-20260719", true): return false
    if not await capture("09-placement-entry.png") or not await click("sport-register", true): return false
    if not await click("campaign-advance-week", true) or not await click("read-sport", true): return false
    if not await click("sport-history", true): return false
    if not await capture("10-table.png"): return false
    var finished := await read_pointer_save()
    var final: Dictionary = finished.PersonalCareer.Sport[4]
    var seat := int(final.Round.Place)
    if not check(node("sport-result") != null and node("sport-table") != null and seat >= 1 and seat <= 4 and
        node("sport-result").get_meta("cup_place") == seat and final.Record.Value == current_record(), "Wrong final table"): return false
    if not await source_payment(str(final.Record.Value), str(final.Charge), "11-final-payment"): return false
    if not await reload_career(): return false
    var restored := await read_pointer_save()
    var fees: Array = restored.Transactions.filter(func(t): return t.Category == "Personal: Municipal court" and t.Amount == -6)
    return check(restored.PersonalCareer.Sport == finished.PersonalCareer.Sport and fees.size() == 2,
        "Bracket or placement charge changed on reload")
