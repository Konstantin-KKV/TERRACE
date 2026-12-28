extends "phase8_platform_route.gd"

func contribution(before:Dictionary)->bool:
    var date := ""
    var expected := 0
    var turns := 1
    var fee := 0
    var flags := OS.get_cmdline_user_args()
    for flag in flags:
        if flag.begins_with("--date="): date = flag.trim_prefix("--date=")
        if flag.begins_with("--fee="): fee = int(flag.trim_prefix("--fee="))
        if flag.begins_with("--place="): expected = int(flag.trim_prefix("--place="))
        if flag.begins_with("--weeks="): turns = int(flag.trim_prefix("--weeks="))
    var target := "meet-date-Judo-"+date
    if not await click("read-sport",true) or not await click("sport-circuit",true):return false
    if not await click(target,true) or not await capture("01-invitation.png"):return false
    var date_button := platform_control(target)
    if not check(date_button != null and date_button.size.x > 200 and date_button.size.y < 115
        and node("meet-host").get_global_rect().intersects(root.get_visible_rect()),
        "Calendar collapsed or tournament off screen"):return false
    if flags.has("--closed") or flags.has("--late"):
        var reason := choose("Too late","Срок оформления") if flags.has("--late") else choose("The host cannot","По условиям въезда")
        if not check(platform_control("meet-block") != null and text_visible(reason)
            and platform_control("meet-enter") == null, "Closed route left entry available"):return false
        var denied := await read_pointer_save()
        if not check(denied.Transactions == before.Transactions and denied.PersonalCareer.Sport == before.PersonalCareer.Sport,
            "Charged a rejected invitation"):return false
        return true
    if not check(node("meet-enter") != null and (node("meet-enter") as Button).disabled,
        "Expected explicit tournament consent"):return false
    if not await click("meet-consent",true) or not await click("meet-enter",true):return false
    if not await capture("02-entry.png"):return false
    var held := await read_pointer_save()
    var order:Dictionary = held.PersonalCareer.Sport.back()
    if not check(held.FormatVersion == 256 and order.Result == null and held.Transactions == before.Transactions
        and order.Day.replace("-","") == date,"Incorrect entry, date or charge"):return false
    if not await reload_career():return false
    if flags.has("--withdraw"):
        if not await click("read-sport",true):return false
        if node("meet-return") == null and not await click("sport-circuit",true):return false
        if not await click(target,true) or not await click("meet-withdraw",true):return false
        var cancelled := await read_pointer_save()
        if not check(cancelled.PersonalCareer.Sport.back().Result == 1 and cancelled.Transactions == before.Transactions,
            "Charged on early withdrawal"):return false
        return await capture("03-withdrawn.png")
    for i in turns:
        if not await click("campaign-advance-week",true):return false
    if not await click("read-sport",true):return false
    if node("meet-return") == null and not await click("sport-circuit",true):return false
    if not await click("meet-result-"+date,true):return false
    var result := await read_pointer_save()
    var receipt:Dictionary = result.PersonalCareer.Sport.back()
    var charges:Array = result.Transactions.filter(func(t):return t.Id == receipt.Charge)
    if not check(current_record() == receipt.Record.Value and receipt.Result == 0 and receipt.Meet == order.Meet
        and charges.size() == 1 and charges[0].Amount == -fee and receipt.has("Placement")
        and text_visible(choose("Place %d of 4","Место %d из 4") % expected),"Missing exact standings or debit"):return false
    if not await capture_folio("03-table.png",node("meet-status")):return false
    if not await source_payment(receipt.Record.Value,str(receipt.Charge),"04-debit"):return false
    if not await reload_career():return false
    var resumed := await read_pointer_save()
    if not check(resumed.PersonalCareer.Sport == result.PersonalCareer.Sport and resumed.Transactions == result.Transactions,
        "Replayed tournament after reload"):return false
    print("CIRCUIT ",date," ",fee," ",receipt.Placement)
    return true
