extends "phase73_balance_route.gd"

func civic_view()->bool:
    return await click("nav-world",true) and await click("world-open-chronicle",true)

func see_paper(key:String)->bool:
    return check(node("civic-publication").get_meta("source","")==key,"Incorrect review or country")

func choose_paper(index:int)->void:
    var year:=node("civic-year") as OptionButton
    year.select(index)
    year.item_selected.emit(index)
    for frame in 5: await process_frame

func capacity(before:Dictionary)->bool:
    if not await civic_view():return false
    var first:Dictionary=before.CivicLife[0]
    if "--cabinet" in OS.get_cmdline_user_args():
        var group:Array=before.CivicLife.filter(func(p):return p.Country==first.Country)
        var most:Dictionary=group.back()
        var former:Dictionary=group.filter(func(p):return p.Cabinet<most.Cabinet).back()
        var successor:Dictionary=group.filter(func(p):return p.Cabinet==most.Cabinet).front()
        if not see_paper(most.Record.Value) or not check(node("civic-next-cabinet")==null,"Future cabinet disclosed"):return false
        if not await click("civic-previous-cabinet",true) or not see_paper(former.Record.Value):return false
        if not await capture_folio("01-previous.png",node("civic-year")):return false
        if not await click("civic-next-cabinet",true) or not see_paper(successor.Record.Value):return false
        if not await capture_folio("02-successor.png",node("civic-direction")):return false
        await choose_paper(group.size()-1)
        if not see_paper(first.Record.Value) or not check(node("civic-previous-cabinet")==null,"Earlier term invented"):return false
        if not await click("civic-hearing-record",true):return false
        var source:String=before.ClubTransitions[0].AccessReviews[0].Decision.Record.Value
        if not check(node("archive-open-document").get_meta("history_id","")==source.replace("-","") and before==await read_pointer_save(),
            "Older cabinet redirected to latest ruling or changed state"):return false
        if not await capture_folio("03-basis.png",node("archive-open-document")):return false
        print("GODOT CABINET PASS ",choose("EN","RU")," editions=",group.size()," cabinet=",most.Cabinet)
        return true
    if not see_paper(first.Record.Value) or not check(node("civic-our-issue")==null and node("civic-our-gate")==null and
        node("civic-next-cabinet")==null,"Future activity in starting edition"):return false
    if not await click("civic-country-1",true) or not check(node("civic-book-evening")==null,"Foreign offer"):return false
    if not await click("civic-country-0",true) or not await capture_folio("01-offer.png",node("civic-book-evening")):return false
    if not await click("civic-book-evening",true):return false
    var paid:=await read_pointer_save()
    if not check(paid.Transactions.back().Amount==-35 and paid.CivicLife==before.CivicLife and
        node("civic-book-evening")==null,"Price, duplicate or early credit"):return false
    if not await click("campaign-advance-week",true) or not await click("campaign-save-command",true):return false
    if not await reload_career() or not await civic_view():return false
    var later:=await read_pointer_save()
    if not see_paper(later.CivicLife[2].Record.Value) or not check(later.CurrentDate=="2026-10-01" and
        later.CivicLife[2].Signals.Culture==3 and node("civic-our-room")!=null and
        node("civic-our-issue")!=null and node("civic-our-gate")!=null,"Missing evidence"):return false
    if not await capture_folio("02-evidence.png",node("civic-factors")):return false
    if not await click("civic-country-1",true) or not check(node("civic-our-room")==null and node("civic-our-issue")==null and
        node("civic-our-gate")==null,"Local activity leaked into foreign report"):return false
    if not await click("civic-country-0",true) or not await click("civic-our-room",true):return false
    var mine:Array=later.CommunityEvents.filter(func(e):return e.OrganizationId==later.SelectedOrganizationId)
    var meeting:String=mine.back().Outcome.HistoryId
    if not check(node("archive-open-document").get_meta("history_id","")==meeting.replace("-","") and
        later==await read_pointer_save(),"Wrong receipt or state after reading"):return false
    if not await capture_folio("03-room.png",node("archive-open-document")):return false
    print("GODOT LOCAL EVIDENCE PASS ",choose("EN","RU")," paid 35, culture 3, checked source after reload")
    return true
