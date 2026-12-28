extends "phase8_season_album.gd"

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var past:=OS.get_cmdline_user_args().has("--past")
    var worked:=past or OS.get_cmdline_user_args().has("--worked")
    var short:=OS.get_cmdline_user_args().has("--short")
    var one:=OS.get_cmdline_user_args().has("--one")
    var press:=not worked and not one
    if not await click("nav-group",true) or not await click("read-constitution",true):return false
    if not past:
        var picker:=node("assembly-governance-kind") as OptionButton
        picker.select(0)
        picker.item_selected.emit(0)
        for frame in 6:await process_frame
        var forecast:=node("repeat-hearing") as Label
        if not check(forecast!=null and forecast.get_meta("objections",-1)==(3 if press else 1 if one else 0),
            "Wrong number of repeated objections"):return false
        if not await capture_folio("01-warning.png",node("assembly-group-summary")):return false
        if not await click("charter-submit",true) or not await click("read-constitution",true):return false
    var line:=node("repeat-hearing") as Label
    if not check(line!=null and line.is_visible_in_tree() and line.get_meta("confidence")== (67 if press else 72),
        "The filed warning was lost"):return false
    if not await capture_folio("02-hearing.png",node("assembly-group-summary")):return false
    var saved:=before
    if not past:
        if not await click("campaign-save-command",true):return false
        saved=read_slot()
    var record:Dictionary=saved.CharterMotions[1]
    var review:Dictionary=record.Reply
    if not check(saved.FormatVersion==294 and review.Unanswered==(3 if press else 1 if one else 0)
        and (review.Display!=null)==(worked or short),"The save lost the evidence"):return false
    if not past:
        var chair:Dictionary=saved.Organizations.filter(func(o):return o.Id==owner)[0]
        if not check(chair.LeadershipConfidence==(67 if press else 72),"The chair's confidence disagrees with the roll"):return false
        for member in record.Seats:
            if member.Member==record.Chair.Value:continue
            var actor:Dictionary=saved.Relationships.filter(func(e):return e.From==member.Member and e.To==record.Chair.Value)[0]
            var prior:Dictionary=before.Relationships.filter(func(e):return e.From==member.Member and e.To==record.Chair.Value)[0]
            if not check(actor.Trust==prior.Trust+(-8 if press else 0),"The wrong voter paid a trust cost"):return false
    var key:String="hearing-display" if worked else "hearing-party" if short else "hearing-first"
    var target:String=review.Display.Value if worked else review.Party.Value if short else review.Previous.Value
    if not await click(key,true):return false
    if not check(node("archive-open-document").get_meta("history_id","")==target.replace("-",""),"Missing vote or shift receipt"):return false
    if not await capture_folio("03-evidence.png",node("archive-desk")):return false
    print("GODOT RECONSIDERATION PASS ",key," ",review.Unanswered," ",target)
    return true
