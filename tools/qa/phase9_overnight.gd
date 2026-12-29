extends "phase9_week.gd"

func current_save()->Dictionary:
    if not await click("campaign-save-command",true):return {}
    return read_slot()

func attendance(data:Dictionary,id:String)->int:
    return data.PassportStamps.filter(func(s):return s.CharacterId==data.PersonalCareer.CharacterId.Value and s.FixtureId==id).size()

func check_cutoff(game:Dictionary,skip:bool)->bool:
    if not await click("campaign-advance-decision",true):return false
    var line:=(node("campaign-status") as Label).text
    print("ROOM STOP ",line)
    var terms:=platform_control("stay-terms-AwayRail")
    var purchase:=find_button("stay-pay-AwayRail",true)
    if not check(terms and terms.has_focus() and purchase and not purchase.disabled and
        choose("two nights","две ночи") in line and "86.03" in line.replace(",",".") and "16" in line,
        "Expected the room cut-off and focus on terms, not payment"):return false
    if not await capture("01-stop.png"):return false
    var due:=await current_save()
    if not check(due.CurrentDate=="2026-09-16" and due.PersonalCareer.Trips.is_empty(),"Missed deadline or debited on review"):return false
    if not await reload_career() or not await click("campaign-advance-decision",true):return false
    if not check(due==await current_save(),"Paused twice but the journey changed"):return false
    if skip:
        if not await click("campaign-advance-day",true) or not await click("post-"+game.Id,true):return false
        var fast:=find_button("trip-AwayExpress",true)
        if not check(fast and not fast.disabled and not platform_control("stay-pay-AwayRail") and
            platform_control("stay-block-AwayRail"),"Expired stay displaced a normal express"):return false
        if not await capture_folio("02-skip.png",fast) or not await click("trip-AwayExpress",true):return false
    elif not await click("stay-pay-AwayRail",true):return false
    var paid:=await current_save()
    if not check(paid.PersonalCareer.Trips.size()==1 and (paid.PersonalCareer.Trips[0].get("Stay")==null)==skip,
        "Wrong ticket after the deadline decision"):return false
    if not await reload_career():return false
    print("GODOT ROOM WINDOW PASS skip ",skip)
    return check(paid==await current_save(),"Journey lost on reload")

func contribution(before:Dictionary)->bool:
    var flags:=OS.get_cmdline_user_args()
    if flags.has("--large-ui"):root.content_scale_factor=1.25
    var g:Dictionary=before.Organizations.filter(func(o):return o.Id==before.SelectedOrganizationId)[0]
    var games:Array=before.Fixtures.filter(func(f):return f.AwayClubId==g.ClubId and f.Date>before.CurrentDate)
    games.sort_custom(func(x,y):return x.Date<y.Date)
    var game:Dictionary=games[0]
    if flags.has("--deadline"):return await check_cutoff(game,flags.has("--skip"))
    var mode:="AwayExpress" if flags.has("--express") else ("AwayBus" if flags.has("--bus") else "AwayRail")
    var action:="stay-pay-"+mode
    if not await click("post-"+game.Id,true):return false
    var day:=find_button("trip-"+mode,true)
    var terms:=platform_control("stay-terms-"+mode)
    if not check(day and day.disabled and (terms!=null or platform_control("long-route-"+mode)!=null) and before==await current_save(),
        "A direct day ticket was offered or reading changed the save"):return false
    if flags.has("--far"):
        if not check(not terms and not platform_control(action) and not platform_control("stay-pay-AwayExpress"),
            "Impossible 4100 km return offered"):return false
        return await capture_folio("01-far.png",day)
    if not check(terms!=null,"Missing overnight schedule"):return false
    if not await capture_folio("01-route.png",platform_control("trip-terms-"+mode)):return false
    if flags.has("--family"):
        var why:=platform_control("stay-block-"+mode) as Label
        if not check(why and choose("committed","планы") in why.text and not platform_control(action),
            "Sunday away despite a paid home visit"):return false
        return check(await current_save()==before,"A closed offer took payment")
    var amount:float=terms.get_meta("total")
    var hours:int=terms.get_meta("total_hours")
    var start:String=terms.get_meta("departure")
    if not check(find_button(action,true)!=null and hours>10,"Unavailable bookable schedule"):return false
    var display:=platform_control("trip-price-"+mode) as Label
    if not check(display and display.get_meta("cents")==roundi(100*amount) and
        abs(display.text.replace(",",".").to_float()-amount)<0.001,"Price excludes rooms"):return false
    if not await click(action,true):return false
    var paid:=await current_save()
    if not check(paid.FormatVersion==309 and paid.PersonalCareer.Trips.size()==before.PersonalCareer.Trips.size()+1,
        "Purchase did not record the new terms"):return false
    var t:Dictionary=paid.PersonalCareer.Trips.back()
    var s:Dictionary=t.Stay.Schedule
    if not check(t.Stay.Match==game.Date and t.Hours==s.Matchday and hours==s.Outward+t.Hours+s.Return and
        abs(t.Cost-amount)<0.001 and abs(amount-t.Stay.Rooms-t.Stay.Fare)<0.001 and paid.Transactions.size()==before.Transactions.size()+1 and
        abs(paid.Transactions.back().Amount+amount)<0.001 and paid.Transactions.back().Id==t.TransactionId and
        paid.Organizations==before.Organizations and paid.MatchdayPlans==before.MatchdayPlans and
        attendance(paid,game.Id)==0 and paid.History.any(func(h):return h.Type=="PrivateAwayStay" and h.RestrictedTo==[] and t.TransactionId in h.RelatedEntityIds),
        "Wrong dates, ledger, party or admission"):return false
    if not await reload_career() or not await click("post-"+game.Id,true):return false
    var receipt:=platform_control("stay-booked")
    if not check(receipt and receipt.get_meta("departure")==start and not platform_control(action),
        "No saved receipt or another sale offered"):return false
    if not await capture_folio("02-paid.png",receipt):return false
    if flags.has("--work"):
        var job:=find_button("work-FullTime",true)
        var warning:=platform_control("career-pay-conflict") as Label
        if not check(job and job.disabled and choose("overnight trip","оплаченным выездом") in job.tooltip_text and
            warning and "24" in warning.text and "2" in warning.text,"Return shift conflict not shown"):return false
        if not await capture_folio("03-work.png",warning) or not await click("ticket-return",true):return false
        if not await click("ticket-return-confirm",true):return false
        if not await click("work-FullTime",true):return false
        var changed:=await current_save()
        if not check(changed.PersonalCareer.Employment!=paid.PersonalCareer.Employment and
            changed.Transactions.back().Category=="Personal: Ticket refund","After refund work change failed"):return false
        if not await reload_career():return false
        print("GODOT ROOM SHIFT PASS")
        return check(changed==await current_save(),"Change after releasing the return was lost")
    if flags.has("--refund"):
        if not await click("ticket-return",true) or not await click("ticket-return-keep",true):return false
        if not check(paid==await current_save(),"Keep booking issued a refund"):return false
        if not await click("ticket-return",true) or not await click("ticket-return-confirm",true):return false
        var returned:=await current_save()
        var credit:Dictionary=returned.Transactions.back()
        if not check(credit.Category=="Personal: Ticket refund" and abs(credit.Amount-floor(amount*80+0.0001)/100.0)<0.001
            and returned.Transactions.size()==paid.Transactions.size()+1 and not platform_control("ticket-return"),
            "Wrong refund before outward travel"):return false
        if not await capture("03-credit.png") or not await reload_career():return false
        print("GODOT RETURN STAY PASS ",amount," refund ",credit.Amount)
        return check(returned==await current_save(),"Refund did not survive reload")
    if not await open_book():return false
    for i in [4,5,6]:
        if not await click("week-date-"+str(i),true):return false
        var note:=platform_control("week-time") as Label
        if not check(note and choose("Away from home","В дороге") in note.text,"No reserved travel on "+str(i)):return false
    if not await capture_folio("03-dates.png",platform_control("personal-week")):return false
    for i in 4:
        if not await click("campaign-advance-day",true):return false
    var riding:=await current_save()
    if not await click("post-"+game.Id,true):return false
    if not check(riding.CurrentDate==start and not platform_control("ticket-return") and attendance(riding,game.Id)==0,
        "Refund after departure or early stamp"):return false
    if not await click("campaign-advance-day",true):return false
    var result:=await current_save()
    if not check(result.CurrentDate==game.Date and result.PersonalCareer.Trips.back().Result==0 and
        attendance(result,game.Id)==1,"No unique admission at kickoff"):return false
    if not await capture("04-arrived.png") or not await click("campaign-advance-day",true) or not await open_book():return false
    if not await click("week-date-0",true):return false
    var still:=platform_control("week-time") as Label
    if not check(still and choose("Away from home","В дороге") in still.text,"Return leg released too early"):return false
    var coming:=await current_save()
    if not await reload_career():return false
    print("GODOT OVERNIGHT PASS ",mode," ",hours," h ",amount," ",game.Date)
    return check(coming==await current_save(),"On-road save lost a leg")
