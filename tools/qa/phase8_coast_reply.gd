extends "phase8_reopened_table.gd"

func coast()->bool:
    return await offers() and await click("exchange-coasts",true)

func capacity(before:Dictionary)->bool:
    var paid:bool="--paid" in OS.get_cmdline_user_args()
    if not await coast():return false
    var people:=node("coast-correspondents")
    if not check(people!=null and people.get_meta("pairs")==1 and people.get_meta("letters")==1 and
        node("coast-count").get_meta("visits")==0 and not node("coast-letters").get_meta("friends"),
        "Coastal terms confused readings with travel"):return false
    if not await capture_folio("01-coast.png",people) or not await click("coast-letters",true):return false
    for frame in 3: await process_frame
    if not check(node("readings-open").has_focus(),"No keyboard focus on the correspondence button"):return false
    if paid:
        if not check(node("readings-early")==null and node("readings-Separate")==null and
            before.InternationalPrograms[0].Outcome.Participants.size()==2 and before==await read_pointer_save(),
            "A successful trip generated a reply"):return false
        if not await capture_folio("02-normal.png",node("readings-bond")):return false
        print("GODOT POSTAL CONTROL PASS ",choose("EN","RU"))
        return true
    if not check(node("readings-early")!=null and node("readings-Separate")!=null,"Missing earlier reading"):return false
    if not await capture_folio("02-reply.png",node("readings-early")):return false
    if not await click("readings-missed",true):return false
    var record:String=before.InternationalPrograms[0].Outcome.HistoryId
    if not check(node("archive-open-document").get_meta("history_id","")==record.replace("-",""),"Wrong trip"):return false
    if not await coast() or not await click("coast-letters",true) or not await click("readings-Separate",true):return false
    var filed:=await read_pointer_save()
    if not check(filed.FormatVersion==230 and filed.TwinEditions.size()==2 and
        filed.TwinEditions.back().Reply.Missed.Value==record and
        filed.TwinEditions.back().Reply.Terms==filed.CoastAgreements.back().Record and
        filed.Transactions[-2].Amount==-35 and filed.Transactions[-1].Amount==-35 and
        filed.Transactions[-1].Source!=filed.Transactions[-2].Source and node("readings-early")==null,
        "Payments or sources do not match"):return false
    if not await reload_career() or not await click("campaign-advance-week",true) or not await click("campaign-save-command",true):return false
    if not await reload_career() or not await coast():return false
    var after:=await read_pointer_save()
    if not check(after.TwinEditions.back().Result==1 and after.InternationalPrograms==before.InternationalPrograms and
        after.CoastAgreements==before.CoastAgreements and node("coast-letters").get_meta("friends") and
        node("coast-correspondents").get_meta("letters")==1,"Retroactive count, diplomacy changed or no new friendship"):return false
    if not await click("coast-letters",true):return false
    if not check(choose("missed trip","сорванного выезда") in node("readings-receipt").text,"Lost source note"):return false
    if not await capture_folio("03-friends.png",node("readings-bond")):return false
    print("GODOT EARLY LETTER PASS ",choose("EN","RU")," separate 35 + 35, friends, no visit")
    return true
