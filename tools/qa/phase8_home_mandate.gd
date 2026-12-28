extends "phase8_season_album.gd"

func capacity(before:Dictionary)->bool:
    var args:=OS.get_cmdline_user_args()
    var past:=args.has("--old")
    var term:="Reopen" if args.has("--hearing") else ("SixWeeks" if args.has("--fixed") else "UntilReview")
    var action:="home-order-"+term
    var expect:=not args.has("--no")
    if not await click("nav-world",true) or not await click("world-open-rules",true):return false
    var saved:=before
    if not past:
        var pick:=node("home-order-reason") as OptionButton
        for reason in ["Admission","Ownership","Federation","TicketPrice","GroundMove"]:
            if not args.has("--"+reason):continue
            if pick!=null:
                for i in pick.item_count:
                    pick.select(i)
                    pick.item_selected.emit(i)
                    for frame in 4:await process_frame
                    if node(action)!=null and node(action).get_meta("cause")==reason:break
            if not check(node(action)!=null and node(action).get_meta("cause")==reason,"Wrong notice"):return false
        if args.has("--sign"):
            if not check(node(action)!=null and not node(action).get_meta("passed"),"An individual was counted without consent"):return false
            if not await capture_folio("00-private.png",node("home-order-personal")):return false
            if not await click("home-order-personal",true):return false
            for frame in 5:await process_frame
        if not check(node(action)!=null and node(action).get_meta("passed")==expect,"Incorrect voting forecast"):return false
        if not await capture_folio("01-motion.png",node(action)):return false
        if not await click(action,true):return false
        for frame in 6:await process_frame
        if not await click("campaign-save-command",true):return false
        saved=read_slot()
        if not check(saved.FormatVersion==298 and saved.HomeMandates.size()==before.get("HomeMandates",[]).size()+1 and
            saved.Transactions==before.Transactions and saved.get("PersonalCareer")==before.get("PersonalCareer") and saved.get("MatchdayPlans")==before.get("MatchdayPlans"),
            "A home mandate rewrote the party or money"):return false
    var state:=node("home-order-result") as Label
    if not check(state!=null and state.get_meta("active")== (past or (expect != (term=="Reopen"))),
        "The decision has the wrong effect"):return false
    if not await capture_folio("02-result.png",state):return false
    var target:String
    if args.has("--minutes") or past:
        target=saved.History.filter(func(h):return h.Type=="HomeMandateVote").back().Id
        if not await click("home-order-vote",true):return false
    elif term=="Reopen":
        target=saved.HomeMandates.back().Hearing.Value
        if not await click("home-order-hearing",true):return false
    else:
        target=saved.HomeMandates.back().Grounds.Source.Value
        if not await click("home-order-source",true):return false
    if not check(node("archive-open-document").get_meta("history_id","")==target.replace("-",""),"Wrong historical source"):return false
    if not await capture_folio("03-source.png",node("archive-desk")):return false
    print("GODOT HOME MANDATE PASS ",target)
    return true
