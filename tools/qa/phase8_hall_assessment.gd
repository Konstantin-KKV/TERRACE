extends "phase8_platform_route.gd"

func contribution(before:Dictionary)->bool:
    var date := ""
    var expected := -1
    for flag in OS.get_cmdline_user_args():
        if flag.begins_with("--date="): date = flag.trim_prefix("--date=")
        if flag.begins_with("--decision="): expected = int(flag.trim_prefix("--decision="))
    if not check(date.length() == 8 and expected in [0,1,2],"Missing verified trial argument"):return false
    if not await click("read-sport",true) or not await click("sport-hall",true):return false
    if not await click("sport-date-"+date,true):return false
    var risk := platform_control("sport-assessment-risk")
    if not check(risk != null and node("sport-consent") != null,"No eligible assessment"):return false
    if not await capture_folio("01-choice.png",risk):return false
    if not await click("sport-consent",true) or not await click("sport-assessment",true):return false
    if not check((node("sport-register") as Button).disabled,"Changed time kept earlier consent"):return false
    if not await click("sport-consent",true) or not await click("sport-register",true):return false
    var held := await read_pointer_save()
    var order:Dictionary = held.PersonalCareer.Sport.back()
    if not check(held.FormatVersion == 255 and order.Assessment.Decision == null and held.Transactions == before.Transactions,
        "An assessment was settled in advance"):return false
    if not await reload_career() or not await click("campaign-advance-week",true):return false
    if not await click("read-sport",true):return false
    if expected == 2:
        if node("sport-skill-Judo") == null and not await click("sport-hall",true):return false
        if not await click("sport-date-20260821",true):return false
        if not check(text_visible(choose("Sports injury","Травма")) and text_visible(choose("Sports break","Перерыв в занятиях"))
            and node("sport-consent") == null and (node("sport-register") as Button).disabled,
            "Earlier date did not apply the injury break"):return false
        if not await capture("02-break.png") or not await click("sport-date-20260822",true):return false
        if not check(node("sport-consent") != null and (node("sport-date-20260822") as Button).get_meta("available",false),
            "First recovered date did not reopen"):return false
        if not await capture("02-return-date.png"):return false
    if not await click("sport-history",true):return false
    var after := await read_pointer_save()
    var final_entry:Dictionary = after.PersonalCareer.Sport.back()
    if not check(final_entry.Assessment.Decision == expected and final_entry.Result == 0 and
        final_entry.Reservation == order.Reservation and current_record() == final_entry.Record.Value and
        platform_control("sport-assessment-result") != null, "Incorrect assessment record"):return false
    if not await capture_folio("03-decision.png",node("sport-assessment-result")):return false
    if not await reload_career():return false
    var resumed := await read_pointer_save()
    if not check(resumed.PersonalCareer.Sport == after.PersonalCareer.Sport and resumed.Transactions == after.Transactions,
        "Assessment or fee changed on reload"):return false
    if expected == 2:
        if not await click("campaign-advance-week",true) or not await click("read-sport",true):return false
        if not check(not text_visible(choose("Sports injury","Травма")), "Break never ended"): return false
        if not await capture("04-recovered.png"):return false
    print("ASSESSMENT ",date," ",final_entry.Assessment)
    return true
