extends "phase73_balance_route.gd"

func capacity(before:Dictionary)->bool:
    var travel:=not OS.get_cmdline_user_args().has("--decline")
    if not await click("nav-group",true) or not await click("council-open-roll",true):return false
    for frame in 8:await process_frame
    if not await capture_folio("01-invite.png",node("visit-desk")) or not await click("visit-book",true):return false
    var host:=await read_pointer_save()
    if not check(host.FormatVersion==225 and host.ArchiveVisits.size()==1 and
        host.Transactions.size()==before.Transactions.size()+1 and host.Transactions.back().Amount==-35,
        "Expected just one host charge"):return false
    if travel and not await click("visit-grant",true):return false
    if not await click("desk-switch",true):return false
    for frame in 9:await process_frame
    var pay:=node("visit-pay") as Button
    if not check(pay!=null and pay.disabled!=travel,"Unexpected right to spend"):return false
    if not await capture_folio("02-guest.png",node("visit-desk")):return false
    if not await click("visit-pay" if travel else "visit-decline",true):return false
    var answer:=await read_pointer_save()
    var bills:Array=answer.Transactions.filter(func(t):return t.Category=="Archive delegation")
    if not check(bills.size()==int(travel) and (not travel or (bills[0].Amount==-60 and
        bills[0].Source==answer.SelectedOrganizationId)) and answer.SelectedOrganizationId!=before.SelectedOrganizationId,
        "Wrong payer, double charge or no receipt"):return false
    if not await reload_career() or not check(answer==await read_pointer_save(),"Changed reservation"):return false
    for action in ["campaign-advance-week","campaign-advance-day","campaign-advance-day","campaign-advance-day"]:
        if not await click(action,true):return false
        for frame in 9:await process_frame
    if not await click("nav-group",true) or not await click("council-open-roll",true):return false
    for frame in 8:await process_frame
    var done:=await read_pointer_save()
    if not check(done.CurrentDate==done.ArchiveVisits[0].Day and done.ArchiveVisits[0].Result==(0 if travel else 1) and node("visit-result")!=null and
        node("visit-pay")==null and done.ArchiveLetters==before.ArchiveLetters and
        done.History.filter(func(r):return r.Type=="ReadingRoomVisit").size()==1,"Exchange outcome or prior correspondence"):return false
    if not await capture_folio("03-report.png",node("visit-desk")) or not await click("desk-switch",true):return false
    for frame in 9:await process_frame
    var shared:=await read_pointer_save()
    if not check(shared.SelectedOrganizationId==before.SelectedOrganizationId and node("visit-result")!=null
        and node("visit-book")==null,"Host missing the annual decision"):return false
    if not await capture_folio("04-host.png",node("visit-desk")) or not await reload_career():return false
    if not check(shared==await read_pointer_save(),"Changed exchange on second load"):return false
    print("GODOT READING VISIT PASS ",choose("EN","RU")," travel=",travel," host=35 guests=",60 if travel else 0)
    return true
