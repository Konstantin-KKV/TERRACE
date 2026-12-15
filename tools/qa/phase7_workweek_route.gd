extends "career_path_route.gd"

# Supply a press-50.json career-horizon checkpoint via TERRACE_QA_CAREER_SLOT.
# The fixture stays intact, including when it predates the working-week rules.
func run() -> void:
    var source := OS.get_environment("TERRACE_QA_CAREER_SLOT")
    var dir := "terrace-workweek-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(source.is_absolute_path() and FileAccess.file_exists(source)
        and save_path.get_base_dir().get_file() == dir and not FileAccess.file_exists(save_path), "Isolated slot required"): return
    var checksum := FileAccess.get_sha256(source)
    if not check(DirAccess.make_dir_recursive_absolute(save_path.get_base_dir()) == OK
        and DirAccess.copy_absolute(source, save_path) == OK, "Could not isolate checkpoint"): return
    var args := OS.get_cmdline_user_args()
    russian = args.has("--language=ru")
    var cook := args.has("--cook")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "Missing menu"): return
    await scene_changed
    await process_frame
    if not await click(choose("Continue campaign", "Продолжить кампанию")): return
    var deadline := Time.get_ticks_msec() + 60000
    while node("read-day") == null and Time.get_ticks_msec() < deadline: await process_frame
    if args.has("--family-sundays"):
        await sunday_visits(source, checksum)
        return
    if args.has("--family-visit") or args.has("--family-chores"):
        await family_recovery(source, checksum, args.has("--family-visit"))
        return
    if not await click("read-day", true) or not await click("act-Volunteer", true): return
    var terms := (node("career-household") as Label).text
    if not check(choose("prepared meal", "готовый ужин") in (node("work-PartTime") as Button).tooltip_text
        and choose("extra work after a shift", "нагрузка после смены") in terms
        and node("work-PartTime").get_meta("health_delta") == -7, "Wrong late-career forecast " + terms): return
    if not await capture_folio("01-busy-week.png", node("career-work-register")): return
    if OS.get_cmdline_user_args().has("--film"):
        for frame in 76: await process_frame
    if cook:
        if not await click("campaign-advance-day", true): return
        if not await click("act-Housework", true) or not await click("act-Rest", true): return
        if not check(node("work-PartTime").get_meta("health_delta") == 1
            and choose("meal prepared at home", "ужин приготовлен дома") in (node("career-household") as Label).text,
            "Cooking or rest did not update the forecast"): return
        if not await capture_folio("02-rested.png", node("career-work-register")): return
        if OS.get_cmdline_user_args().has("--film"):
            for frame in 76: await process_frame
    if not await click("campaign-save-command", true) or not await reload_career(): return
    if not await click("campaign-advance-week", true): return
    if not await click("campaign-save-command", true): return
    var data := FileAccess.get_file_as_bytes(save_path)
    if data.size() > 2 and data[0] == 31 and data[1] == 139:
        data = data.decompress_dynamic(128 * 1024 * 1024, FileAccess.COMPRESSION_GZIP)
    var snapshot: Dictionary = JSON.parse_string(data.get_string_from_utf8())
    if not check(not snapshot.is_empty(), "Missing saved ledger"): return
    var bills: Array = snapshot.Transactions.filter(func(t): return t.Date == "2076-07-06" and t.Category == "Personal: Household essentials")
    if not check(bills.size() == 1 and bills[0].Amount == (-20 if cook else -30.5)
        and bills[0].Source == snapshot.PersonalCareer.CharacterId.Value and FileAccess.get_sha256(source) == checksum,
        "Unexpected receipt or changed source"): return
    if not await reload_career(): return
    print("GODOT PHASE7 WORKWEEK PASS ", choose("EN", "RU"), " 2076 meal and rest=", cook, " paid=", bills[0].Amount)
    root.close_requested.emit()

# Both runs start at the genuine family-support floor in seed 99 recovery-50.
# Spend the same three hours per week. Compare the support, the bill and the
# personal debit, with no change to employment or group control.
func read_family_slot() -> Dictionary:
    var data := FileAccess.get_file_as_bytes(save_path)
    if data.size() > 2 and data[0] == 31 and data[1] == 139:
        data = data.decompress_dynamic(128 * 1024 * 1024, FileAccess.COMPRESSION_GZIP)
    return JSON.parse_string(data.get_string_from_utf8())

func family_recovery(source: String, checksum: String, visit: bool) -> void:
    var start := read_family_slot()
    if not check(start.CurrentDate == "2076-07-01" and start.PersonalCareer.FamilySupport == 0,
        "Expected an exhausted household on 1 July 2076"): return
    var player: String = start.PersonalCareer.CharacterId.Value
    if not await click("read-day", true): return
    if not await capture_folio("01-before.png", node("career-work-register")): return
    for week in 4:
        if not await click("act-Family" if visit else "act-Housework", true): return
        if not await click("campaign-advance-week", true): return
        if week == 1:
            if not await click("campaign-save-command", true) or not await reload_career(): return
            if not await click("read-day", true): return
    if not await capture_folio("02-after.png", node("career-work-register")): return
    if not await click("campaign-save-command", true) or not await reload_career(): return
    if not await click("campaign-save-command", true): return
    var end := read_family_slot()
    var bills := 0
    var spent := 0.0
    var fees := 0
    for tx in end.Transactions.slice(start.Transactions.size()):
        if tx.Category == "Personal: Household essentials":
            bills += 1
            if not check(tx.Amount == (-27 if visit else -20) and tx.Source == player, "Wrong bill or payer"): return
            spent -= tx.Amount
        if tx.Category == "Personal: Spend time with family":
            fees += 1
            if not check(tx.Amount == -5 and tx.Source == player, "Wrong visit fee"): return
            spent -= tx.Amount
    var hours := 0
    for act in end.PersonalCareer.Activities.slice(start.PersonalCareer.Activities.size()):
        hours += int(act.Hours)
    var support: int = end.PersonalCareer.FamilySupport
    if not check(end.CurrentDate == "2076-07-29" and hours == 12 and bills == 4 and fees == (4 if visit else 0)
        and support == (60 if visit else 20) and end.PersonalCareer.IsPersonalMode and end.PersonalCareer.CharacterId.Value == player
        and FileAccess.get_sha256(source) == checksum, "Household path changed %s %d %d %d %d" % [end.CurrentDate,hours,bills,fees,support]): return
    print("GODOT FAMILY RECOVERY PASS ",choose("EN","RU"), " 2076-07-29 hours=",hours," support=",support," household+visits=",spent)
    root.close_requested.emit()

# Same seed 99 recovery slot as the manual visit control. Reserve four
# Sundays with one input, reload midway and check fees.
func sunday_visits(source: String, checksum: String) -> void:
    var start := read_family_slot()
    if not check(start.CurrentDate == "2076-07-01" and start.PersonalCareer.FamilySupport == 0,
        "Expected an exhausted household on 1 July 2076"): return
    if not await click("read-day", true) or not await click("act-FamilySundays", true): return
    if not await click("campaign-save-command", true): return
    var reserved := read_family_slot()
    if not check(reserved.PersonalCareer.FamilySupport == 0 and reserved.PersonalCareer.Activities.size() == start.PersonalCareer.Activities.size() + 1,
        "Advance reservation credited an unearned visit"): return
    for week in 4:
        var status := node("career-family-sundays") as Label
        var offer := node("act-FamilySundays") as Button
        if not check(offer != null and offer.disabled and status != null and choose("Family visits paid", "Встречи с семьёй оплачены") in status.text,
            "Missing booked dates or available duplicate booking"): return
        if week == 0 and not await capture_folio("01-reserved.png", status): return
        if not await click("campaign-advance-week", true): return
        if week == 1:
            if not await click("campaign-save-command", true) or not await reload_career(): return
            if not check(read_family_slot().PersonalCareer.FamilySupport == 30, "Two visits should have settled"): return
            if not await click("read-day", true): return
    if not check(node("career-family-sundays") == null and not (node("act-FamilySundays") as Button).disabled,
        "The four-week reservation did not expire"): return
    if not await capture_folio("02-complete.png", node("act-FamilySundays")): return
    if not await click("campaign-save-command", true) or not await reload_career(): return
    if not await click("campaign-save-command", true): return
    var end := read_family_slot()
    var bills := 0
    var charges := 0
    for tx in end.Transactions.slice(start.Transactions.size()):
        if tx.Category == "Personal: Household essentials":
            bills += 1
            if not check(tx.Amount == -27 and tx.Source == start.PersonalCareer.CharacterId.Value, "Wrong household bill"): return
        if tx.Category == "Personal: Four family Sundays":
            charges += 1
            if not check(tx.Amount == -20 and tx.Source == start.PersonalCareer.CharacterId.Value, "Wrong plan fee"): return
        if not check(tx.Category != "Personal: Spend time with family", "Charged twice for a visit"): return
    var hours := 0
    var dates := []
    for act in end.PersonalCareer.Activities.slice(start.PersonalCareer.Activities.size()):
        hours += int(act.Hours)
        if int(act.Kind) == 1: dates.append(act.On)
    if not check(end.CurrentDate == "2076-07-29" and dates == ["2076-07-05", "2076-07-12", "2076-07-19", "2076-07-26"]
        and hours == 13 and bills == 4 and charges == 1 and end.PersonalCareer.FamilySupport == 60
        and end.PersonalCareer.CharacterId.Value == start.PersonalCareer.CharacterId.Value and end.PersonalCareer.IsPersonalMode
        and FileAccess.get_sha256(source) == checksum, "Sunday plan did not survive reload"): return
    print("GODOT SUNDAYS PASS ", choose("EN", "RU"), " 2076-07-29 hours=13 support=60 household+visits=128")
    root.close_requested.emit()
