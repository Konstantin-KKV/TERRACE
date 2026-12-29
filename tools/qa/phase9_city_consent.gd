extends "phase8_platform_route.gd"

func contribution(before:Dictionary)->bool:
    var available:bool=before.CurrentDate=="2026-08-12"
    if OS.get_cmdline_user_args().has("--large-ui"):root.content_scale_factor=1.25
    if not await click("read-city-life",true):return false
    var attend:=find_button("city-attend",true)
    var reason:=platform_control("contact-stance-city") as Label
    if not check(attend and attend.disabled!=available,"Wrong state on "+before.CurrentDate):return false
    var state:=before
    if not available:
        var waiting:bool=before.CurrentDate=="2026-07-29"
        var words:=choose("account first","жду обещанный рассказ") if waiting else choose("next game","общий матч")
        if not check(reason and words in reason.text and "Aida Karimova" in reason.text,
            "Missing reason for a closed introduction"):return false
        if not await capture_folio("01-unavailable.png",reason):return false
        if not check(before==await read_pointer_save(),"Looking at the host changed the career"):return false
        if not await reload_career() or not await click("read-city-life",true):return false
        if not check(find_button("city-attend",true).disabled and before==await read_pointer_save(),
            "Restart gave permission or took a fee"):return false
        if not waiting:return check(not find_button("city-letter",true) and not find_button("contact-talk-city",true),
            "Offered the same letter or call again")
        if not await click("city-letter",true):return false
        var input:=platform_control("account-copy") as LineEdit
        if not check(input and input.has_focus(),"Reply lost keyboard focus"):return false
        var text:=choose("I remember our red and white scarves.","Помню наши красно-белые шарфы.")
        input.text=text
        input.text_changed.emit(text)
        if not await capture_folio("02-reply.png",input) or not await click("account-send",true):return false
        if not await click("campaign-advance-week",true) or not await click("read-city-life",true):return false
        if not await capture_folio("03-call.png",platform_control("contact-talk-city")):return false
        var before_call:=await read_pointer_save()
        if not check(before_call.CurrentDate=="2026-08-05" and before_call.PersonalCareer.LettersHome.back().Sent=="2026-07-29",
            "The original promise did not get the late reply"):return false
        if not await click("contact-talk-city",true):return false
        var called:=await read_pointer_save()
        if not check(called.CurrentDate=="2026-08-05" and called.PersonalCareer.ContactRepairs.size()==1
            and called.Transactions==before_call.Transactions and find_button("city-attend",true).disabled
            and called.History.all(func(h):return not text in h.Description),"Unexpected bill, disclosure or instant repair"):return false
        if not await click("read-day",true) or not await click("trip-HomeTicket",true):return false
        if not await click("campaign-advance-week",true) or not await click("read-city-life",true):return false
        state=await read_pointer_save()
        if not check(state.CurrentDate=="2026-08-12" and not find_button("city-attend",true).disabled,
            "Shared visit did not reopen the table"):return false
        attend=find_button("city-attend",true)
    if not await capture_folio("04-reconnected.png",attend) or not await click("city-attend",true):return false
    var after:=await read_pointer_save()
    var visits:Array=after.PersonalCareer.get("CityVisits",[])
    var fees:Array=after.Transactions.filter(func(t):return t.Category=="Personal: City session")
    var peer:String=state.PersonalCareer.ContactRepairs.back().Reader.Value
    if not check(visits.size()==1 and visits[0].Host.Value==peer and visits[0].Activity==0 and
        visits[0].On==state.CurrentDate and fees.size()==1 and fees[0].Id==visits[0].Payment and
        fees[0].Amount==-3 and after.Transactions.size()==state.Transactions.size()+1 and
        after.PersonalCareer.Commitments.back().RecordId==visits[0].Meeting and
        after.PersonalCareer.Commitments.back().Hours==2,"Visit did not reach the host exactly once"):return false
    if not await capture_folio("05-meeting.png",platform_control("city-speaker")):return false
    if not await reload_career() or not await click("read-city-life",true):return false
    return check(find_button("city-attend",true)==null and after==await read_pointer_save(),
        "Second debit or meeting after reload")
