extends "phase8_platform_route.gd"

func capacity(before:Dictionary)->bool:
    var args:=OS.get_cmdline_user_args()
    var lead:=7 if "--interim" in args else (4 if "--ordinary" in args else 6)
    if not await click("nav-culture",true) or not await click("read-programme",true):return false
    var which:=platform_control("community-programme-kind") as OptionButton
    var scale:=platform_control("community-programme-scale") as OptionButton
    var days:=platform_control("community-programme-days") as SpinBox
    if not check(which!=null and scale!=null and days!=null,"Missing planner"):return false
    which.select(0)
    which.item_selected.emit(0)
    scale.select(1)
    scale.item_selected.emit(1)
    days.value=4
    for frame in 6:await process_frame
    var quote:=platform_control("community-forecast") as Label
    var link:=platform_control("community-reading-bulletin")
    var reserve:=platform_control("community-reserve") as Button
    var phrase:=choose("open reading ","открытый вечер за ")+str(lead)
    if not check(quote!=null and phrase in quote.text and link!=null and reserve!=null and reserve.disabled==(lead>4),"Wrong notice or payment enabled"):return false
    if not await capture_folio("01-terms.png",link):return false
    if "--source" in args:
        if not await click("community-reading-bulletin",true):return false
        var issue:=platform_control("civic-publication")
        var law:=platform_control("civic-reading-notice") as Label
        var domestic:Array=before.CivicLife.filter(func(e):return e.Country==before.CivicLife[0].Country)
        if not check(issue!=null and law!=null and phrase in law.text and issue.get_meta("source","")==domestic.back().Record.Value,"Wrong bulletin"):return false
        if not await capture_folio("02-source.png",law):return false
        var preview:=await read_pointer_save()
        return check(preview.Transactions==before.Transactions and preview.get("CommunityEvents",[])==before.get("CommunityEvents",[]),"Reading spent cash")
    if "--crew" in args:
        if not await click("community-crew-search",true):return false
        var offer:=platform_control("community-crew-pay") as Button
        var details:=platform_control("community-crew-quote") as Label
        if not check(offer!=null and offer.get_meta("date","")=="2026-10-05" and details!=null and
            choose("Alternative","Другой вариант") in details.text,"No same-day fallback"):return false
        if not await capture_folio("02-staff.png",offer) or not await click("community-crew-pay",true):return false
        var staffed:=await read_pointer_save()
        var event:Dictionary=staffed.CommunityEvents.back()
        if not check(event.Scale==0 and event.Cost==35 and event.EventDate=="2026-10-05" and
            event.Team.Jobs.size()==2 and event.Team.Jobs[0].Worker!=event.Team.Jobs[1].Worker,"Wrong size or crew"):return false
        for day in 4:
            if not await click("campaign-advance-day",true):return false
        var held:=await read_pointer_save()
        var final:Dictionary=held.CommunityEvents.filter(func(e):return e.Id==event.Id)[0]
        if not check(final.Outcome.Result==1 and final.Outcome.Participants.size()==2,"Local evening failed"):return false
        if not await reload_career():return false
        return check(await read_pointer_save()==held,"Staffed evening did not survive")
    var local:="--local" in args
    if local:
        scale.select(0)
        scale.item_selected.emit(0)
        days.value=2
    elif lead>4:
        if not await click("community-other-date",true):return false
    for frame in 6:await process_frame
    if not check(days.value==(2 if local else lead) and not reserve.disabled and link.visible!=local,"Bad alternative"):return false
    if not await capture_folio("02-pay.png",reserve) or not await click("community-reserve",true):return false
    var paid:=await read_pointer_save()
    var meeting:Dictionary=paid.CommunityEvents.back()
    if not check(paid.Transactions.size()==before.Transactions.size()+1 and meeting.OrganizationId==before.SelectedOrganizationId and
        meeting.Kind==0 and meeting.Scale==(0 if local else 1) and meeting.Cost==(35 if local else 52.5) and
        meeting.EventDate==str(before.CurrentDate).left(8)+"0"+str(3 if local else lead+1),"Incorrect booking"):return false
    if not await reload_career():return false
    var restored:=await read_pointer_save()
    return check(restored.CommunityEvents==paid.CommunityEvents and restored.Transactions==paid.Transactions,"Booking changed across reload")
