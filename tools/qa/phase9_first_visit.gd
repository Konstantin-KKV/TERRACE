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
    if not await click("read-career-path",true):return false
    if not await click("career-path-goals",true):return false
    var picker:=node("career-direction-picker") as OptionButton
    for i in 5:await process_frame
    if not check(picker.has_focus() and root.get_visible_rect().encloses(picker.get_global_rect()),
        "Goals did not focus the active choice"):return false
    await step(KEY_SPACE)
    for i in picker.item_count:
        if picker.get_popup().get_focused_item()==2:break
        await step(KEY_DOWN)
    await step(KEY_ENTER)
    for i in 5:await process_frame
    if not check(picker.get_selected_id()==2,"Could not choose art goal"):return false
    if not await click("career-direction-save",true):return false
    var changed:=await read_pointer_save()
    var aims:Array=changed.PersonalCareer.Aims
    if not check(aims.size()==2 and aims[1].Aim==2 and aims[1].On==final.CurrentDate and
        aims[0]==data.PersonalCareer.Aims[0] and independent(changed) and changed.Transactions==final.Transactions
        and changed.PassportStamps==final.PassportStamps and changed.Organizations==final.Organizations,
        "Next goal changed earlier decisions"):return false
    if not await capture("07-next.png") or not await reload_career():return false
    if not check(changed==await read_pointer_save(),"New aim lost on reload"):return false
    print("S02 PASS nonmember ",initial," to ",initial-5," fee=3 study=12 ticket=",final.PersonalCareer.Trips[0].Cost)
    return true
