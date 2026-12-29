extends "phase9_week.gd"

func contribution(before:Dictionary)->bool:
    var busy:=OS.get_cmdline_user_args().has("--busy")
    if not await open_book():return false
    var state:=await read_pointer_save()
    if not check(state.PersonalCareer==before.PersonalCareer and state.Transactions==before.Transactions,
        "Opening a week changed personal terms"):return false
    var button:=find_button("week-repeat",true)
    var menu:=platform_control("week-routine-menu") as Label
    var cell:=find_button("week-date-0",true)
    if not check(button and button.disabled==busy and "17" in button.text and "6" in button.text and
        menu and " · " in menu.text and cell and cell.get_meta("free")==(5 if busy else 7),
        "Wrong routine terms or availability"):return false
    if not check(platform_control("week-visit-forecast") and not platform_control("day-review-option"),
        "Missing cost forecast or duplicate current visit"):return false
    var book:=platform_control("personal-week") as FoldableContainer
    for folded in [true,false]:
        book.grab_focus()
        await step(KEY_ENTER)
        for i in 6:await process_frame
        if not check(book.folded==folded and (platform_control("day-review-option")!=null)==folded,
            "Daily shortcut did not follow the planner"):return false
    if not await capture("00-week.png") or not await capture_folio("01-review.png",platform_control("week-previous")):return false
    if not await click("week-date-1",true):return false
    if not check(platform_control("day-review-option") and find_button("week-repeat",true)==null,"Future activity could be billed today"):return false
    if not await click("week-date-0",true):return false
    if not check(state==await read_pointer_save(),"Looking ahead started an activity"):return false
    if busy:
        var reason:=platform_control("week-repeat-reason") as Label
        if not check(reason and "6" in reason.text and choose("separately","отдельности") in reason.text,
            "Missing reason for individual choices"):return false
        if not await click("act-Study",true):return false
    else:
        var after_text:=platform_control("week-repeat-after") as Label
        if not check(after_text and "2/3" in after_text.text,"Missing class progress"):return false
        if not await click("week-repeat",true):return false
        for i in 8:await process_frame
        if not check(find_button("week-date-0",true) and find_button("week-date-0",true).has_focus(),
            "Focus did not return to today"):return false
    var after:=await read_pointer_save()
    var work:Array=after.PersonalCareer.Activities
    var payments:Array=after.Transactions
    var count:=1 if busy else 2
    if not check(after.CurrentDate==state.CurrentDate and work.size()==state.PersonalCareer.Activities.size()+count and
        payments.size()==state.Transactions.size()+count and after.Organizations==state.Organizations and
        after.PersonalCareer.Commitments==state.PersonalCareer.Commitments,"Different day, people or number of debits"):return false
    for i in count:
        var item:Dictionary=work[work.size()-count+i]
        var receipt:Dictionary=payments[payments.size()-count+i]
        if not check(item.Kind==[2,1][i] and item.On==state.CurrentDate and item.Hours==3 and
            item.TransactionId==receipt.Id and receipt.Amount==[-12,-5][i] and
            after.History.filter(func(h):return h.Id==item.RecordId.Value and h.Type=="PersonalActivity" and h.RestrictedTo.is_empty()).size()==1,
            "Wrong diary entry or missing matching payment"):return false
    if not await reload_career() or not await open_book():return false
    button=find_button("week-repeat",true)
    if not check((button.disabled if busy and button else (not busy and button==null)) and
        find_button("week-date-0",true).get_meta("free")==(2 if busy else 1)
        and after==await read_pointer_save(),"Routine repeated or shift lost after reload"):return false
    if not await capture_folio("02-reload.png",platform_control("week-previous")):return false
    for i in count:
        if not await click("week-record-"+["Study","Family"][i],true):return false
        var record:=platform_control("career-path-detail")
        if not check(record and record.get_meta("history_id","")==work[work.size()-count+i].RecordId.Value,
            "Receipt should target today's activity"):return false
        if i==0 and not await capture("03-entry.png"):return false
        if not await open_book():return false
    if not check(after==await read_pointer_save(),"Review repeated an activity"):return false
    print("GODOT ROUTINE PASS ",root.size," ",choose("EN","RU")," busy=",busy," charges=",count)
    return true
