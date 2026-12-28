extends "phase8_platform_route.gd"

func contribution(before:Dictionary)->bool:
    var args:=OS.get_cmdline_user_args()
    var permit:=not (args.has("--last") or args.has("--partnership"))
    var refused:=args.has("--late") or args.has("--trainee") or args.has("--busy")
    var event:Dictionary=before.InternationalPrograms[0]
    var target:String=event.FixtureId
    var pay:=93 if permit else 87
    var filing:=2 if permit else 1
    if not await click("post-"+target,true):return false
    var hours:=platform_control("career-day-hours")
    if not check(hours!=null,"Missing diary hours"):return false
    var reserved:int=hours.get_meta("booked")
    var free:int=hours.get_meta("free")
    var fast:=platform_control("trip-AwayExpress") as Button
    var train:=platform_control("trip-AwayRail") as Button
    var terms:=platform_control("passage-AwayExpress") as Label
    if not check(terms!=null and train!=null and fast!=null and terms.get_meta("cost")==pay and
        terms.get_meta("hours")==filing and fast.disabled==refused and (not args.has("--last") or train.disabled),
        "Wrong crossing terms or deadline"):return false
    if not await capture_folio("01-terms.png",platform_control("career-fixture-page")):return false
    if refused:
        if not check(train.disabled,"Blocked rail still sold"):return false
        var denied:=await read_pointer_save()
        return check(before.Transactions==denied.Transactions and before.History==denied.History and denied.PersonalCareer.Trips.is_empty(),
            "Preview spent or booked")
    if not await click("trip-AwayExpress",true):return false
    var signed:=await read_pointer_save()
    var ticket:Dictionary=signed.PersonalCareer.Trips[0]
    if not check(signed.FormatVersion==276 and ticket.Passage.BookingHours==filing and ticket.Passage.Permit==permit
        and ticket.Cost==pay and ticket.Hours==4 and signed.Transactions.size()==before.Transactions.size()+1 and
        signed.Transactions.back().Amount==-pay and signed.Organizations==before.Organizations,"Wrong fare, funds or diary"):return false
    if not await reload_career() or not await click("post-"+target,true):return false
    hours=platform_control("career-day-hours")
    if not check(hours!=null and hours.get_meta("booked")==reserved+filing and hours.get_meta("free")==free-filing,
        "Time charged without a matching diary entry"):return false
    var slip:=platform_control("passage-paid") as Label
    if not check(slip!=null and platform_control("trip-AwayExpress")==null,"Ticket lost or on sale twice"):return false
    if not await capture_folio("02-receipt.png",platform_control("career-fixture-page")):return false
    if not await click("passage-source",true):return false
    var bulletin:=platform_control("passage-rules") as Label
    if not check(bulletin!=null and choose("Norhaven","Норхейвеном") in bulletin.text and
        bulletin.get_meta("history_id","")==ticket.Passage.Bulletin.Value.replace("-",""),
        "Wrong visitor rules at purchase"):return false
    if not await capture_folio("03-mandate.png",slip):return false
    if not await click("passage-source",true) or not check(platform_control("passage-rules")==null,"Rules stayed open"):return false
    if not check(signed==await read_pointer_save(),"Reading the terms changed the trip"):return false
    if not await reload_career():return false
    if args.has("--last"):
        if not await click("campaign-advance-day",true):return false
    else:
        for i in 2:
            if not await click("campaign-advance-week",true):return false
    var settled:=await read_pointer_save()
    var trip:Dictionary=settled.PersonalCareer.Trips[0]
    print("CROSSING ",target," spent=",pay," time=",filing," result=",trip.Result)
    if not check(trip.Result==0 and trip.Passage==ticket.Passage and settled.InternationalPrograms[0].Outcome.Participants.is_empty(),
        "Personal ticket and group attendance did not separate"):return false
    return await reload_career() and check(settled==await read_pointer_save(),"Changed after crossing")
