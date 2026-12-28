extends "phase8_platform_route.gd"

func page()->bool:
    return await click("nav-culture",true) and await click("read-programme",true)

func capacity(before:Dictionary)->bool:
    var allow:=OS.get_cmdline_user_args().has("--local")
    var group:String=before.SelectedOrganizationId
    if not await page():return false
    var scope:=platform_control("community-programme-scale") as OptionButton
    var days:=platform_control("community-programme-days") as SpinBox
    if not check(scope!=null and days!=null,"Missing programme inputs"):return false
    scope.select(1)
    scope.item_selected.emit(1)
    days.value=6
    for frame in 7:await process_frame
    var limit:=platform_control("programme-authority") as Label
    var name:=platform_control("programme-volunteer") as OptionButton
    if not check(limit!=null and "52" in limit.text and name!=null and name.item_count==1 and
        "Aida" in name.text,"Only the qualified volunteer can take this order"):return false
    var target:String=platform_control("programme-event-date").text
    if not await capture_folio("01-order.png",limit):return false
    if not await click("programme-smaller" if allow else "programme-delegate",true):return false
    var asked:=await read_pointer_save()
    if not check(asked.FormatVersion==268 and asked.Transactions==before.Transactions and
        asked.ProgrammeOrders.size()==1 and asked.ProgrammeOrders[0].AllowLocal==allow and
        asked.ProgrammeOrders[0].Answer==null and platform_control("programme-authority")==null,
        "An instruction charged cash or could be signed twice"):return false
    if not await reload_career() or not check(asked==await read_pointer_save(),"Pending mandate changed"):return false
    if not await click("campaign-advance-day",true) or not await page():return false
    var reply:=platform_control("programme-answer") as Label
    if not check(reply!=null and ("35" in reply.text)==allow and
        platform_control("programme-event-date").text==target and platform_control("community-programme-kind")==null,
        "Wrong booking reply or a different draft date"):return false
    if not await capture_folio("02-reply.png",reply):return false
    if not await click("drive-planner",true) or not check(platform_control("community-programme-kind")!=null,
        "Did not return to planning"):return false
    if not await click("programme-record",true):return false
    var after:=await read_pointer_save()
    var answer:Dictionary=after.ProgrammeOrders[0].Answer
    var events:Array=after.CommunityEvents.filter(func(m):return m.OrganizationId==group)
    if not check(int(answer.Reply)==(1 if allow else 5) and events.size()==int(allow) and
        (not allow or events[0].Cost==35 and events[0].FundId==null and events[0].Scale==0),
        "Wrong permission, price or private payment"):return false
    if not await click("campaign-advance-week",true) or not await page():return false
    var end:=await read_pointer_save()
    var completed:Array=end.CommunityEvents.filter(func(m):return m.OrganizationId==group)
    if not check(completed.size()==int(allow) and (not allow or completed[0].Outcome.Impact==4 and
        completed[0].Outcome.Result==1 and end.Transactions.filter(func(t):return t.Id==completed[0].TransactionId).size()==1),
        "Wrong project delivery or repeated payment"):return false
    if not await capture_folio("03-end.png",platform_control("programme-answer")):return false
    if not await reload_career() or not check(end==await read_pointer_save(),"Programme result changed on load"):return false
    print("ORDER ",allow," ",answer.Reply)
    return true

func contribution(before:Dictionary)->bool:
    if not await click("read-membership",true):return false
    var goal:=platform_control("career-programme-goal") as Label
    if not check(goal!=null and choose("Proposed","Предложение") in goal.text and
        "35" not in goal.text and platform_control("programme-delegate")==null,"Private authority exposed"):return false
    if not await capture_folio("01-purpose.png",goal):return false
    if not await click("campaign-advance-day",true) or not await click("read-membership",true):return false
    var filed:=platform_control("career-programme-goal") as Label
    if not check(filed!=null and choose("On the programme","В программе") in filed.text and "35" not in filed.text,
        "Missing public booking or leaked payment"):return false
    if not await capture_folio("02-booked.png",filed):return false
    var saved:=await read_pointer_save()
    if not check(saved.ProgrammeOrders[0].Answer.Reply==0 and
        saved.PersonalCareer.Commitments==before.PersonalCareer.Commitments,"Player signed for a group"):return false
    if not await reload_career() or not check(saved==await read_pointer_save(),"Mandate lost after loading"):return false
    return true
