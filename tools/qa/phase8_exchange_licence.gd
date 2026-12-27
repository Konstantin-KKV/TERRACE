extends "phase73_balance_route.gd"

func capacity(before:Dictionary)->bool:
    var flags:=OS.get_cmdline_user_args()
    var late:bool="--late" in flags
    var withdraw:bool="--withdraw" in flags
    var skip:bool="--skip" in flags
    var who:String=before.SelectedOrganizationId
    var trip:Dictionary=before.InternationalPrograms[0]
    var cost:float=before.Organizations.filter(func(o):return o.Id==who)[0].Cash
    if not await click("nav-world",true) or not await click("world-open-exchange",true):return false
    var timing:=node("exchange-licence-timing") as Label
    var quote:=node("exchange-licence-cost") as Label
    if not check(timing!=null and timing.get_meta("in_time")!=late and quote!=null and
        "78" in quote.text and "200" in quote.text and (node("exchange-licence-file")==null)==late,
        "Wrong exchange estimate or fee action"):return false
    if not check(node("coast-honoured")==null,"Paid journey warning duplicated"):return false
    if not await capture_folio("01-offer.png",node("exchange-licence-heading")):return false
    if withdraw:
        if not check("100" in quote.text,"Missing rail refund"):return false
        if not await click("exchange-licence-plan",true) or not await click("matchday-cancel-travel",true):return false
        var dialog:=current_scene.find_child("cancel-away-travel-dialog",true,false) as ConfirmationDialog
        if not check(dialog!=null and dialog.visible,"No refund review"):return false
        dialog.get_ok_button().pressed.emit()
        for frame in 8:await process_frame
        var cancelled:=await read_pointer_save()
        var balance:float=cancelled.Organizations.filter(func(o):return o.Id==who)[0].Cash
        if not check(balance==cost+100 and cancelled.InternationalPrograms==before.InternationalPrograms and
            cancelled.ClubTransitions==before.ClubTransitions,"Refund affected unrelated records"):return false
        if not await capture_folio("02-refund.png",node("matchday-cancellation-record")):return false
        if not await reload_career() or not await click("nav-world",true) or not await click("world-open-exchange",true):return false
        if not check(node("exchange-licence-timing")==null and cancelled==await read_pointer_save(),"Cancelled trip returned"):return false
        print("GODOT EXCHANGE REFUND PASS ",choose("EN","RU")," 100 returned, 78 retained")
        return true
    if late:
        if not await click("nav-world",true) or not await click("world-open-rules",true):return false
        if not check(choose("Later matches","Только на будущие") in node("licence-file").text,"Late filing mislabeled"):return false
        if not await click("licence-file",true):return false
    elif not skip and not await click("exchange-licence-file",true):return false
    var filed:=await read_pointer_save()
    var now:float=filed.Organizations.filter(func(o):return o.Id==who)[0].Cash
    if not check(now==cost-(0 if skip else 35) and filed.MatchdayPlans==before.MatchdayPlans,
        "Wrong licence fee or altered rail payment"):return false
    if not await reload_career() or not await click("nav-world",true) or not await click("world-open-rules",true):return false
    var due:=node("rules-licence-timing")
    if not check(due!=null and due.get_meta("pending")!=skip and due.get_meta("in_time")!=late
        and filed==await read_pointer_save(),"Bad pending dates"):return false
    if not await capture_folio("02-ruling.png",due):return false
    for i in 2:
        if not await click("campaign-advance-day",true):return false
    var after:=await read_pointer_save()
    var visit:Dictionary=after.InternationalPrograms.filter(func(p):return p.Id==trip.Id)[0]
    var people:int=visit.Outcome.Participants.size()
    if not check(people==(0 if late or skip else 2) and visit.TransactionId==trip.TransactionId,"Wrong turnout"):return false
    if not await reload_career() or not await click("nav-world",true) or not await click("world-open-rules",true):return false
    if not check(node("rules-licence-timing")==null and after==await read_pointer_save(),"Trip persisted after settlement"):return false
    if not skip:
        if not await click("licence-restored",true):return false
        var receipt:=node("archive-open-document")
        var key:String=after.ClubTransitions[0].Federation.ClearanceId.Value
        if not check(receipt!=null and receipt.get_meta("history_id","")==key.replace("-",""),"Wrong ruling"):return false
        if not check(choose("Club licence restored","Лицензия клуба восстановлена").to_lower() in
            str(node("archive-paper-title").text).to_lower(),"Wrong language for ruling"):return false
        if not await capture_folio("03-history.png",receipt):return false
        if not await click("licence-proof-filing",true):return false
        var filed_key:String=after.ClubTransitions[0].Federation.SubmissionId.Value
        if not check(node("archive-open-document").get_meta("history_id","")==filed_key.replace("-",""),"Wrong filing"):return false
        if not await click("licence-proof-transfer",true):return false
        var transfer:String=after.ClubTransitions[0].TransferId.Value
        if not check(node("archive-open-document").get_meta("history_id","")==transfer.replace("-",""),"Wrong source"):return false
    print("GODOT EXCHANGE LICENCE PASS ",choose("EN","RU")," late=",late," skip=",skip," attendees=",people)
    return true
