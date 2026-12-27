extends "phase73_balance_route.gd"

func capacity(before:Dictionary)->bool:
    var sponsor:=OS.get_cmdline_user_args().has("--register")
    var who:String=before.SelectedOrganizationId
    var plans:Array=before.MatchdayPlans.filter(func(p):return p.OrganizationId==who and p.get("Outcome")==null)
    if not check(plans.size()==1,"Expected a prepaid trip"):return false
    var booking:Dictionary=plans.front()
    var key:String=booking.FixtureId.replace("-","")
    var old_money:float=before.Organizations.filter(func(o):return o.Id==who)[0].Cash
    if not await click("nav-world",true) or not await click("world-open-rules",true):return false
    var warning:=node("gate-change-"+key) as Label
    if not check(warning!=null and warning.get_meta("missing")==2 and warning.get_meta("required") and
        warning.text.contains("45"),"Failed to connect announcement to paid trip"):return false
    if not await capture_folio("01-changes.png",node("gate-changes")):return false
    if sponsor:
        if not await click("trust-credentials",true):return false
        warning=node("gate-change-"+key) as Label
        if not check(warning!=null and warning.get_meta("missing")==0,"Sponsorship did not update roster"):return false
        if not await capture_folio("02-register.png",node("gate-changes")):return false
    if not await click("gate-booking-"+key,true):return false
    if not check(node("matchday-cancel-travel")!=null,"Incorrect paid fixture"):return false
    if not await capture_folio("03-ticket.png",node("matchday-cancel-travel")):return false
    if not sponsor:
        if not await click("matchday-cancel-travel",true):return false
        var dialog:=current_scene.find_child("cancel-away-travel-dialog",true,false) as ConfirmationDialog
        if not check(dialog!=null and dialog.visible,"Refund not confirmed"):return false
        dialog.get_ok_button().pressed.emit()
        for frame in 8:await process_frame
        if not check(node("matchday-cancellation-record")!=null,"No cancellation receipt"):return false
        if not await capture_folio("04-cancel.png",node("matchday-cancellation-record")):return false
    var order:=await read_pointer_save()
    var balance:float=order.Organizations.filter(func(o):return o.Id==who)[0].Cash
    var same:Dictionary=order.MatchdayPlans.filter(func(p):return p.Id==booking.Id)[0]
    if not check(same.TransactionId==booking.TransactionId and balance-old_money==(-16 if sponsor else 45) and
        (same.get("Cancellation")==null)==sponsor,"Original invoice or cash changed"):return false
    if not await reload_career() or not check(order==await read_pointer_save(),"Decision changed on load"):return false
    if not await click("nav-world",true) or not await click("world-open-rules",true):return false
    if not check((node("gate-changes")!=null)==sponsor,"Wrong prepaid trip after load"):return false
    print("GODOT PAID ACCESS PASS ",choose("EN","RU")," sponsorship=",sponsor," cash=",balance-old_money)
    return true
