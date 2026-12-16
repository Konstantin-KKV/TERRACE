extends "phase8_club_trust_route.gd"

func run()->void:
    var dir:="terrace-ticket-income-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",dir)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==dir and not FileAccess.file_exists(save_path),"Unsafe new profile"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    var attend:=OS.get_cmdline_user_args().has("--attend")
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"Missing menu"):return
    await scene_changed
    await process_frame
    if not await career_open("Mikhail Orlov") or not await click("campaign-career-mode",true):return
    if not await club_desk() or not await click("ownership-follow",true):return
    for i in 3:
        if not await click("campaign-advance-day",true):return
    if not await club_desk() or not await click("trust-split",true) or not await click("trust-review",true):return
    if not await click("trust-submit",true) or not await click("trust-credentials",true):return
    if attend:
        if not await click("campaign-career-mode",true) or not await click("trip-HomeTicket",true):return
        if not await click("campaign-career-mode",true) or not await club_desk():return
    if not await click("trust-match",true) or not await click("matchday-book-on-ticket-home-banner",true):return
    if not await click("campaign-advance-fixture",true) or not await click("campaign-advance-day",true):return
    if not await club_desk():return
    var before:=await read_pointer_save()
    if not check(node("licence-gap")!=null and before.ClubTrust.Ruling.Decision==0 and
        before.Transactions.any(func(t):return t.Id==before.ClubTrust.Ruling.ReturnToGroup and t.Amount==35),
        "The trust had no documented funding gap or refund"):return
    if not await capture_folio("01-gap.png",node("licence-gap")):return
    if not await click("licence-file",true):return
    var paid:=await read_pointer_save()
    var application:Dictionary=paid.ClubTransitions[0].Federation
    var due:=25 if attend else 35
    if not check((paid.FormatVersion==103)==attend and application.has("Gate")==attend and
        paid.Transactions.size()==before.Transactions.size()+(2 if attend else 1) and
        paid.Transactions.back().Id==application.TransactionId and paid.Transactions.back().Amount==-due and
        paid.PersonalCareer.Trips==before.PersonalCareer.Trips,"Incorrect coverage or duplicate personal charge"):return
    if attend:
        if not check(application.Gate.Admissions==[paid.PersonalCareer.Trips[0].TransactionId] and
            paid.Transactions[-2].Id==application.Gate.Payment and paid.Transactions[-2].Amount==-10,
            "The contribution did not match the ticket"):return
    if not await capture_folio("02-filed.png",node("licence-file")):return
    if not await reload_career() or not await club_desk():return
    for i in 2:
        if not await click("campaign-advance-day",true):return
    var resolved:=await read_pointer_save()
    if not await reload_career() or not await club_desk():return
    var stored:=await read_pointer_save()
    if not check(stored.ClubTransitions==resolved.ClubTransitions and
        stored.ClubTransitions[0].Federation.ClearanceId!=null and node("licence-file").disabled and
        stored.ClubTrust.Ruling==before.ClubTrust.Ruling and stored.Transactions.filter(func(t):return t.Category=="Personal: Home ticket").size()==(1 if attend else 0),
        "A licence or a refund was rolled back or charged again"):return
    if not await capture_folio("03-cleared.png",node("licence-file")):return
    print("GODOT GATE INCOME PASS ",root.size," ",choose("EN","RU")," paid=",attend," club=",35-due," group=",due," returned=35 reload=2")
    root.close_requested.emit()
