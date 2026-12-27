extends "phase73_balance_route.gd"

func capacity(before:Dictionary)->bool:
    var flags:=OS.get_cmdline_user_args()
    if not await click("nav-world",true) or not await click("world-open-rules",true):return false
    if "--closed" in flags or "--vacant" in flags:
        var reason:=node("stand-testimony-reason") as Label
        var expected:=choose("No cooperative seat","нет места") if "--vacant" in flags else choose("refusals only","только отказы")
        if not check(reason!=null and expected in reason.text and node("access-submit")==null,"Wrong channel or reason"):return false
        if not await capture_folio("01-unavailable.png",reason) or not check(before==await read_pointer_save(),"Refusal charged"):return false
        print("GODOT SEAT REFUSAL PASS ",choose("EN","RU")," ",expected)
        return true
    var statement:=node("stand-testimony") as Label
    if not check(statement!=null and node("access-estimate")!=null,"Missing cooperative report"):return false
    if not await capture_folio("01-filing.png",statement):return false
    var seat:String=before.ClubTrust.Ruling.Record.Value
    var boycott:String=before.ClubTransitions[0].Boycotts[0].Result.RecordId.Value
    var licence:=node("licence-file") as Button
    if not check(licence.disabled and choose("cooperative","через совет") in licence.text and
        choose("already paid","уже оплачено") in node("access-submit").text,"Unclear prior payment"):return false
    if "--decisive" in flags:
        var filed:bool="--abstain" not in flags
        if filed and not await click("access-submit",true):return false
        for week in 5:
            if not await click("campaign-advance-week",true):return false
        if not await click("campaign-save-command",true) or not await reload_career():return false
        var resolved:=read_slot()
        var vote:Dictionary=resolved.ClubTransitions[0].AccessReviews[-1].Decision
        if not check(resolved.CurrentDate=="2027-09-09" and vote.After==(5 if filed else 4) and
            vote.RevisitOn==("2030-08-22" if filed else "2028-08-22") and vote.Implemented!=null,
            "The live result diverged from the paired campaign"):return false
        if not await click("nav-world",true) or not await click("world-open-rules",true):return false
        var ruling:=node("access-ruling") as Button
        if not check(ruling!=null and ruling.get_meta("effective",false),"Missing implementation record"):return false
        if not await capture_folio("04-decision.png",ruling):return false
        print("GODOT SEAT PAIR PASS ",choose("EN","RU")," filed=",filed," state=",vote.After," revisit=",vote.RevisitOn)
        return true
    if "--seat" in flags or "--vote" in flags:
        var via_seat:bool="--seat" in flags
        if not await click("stand-seat-source" if via_seat else "stand-vote-source",true):return false
        var paper:=node("archive-open-document")
        if not check(paper!=null and paper.get_meta("history_id","")== (seat if via_seat else boycott).replace("-",""),"Missing public source"):return false
        if not await capture_folio("02-proof.png",paper) or not check(before==await read_pointer_save(),"Source changed"):return false
        print("GODOT SEAT HISTORY PASS ",choose("EN","RU")," seat=",via_seat)
        return true
    if not await click("access-submit",true):return false
    var after:=await read_pointer_save()
    var submissions:Array=after.ClubTransitions[0].AccessReviews[-1].Submissions
    if not check(submissions.size()==1 and after.FormatVersion==226 and before.Transactions==after.Transactions and
        submissions[0].Testimony.Seat.Value==seat and submissions[0].Testimony.Boycott.Value==boycott and
        node("access-submit")==null,"Wrong charge, repeat action or record"):return false
    if not await reload_career():return false
    if not check(after==await read_pointer_save(),"Changed report on load"):return false
    if not await click("nav-world",true) or not await click("world-open-rules",true):return false
    var fold:=node("access-register") as FoldableContainer
    fold.folded=false
    for frame in 6:await process_frame
    if not check(node("gate-seat-mandate").is_visible_in_tree() and node("access-submit")==null,"Missing mandate after load"):return false
    if not await click("gate-seat-report",true):return false
    var doc:=node("archive-open-document")
    if not check(doc!=null and doc.get_meta("history_id","")==submissions[0].Record.Value.replace("-",""),"Wrong report"):return false
    if not await capture_folio("03-filed.png",doc):return false
    print("GODOT SEAT TESTIMONY PASS ",choose("EN","RU")," seat=1 charge=0 reload=1")
    return true
