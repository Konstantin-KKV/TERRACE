extends "phase8_platform_route.gd"

func open_letters(peer:String)->bool:
    if platform_control("relationship-subject")==null and not await click("nav-relationships",true):return false
    if platform_control("relationship-meeting")==null and not await click("read-dossier",true):return false
    var selector:=platform_control("relationship-subject") as OptionButton
    if not check(selector!=null,"Missing other group"):return false
    for i in selector.item_count:
        if selector.get_item_metadata(i)==peer:
            selector.select(i)
            selector.item_selected.emit(i)
            for frame in 6:await process_frame
            return true
    return check(false,"Other club is not represented")

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var meeting:Dictionary=before.History.filter(func(h):return h.Type=="OpenMeetingHeld" and h.RelatedEntityIds[0]==owner).back()
    var peer:String=meeting.RelatedEntityIds[1]
    if not await open_letters(peer):return false
    var source:=platform_control("programme-result")
    if not check(source!=null,"No programme source"):return false
    var result:String=source.get_meta("source")
    var score:Dictionary=before.History.filter(func(h):return h.Id.replace("-","")==result and h.Type=="FixtureResult")[0]
    var game:String=score.RelatedEntityIds[0]
    if not await capture_folio("01-score.png",node("programme-title")) or not await click("programme-Invite",true):return false
    var action:="Accept"
    for flag in ["Sport","Mediate","Decline","Postpone","Discuss"]:
        if OS.get_cmdline_user_args().has("--"+flag):action=flag
    if not check(platform_control("programme-Drive")==null and platform_control("programme-Decline")!=null,"Wrong options for another club"):return false
    if not await capture_folio("02-replies.png",node("programme-title")) or not await click("programme-"+action,true):return false
    var booked:=await read_pointer_save()
    var file:Dictionary=booked.StandDebates[0]
    if not check(booked.FormatVersion==279 and file.Meeting.Value==meeting.Id and file.Column.Fixture.Value==game and
        file.Column.Result.Value==score.Id and file.Entries.size()==2 and
        booked.Transactions.size()==before.Transactions.size()+int(action=="Sport"),"Incident source or fee mismatch"):return false
    if not await capture_folio("03-filed.png",node("programme-title")):return false
    if not await reload_career() or not check(booked==await read_pointer_save(),"Proposal changed on reload"):return false
    if action=="Postpone":
        if not await open_letters(peer) or not await click("programme-Withdraw",true):return false
    if not await click("campaign-advance-week",true):return false
    var done:=await read_pointer_save()
    var item:Dictionary=done.StandDebates[0].Entries.back()
    var note:Dictionary=done.History.filter(func(h):return h.Id==item.Record.Value)[0]
    var witness:Array=[]
    var sides:=0
    for p in before.MatchdayPlans:
        if p.FixtureId!=game or not p.OrganizationId in [owner,peer] or p.Outcome==null or p.Outcome.AttendeeIds.is_empty():continue
        sides+=1
        witness.append_array(p.Outcome.AttendeeIds)
    var expected:String={"Accept":"JointReport" if sides==2 else "SingleReport","Sport":"Played","Decline":"Decline",
        "Mediate":"Reconciled","Postpone":"Withdraw","Discuss":"Discuss"}[action]
    if not check(expected in note.Description and game in note.RelatedEntityIds and note.RestrictedTo==[owner,peer] and
        (action!="Accept" or item.People.size()==witness.size() and item.People.all(func(p):return p.Value in witness)),
        "Wrong authors or decision "+note.Description):return false
    if not await reload_career() or not await open_letters(peer):return false
    if not await capture_folio("04-outcome.png",node("programme-title")):return false
    var show_match:=OS.get_cmdline_user_args().has("--score")
    if not await click("programme-result" if show_match else "programme-paper",true):return false
    for frame in 8:await process_frame
    var paper:=platform_control("archive-open-document")
    if not check(paper!=null and paper.get_meta("history_id","")== (result if show_match else note.Id.replace("-","")),"Wrong paper"):return false
    if not await capture_folio("05-minutes.png",paper):return false
    print("COLUMNS ",action," ",expected," writers ",item.People.size())
    return check(done==await read_pointer_save(),"Review modified a receipt")
