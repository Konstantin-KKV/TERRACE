extends "phase8_platform_route.gd"

func contribution(before:Dictionary)->bool:
    var regular:=OS.get_cmdline_user_args().has("--regular")
    var ordinary:=OS.get_cmdline_user_args().has("--ordinary")
    var swap:=not regular and not ordinary
    var duty:Dictionary=before.StandBreaks[0]
    var team:String=duty.Group.Value
    var trip:Dictionary=before.MatchdayPlans.filter(func(p):return p.OrganizationId==team and p.FixtureId!=duty.First.Value)[0]
    if not await click("read-day",true):return false
    var base:=find_button("civil-CommunityDesk",true)
    var combined:=find_button("civil-CommunityDesk-Wednesday",true)
    if not check(base!=null and base.get_meta("first_pay_cents")==3400 and
        base.get_meta("wed")==6 and base.get_meta("fri")==6 and (combined==null)==ordinary,"Wrong eligibility for temporary work"):return false
    if not ordinary and not check(combined.get_meta("wed")==5 and combined.get_meta("fri")==7 and
        combined.get_meta("first_pay_cents")==3400,"Combined hours or pay mismatch"):return false
    if not await capture_folio("01-jobs.png",base):return false
    if not await click_button(combined if swap else base):return false
    var signed:=await read_pointer_save()
    var post:Dictionary=signed.PersonalCareer.Postings[0]
    if not check(signed.Transactions==before.Transactions and post.has("CoverProof")==swap and
        (not swap or signed.FormatVersion==286 and post.CoverProof==duty.Cover.Proof),"Missing cover shift or paid up front"):return false
    if not await reload_career() or not await click("read-day",true):return false
    if not await click("post-"+str(trip.FixtureId),true):return false
    var book:=find_button("away-day-WithGroup-",true,true)
    if not check(book!=null and book.disabled!=swap,"The Friday conflict did not follow the schedule"):return false
    if not await capture_folio("02-friday.png",book):return false
    if swap and not await click_button(book):return false
    for week in 5:
        if not await click("campaign-advance-week",true):return false
    var end:=await read_pointer_save()
    var payments:Array=end.Transactions.slice(before.Transactions.size()).filter(func(t):return t.Category=="Personal: Weekly pay")
    var day:Dictionary=end.MatchdayPlans.filter(func(p):return p.OrganizationId==team and p.FixtureId==trip.FixtureId)[0].Outcome
    if not check(payments.size()==5 and payments.slice(1).all(func(t):return t.Amount==34) and
        (duty.Member.Value in day.AttendeeIds)!=ordinary and (post.Work!=null) and
        (before.PersonalCareer.CharacterId.Value in day.AttendeeIds)==swap,"Wrong attendance or payroll"):return false
    if not await reload_career() or not await click("read-personal-money",true):return false
    print("COVER-ROTA swap=",swap," ordinary=",ordinary," present=",day.AttendeeIds.size())
    return await capture_folio("03-payroll.png",node("journal-page"))
