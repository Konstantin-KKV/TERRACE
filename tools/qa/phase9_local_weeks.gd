extends "phase9_week.gd"

func week_save()->Dictionary:
    if not await click("campaign-save-command",true):return {}
    return read_slot()

func present(data:Dictionary,match_id:String)->bool:
    return data.PassportStamps.any(func(s):return s.CharacterId==data.PersonalCareer.CharacterId.Value and s.FixtureId==match_id)

func contribution(before:Dictionary)->bool:
    var flags:=OS.get_cmdline_user_args()
    if flags.has("--large-ui"):root.content_scale_factor=1.25
    var g:Dictionary=before.Organizations.filter(func(o):return o.Id==before.SelectedOrganizationId)[0]
    var c:Dictionary=before.PersonalCareer
    if not check(c.IsPersonalMode and g.LeaderId!=c.CharacterId.Value,"Expected an ordinary member"):return false
    if not await open_book():return false
    var source:=platform_control("week-time") as Label
    if not check(source!=null and before==await week_save(),"Checking the week changed play"):return false
    if not await capture_folio("01-week.png",platform_control("personal-week")):return false
    var proof:Dictionary
    if flags.has("--quiet"):
        if not check(before.CurrentDate=="2026-12-24","Expected a break"):return false
        if not await click("act-Rest",true):return false
        proof=await week_save()
        var rest:Dictionary=proof.PersonalCareer.Activities.back()
        if not check(rest.On==before.CurrentDate and rest.Kind==0 and rest.Hours==2 and
            proof.PersonalCareer.Health>c.Health and proof.Transactions==before.Transactions and
            before.PassportStamps==proof.PassportStamps,"Rest failed during the break"):return false
        if not await capture_folio("02-rest.png",platform_control("act-Rest")):return false
    elif flags.has("--print"):
        if not await click("read-city-life",true) or not await click("city-attend",true):return false
        if not await capture_folio("02-table.png",platform_control("city-speaker")) or not await click("city-stay",true):return false
        proof=await week_save()
        var hosted:Dictionary=proof.PersonalCareer.CityVisits.back()
        var volunteer:Dictionary=proof.PersonalCareer.Activities.back()
        if not check(hosted.Activity==0 and hosted.Group.Value==g.Id and volunteer.Kind==3 and volunteer.Hours==3
            and proof.PersonalCareer.Commitments.back().RecordId==hosted.Meeting and proof.PersonalCareer.Commitments.back().Hours==2
            and proof.Transactions.size()==before.Transactions.size()+1 and proof.Transactions.back().Id==hosted.Payment,
            "Missing printing session or charged a second time"):return false
        if not await capture_folio("03-work.png",platform_control("city-answer")):return false
    else:
        var dates:Array=before.Fixtures.filter(func(f):return g.ClubId in [f.HomeClubId,f.AwayClubId] and f.Date>before.CurrentDate and f.Result==null)
        dates.sort_custom(func(x,y):return x.Date<y.Date)
        var home:Dictionary=dates[0]
        var away:Dictionary=dates[1]
        if not check(home.HomeClubId==g.ClubId and away.AwayClubId==g.ClubId,"Wrong pair of games"):return false
        if not await click("campaign-advance-day",true):return false
        var watched:=await week_save()
        if not check(watched.CurrentDate==home.Date and present(watched,home.Id)!=flags.has("--absent")
            and watched.PersonalCareer.Trips.is_empty(),"Incorrect group attendance"):return false
        if not await capture("02-home.png") or not await click("campaign-advance-day",true):return false
        if not await click("read-day",true) or not await click("post-"+away.Id,true):return false
        var fares:=await week_save()
        if not await capture_folio("03-offers.png",platform_control("career-away-practice")):return false
        if flags.has("--bus"):
            var bus:=find_button("trip-AwayBus",true)
            var fast:=find_button("trip-AwayExpress",true)
            if not check(not platform_control("trip-AwayRail") and bus and bus.disabled and fast and fast.disabled
                and fares.PersonalCareer.Trips.is_empty(),"Wrong service or impossible departure"):return false
            proof=fares
        else:
            if not await click("trip-AwayRail",true):return false
            var paid:=await week_save()
            var trip:Dictionary=paid.PersonalCareer.Trips[0]
            if not check(trip.Travel==1 and trip.FixtureId.Value==away.Id and trip.Result==null and not present(paid,away.Id)
                and paid.MatchdayPlans==fares.MatchdayPlans and fares.Transactions.size()+1==paid.Transactions.size()
                and abs(paid.Transactions.back().Amount+trip.Cost)<0.001,"A reservation generated attendance or changed group plans"):return false
            if not await reload_career():return false
            for day in 6:
                if not await click("campaign-advance-day",true):return false
            proof=await week_save()
            if not check(proof.CurrentDate==away.Date and present(proof,away.Id) and
                proof.PersonalCareer.Trips[0].Result==0 and proof.PersonalCareer.Trips.size()==1,"Paid rail or arrival lost"):return false
            if not await capture("04-arrived.png"):return false
    if not await reload_career():return false
    print("GODOT LOCAL WEEK PASS ",g.Name," ",before.CurrentDate," -> ",proof.CurrentDate)
    return check(proof.PersonalCareer.IsPersonalMode and proof==await week_save(),"Reopening changed play")
