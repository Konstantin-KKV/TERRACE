extends "phase8_platform_route.gd"

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var donors:=OS.get_cmdline_user_args().has("--donors")
    var later:=OS.get_cmdline_user_args().has("--later")
    if not await click("nav-culture",true) or not await click("read-programme",true):return false
    var which:=platform_control("community-programme-kind") as OptionButton
    var size:=platform_control("community-programme-scale") as OptionButton
    if not check(which!=null and size!=null,"Missing programme choices"):return false
    if donors or later:
        which.select(2 if later else 1)
        which.item_selected.emit(which.selected)
    else:
        size.select(1)
        size.item_selected.emit(1)
    for t in 5:await process_frame
    if donors:
        var account:=platform_control("community-programme-payment") as OptionButton
        account.select(1)
        account.item_selected.emit(1)
    if not await click("community-crew-search",true):return false
    var button:=platform_control("community-crew-pay") as Button
    var detail:=platform_control("community-crew-quote") as Label
    if not check(button!=null and detail!=null,"No workable team: "+str(detail.text if detail!=null else "missing")):return false
    var day:String=button.get_meta("date")
    var cash:float=button.get_meta("cash")
    if not check((donors and cash==751) or ((not donors) and choose("Alternative","Другой вариант") in detail.text),
        "Missing revised scope or price: "+detail.text):return false
    if later and not check(day>="2026-07-11","Clashed with an earlier agreement"):return false
    if not await capture_folio("01-team.png",detail):return false
    if not await click("community-crew-pay",true):return false
    var saved:=await read_pointer_save()
    var booked:Dictionary=saved.CommunityEvents.back()
    var jobs:Array=booked.Team.Jobs
    if not check(saved.CommunityEvents.size()==before.CommunityEvents.size()+1 and
        saved.Transactions.size()==before.Transactions.size()+3 and booked.Scale==0 and
        booked.EventDate==day and jobs.size()==2 and jobs[0].Worker!=jobs[1].Worker and
        saved.Organizations.filter(func(o):return o.Id==owner)[0].Cash==cash,
        "Bill or crew does not match preview"):return false
    if donors and not check(saved.RestrictedFunds[0].Movements.back().Amount==60 and booked.FundId!=null,
        "Materials charged to restricted account"):return false
    if not await reload_career():return false
    if not await click("campaign-advance-week",true):return false
    if later and not await click("campaign-advance-week",true):return false
    var closed:=await read_pointer_save()
    var outcome:Dictionary=closed.CommunityEvents.filter(func(m):return m.Id==booked.Id)[0].Outcome
    if not check(outcome.Result==1 and outcome.Impact>0 and
        closed.History.filter(func(h):return h.Type=="EventTeamResult").size()==(6 if later else 2),
        "Shifts did not deliver"):return false
    if not await reload_career():return false
    var reopened:=await read_pointer_save()
    if not check(closed==reopened,"Result diverged"):return false
    if not await click("nav-culture",true) or not await click("read-programme",true):return false
    print("TEAM ",day," cash=",cash," work=",outcome.Impact," workers=",jobs.size())
    return await capture_folio("02-delivered.png",platform_control("community-event-archive"))
