extends "career_path_route.gd"

func edge(state:Dictionary,reader:String)->Dictionary:
    return state.Relationships.filter(func(r):return r.From==reader and r.To==state.PersonalCareer.CharacterId.Value)[0]

func run()->void:
    var dir:="terrace-letter-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",dir)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==dir and not FileAccess.file_exists(save_path),"Private slot missing"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    var late:=OS.get_cmdline_user_args().has("--late")
    var skip:=OS.get_cmdline_user_args().has("--pass")
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"Missing menu"):return
    await scene_changed
    await process_frame
    if not await career_open("Mikhail Orlov") or not await click("trip-HomeTicket",true):return
    if not await click("read-membership",true) or not await click("person-MeetSupporter-",true,true):return
    for i in 2:
        if not await click("campaign-advance-week",true):return
    if not await click("read-day",true) or not await capture_folio("01-request.png",node("account-request")):return
    var offered:=await read_pointer_save()
    if not await click("account-pass" if skip else "account-promise",true):return
    var promise:=await read_pointer_save()
    var q:Dictionary=promise.PersonalCareer.LettersHome[0].Request
    var reader:String=q.Reader.Value
    if not check(promise.FormatVersion==129 and q.Asked=="2026-07-15" and q.Due=="2026-07-23" and
        q.ReaderStamp!=null and offered.Relationships==promise.Relationships and
        promise.PersonalCareer.LettersHome[0].Accepted!=skip,"Offer lost a witness or changed trust"):return
    if not await reload_career() or not await click("read-membership",true):return
    if not await click("role-Resign-",true,true) or not await click("read-day",true):return
    if skip:
        if not check(node("account-send")==null and node("account-promise")==null,"Decline reopened"):return
        if not await click("read-career-path",true) or not await capture("02-declined.png"):return
        var left:=await read_pointer_save()
        if not check(edge(left,reader)==edge(offered,reader) and
            left.History.filter(func(r):return r.Type=="PrivateAccountPromise" and r.Description=="Passed").size()==1,
            "Penalty after declining"):return
        print("GODOT PRIVATE ACCOUNT PASS ",choose("EN","RU")," ",root.size," declined=1 delta=0")
        root.close_requested.emit()
        return
    if not await capture_folio("02-left.png",node("account-reader")):return
    if not await click("campaign-advance-week",true) or not await click("campaign-advance-day",true):return
    if not await click("read-day",true) or not await capture_folio("03-due.png",node("account-reader")):return
    if late:
        if not await click("campaign-advance-day",true) or not await click("read-day",true):return
        var missed:=await read_pointer_save()
        if not check(missed.PersonalCareer.LettersHome[0].Missed=="2026-07-24" and
            edge(missed,reader).Trust==edge(offered,reader).Trust-8,"Silent deadline"):return
        if not await reload_career() or not await click("read-day",true):return
    var editor:=node("account-copy") as LineEdit
    if not check(editor!=null and find_button("account-send",true).disabled,"Empty note accepted"):return
    var line:=choose("The back row kept singing after the whistle.","После свистка задний ряд ещё пел.")
    editor.text=line
    editor.text_changed.emit(line)
    var written:=await read_pointer_save()
    if not check(written.PersonalCareer.LettersHome[0].get("Draft")==line and
        written.History.all(func(h):return not h.Description.contains(line)),"Unsent draft leaked or was lost"):return
    if not await reload_career() or not await click("read-day",true):return
    editor=node("account-copy") as LineEdit
    if not check(editor!=null and editor.text==line and not find_button("account-send",true).disabled,"Draft lost on reload"):return
    if not await capture_folio("04-reply.png",editor) or not await click("account-send",true):return
    if not await click("account-history",true):return
    var original:=node("account-original") as Label
    if not check(original!=null and original.text==line,"Private text missing in diary"):return
    if not await capture_folio("05-diary.png",original):return
    var final:=await read_pointer_save()
    var receipts:Array=final.History.filter(func(h):return h.Type=="PrivateAccountPromise")
    var delta:=( -5 if late else 6)
    if not check(not final.PersonalCareer.LettersHome[0].has("Draft") and edge(final,reader).Trust==edge(offered,reader).Trust+delta and
        edge(final,reader).Affinity==edge(offered,reader).Affinity and receipts.size()==(3 if late else 2) and
        receipts.all(func(h):return h.RestrictedTo==[] and not h.Description.contains(line)) and
        final.Organizations.filter(func(o):return o.Id==final.SelectedOrganizationId)[0].Members[final.PersonalCareer.CharacterId.Value]==7,
        "Wrong trust, restored membership or public letter"):return
    if not await reload_career():return
    var after:=await read_pointer_save()
    if not check(after.PersonalCareer.LettersHome==final.PersonalCareer.LettersHome and
        edge(after,reader)==edge(final,reader),"Changed letter on reload"):return
    if OS.get_cmdline_user_args().has("--album"):
        await album_witness(reader,line,not OS.get_cmdline_user_args().has("--independent"))
        return
    if OS.get_cmdline_user_args().has("--repair"):
        await repair(after,reader)
        return
    print("GODOT PRIVATE ACCOUNT PASS ",choose("EN","RU")," ",root.size," late=",int(late)," delta=",delta," reload=1")
    root.close_requested.emit()

func repair(after:Dictionary,reader:String)->void:
    if not await click("read-day",true):return
    if not check(node("contact-stance-day")!=null and node("contact-talk-day")==null,"Instant reconciliation"):return
    if not await click("campaign-advance-day",true) or not await click("read-day",true):return
    if not await capture_folio("06-offer.png",node("contact-stance-day")) or not await click("contact-talk-day",true):return
    if not check(node("contact-talk-day")==null,"Repeated calls possible"):return
    var called:=await read_pointer_save()
    if not await reload_career():return
    var repaired:=await read_pointer_save()
    if not check(repaired.FormatVersion==130 and repaired.PersonalCareer.ContactRepairs.size()==1 and
        repaired.PersonalCareer.ContactRepairs==called.PersonalCareer.ContactRepairs and
        repaired.PersonalCareer.ContactRepairs[0].Day=="2026-07-25" and
        edge(repaired,reader).Trust==edge(after,reader).Trust+2 and edge(repaired,reader).Affinity==edge(after,reader).Affinity+1 and
        repaired.History.filter(func(r):return r.Type=="PrivateContactRepair" and r.RestrictedTo==[]).size()==1 and
        repaired.Organizations.filter(func(o):return o.Id==repaired.SelectedOrganizationId)[0].Members[repaired.PersonalCareer.CharacterId.Value]==7,
        "Incorrect restored call, audience, role or trust"):return
    if not await click("read-career-path",true) or not await click("career-path-Life",true):return
    if not await click("contact-timeline",true):return
    var history:=node("career-path-events") as ItemList
    if not check(history.get_meta("contact_count")==5 and history.item_count==5 and
        not node("career-path-filters").visible and node("contact-heading").visible and
        (node("contact-heading") as Label).text.contains("Aida Karimova"),
        "Expected five contact entries, got "+str(history.item_count)):return
    if not await capture_folio("07-history.png",node("contact-timeline")):return
    if not await click("contact-timeline",true):return
    if not check(history.item_count>5 and history.get_meta("contact_count")==0 and node("career-path-filters").visible and
        not node("contact-heading").visible,"History filter stuck"):return
    print("GODOT CONTACT REPAIR PASS ",choose("EN","RU")," ",root.size," calls=1 entries=5 returned=0")
    root.close_requested.emit()

func album_witness(reader:String,letter:String,joint:bool)->void:
    for i in 2:
        if not await click("campaign-advance-day",true):return
    if not await click("read-day",true):return
    if not check(node("page-request")!=null,"Witness missing after a timely letter"):return
    if not await capture_folio("06-proposal.png",node("page-request")):return
    var before:=await read_pointer_save()
    if not await click("page-joint" if joint else "page-solo",true):return
    if not check(node("page-request")==null and node("page-history")!=null,"Page could be signed twice"):return
    if not await click("page-history",true) or not await click("contact-timeline",true):return
    var list:=node("career-path-events") as ItemList
    if not check(node("page-source")!=null and list!=null and list.item_count==4,
        "Need one combined decision and caption in this timeline"):return
    var book:=node("contact-book")
    if not check(book!=null and book.get_meta("cooperation")==int(joint) and book.get_meta("credit")==int(joint)
        and book.get_meta("familiarity")==3 and book.get_meta("disagreements")==int(not joint),"Contact facts collapsed"):return
    if not await capture_folio("07-page.png",book):return
    var signed:=await read_pointer_save()
    if not check(signed.FormatVersion==131 and signed.PersonalCareer.WitnessPages.size()==1 and
        signed.PersonalCareer.WitnessPages[0].Joint==joint and signed.PersonalCareer.WitnessPages[0].Reader.Value==reader and
        signed.PersonalCareer.Keepsakes.size()==1 and signed.PersonalCareer.Keepsakes[0].Kind==(0 if joint else 3) and
        signed.PersonalCareer.Keepsakes[0].Caption.contains("Aida Karimova")==joint and
        not signed.PersonalCareer.Keepsakes[0].Caption.contains(letter) and signed.Transactions==before.Transactions and
        signed.Relationships==before.Relationships and
        signed.History.filter(func(r):return r.Type=="PrivateWitnessPage" and r.RestrictedTo==[]).size()==1,
        "Invalid page, cost, privacy or relationship change"):return
    if not await reload_career():return
    var copy:=await read_pointer_save()
    if not check(copy.PersonalCareer.WitnessPages==signed.PersonalCareer.WitnessPages and
        signed.PersonalCareer.Keepsakes==copy.PersonalCareer.Keepsakes,"Missing signatures after reload"):return
    if not await click("read-travel-book",true):return
    var pages:=node("passport-keepsakes") as FoldableContainer
    if not check(pages!=null,"No scrapbook"):return
    pages.folded=false
    await process_frame
    await process_frame
    var picker:=node("passport-scrapbook-kind") as OptionButton
    picker.select(0 if joint else 3)
    picker.item_selected.emit(picker.selected)
    await process_frame
    if not check(node("passport-witness")!=null,"Missing original from passport"):return
    if not await capture_folio("08-passport.png",node("passport-witness")):return
    if not await click("passport-witness",true) or not check(node("page-source")!=null,"Source link lost"):return
    print("GODOT WITNESS PAGE PASS ",choose("EN","RU")," ",root.size," joint=",int(joint)," days=2 entries=4 reload=1")
    root.close_requested.emit()
