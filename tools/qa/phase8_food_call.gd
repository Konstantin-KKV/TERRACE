extends "phase8_platform_route.gd"

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var args:=OS.get_cmdline_user_args()
    var cancelled:=args.has("--cancel")
    var strict:=args.has("--strict")
    var big:=args.has("--large-group")
    if not await click("nav-culture",true) or not await click("read-programme",true):return false
    var kind:=platform_control("community-programme-kind") as OptionButton
    var scale:=platform_control("community-programme-scale") as OptionButton
    var days:=platform_control("community-programme-days") as SpinBox
    if not check(kind!=null and scale!=null and days!=null,"Missing programme terms"):return false
    kind.select(1)
    kind.item_selected.emit(1)
    scale.select(1)
    scale.item_selected.emit(1)
    days.value=6
    for frame in 6:await process_frame
    var key:="drive-strict" if strict else "drive-flexible"
    var expected_day:=(platform_control("programme-event-date") as Label).text
    var offer:=platform_control(key)
    if not check(offer!=null and offer.size.x>180 and offer.size.y<120,"No readable pledge offer"):return false
    if not await capture_folio("01-terms.png",offer) or not await click(key,true):return false
    var signed:=await read_pointer_save()
    if not check(signed.FormatVersion==259 and signed.Transactions==before.Transactions and
        signed.FoodCalls[0].Signers.size()==(6 if big else 4) and signed.FoodCalls[0].AllowSmaller==(not strict),
        "Pledge created money or changed terms"):return false
    if not await reload_career() or not await click("nav-overview",true) or not await click("hq-food-call",true):return false
    if not check(platform_control("community-reserve")==null and platform_control("drive-planner")!=null and
        platform_control("drive-signers")!=null,
        "Concurrent charge or missing signed roll"):return false
    if not await capture_folio("02-names.png",platform_control("drive-cancel")):return false
    if cancelled and not await click("drive-cancel",true):return false
    if not await click("campaign-advance-day",true) or not await click("nav-overview",true) or not await click("hq-food-call",true):return false
    var text:=(platform_control("community-forecast") as Label).text
    if not check((platform_control("programme-event-date") as Label).text==expected_day and
        platform_control("community-programme-kind")==null and text.contains("90" if cancelled or strict or big else "60"),
        "Receipt shows a different date, scale or price: "+text):return false
    if not await capture_folio("03-terms.png",platform_control("drive-report")):return false
    var resolved:=await read_pointer_save()
    var result:Dictionary=resolved.FoodCalls[0].Answer
    var verdict:=0 if cancelled else 4 if big else 1 if strict else 5
    var cash=before.Organizations.filter(func(o):return o.Id==owner)[0].Cash
    if not check(result.Decision==verdict and resolved.Organizations.filter(func(o):return o.Id==owner)[0].Cash==cash,
        "Unexpected decision or cash "+str(result)):return false
    if cancelled or strict:
        if not check(resolved.RestrictedFunds.is_empty() and resolved.CommunityEvents.is_empty(),
            "Insufficient or withdrawn promises became cash"):return false
    else:
        var movement:Array=resolved.RestrictedFunds[0].Movements
        if not check(movement.size()==2 and movement[0].Amount==(90 if big else 60) and movement[1].Amount==movement[0].Amount
            and resolved.CommunityEvents[0].Id==result.Booking.Value,"Bad funding or booking"):return false
        if not await click("campaign-advance-week",true) or not await click("nav-overview",true) or not await click("hq-food-call",true):return false
        var done:=await read_pointer_save()
        if not check(done.CommunityEvents[0].Outcome.Impact>0 and done.RestrictedFunds==resolved.RestrictedFunds,"Replay of credit"):return false
        if not await capture_folio("04-final.png",platform_control("drive-receipt")) or not await click("drive-receipt",true):return false
        for frame in 12:await process_frame
        if not await capture("05-receipt.png"):return false
        if not await click("nav-overview",true) or not await click("hq-food-call",true):return false
    if not await click("drive-planner",true):return false
    if not check(platform_control("community-programme-kind")!=null and platform_control("drive-planner")==null,
        "Back to planning did not restore the form"):return false
    if not await reload_career():return false
    var after:=await read_pointer_save()
    if not check(after.FoodCalls==resolved.FoodCalls and after.RestrictedFunds==resolved.RestrictedFunds,"Ledger changed on reload"):return false
    print("GODOT FOOD CALL ",verdict," ",result.Confirmed.size())
    return true
