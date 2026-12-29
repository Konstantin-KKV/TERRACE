extends "phase8_platform_route.gd"

func contribution(before:Dictionary)->bool:
    var flags:=OS.get_cmdline_user_args()
    var sign:=flags.has("--sign")
    var miss:=flags.has("--pass")
    var gap:=flags.has("--gap")
    if flags.has("--large-ui"):root.content_scale_factor=1.25
    var group:String=before.SelectedOrganizationId
    var game:String=before.Fixtures.filter(func(f):return f.Date=="2026-07-24" and f.AwayClubId.ends_with("0001"))[0].Id
    var title:="career-duty-away-rail"
    var personal:String=before.PersonalCareer.CharacterId.Value
    if sign or gap:
        if not await click("post-"+game,true):return false
        var forecast:=platform_control("away-day-budget-"+group) as Label
        if not check(forecast and choose("travel budget","средств группы") in forecast.text,"Missing rail budget caution"):return false
        if not await capture_folio("01-forecast.png",forecast):return false
        if not await click("away-day-WithGroup-"+group,true):return false
        if not check(platform_control("away-day-receipt") and not platform_control("away-day-choices"),
            "Missing sign-up or a second choice became available"):return false
        var signed:=platform_control("away-day-transport") as Label
        if not check(signed and choose("travel budget","бюджете на выезды") in signed.text,"Lost warning on the receipt"):return false
        if gap:
            if not await capture_folio("02-gap.png",signed):return false
            if not check(not platform_control("away-duty-terms"),"Promised a departure with no affordable ticket"):return false
            if not await click("campaign-advance-decision",true):return false
            if not check(node("campaign-advance-decision").get_meta("stop_reason","")!="CrewBooking","Stopped at unaffordable quote"):return false
        else:
            var hint:=platform_control("away-duty-quote") as Label
            if not check(hint and "90" in hint.text,"Missing duty price"):return false
            if not await capture_folio("02-signed.png",hint):return false
            if not await click("away-duty-terms",true):return false
    else:
        var held:=before
        for loaded in [false,true]:
            if loaded and not await reload_career():return false
            if not await click("campaign-advance-decision",true):return false
            for i in 12:await process_frame
            var state:=node("campaign-status") as Label
            if not check(node("campaign-advance-decision").get_meta("stop_reason","")=="CrewBooking" and
                choose("Unbooked trip","Выезд без брони") in state.text and "90" in state.text,
                "No specific actionable deadline"):return false
            var head:=platform_control("career-duty-fixture")
            if not check(head and head.has_focus() and platform_control("campaign-scroll").get_global_rect().encloses(head.get_global_rect()),
                "A payment received focus or the fixture is clipped"):return false
            if not loaded and not await capture("02-deadline.png"):return false
            var day:=await read_pointer_save()
            if not check(day.CurrentDate=="2026-07-23" and (not loaded or held==day) and
                before.PersonalCareer.AwayDays==day.PersonalCareer.AwayDays,
                "Deadline or reload changed the promised visit"):return false
            held=day
    if not gap:
        var picker:=platform_control("career-duty-fixture") as OptionButton
        var rail:=platform_control(title) as Button
        var expensive:=platform_control("career-duty-away-charter") as Button
        var reason:=platform_control("career-fare-away-charter") as Label
        print("CREW ",picker.text if picker else "-", " ",rail.text if rail else "-", " ",reason.text if reason else "-")
        if not check(picker and "24" in picker.text and rail and not rail.disabled and "90" in rail.text and
            expensive and expensive.disabled and reason and "180" in reason.text and choose("Short by","Не хватает") in reason.text,
            "Wrong date, balance or group decision"):return false
        if not await capture_folio("03-fares.png",rail):return false
        var seen:=await read_pointer_save()
        if not check(seen.MatchdayPlans.filter(func(p):return p.OrganizationId==group and p.FixtureId==game).is_empty(),
            "Opening the quote spent group money"):return false
        if miss:
            if not await click("campaign-advance-day",true):return false
        else:
            if not await click(title,true):return false
            var paid:=await read_pointer_save()
            var charges:Array=paid.Transactions.slice(seen.Transactions.size())
            if not check(charges.size()==1 and charges[0].Source==group and charges[0].Amount==-90 and
                paid.PersonalCareer.Duties.back().Subject==paid.MatchdayPlans.back().Id and
                paid.PersonalCareer.AwayDays==seen.PersonalCareer.AwayDays,"Wrong charge, duty or trip"):return false
            if not await reload_career() or not await click("campaign-advance-decision",true):return false
    var after:=await read_pointer_save()
    var attendance:Array=after.PassportStamps.filter(func(s):return s.CharacterId==personal and s.FixtureId==game)
    var outcome:Dictionary=after.PersonalCareer.AwayDays.back()
    if not check(after.CurrentDate=="2026-07-24" and outcome.Result==int(miss or gap) and
        attendance.size()==int(not miss and not gap) and outcome.Fixture.Value==game,"Wrong outcome, stamp or match"):return false
    if not await capture("04-result.png"):return false
    return check(await reload_career() and after==await read_pointer_save(),"Result changed on reload")
