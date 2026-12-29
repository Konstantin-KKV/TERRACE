extends "phase8_platform_route.gd"

func capacity(before:Dictionary)->bool:
    if OS.get_cmdline_user_args().has("--large-ui"):
        root.content_scale_factor=1.25
        for i in 4:await process_frame
    var sponsor:=OS.get_cmdline_user_args().has("--register")
    var miss:=OS.get_cmdline_user_args().has("--miss")
    var who:String=before.SelectedOrganizationId
    var trip:Dictionary=before.MatchdayPlans.filter(func(p):return p.OrganizationId==who)[0]
    var start:float=before.Organizations.filter(func(o):return o.Id==who)[0].Cash
    if not check(before.CurrentDate=="2026-08-18" and trip.Cost==90 and trip.get("Outcome")==null,"Wrong booking"):return false
    if not await click("campaign-advance-decision",true):return false
    for i in 8:await process_frame
    var terms:=platform_control("matchday-refund-today") as Label
    var clock:=find_button("campaign-advance-decision",true)
    var status:=platform_control("campaign-status") as Label
    if not check(clock.get_meta("stop_reason","")=="EmptyTravel" and terms and terms.has_focus() and
        "45" in status.text and choose("No travellers","никто не едет") in terms.text and "45" in terms.text and "90" in terms.text and
        "16" in find_button("matchday-review-access",true).text,
        "Expected an empty roster, a safe focus, access quote and refundable amount"):return false
    var clip:=platform_control("campaign-scroll").get_global_rect()
    if not await capture("01-stop.png"):return false
    for part in [terms,find_button("matchday-review-access",true),find_button("matchday-cancel-travel",true)]:
        if not check(clip.encloses(part.get_global_rect()),"Outside view "+part.name+" "+str(part.get_global_rect())+" in "+str(clip)):return false
    var last:=await read_pointer_save()
    if not check(last.CurrentDate=="2026-08-19" and last.MatchdayPlans==before.MatchdayPlans and
        last.Transactions==before.Transactions,"Paid on review or missed last date"):return false
    if not await reload_career() or not await click("campaign-advance-decision",true):return false
    for i in 6:await process_frame
    if not check(last==await read_pointer_save(),"Advancing again spent or passed the deadline"):return false
    if sponsor:
        if not await click("matchday-review-access",true):return false
        if not check(last==await read_pointer_save(),"Registration paid on inspection"):return false
        if not await capture_folio("02-access.png",find_button("trust-credentials",true)):return false
        if not await click("trust-credentials",true):return false
    elif miss:
        if not await click("campaign-advance-day",true):return false
        var expired:=platform_control("matchday-refund-today") as Label
        if not check(expired and choose("No refund left","Срок возврата истёк") in expired.text,
            "Late refund still available"):return false
        if not await capture_folio("02-expired.png",expired):return false
    else:
        for confirm in [false,true]:
            if not await click("matchday-cancel-travel",true):return false
            var dialog:=current_scene.find_child("cancel-away-travel-dialog",true,false) as ConfirmationDialog
            if not check(dialog and dialog.visible and "45" in dialog.dialog_text and dialog.get_cancel_button().has_focus(),
                "Missing summary or destructive default"):return false
            if confirm:dialog.get_ok_button().pressed.emit()
            else:dialog.get_cancel_button().pressed.emit()
            for frame in 8:await process_frame
            if not confirm and not check(last==await read_pointer_save(),"Aborted cancellation changed the world"):return false
        if not await capture_folio("02-refund.png",platform_control("matchday-cancellation-record")):return false
    var order:=await read_pointer_save()
    var cash:float=order.Organizations.filter(func(o):return o.Id==who)[0].Cash
    var delta:float=-16 if sponsor else (0 if miss else 45)
    var payments:Array=order.Transactions.slice(last.Transactions.size())
    var ours:Array=payments.filter(func(p):return p.Source==who or p.Destination==who)
    print("LEDGER additions=",payments.size()," group=",ours.size()," change=",cash-start)
    if not check(cash==start+delta and order.Transactions.slice(0,last.Transactions.size())==last.Transactions and
        ours.size()==(0 if miss else 1) and (miss or ours[0].Amount==delta),
        "Decision settled wrong amount"):return false
    if not await reload_career() or not check(order==await read_pointer_save(),"Wrong settlement on load"):return false
    for i in (1 if miss else 2):
        if not await click("campaign-advance-day",true):return false
    var end:=await read_pointer_save()
    var same:Dictionary=end.MatchdayPlans.filter(func(p):return p.Id==trip.Id)[0]
    if not check(end.CurrentDate=="2026-08-21" and same.TransactionId==trip.TransactionId,"Lost original payment"):return false
    if sponsor or miss:
        if not check(same.get("Cancellation")==null and same.Outcome.AttendeeIds.size()==(2 if sponsor else 0),
            "Wrong actual attendance"):return false
    elif not check(same.Cancellation.Refund==45 and same.get("Outcome")==null,"Cancelled trip delivered"):return false
    if not await reload_career() or not check(end==await read_pointer_save(),"History changed on load"):return false
    print("GODOT GROUP RETURN PASS ",choose("EN","RU")," cash=",delta," attendance=",same.get("Outcome"))
    return true
