extends "phase73_balance_route.gd"

func cup_board()->bool:
    if node("cup-status")!=null and node("cup-status").is_visible_in_tree():return true
    if not await click("nav-world",true):return false
    return await click("world-open-exchange",true)

func capacity(before:Dictionary)->bool:
    if not await cup_board():return false
    var later:=OS.get_cmdline_user_args().has("--saturday")
    var label:=node("cup-weekend-offer") as Label
    if not check(label!=null and label.is_visible_in_tree() and "16" in label.text and "17" in label.text,
        "Expected the original date and revised refund cutoff"):return false
    if not await capture_folio("01-option.png",node("cup-status")):return false
    if later:
        if not await click("cup-weekend",true):return false
        var now:=await read_pointer_save()
        if not check(now.Transactions==before.Transactions and now.MatchdayPlans==before.MatchdayPlans and
            now.Interruption.Saturday.From=="2026-09-16" and now.Interruption.Saturday.To=="2026-09-19" and
            node("cup-weekend")==null and "19" in (node("cup-notice") as Label).text,"Incomplete switch"):return false
        if not await capture_folio("02-rebook.png",node("cup-status")):return false
        for key in ["cup-endorsement","cup-programme","cup-switch"]:
            if not await cup_board() or not await click(key,true):return false
            var paper:=node("archive-selected-detail") as Label
            var expected:="16" if key=="cup-programme" else "19"
            if not check(paper!=null and paper.is_visible_in_tree() and expected in paper.text,
                "Invalid date on "+key+" "+str(paper.text if paper else "none")):return false
            if not await capture_folio("03-"+key+".png",node("archive-desk")):return false
    var written:=await read_pointer_save()
    if not await click("campaign-load-command",true):return false
    for i in 800:
        await process_frame
        if node("campaign-loading")==null:break
    var status:=node("campaign-status") as Label
    if not check(status!=null and status.text==choose("Campaign loaded.","Кампания загружена."),"Load failed"):return false
    var loaded:=await read_pointer_save()
    if not check(loaded.Interruption==written.Interruption and loaded.History==written.History and loaded.Transactions==written.Transactions,
        "Reload rewrote the notices or fare"):return false
    for i in 2:
        if not await click("campaign-advance-week",true):return false
    var old:=await read_pointer_save()
    if not check(old.CurrentDate=="2026-09-16","Did not reach original matchday"):return false
    if not await cup_board():return false
    if not check(node("cup-first")!=null and (node("cup-second")==null)==later,"Phantom or missing score"):return false
    if later:
        for i in 3:
            if not await click("campaign-advance-day",true):return false
    if not await cup_board():return false
    if not check(node("cup-second")!=null,"Missing second result"):return false
    if not await capture_folio("04-final.png",node("cup-status")) or not await click("cup-second",true):return false
    var final:=await read_pointer_save()
    var rail:Array=final.MatchdayPlans.filter(func(p):return p.OrganizationId==before.SelectedOrganizationId and p.OptionId=="away-rail")
    var date:="2026-09-19" if later else "2026-09-16"
    return check(rail.size()==1 and rail[0].Outcome.ResolvedOn==date and final.CurrentDate==date,
        "Group travel and fixture resolved on different dates")
