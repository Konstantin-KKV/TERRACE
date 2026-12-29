extends "phase9_week.gd"

func contribution(before:Dictionary)->bool:
    var flags:=OS.get_cmdline_user_args()
    var risk:=flags.has("--risk")
    var miss:=flags.has("--miss")
    var held:Dictionary=before.PersonalCareer.Sport.back()
    var due:=2 if risk else 5
    if not await open_book() or not await click("week-date-"+str(due),true):return false
    for i in 6:await process_frame
    var line:=find_button("week-court",true)
    var selected:=find_button("week-date-"+str(due),true)
    if not check(selected.get_meta("free")==5 and line and line.get_meta("reservation")==held.Reservation.Value and
        choose("on attendance","при участии") in line.text and "4" in line.text and choose("withdraw by","отмена по") in line.text,
        "Time or locked price missing"):return false
    if not await capture_folio("01-schedule.png",platform_control("week-time")):return false
    if not await click("week-court",true):return false
    for i in 8:await process_frame
    var cancel:=find_button("sport-withdraw",true)
    if not check(cancel and not cancel.has_focus() and find_button("sport-date-20260706",true).has_focus(),
        "Review did not select the booked day safely"):return false
    if not check(before==await read_pointer_save(),"Review charged or withdrew"):return false
    if not await reload_career() or not await click("campaign-advance-decision",true):return false
    var clock:=find_button("campaign-advance-decision",true)
    var status:=platform_control("campaign-status") as Label
    if not check(clock.get_meta("stop_reason","")=="Court","Skipped court decision"):return false
    if risk and not check(status and choose("short 4","не хватает 4") in status.text and
        find_button("sport-withdraw",true),"Unclear shortage"):return false
    if risk:
        var warning:=platform_control("sport-last-day") as Label
        if not check(warning and choose("before Monday pay","до начисления зарплаты") in warning.text and
            not platform_control("sport-review-rest"),"Missing pay order or wrong recovery option"):return false
    if not await capture("02-stop.png"):return false
    var record:=platform_control("career-path-detail")
    var selected_source:=str(record.get_meta("history_id","")) if record else ""
    var stop:=await read_pointer_save()
    if risk:
        if not check(stop.CurrentDate=="2026-07-05" and stop.PersonalCareer.Sport==before.PersonalCareer.Sport,
            "Expected the last free cancellation day"):return false
        if not await click("campaign-advance-decision",true):return false
        if not check(stop==await read_pointer_save(),"Automatic skip ignored a deadline"):return false
        if not miss and not await click("sport-withdraw",true):return false
        if not await click("campaign-advance-day",true):return false
    var after:=await read_pointer_save()
    var session:Dictionary=after.PersonalCareer.Sport.back()
    if not check(after.CurrentDate=="2026-07-06" and session.Reservation==held.Reservation and session.Record.Value!="",
        "Booking or settlement date changed"):return false
    var charges:Array=after.Transactions.filter(func(t):return t.Category=="Personal: Municipal court")
    var wages:Array=after.Transactions.filter(func(t):return t.Category=="Personal: Weekly pay")
    if not check(wages.size()==1 and wages[0].Amount>0,"Expected real Monday payday"):return false
    if risk:
        if not check(session.Result==(5 if miss else 1) and charges.is_empty() and not session.get("Charge") and
            after.PersonalCareer.Trips==before.PersonalCareer.Trips,"Incorrect withdrawal, secondary debit or travel loss"):return false
    elif not check(session.Result==0 and selected_source==session.Record.Value and charges.size()==1 and
        session.Charge==charges[0].Id and charges[0].Amount==-4,"Did not open the paid result"):return false
    if not await reload_career() or not await open_book():return false
    if not check(find_button("week-date-0",true).get_meta("free")== (7 if risk else 5) and
        after==await read_pointer_save(),"Hours or payment changed on reload"):return false
    if risk and not miss:
        if not check(not platform_control("week-court"),"Cancelled fee still on plan"):return false
    else:
        if not await click("week-court",true):return false
        record=platform_control("career-path-detail")
        if not check(record and record.get_meta("history_id")==session.Record.Value,"Wrong diary result"):return false
    if not await capture("03-restored.png"):return false
    print("GODOT COURT CLOCK PASS ",root.size," risk=",risk," miss=",miss," fees=",charges.size())
    return true
