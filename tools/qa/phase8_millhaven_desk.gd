extends "phase73_balance_route.gd"

func show_mill()->bool:
    if node("loan-outcome")!=null and node("loan-outcome").is_visible_in_tree():return true
    if not await click("nav-world",true):return false
    return await click("world-open-exchange",true)

func capacity(before:Dictionary)->bool:
    var food:=OS.get_cmdline_user_args().has("--food")
    var art:=OS.get_cmdline_user_args().has("--art")
    var keep:=OS.get_cmdline_user_args().has("--candidate")
    if not await show_mill():return false
    if not check(node("mill-art")!=null and node("mill-volunteers")!=null,"Missing print decision"):return false
    if not await capture_folio("01-columns.png",node("loan-title")):return false
    if not await click("mill-art" if art else "mill-volunteers",true):return false
    var signed:=await read_pointer_save()
    if not check(signed.FormatVersion==235 and signed.Transactions.size()==before.Transactions.size()+1 and
        signed.Transactions.back().Amount==-12 and signed.Transactions.back().Id==signed.ReadingDesk.Payment and
        node("mill-art")==null and node("mill-admit")!=null,"Invalid payment or application"):return false
    if not check(node("mill-stories")!=null and node("mill-parcels")!=null and node("mill-stories").get_meta("volunteers")==4,
        "Expected two activities with four volunteers"):return false
    if not await capture_folio("02-applicant.png",node("loan-title")):return false
    if not keep and not await click("mill-admit",true):return false
    var key:="mill-parcels" if food else "mill-stories"
    var estimate:int=node(key).get_meta("impact")
    var volunteers:int=node(key).get_meta("volunteers")
    if not check(volunteers==(4 if keep else 5) and (food or estimate==(15 if keep else (18 if art else 16))),
        "Candidate attendance or skills were counted early"):return false
    if not await capture_folio("03-forecast.png",node("loan-title")):return false
    if not await click(key,true):return false
    var order:=await read_pointer_save()
    if not check(order.Transactions.size()==signed.Transactions.size()+1 and node("mill-next-paid")!=null,
        "Follow-up evening was not charged once"):return false
    if not await reload_career():return false
    if not check(order==await read_pointer_save(),"The booking or correspondent changed on reload"):return false
    if not await click("campaign-advance-week",true):return false
    for i in 3:
        if not await click("campaign-advance-day",true):return false
    if not await show_mill():return false
    if not await capture_folio("04-night.png",node("loan-title")):return false
    if not await click("mill-next-result",true):return false
    var end:=await read_pointer_save()
    var booked:Dictionary=order.CommunityEvents.back()
    var result:Dictionary=end.CommunityEvents.filter(func(e):return e.Id==booked.Id)[0].Outcome
    if not check(result.Participants.size()==volunteers and result.Impact==estimate,
        "Forecast differs from the real programme"):return false
    print("MILLHAVEN STAFF ",volunteers," impact ",estimate," food ",food," illustrator ",art)
    return await capture_folio("05-archive.png",node("archive-desk"))
