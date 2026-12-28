extends "phase73_balance_route.gd"

func capacity(before:Dictionary)->bool:
    var regular:=OS.get_cmdline_user_args().has("--regular")
    var first:Dictionary=before.History.filter(func(h):return h.Type=="ReadingRoomVisit")[0]
    if not await click("nav-group",true) or not await click("council-open-roll",true):return false
    for frame in 8:await process_frame
    if not check(node("visit-earlier-terms")!=null and node("visit-book")!=null and
        node("visit-earlier")!=null,"Two dates needed"):return false
    if not await capture_folio("01-terms.png",node("visit-desk")):return false
    if not await click("visit-book" if regular else "visit-earlier",true):return false
    var planned:=await read_pointer_save()
    var invitation:Dictionary=planned.ArchiveVisits.back()
    var wait:=int((Time.get_unix_time_from_datetime_string(invitation.Day)-Time.get_unix_time_from_datetime_string(before.CurrentDate))/86400)
    if not check(planned.ArchiveVisits.size()==2 and planned.ArchiveVisits[0]==before.ArchiveVisits[0] and
        planned.Transactions.size()==before.Transactions.size()+1 and planned.Transactions.back().Amount==-35 and
        ((regular and wait>=10 and invitation.get("EarlierVisit")==null) or (not regular and wait>=7 and wait<10 and
        planned.FormatVersion==274 and invitation.EarlierVisit.Value==first.Id)),"Wrong date, fee or previous evidence"):return false
    if not check(node("visit-grant")==null,"An already funded branch should not need a grant"):return false
    if not await click("desk-switch",true):return false
    for frame in 9:await process_frame
    if not await capture_folio("02-reply.png",node("visit-desk")) or not await click("visit-pay",true):return false
    var paid:=await read_pointer_save()
    if not check(paid.Transactions.back().Amount==-60 and paid.Transactions.back().Source==paid.SelectedOrganizationId and
        paid.SelectedOrganizationId!=before.SelectedOrganizationId,"Wrong travel bill"):return false
    if not await reload_career() or not check(paid==await read_pointer_save(),"Changed reservation"):return false
    while wait>0:
        if not await click("campaign-advance-week" if wait>=7 else "campaign-advance-day",true):return false
        wait-=7 if wait>=7 else 1
        for frame in 9:await process_frame
    if not await click("nav-group",true) or not await click("council-open-roll",true):return false
    for frame in 8:await process_frame
    var end:=await read_pointer_save()
    var records:Array=end.History.filter(func(h):return h.Type=="ReadingRoomVisit")
    if not check(end.CurrentDate==invitation.Day and end.ArchiveVisits[-1].Result==0 and
        records.size()==2 and records[0]==first and end.OrganizationRelationships.filter(
        func(r):return r.get("LastHistoryId","")==records[1].Id).size()==2,"Missing visitors or group contacts"):return false
    if not await capture_folio("03-desk.png",node("visit-desk")):return false
    if not regular:
        if not await click("visit-first-source",true):return false
        for frame in 12:await process_frame
        var doc:=node("archive-open-document")
        if not check(doc!=null and doc.get_meta("history_id","")==first.Id.replace("-",""),"Wrong earlier visit"):return false
        if not await capture_folio("04-first.png",doc):return false
    if not await reload_career() or not check(end==await read_pointer_save(),"Exchange repeated"):return false
    print("GODOT RETURNING READERS PASS ",choose("EN","RU")," ",invitation.Day)
    return true
