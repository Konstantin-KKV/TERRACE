extends "phase8_platform_route.gd"

func team_desk()->bool:
    if platform_control("event-crew")!=null:return true
    if not await click("nav-culture",true):return false
    if not await click("read-programme",true):return false
    for i in 12:await process_frame
    return check(platform_control("event-crew")!=null,"Missing team on the active date")

func capacity(before:Dictionary)->bool:
    if not await team_desk():return false
    if OS.get_cmdline_user_args().has("--decline"):
        var workers:=platform_control("crew-worker") as OptionButton
        var tasks:=platform_control("crew-role") as OptionButton
        var aida:=-1
        for i in workers.item_count:
            if "Aida" in workers.get_item_text(i):aida=i
        if not check(aida>=0,"Missing returning worker"):return false
        workers.select(aida)
        workers.item_selected.emit(aida)
        await process_frame
        var offer:=platform_control("crew-book") as Button
        var terms:=platform_control("crew-details") as Label
        if not check(offer.disabled and choose("Declined","Отказ") in terms.text,"Unwilling worker forced into dispatch"):return false
        if not await capture_folio("01-refusal.png",platform_control("community-event-archive")):return false
        tasks.select(1)
        tasks.item_selected.emit(1)
        workers.select(aida)
        workers.item_selected.emit(aida)
        if not check(not offer.disabled,"Packing is still refused"):return false
        if not await click("crew-book",true):return false
        var assigned:=await read_pointer_save()
        var signed:Dictionary=assigned.CommunityEvents[1].Team.Jobs[0]
        if not check(signed.Missed==1 and signed.Experience==0 and signed.Task==3 and
            signed.Worker==before.CommunityEvents[0].Team.Jobs[0].Worker,"Missed work became experience"):return false
        if not await click("campaign-advance-week",true):return false
        var state:=await read_pointer_save()
        if not check(state.CommunityEvents[1].Outcome.Impact==0 and state.Transactions.filter(
            func(t):return t.Category=="EventTeamSupplies").size()==2,"Understaffed project produced a reward"):return false
        if not await reload_career() or not await team_desk():return false
        var short:=platform_control("crew-result-Table") as Label
        if not check(short!=null and choose("Too few","Не хватило") in short.text,"Lost shortfall"):return false
        return await capture_folio("02-short.png",platform_control("community-event-archive"))
    var solo:=OS.get_cmdline_user_args().has("--solo")
    var expected:=1 if solo else 2
    var due:String=before.CommunityEvents[0].EventDate
    if not await capture_folio("01-offer.png",platform_control("community-event-archive")):return false
    for count in expected:
        var info:=platform_control("crew-details") as Label
        var pay:=platform_control("crew-book") as Button
        print("CREW OFFER ",info.text if info else "none")
        if not check(pay!=null and not pay.disabled,"Missing available volunteer"):return false
        if not await click("crew-book",true):return false
        var now:=await read_pointer_save()
        var jobs:Array=now.CommunityEvents[0].Team.Jobs
        if not check(jobs.size()==count+1 and now.FormatVersion>=240 and
            now.Transactions.filter(func(t):return t.Category=="EventTeamSupplies").size()==jobs.size() and
            now.History.filter(func(h):return h.Type=="EventTeamBooked").size()==jobs.size(),
            "Duplicated bookings or missing receipt"):return false
    if not await reload_career() or not await team_desk():return false
    if not check((platform_control("crew-book")!=null)==solo,"Open jobs changed at reload"):return false
    if not await capture_folio("02-booked.png",platform_control("community-event-archive")):return false
    if not await click("campaign-advance-week",true):return false
    var closed:=await read_pointer_save()
    var result:Dictionary=closed.CommunityEvents[0].Outcome
    print("CREW RESULT ",due," impact=",result.Impact," hands=",result.Participants.size())
    if not check(closed.History.filter(func(h):return h.Type=="EventTeamResult").size()==expected and
        result.Date==due and result.Participants.size()==2,"Invalid attendance or project report"):return false
    if not await reload_career() or not await team_desk():return false
    var line:=platform_control("crew-result-Artwork") as Label
    if not check(line!=null and "+" in line.text and platform_control("crew-book")==null and
        (platform_control("crew-result-Camera")!=null)!=solo,"Missing true role result after reload"):return false
    if not await capture_folio("03-work.png",platform_control("community-event-archive")):return false
    if not await click("crew-paper-Artwork",true):return false
    for i in 18:await process_frame
    var paper:=platform_control("archive-selected-detail") as Label
    print("CREW ARCHIVE ",paper.text if paper else "missing")
    if not check(paper!=null and choose("Artwork","Оформление") in paper.text,"Wrong project paper"):return false
    return await capture_folio("04-entry.png",platform_control("archive-desk"))
