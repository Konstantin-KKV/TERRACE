extends "phase8_platform_route.gd"

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var wait:=OS.get_cmdline_user_args().has("--wait")
    var cancel:=OS.get_cmdline_user_args().has("--cancel")
    var option:="away-rail" if wait else "away-rail-pair"
    var slots:=3 if wait else 2
    var plans:Array=before.MatchdayPlans.filter(func(p):return p.OptionId=="away-charter" and p.OrganizationId!=owner and p.Outcome==null)
    if not check(plans.size()==1,"Missing competing visitors"):return false
    var fid:String=plans[0].FixtureId
    if not await click("nav-matchday",true):return false
    if not await click("travel-preview-"+option,true):return false
    var text:=platform_control("travel-fare-warning") as Label
    if not check(text!=null and (choose("waiting list","очереди") if wait else choose("third","третье")) in text.text,
        "Missing price versus queue warning"):return false
    if not await capture_folio("01-rates.png",platform_control("travel-fare-book")):return false
    var quote:=await read_pointer_save()
    if not check(quote.Transactions==before.Transactions and quote.MatchdayPlans==before.MatchdayPlans,"Quote spent money"):return false
    if not await click("travel-pay-"+option,true):return false
    var paid:=await read_pointer_save()
    var booked:Array=paid.MatchdayPlans.filter(func(p):return p.OrganizationId==owner and p.FixtureId==fid)
    if not check(booked.size()==1,"Duplicate or unrelated sale"):return false
    var booking:Dictionary=booked[0]
    var pool:Dictionary=paid.GuestSectors.filter(func(p):return p.Match.Value==fid)[0]
    var order:Dictionary=pool.Orders.back()
    if not check(booking.OptionId==option and booking.Capacity==slots and order.Guaranteed==2 and order.Requested==slots and
        booking.TransactionId==order.Payment and paid.Transactions.size()==before.Transactions.size()+1 and
        paid.Transactions.back().Id==order.Payment and paid.Transactions.back().Amount==-booking.Cost and
        (wait or paid.FormatVersion==247),"Charge, seats or order mismatched"):return false
    if not await reload_career() or not await click("nav-matchday",true):return false
    var forecast:=platform_control("guest-review-terms") as Label
    if not check(platform_control("guest-release-forecast")==null and (not wait or
        forecast!=null and choose("one more place","ещё одно место") in forecast.text),"Missing or repeated release terms"):return false
    var stock:=platform_control("guest-group-places")
    if not check((forecast!=null)==wait and stock!=null and platform_control("travel-pay-"+option)==null,"Queue changed on load"):return false
    if not await capture_folio("02-order.png",stock):return false
    if cancel:
        if not await click("matchday-cancel-travel",true):return false
        var dialog:=current_scene.find_child("cancel-away-travel-dialog",true,false) as ConfirmationDialog
        if not check(dialog!=null and dialog.visible,"Missing withdrawal confirmation"):return false
        dialog.get_ok_button().pressed.emit()
        for frame in 8:await process_frame
        if not await capture_folio("03-refund.png",platform_control("matchday-cancellation-record")):return false
        var returned:=await read_pointer_save()
        if not check(returned.Transactions.size()==paid.Transactions.size()+1 and returned.Transactions.back().Amount>0,
            "Missing refund"):return false
        if not await reload_career():return false
    if not await click("campaign-advance-week",true):return false
    var after:=await read_pointer_save()
    var settled:Dictionary=after.MatchdayPlans.filter(func(p):return p.Id==booking.Id)[0]
    var entries:Array=after.PassportStamps.filter(func(s):return s.FixtureId==fid)
    var expected:=0 if cancel else slots
    if not check(entries.size()==expected+3 and ((settled.Outcome==null and settled.Cancellation!=null) if cancel
        else settled.Outcome.AttendeeIds.size()==expected),"Entry does not match the order"):return false
    print("PAIR fare=",booking.Cost," guests=",expected," total=",entries.size())
    return await reload_career()
