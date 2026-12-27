extends "phase73_balance_route.gd"

func rules_view()->bool:
    return await click("nav-world",true) and await click("world-open-rules",true)

func desk(waiting:int)->bool:
    var note:=node("stand-reopening") as Label
    return check(note!=null and note.get_meta("waiting")==waiting and
        note.get_meta("ready")==2-waiting,"Unexpected group return forecast")

func capacity(before:Dictionary)->bool:
    if not await rules_view() or not desk(2):return false
    if not check(node("trust-credentials")==null or not node("trust-credentials").is_visible_in_tree(),"Registration offered after repeal"):return false
    if not await capture_folio("01-before.png",node("stand-reopening")):return false
    var flags:=OS.get_cmdline_user_args()
    if "--broken" in flags:
        if not check(node("stand-no-contact")!=null and node("stand-book")==null,"Useless paid meeting offered"):return false
        if not await capture_folio("02-contact.png",node("stand-no-contact")):return false
        if not check(before==await read_pointer_save(),"No contact screen modified campaign"):return false
        print("GODOT RETURN NO CONTACT PASS ",choose("EN","RU"))
        return true
    var votes:Array=before.ClubTransitions[0].Boycotts
    if "--protest" in OS.get_cmdline_user_args():
        if not await click("stand-protest",true):return false
        for frame in 8:await process_frame
        var doc:=node("archive-open-document")
        if not check(doc!=null and doc.get_meta("history_id","")==votes[-1].Result.RecordId.Value.replace("-",""),
            "Wrong historical boycott"):return false
        if not await capture_folio("02-proof.png",doc) or not check(before==await read_pointer_save(),"Reading modified campaign"):return false
        print("GODOT RETURN ARCHIVE PASS ",choose("EN","RU"))
        return true
    for i in [1,2]:
        if not await click("stand-book",true):return false
        if not desk(2 if "--intake" in flags else 3-i) or not check(node("stand-date")!=null and node("stand-book")==null,"Paid twice or credited before attendance"):return false
        for day in 2:
            if not await click("campaign-advance-day",true):return false
        if not await click("campaign-save-command",true) or not await reload_career():return false
        if not await rules_view() or not desk(2 if i==1 and "--intake" in flags else 2-i):return false
        var after:=read_slot()
        var meetings:Array=after.CommunityEvents.filter(func(e):return e.OrganizationId==before.SelectedOrganizationId and e.Kind==0)
        if not check(meetings.size()==i and meetings[-1].Cost==35 and meetings[-1].Outcome.Participants.size()==3 and
            after.ClubTransitions[0].Boycotts==votes and after.History.slice(0,before.History.size())==before.History,
            "Meeting receipt, attendance or previous decisions changed"):return false
        if not await capture_folio("0"+str(i+1)+"-meeting.png",node("stand-reopening")):return false
    if not check(node("stand-book")==null,"Offers more paid nights after return"):return false
    print("GODOT RETURN NIGHTS PASS ",choose("EN","RU")," paid=70 intake=", "--intake" in flags," reload=2")
    return true
