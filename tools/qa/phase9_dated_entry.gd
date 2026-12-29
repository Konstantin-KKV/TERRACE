extends "phase8_platform_route.gd"

const MATCH_ID := "8d000000-0002-0001-07f0-000000000008"

func dated_book()->Dictionary:
    if not await click("campaign-save-command",true):return {}
    return read_slot()

func open_ticket()->bool:
    if not await click("read-day",true):return false
    for frame in 12:await process_frame
    var notice:=platform_control("fan-id-match") as Label
    if not notice:
        print("CURRENT ADMISSION ",find_button("trip-HomeTicket",true)," ",platform_control("fan-id-issued"))
    return check(notice and "03.10.2032" in notice.text and choose("Fan ID required","На входе нужен Fan ID") in notice.text,"Missing dated requirement")

func contribution(before:Dictionary)->bool:
    if OS.get_cmdline_user_args().has("--large-ui"):
        root.content_scale_factor=1.25
        for frame in 10:await process_frame
        if not check(is_equal_approx(root.content_scale_factor,1.25),"Scale was not applied"):return false
    print("REVIEW SCALE ",root.content_scale_factor," · ",root.size)
    if not check(before.CurrentDate=="2032-09-29","Wrong season") or not await open_ticket():return false
    var actor:String=before.PersonalCareer.CharacterId.Value
    var paid:=func(world):return world.Transactions.filter(func(t):return t.Source==actor and t.Category=="Personal: Fan ID registration")
    var stamp:=func(world):return world.PassportStamps.filter(func(t):return t.CharacterId==actor and t.FixtureId==MATCH_ID)
    var trip:=func(world):return world.PersonalCareer.Trips.filter(func(t):return t.FixtureId.Value==MATCH_ID)
    var terms:=platform_control("fan-id-terms") as Label
    var total_label:=platform_control("fan-id-total-HomeTicket") as Label
    if not check(total_label and choose("30.66 · left 32.12","30,66 · останется 32,12") in total_label.text,
        "Combined budget excludes admission"):return false
    var pay:=find_button("fan-id",true)
    var ticket:=find_button("trip-HomeTicket",true)
    if not check(terms and pay and not pay.disabled and ticket and ticket.disabled and
        choose("62.78 → 54.78","62,78 → 54,78") in terms.text and choose("1h today","1 ч сегодня") in terms.text,
        "Expected private cost, one hour and blocked ticket"):return false
    if not await capture_folio("01-gate.png",platform_control("fan-id-match")):return false
    var decline:=OS.get_cmdline_user_args().has("--decline")
    if decline:
        if not check(before==await dated_book(),"Reading a rule charged the supporter"):return false
        if not await reload_career() or not await open_ticket():return false
    else:
        if not await click("fan-id",true):return false
        var signed:=await dated_book()
        var fees:Array=paid.call(signed)
        var register:Array=signed.PersonalCareer.Commitments.filter(func(c):return c.Kind==10)
        if not check(fees.size()==1 and fees[0].Amount==-8 and fees[0].Date==before.CurrentDate and
            signed.Transactions.size()==before.Transactions.size()+1 and signed.PersonalCareer.Trips==before.PersonalCareer.Trips and
            register.size()==1 and register[0].Hours==1 and register[0].On==before.CurrentDate,
            "Registration bundled a fare or cost the wrong amount"):return false
        if not await reload_career() or not await click("read-day",true):return false
        for frame in 12:await process_frame
        var receipt:=platform_control("fan-id-issued") as Label
        ticket=find_button("trip-HomeTicket",true)
        if not check(not platform_control("fan-id-total-HomeTicket"),"Credential counted twice"):return false
        if not check(receipt and choose("Personal funds","Личные средства") in receipt.text and not platform_control("fan-id-match")
            and not platform_control("fan-id") and ticket and not ticket.disabled,"Registration failed to reopen ticket"):return false
        if not await capture_folio("02-choice.png",ticket):return false
        if not await click("trip-HomeTicket",true):return false
        var booked:=await dated_book()
        var fares:Array=trip.call(booked)
        if not check(fares.size()==1 and is_equal_approx(fares[0].Cost,22.66) and booked.Transactions.size()==signed.Transactions.size()+1
            and paid.call(booked)==fees,"Wrong ticket, duplicate fee or charge"):return false
    var after:=before
    for i in 6:
        if after.CurrentDate=="2032-10-03":break
        if not await click("campaign-advance-day",true):return false
        after=await dated_book()
    var total:=0 if decline else 1
    if not check(after.CurrentDate=="2032-10-03" and stamp.call(after).size()==total and paid.call(after).size()==total and
        trip.call(after).size()==total,"Gate outcome, fee or stamp mismatch"):return false
    if not await reload_career() or not check(after==read_slot(),"Lost the decision"):return false
    if not await capture("03-matchday.png"):return false
    print("GODOT DATED ENTRY PASS ",choose("EN","RU")," paid=",total," stamps=",total," on ",after.CurrentDate)
    return true
