extends "career_path_route.gd"

# Run in an isolated native profile. Exercise real controls and saved receipts.
func quote(job: String, cents: int, hours: int, health: int) -> bool:
    var offer := node("work-" + job) as Button
    return check(offer != null and offer.is_visible_in_tree() and offer.get_meta("pay_cents") == cents
        and offer.get_meta("weekday_hours") == hours and offer.get_meta("health_delta") == health,
        "Unexpected work forecast for " + job + " at " + str(cents))

func household() -> void:
    if not check(node("career-household") == null, "Missing opening grace period"): return
    for week in 4:
        if not await click("campaign-advance-week", true): return
    if not await capture_folio("04-household.png", node("career-work-register")): return
    if not await click("act-Housework", true): return
    var snap := await read_pointer_save()
    if not check(snap.PersonalCareer.FirstHouseholdBill == "2026-08-03" and snap.PersonalCareer.Activities.size() == 1,
        "Missing first bill or household task"): return
    if not await reload_career(): return
    if not check((node("act-Housework") as Button).disabled, "Reload offered duplicate household savings"): return
    for week in 4:
        if not await click("campaign-advance-week", true): return
    snap = await read_pointer_save()
    var charges: Array = snap.Transactions.filter(func(t): return t.Category == "Personal: Household essentials")
    if not check(charges.size() == 4 and charges[0].Amount == -20 and charges[3].Amount == -26
        and charges[3].Source == snap.PersonalCareer.CharacterId.Value, "Weekly bill did not respect cash or personal account"): return
    if not await reload_career() or not check(node("career-household-warning") != null, "Shortfall missing on reload"): return
    if russian and not check(not text_visible("Your personal funds"), "Untranslated ticket shortfall"): return
    if not await capture_folio("05-shortfall.png", node("career-work-register")): return
    if not await click("work-FullTime", true) or not await click("act-Housework", true): return
    if not quote("FullTime", 3120, 4, -4): return
    if not await click("campaign-advance-week", true) or not check(node("career-household-warning") == null, "Household recovery failed"): return
    if not await capture_folio("06-recovery.png", node("career-work-register")): return
    print("GODOT HOUSEHOLD PASS ", choose("EN", "RU"), " grace, home care, reload, personal bill, shortfall, recovery")
    root.close_requested.emit()

func run() -> void:
    var dir := "terrace-pay-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == dir and not FileAccess.file_exists(save_path), "Unsafe payroll slot"): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "Missing main menu"): return
    await scene_changed
    await process_frame
    if not await career_open("Aida Karimova"): return
    if not quote("PartTime", 3000, 7, 3) or not quote("FullTime", 5200, 4, -8): return
    if not await capture_folio("01-opening.png", node("career-work-register")): return
    if not await click("work-Unemployed", true): return
    if OS.get_cmdline_user_args().has("--household"):
        await household()
        return
    if not quote("Unemployed", 0, 10, 3) or not check((node("work-FullTime") as Button).disabled, "Two shifts in a day"): return
    for day in 4:
        if not await click("campaign-advance-day", true): return
    if not quote("FullTime", 0, 4, 3) or not await click("work-FullTime", true): return
    var snapshot := await read_pointer_save()
    if not check(snapshot.get("FormatVersion") == 32 and snapshot.PersonalCareer.WorkChanges.size() == 2, "Missing shifts"): return
    if not await reload_career() or not quote("FullTime", 0, 4, 3): return
    if not await capture_folio("02-sunday.png", node("career-work-register")): return
    if not await click("campaign-advance-day", true) or not quote("FullTime", 5200, 4, -8): return
    if not await click("campaign-advance-week", true): return
    snapshot = await read_pointer_save()
    var pay: Array = snapshot.Transactions.filter(func(t): return t.Category == "Personal: Weekly pay")
    if not check(pay.size() == 1 and pay[0].Amount == 52 and pay[0].Date == "2026-07-13"
        and pay[0].Destination == snapshot.PersonalCareer.CharacterId.Value, "Weekly pay missing or retroactive"): return
    if not await capture_folio("03-paid.png", node("career-work-register")): return
    print("GODOT PERSONAL PAY PASS ", choose("EN", "RU"), " switch, reload, previous weekdays, personal receipt")
    root.close_requested.emit()
