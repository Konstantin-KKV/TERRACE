extends "phase8_two_hosts.gd"

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var joint:Array=before.History.filter(func(h):return h.Type=="CommunityEventScheduled" and h.RelatedEntityIds.size()==12 and h.RelatedEntityIds[1]==owner)
    if not check(before.FormatVersion==303 and joint.size()>0,"Missing return from a skipped year"):return false
    if not await click("nav-records",true):return false
    for frame in 5:await process_frame
    if platform_control("archive-search")==null:
        if not await click("cashbook-archive-index" if find_button("cashbook-archive-index",true)!=null else "read-archive",true):return false
    var field:=platform_control("archive-search") as LineEdit
    var rows:=platform_control("archive-records") as ItemList
    var term:=choose("No story evening in","вечера историй не было")
    field.text="zz_no_such_gathering"
    field.text_changed.emit(field.text)
    await process_frame
    if not check(rows.item_count==1 and not rows.is_item_selectable(0) and platform_control("archive-open-document")==null,
        "An empty search kept a selected paper"):return false
    field.text=term
    field.text_changed.emit(term)
    for frame in 5:await process_frame
    if not check(rows.item_count==joint.size() and rows.is_item_selectable(0),"Missing or foreign pair in archive "+str(rows.item_count)+"/"+str(joint.size())):return false
    for i in rows.item_count:
        rows.select(i)
        rows.item_selected.emit(i)
        for frame in 3:await process_frame
        var paper:=platform_control("archive-open-document")
        if not check(paper!=null,"Missing opened paper"):return false
        var opened:String=paper.get_meta("history_id","")
        var matches:Array=joint.filter(func(e):return e.Id.replace("-","")==opened)
        if matches.size()!=1:
            print("FILING ",opened," expected=",joint[0].Id," row=",rows.get_item_text(i).left(185))
            await capture("00-search.png")
            return check(false,"Wrong partnership opened")
        var ids:Array=matches[0].RelatedEntityIds
        var earlier:Dictionary=before.MatchdayPlans.filter(func(p):return p.get("Outcome")!=null and p.Outcome.HistoryId==ids[10])[0]
        var home:Dictionary=before.MatchdayPlans.filter(func(p):return p.get("Outcome")!=null and p.Outcome.HistoryId==ids[11])[0]
        var trip:Dictionary=before.MatchdayPlans.filter(func(p):return p.get("Outcome")!=null and p.Outcome.HistoryId==ids[6])[0]
        var party:Array=before.Characters.filter(func(c):return c.Id==ids[4] or c.Id==ids[5])
        var day:Array=Array(home.Outcome.ResolvedOn.split("-"))
        var display:String=rows.get_item_tooltip(i)
        if not check(party.size()==2 and home.OrganizationId==owner and home.Venue==0 and home.Outcome.HistoryId==ids[11]
            and trip.Venue==1 and trip.OrganizationId==owner and trip.Outcome.ResolvedOn>home.Outcome.ResolvedOn
            and earlier.Venue==0 and earlier.OrganizationId==owner and earlier.Outcome.ResolvedOn<home.Outcome.ResolvedOn
            and term in display and ".".join([day[2],day[1],day[0]]) in display
            and party.all(func(c):return c.Name in display and c.Id in earlier.Outcome.AttendeeIds and c.Id in home.Outcome.AttendeeIds and c.Id in trip.Outcome.AttendeeIds),
            "Wrong date, language or host: "+display):return false
    if not await capture_folio("01-gathering.png",platform_control("archive-open-document")):return false
    if not check(before==await read_host_slot(),"Reading altered the group"):return false
    if not await reload_career() or not check(before==await read_host_slot(),"Lost the shared match"):return false
    print("SHARED HOST programme=",joint.size()," year=",before.CurrentDate)
    return true
