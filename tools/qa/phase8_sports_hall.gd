extends "career_path_route.gd"

# Numeric CourtResult discriminants in the saved career.
const COMPLETED := 0
const WITHDRAWN := 1

# A real private career from the menu, without group privileges or a supplied save.
func run() -> void:
    var dir := "terrace-hall-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == dir and not FileAccess.file_exists(save_path), "Unsafe court slot"): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "Missing main menu"): return
    await scene_changed
    await process_frame
    if not await career_open("Nikita Lebedev") or not await click("read-sport", true): return
    if not await click("sport-hall", true): return
    if not check(node("sport-skill-Boxing") != null and node("sport-skill-Wrestling") != null
        and node("sport-skill-Judo") != null, "Missing discipline profile"): return
    if not await capture("01-options.png"): return
    var date := ""
    for item in current_scene.find_children("sport-date-*","Button",true,false):
        if item.get_meta("available",false):
            date = str(item.name)
            break
    if not check(date != "", "No open class"): return
    if not await click(date,true): return
    if not check((node("sport-register") as Button).disabled, "Booking without consent"): return
    if not await click("sport-consent",true) or not await capture("02-consent.png"): return
    if not await click("sport-consent",true): return
    if not check((node("sport-register") as Button).disabled,"Revocation left booking enabled"): return
    if not await click("sport-consent",true) or not await click("sport-register",true): return
    var held := await read_pointer_save()
    var terms: Dictionary = held.PersonalCareer.Sport[0].Hall
    if not check(held.FormatVersion == 254 and terms.PriorVisits == 0 and not terms.ReturningOnly
        and held.Transactions.all(func(t): return t.Category != "Personal: Municipal court"), "Precharge or invented experience"): return
    if not await reload_career() or not await click("read-sport",true): return
    if node("sport-skill-Boxing") == null and not await click("sport-hall",true): return
    if not await click(date,true) or not await capture("03-held.png"): return
    if OS.get_cmdline_user_args().has("--withdraw"):
        if not await click("sport-withdraw",true): return
        var cancelled := await read_pointer_save()
        if not check(cancelled.PersonalCareer.Sport[0].Result == WITHDRAWN and cancelled.Transactions == held.Transactions,
            "Charged a cancelled session"): return
        if not await click("sport-hall",true) or not await click("sport-date-20260701",true): return
        if not check(not (node("sport-register") as Button).disabled and node("sport-consent") == null,
            "Did not release the pitch after hall withdrawal"): return
        if not await capture("04-released.png"): return
    else:
        if not await click("campaign-advance-week",true): return
        if date.right(2).to_int() > 8 and not await click("campaign-advance-week",true): return
        if not await click("read-sport",true) or not await click("sport-history",true): return
        var done := await read_pointer_save()
        var receipt: Dictionary = done.PersonalCareer.Sport[0]
        if not check(receipt.Result == COMPLETED and receipt.Hall == terms and node("sport-hall-terms") != null
            and current_record() == receipt.Record.Value, "Missing settled hall record"): return
        if not await capture("04-skill.png") or not await source_payment(receipt.Record.Value,str(receipt.Charge),"05-fee"): return
        if not await click("career-source-sport",true) or not await capture("06-return.png"): return
        if not check(node("sport-skill-Judo") != null, "History returned to football"): return
        if not await reload_career(): return
        var restored := await read_pointer_save()
        var fees: Array = restored.Transactions.filter(func(t): return t.Category == "Personal: Municipal court")
        if not check(restored.PersonalCareer.Sport == done.PersonalCareer.Sport and fees.size() == 1
            and fees[0].Id == receipt.Charge, "Replayed payment or changed evidence"): return
    print("GODOT SPORTS HALL PASS ",choose("EN","RU")," ",root.size," ",date," ",terms)
    root.close_requested.emit()
