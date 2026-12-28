extends "phase8_season_album.gd"

func desk()->bool:
    if node("home-call-count")!=null and node("home-call-count").is_visible_in_tree():return true
    return await click("nav-world",true) and await click("world-open-rules",true)

func active(missing:int)->bool:
    var call:=node("home-call-count")
    return check(call!=null and call.get_meta("waiting")==missing and call.get_meta("returned")==1-missing,
        "An invitation was counted as an actual visit or a new connection was missed")

func capacity(before:Dictionary)->bool:
    var args:=OS.get_cmdline_user_args()
    var friend:=args.has("--familiar")
    var absent:=args.has("--missing")
    var past:=args.has("--old")
    if not await desk() or not active(0 if past else 1):return false
    if not await capture_folio("01-readers.png",node("home-call-count")):return false
    if absent or past:
        if not check(node("home-call-book")==null,"An impossible invitation was sold"):return false
        if not await click("campaign-save-command",true):return false
        return check(read_slot()==before,"Inspecting a return changed history")
    for i in range(1 if friend else 2):
        var old:=read_slot()
        if not await click("home-call-book",true):return false
        if not active(1) or not check(node("home-call-book")==null and node("home-call-date")!=null,
            "Duplicate sale or instant attendance"):return false
        if not await click("campaign-save-command",true):return false
        var paid:=read_slot()
        if not check(paid.HomeMandates==before.HomeMandates and paid.CommunityEvents.size()==old.CommunityEvents.size()+1 and
            paid.Transactions.size()==old.Transactions.size()+1 and paid.CommunityEvents.back().Cost==35 and
            paid.CommunityEvents.back().get("Outcome")==null,"A meeting rewrote a vote or missed the payment"):return false
        if not await capture_folio("02-paid-"+str(i)+".png",node("home-call-date")):return false
        for day in 2:
            if not await click("campaign-advance-day",true):return false
            for frame in 5:await process_frame
        if not await desk() or not active(0 if friend or i==1 else 1):return false
        if not await click("campaign-save-command",true):return false
        var after:=read_slot()
        if not check(after.CommunityEvents.back().Outcome.Participants.size()==3 and
            after.HomeMandates==before.HomeMandates,"The real audience and the return disagreed"):return false
        if not await capture_folio("03-contact-"+str(i)+".png",node("home-call-count")):return false
    if not await click("home-order-vote",true):return false
    var vote:String=before.History.filter(func(h):return h.Type=="HomeMandateVote").back().Id
    if not check(node("archive-open-document").get_meta("history_id","")==vote.replace("-",""),"The dated review has gone missing"):return false
    return await capture_folio("04-review.png",node("archive-desk"))
