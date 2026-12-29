extends "phase8_platform_route.gd"

# Home admission is paid already. The filing deadline may fall on the
# same day as its result. The second fixture must remain actionable.
func contribution(before:Dictionary)->bool:
    var flags:=OS.get_cmdline_user_args()
    var permit:=not flags.has("--rail")
    var skip:=flags.has("--express")
    var game:String=before.InternationalPrograms[0].FixtureId
    var day:="2026-07-10" if permit else "2026-07-09"
    var stopped:=before
    var initial:int=before.PersonalCareer.Trips.size()
    if skip:
        if not check(initial==0 and before.CurrentDate==day,"Expected both tickets to be open"):return false
        if not await click("post-"+game,true):return false
        if not check(not (platform_control("trip-AwayRail") as Button).disabled,"Rail missing"):return false
        if not await capture_folio("01-rail.png",platform_control("career-fixture-page")):return false
        if not await click("campaign-advance-day",true) or not await click("campaign-advance-decision",true):return false
        if not check(choose("Away express ticket","Билет на экспресс") in (node("campaign-status") as Label).text,
            "Missing newly urgent express fare"):return false
        if not check((platform_control("trip-AwayRail") as Button).disabled,"Late rail still accepted"):return false
        stopped=await read_pointer_save()
        if not check(stopped.CurrentDate=="2026-07-10","Lost express after declining rail"):return false
    else:
        if not check(before.PersonalCareer.Trips.size()==1,"Expected the nearby home ticket"):return false
        if not await click("campaign-advance-decision",true):return false
        var status:=node("campaign-status") as Label
        var clock:=node("campaign-advance-decision")
        print("CROSSING STOP ",status.text)
        if not check(clock.get_meta("stop_reason","")=="PersonalTicket" and
            choose("Away rail ticket","Билет на поезд") in status.text and
            str(62 if permit else 56) in status.text and
            (choose("Visitor permit","Разрешение на въезд") in status.text)==permit,
            "No priced rail filing stop"):return false
        var ordinary:=platform_control("trip-AwayRail") as Button
        if not check(ordinary and not ordinary.disabled,"Clock opened the wrong fixture"):return false
        if not await capture_folio("01-stop.png",platform_control("career-fixture-page")):return false
        stopped=await read_pointer_save()
        if not check(stopped.CurrentDate==day and stopped.PersonalCareer.Trips.size()==1,"Skipped a fare or booked on preview"):return false
        if not await reload_career() or not await click("campaign-advance-decision",true):return false
        if not check(stopped==await read_pointer_save(),"An open deadline moved or changed on reload"):return false
    var kind:="AwayExpress" if skip else "AwayRail"
    var fee:=87 if skip else (62 if permit else 56)
    var hours:=platform_control("career-day-hours")
    var free:int=hours.get_meta("free")
    if not await click("trip-"+kind,true):return false
    var paid:=await read_pointer_save()
    if not check(paid.PersonalCareer.Trips.size()==initial+1 and paid.Transactions.size()==stopped.Transactions.size()+1 and
        paid.Organizations==stopped.Organizations and paid.Transactions.back().Amount==-fee,
        "Expected a single personal debit"):return false
    var ticket:Dictionary=paid.PersonalCareer.Trips.back()
    if not check(ticket.FixtureId.Value==game and ticket.Cost==fee and ticket.Passage.Permit==permit and
        ticket.Passage.Deadline==stopped.CurrentDate and ticket.Passage.BookingHours==(2 if permit else 1),
        "Wrong deadline or crossing terms"):return false
    if not await reload_career() or not await click("post-"+game,true):return false
    if not check(platform_control("passage-paid")!=null and platform_control("trip-"+kind)==null and
        platform_control("career-day-hours").get_meta("free")==free-ticket.Passage.BookingHours,
        "Filing time lost or sold twice"):return false
    if not await capture_folio("02-paid.png",platform_control("career-fixture-page")):return false
    if not await click("campaign-advance-week",true):return false
    var settled:=await read_pointer_save()
    var used:Dictionary=settled.PersonalCareer.Trips.back()
    print("PASSAGE CLOCK ",kind," ",day," charged=",fee," used=",used.Result)
    if not check(used.Result==0 and ticket.Passage==used.Passage and
        settled.InternationalPrograms[0].Outcome.Participants.is_empty(),"Attendance or group privacy failure"):return false
    return await reload_career() and check(settled==await read_pointer_save(),"Settlement changed on reload")
