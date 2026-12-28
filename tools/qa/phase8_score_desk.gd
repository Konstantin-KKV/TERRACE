extends "phase8_platform_route.gd"

func contribution(before:Dictionary)->bool:
    var poor:=OS.get_cmdline_user_args().has("--poor")
    var who:String=before.PersonalCareer.CharacterId.Value
    var club:String=before.Fixtures[0].HomeClubId
    var games:Array=before.Fixtures.filter(func(f):return f.Date>before.CurrentDate and f.AwayClubId==club)
    if not check(not games.is_empty(),"No away game"):return false
    var game:String=games.front().Id
    if not await click("post-"+game,true):return false
    var remote:=platform_control("away-day-ScoreDesk") as Button
    if not check(remote!=null and not remote.disabled,"Missing home brief"):return false
    if poor:
        var regular:=platform_control("trip-AwayRail") as Button
        var express:=platform_control("trip-AwayExpress") as Button
        if not check(regular!=null and express!=null and regular.disabled and express.disabled,
            "Expected both tickets over budget"):return false
    if not await capture_folio("01-alternative.png",remote):return false
    if not await click("away-day-ScoreDesk",true):return false
    var signed:=await read_pointer_save()
    var choice:Dictionary=signed.PersonalCareer.AwayDays.back()
    if not check(signed.FormatVersion==245 and signed.Transactions==before.Transactions and choice.Choice==3
        and choice.Fixture.Value==game and choice.Result==null,"Wrong reservation or premature payment"):return false
    if not await reload_career() or not await click("post-"+game,true):return false
    if not check(platform_control("score-desk-receipt")!=null and platform_control("trip-AwayRail")==null,
        "Reservation lost or a second trip offered"):return false
    for week in (4 if poor else 2):
        if not await click("campaign-advance-week",true):return false
    var settled:=await read_pointer_save()
    var report:Dictionary=settled.PersonalCareer.AwayDays.back()
    if not check(report.Result==8 and report.Wage==null and settled.PassportStamps.filter(
        func(s):return s.CharacterId==who and s.FixtureId==game).is_empty(),"Remote work became a visit or wage"):return false
    if not await reload_career() or not await click("read-career-path",true) or not await click("career-path-Life",true):return false
    var history:=platform_control("career-path-events") as ItemList
    for i in mini(20,history.item_count):
        history.select(i)
        history.item_selected.emit(i)
        for t in 3:await process_frame
        if platform_control("score-desk-result")!=null:break
    var proof:=platform_control("score-desk-result") as Label
    if not check(proof!=null and "–" in proof.text,"Missing score in personal journal"):return false
    if not await capture_folio("02-brief.png",proof):return false
    if not await click("read-day",true):return false
    var post:=platform_control("civil-CopyDesk") as Button
    if poor:return check(post==null,"Single brief unlocked paid work")
    if not check(post!=null and not post.disabled,"Two briefs did not qualify"):return false
    if not await capture_folio("03-copy.png",post) or not await click("civil-CopyDesk",true):return false
    var contract:=await read_pointer_save()
    var work:Dictionary=contract.PersonalCareer.Postings.back().Work
    if not check(work.First.Source==contract.PersonalCareer.AwayDays[0].Outcome and work.Latest.Source==report.Outcome,
        "Contract cites another portfolio"):return false
    if not await reload_career():return false
    for week in 2:
        if not await click("campaign-advance-week",true):return false
    var paid:=await read_pointer_save()
    var wages:Array=paid.Transactions.slice(contract.Transactions.size()).filter(func(t):return t.Category=="Personal: Weekly pay")
    print("SCORE DESK ",wages.map(func(t):return t.Amount))
    return check(wages.size()==2 and wages.back().Amount==36,"Missing paid copy work")
