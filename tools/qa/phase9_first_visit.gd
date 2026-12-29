extends "phase8_supporter_start.gd"

func capture_folio(filename:String,anchor:Control)->bool:
    if filename!="05-visit.png":return await super.capture_folio(filename,anchor)
    # Inspect the actual scroll offset after opening Matches. Do not pan to the list.
    for i in 5:await process_frame
    var scope:=anchor.get_parent()
    while scope!=null and not scope is ScrollContainer:scope=scope.get_parent()
    var clip:Rect2=scope.get_global_rect()
    var receipt:=node("career-path-detail")
    var stamp:=find_button("career-source-travel-book",true)
    if not check(receipt and stamp,"Missing receipt or passport link"):return false
    print("S02 READ ",clip," list ",anchor.get_global_rect()," details ",receipt.get_global_rect()," stamp ",stamp.get_global_rect())
    if not await capture(filename):return false
    return check(clip.encloses(anchor.get_global_rect()) and clip.encloses(stamp.get_global_rect()) and
        clip.has_point(receipt.global_position),"Diary rows and stamp are not readable together")

func independent(data:Dictionary)->bool:
    var applicant_id:String=data.PersonalCareer.CharacterId.Value
    return not data.Organizations.any(func(o):return o.Members.has(applicant_id))

func play_first_date(data:Dictionary,role:int)->bool:
    if not check(role==0 and independent(data),"Need an unaffiliated new career"):return false
    if not await click("read-day",true) or not await capture("02a-today.png"):return false
    var hours:=node("career-day-hours")
    var visit:=find_button("day-review-option",true)
    if not check(hours and visit and not visit.disabled,"No opening activity"):return false
    var initial:=int(hours.get_meta("free"))
    print("S02 START ",initial," ",visit.text)
    if not await click("day-review-option",true) or not await capture("02b-meeting.png"):return false
    if not check(data==await read_pointer_save(),"Review spent time or funds"):return false
    if not await click("city-attend",true):return false
    var met:=await read_pointer_save()
    var contacts:Array=met.PersonalCareer.get("CityVisits",[])
    if not check(contacts.size()==1 and contacts[0].On==data.CurrentDate and contacts[0].Activity==0 and
        met.Transactions.filter(func(t):return t.Id==contacts[0].Payment and t.Amount==-3).size()==1 and
        met.PersonalCareer.Commitments.any(func(c):return c.RecordId==contacts[0].Meeting) and
        met.History.any(func(h):return h.Id==contacts[0].Receipt.Value and contacts[0].Meeting.Value in h.RelatedEntityIds)
        and independent(met),"Missing personal introduction or fee"):return false
    if not await click("read-day",true):return false
    if not check(node("career-day-hours").get_meta("free")==initial-2,"No time reserved for city visit"):return false
    if not await click("act-Study",true):return false
    var studied:=await read_pointer_save()
    var person:Dictionary=studied.PersonalCareer
    if not check(person.EducationSessions==1 and person.Activities.size()==1 and person.Activities[0].Hours==3 and
        studied.Transactions.filter(func(t):return t.Id==person.Activities[0].TransactionId and t.Amount==-12).size()==1 and
        node("career-day-hours").get_meta("free")==initial-5 and person.CityVisits==contacts and independent(studied),
        "Study, personal funds or remaining time incorrect"):return false
    if not await capture("02c-time.png") or not await reload_career():return false
    if not check(await read_pointer_save()==studied,"Changed schedule on resume"):return false
    if not await click("read-career-path",true) or not await super.play_first_date(studied,role):return false
    var final:=await read_pointer_save()
    if not check(independent(final) and final.PersonalCareer.CityVisits==contacts and
        final.PersonalCareer.Activities==person.Activities and final.PersonalCareer.EducationSessions==1,
        "An earlier decision vanished or group membership changed"):return false
    if not await click("career-source-travel-book",true):return false
    if not await capture_folio("06-passport.png",node("career-passport-stamp-0")):return false
    if not check(await read_pointer_save()==final,"Reading the stamp changed the record"):return false
    var collecting:=OS.get_cmdline_user_args().has("--collect")
    var goal:=10 if collecting else 2
    if collecting:
        if not await click("passport-next-goal",true):return false
    elif not await click("read-career-path",true) or not await click("career-path-goals",true):return false
    var picker:=node("career-direction-picker") as OptionButton
    for i in 5:await process_frame
    if not check(picker.has_focus() and root.get_visible_rect().encloses(picker.get_global_rect()),
        "Goals did not focus the active choice"):return false
    await step(KEY_SPACE)
    for i in picker.item_count:
        if picker.get_popup().get_focused_item()==goal:break
        await step(KEY_DOWN)
    await step(KEY_ENTER)
    for i in 5:await process_frame
    if not check(picker.get_selected_id()==goal,"Could not choose next goal"):return false
    if not await click("career-direction-save",true):return false
    var changed:=await read_pointer_save()
    var aims:Array=changed.PersonalCareer.Aims
    if not check(aims.size()==2 and aims[1].Aim==goal and aims[1].On==final.CurrentDate and
        aims[0]==data.PersonalCareer.Aims[0] and independent(changed) and changed.Transactions==final.Transactions
        and changed.PassportStamps==final.PassportStamps and changed.Organizations==final.Organizations,
        "Next goal changed earlier decisions"):return false
    if not await capture("07-next.png") or not await reload_career():return false
    if not check(changed==await read_pointer_save(),"New aim lost on reload"):return false
    if collecting and not await file_stub(changed):return false
    print("S02 PASS nonmember ",initial," to ",initial-5," fee=3 study=12 ticket=",final.PersonalCareer.Trips[0].Cost)
    return true

func file_stub(before:Dictionary)->bool:
    if not await click("read-day",true):return false
    var hours:=int(node("career-day-hours").get_meta("free"))
    if not await click("read-career-path",true):return false
    var lead:=find_button("interest-ticket",true)
    var fixture:String=before.PersonalCareer.Trips[0].FixtureId.Value
    if not check(lead and not lead.get_meta("group_visit") and lead.get_meta("fixture_id")==fixture,"Goal did not find the attended ticket"):return false
    if not await capture_folio("08-lead.png",node("career-direction-picker")) or not await click("interest-ticket",true):return false
    for frame in 7:await process_frame
    var caption:=node("passport-scrapbook-caption") as LineEdit
    var matches:=node("passport-scrapbook-fixture") as OptionButton
    var kind:=node("passport-scrapbook-kind") as OptionButton
    print("S02 NOTE ",caption," ",kind.selected if kind else -1," ",matches.get_item_metadata(matches.selected) if matches else null," ",fixture," owner=",root.gui_get_focus_owner()," area=",caption.get_global_rect() if caption else Rect2()," view=",root.get_visible_rect()," fold=",node("passport-keepsakes"))
    if not await capture("09-review.png"):return false
    if not check(caption and caption.has_focus() and matches and kind and kind.selected==2 and
        matches.get_item_metadata(matches.selected)==fixture and root.get_visible_rect().encloses(caption.get_global_rect()),
        "Wrong notebook fixture, page or focus"):return false
    var submit:=node("passport-scrapbook-file")
    var viewport:=caption.get_parent()
    while viewport and not viewport is ScrollContainer:viewport=viewport.get_parent()
    if not check(submit and viewport and viewport.get_global_rect().encloses(submit.get_global_rect()) and
        viewport.get_global_rect().encloses(caption.get_global_rect()),"Caption or submit needs extra scrolling"):return false
    if not check(before==await read_pointer_save(),"Review spent an hour"):return false
    var note:=choose("My first home ticket.","Мой первый домашний билет.")
    if not await fill_field("passport-scrapbook-caption",note) or not await capture("09-stub.png"):return false
    if not await click("passport-scrapbook-file",true):return false
    var after:=await read_pointer_save()
    var entries:Array=after.PersonalCareer.Keepsakes
    if not check(entries.size()==1 and entries[0].FixtureId.Value==fixture and entries[0].Kind==2
        and entries[0].Caption==note and after.Transactions==before.Transactions and after.PassportStamps==before.PassportStamps
        and after.Organizations==before.Organizations,"Incorrect ticket note or unexpected charge"):return false
    if not await reload_career() or not await click("read-day",true):return false
    if not check(node("career-day-hours").get_meta("free")==hours-1,"Expected one hour to file"):return false
    if not await click("read-career-path",true):return false
    if not check(find_button("interest-ticket",true)==null and after==await read_pointer_save(),"Reused filed ticket"):return false
    print("TICKET GOAL PASS ",hours," to ",hours-1)
    return true
