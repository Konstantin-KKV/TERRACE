extends "phase73_balance_route.gd"

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var joint:=not OS.get_cmdline_user_args().has("--ordinary")
    var held:=func(m):return m.Group.Value==owner
    var old:Array=before.StandMinutes.filter(held)
    if not await click("front-compact",true):return false
    for i in 12:await process_frame
    if not check(node("joint-pair")!=null and node("stand-call")!=null and node("stand-keep")!=null and
        node("stand-joint")!=null,"Missing voluntary alternative"):return false
    if not await capture_folio("01-offer.png",node("stand-joint")):return false
    if not await click("stand-joint" if joint else "stand-call",true):return false
    var answer:=await read_pointer_save()
    var entries:Array=answer.StandMinutes.filter(held)
    var last:Dictionary=entries.back()
    if not check(entries.size()==old.size()+1 and entries[0]==old[0] and last.Against==1 and
        last.For==(2 if joint else 1) and last.Result==(3 if joint else 2) and
        last.Motion==(3 if joint else 2) and last.has("Pair")==joint and
        answer.Transactions==before.Transactions and node("stand-active")==null,"Hearing changed history or opened orders early"):return false
    if not await capture_folio("02-result.png",node("stand-verdict")):return false
    if joint:
        if not check(answer.FormatVersion==219 and node("joint-prior")!=null,"Lost pair or prior meeting"):return false
        if not await click("joint-prior",true):return false
        for frame in 6:await process_frame
        var detail:=node("archive-selected-detail") as Label
        if not check(detail!=null and detail.is_visible_in_tree() and detail.text.length()>0,"No first visit"):return false
        if not await capture_folio("03-prior.png",detail):return false
    if not await reload_career() or not check(answer==await read_pointer_save(),"Lost the recorded call"):return false
    if joint:
        if not find_button("front-compact",true) and not await click("nav-overview",true):return false
        for i in 12:await process_frame
        if not await click("front-compact",true) or not await click("stand-book",true):return false
        for week in 3:
            if not await click("campaign-advance-week",true):return false
            for i in 8:await process_frame
        if not check(node("stand-joint")==null,"The same pair could be used twice"):return false
        if not await click("stand-call",true):return false
        var final:=await read_pointer_save()
        var votes:Array=final.StandMinutes.filter(held)
        if not check(votes.back().Result==0 and votes.back().For==4 and votes.back().Against==1 and
            votes[0]==old[0] and node("stand-active")!=null,"Missing second vote or dissent"):return false
        if not await capture_folio("04-return.png",node("stand-verdict")):return false
        if not await click("first-compact",true) or not await reload_career() or not check(final==await read_pointer_save(),"Opening book or return changed"):return false
    print("GODOT JOINT CALL PASS ",root.size," joint=",joint," vote=",last.For,"/",last.Against)
    return true
