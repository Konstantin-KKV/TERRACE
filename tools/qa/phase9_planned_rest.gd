extends "phase9_week.gd"

func snapshot_rest()->Dictionary:
    if not await click("campaign-save-command",true):return {}
    return read_slot()

func contribution(before:Dictionary)->bool:
    var flags:=OS.get_cmdline_user_args()
    var cancel:=flags.has("--cancel")
    if flags.has("--large-ui"):root.content_scale_factor=1.25
    if not check(before.CurrentDate=="2026-09-02" and before.PersonalCareer.Health<=82,"Expected a tired worker"):return false
    if not await open_book():return false
    if not check(find_button("trip-HomeTicket",true).disabled,"Evening ticket already available to exhausted worker"):return false
    if not check(not platform_control("week-rest-plan") and find_button("act-Rest",true).disabled,
        "Expected an occupied evening"):return false
    if not await click("week-date-1",true):return false
    var reserve:=platform_control("week-rest-plan")
    if not check(reserve and choose("2 h left","останется 2 ч") in (reserve as Button).text,
        "Wrong free time after tomorrow's rest"):return false
    if not await capture_folio("01-before.png",reserve):return false
    if not await click("week-rest-plan",true):return false
    var held:=await snapshot_rest()
    var c:Dictionary=held.PersonalCareer
    if not check(held.FormatVersion==310 and c.Health==before.PersonalCareer.Health and
        c.Activities==before.PersonalCareer.Activities and c.RestPlans.size()==1 and c.RestPlans[0].On=="2026-09-03"
        and c.RestPlans[0].Result==null and not platform_control("week-rest-plan") and
        before.Transactions==held.Transactions,"Reservation healed, repeated or took money"):return false
    if not await reload_career() or not await open_book() or not await click("week-date-1",true):return false
    var time:=platform_control("week-time") as Label
    if not check(time and choose("Rest","Отдых") in time.text and platform_control("week-rest-release") and
        not platform_control("week-rest-plan"),"Reload lost protected hours"):return false
    if not await capture_folio("02-held.png",time):return false
    if cancel:
        if not await click("week-rest-release",true):return false
        if not check(platform_control("week-rest-plan")!=null,"Cancellation did not release tomorrow"):return false
    if not await click("campaign-advance-day",true):return false
    var after:=await snapshot_rest()
    var result:Dictionary=after.PersonalCareer
    var rest:Dictionary=result.RestPlans[0]
    var expected:int=int(c.Health)+(0 if cancel else 18)
    var actor:String=c.CharacterId.Value
    var own:=func(t):return t.Source==actor or t.Destination==actor
    print("RECOVERY CHECK now ",after.CurrentDate," health ",result.Health," vs ",expected," result ",rest.Result,
        " activities ",result.Activities.size()," vs ",c.Activities.size()," new ledger lines ",
        after.Transactions.size()-before.Transactions.size()," own ",after.Transactions.filter(own).size()-before.Transactions.filter(own).size())
    if not check(result.Health==expected and rest.Result==(1 if cancel else 0) and
        result.Activities.size()==c.Activities.size()+(0 if cancel else 1) and
        before.Transactions.filter(own)==after.Transactions.filter(own),
        "Wrong recovery, action count or charge"):return false
    if not await reload_career() or not check(after==await snapshot_rest(),"Duplicate recovery on reload"):return false
    if not await open_book() or not await click("week-date-0",true):return false
    if cancel:
        if not check(not platform_control("week-rest-diary") and not find_button("act-Rest",true).disabled,
            "Cancelled rest took the day"):return false
    else:
        var a:Dictionary=result.Activities.back()
        if not check(a.Kind==0 and a.Hours==2 and a.On==after.CurrentDate and rest.Before==c.Health and
            rest.After==expected and find_button("act-Rest",true).disabled,"Rest missing or repeatable"):return false
        if not await click("week-rest-diary",true):return false
        if not check(text_visible(choose("Set aside on","Запланировано")) and text_visible(str(int(c.Health))+" → "+str(expected)),
            "No dated recovery in private journal"):return false
    if not await capture("03-result.png") or not await click("read-day",true):return false
    var ticket:=find_button("trip-HomeTicket",true)
    if not check(ticket and ticket.disabled==cancel,"Gate condition did not track recovery"):return false
    if not cancel:
        if not await click("trip-HomeTicket",true):return false
        var paid:=await snapshot_rest()
        var trip:Dictionary=paid.PersonalCareer.Trips.back()
        if not check(trip.Cost==22 and trip.Result==null and paid.Transactions.back().Id==trip.TransactionId
            and paid.Transactions.back().Amount==-22 and paid.PassportStamps==after.PassportStamps,
            "Expected one home ticket, no early stamp"):return false
        if not await click("campaign-advance-day",true):return false
        var matchday:=await snapshot_rest()
        var marks:Array=matchday.PassportStamps.filter(func(s):return s.CharacterId==actor and s.FixtureId==trip.FixtureId.Value)
        var ticket_result=matchday.PersonalCareer.Trips.back().Result
        print("GATE CHECK ",matchday.CurrentDate," outcome ",ticket_result," stamps ",marks.size(),
            " prior membership test ",ticket_result in [0,1]," health ",matchday.PersonalCareer.Health)
        if not check(matchday.CurrentDate=="2026-09-04" and (ticket_result==0 or ticket_result==1) and
            marks.size()==1,"Expected a single match admission"):return false
        if not await capture("04-match.png") or not await reload_career():return false
        if not check(matchday==await snapshot_rest(),"Admission changed on reload"):return false
    print("GODOT SCHEDULED REST PASS ",int(c.Health)," -> ",expected," released=",cancel)
    return true
