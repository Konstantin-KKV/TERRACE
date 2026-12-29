extends "phase8_platform_route.gd"

func fees(data:Dictionary)->Array:
    return data.Transactions.filter(func(t):return t.Category=="Personal: City session")

func following(data:Dictionary)->Array:
    return data.History.filter(func(h):return h.Type in ["CityInvitationAccepted","CityInvitationDeclined"])

func city()->bool:
    if not await click("read-city-life",true):return false
    for i in 6:await process_frame
    return true

func contribution(before:Dictionary)->bool:
    var flags:=OS.get_cmdline_user_args()
    var decline:=flags.has("--decline")
    var miss:=flags.has("--miss")
    if not await city() or not check(platform_control("city-regular")==null,"Unearned host"):return false
    if not await click("city-attend",true):return false
    var voice:=platform_control("city-speaker") as Label
    if not check(voice!=null,"Missing host"):return false
    var person:=voice.text
    if not await capture_folio("01-request.png",voice):return false
    if not await click("city-leave" if decline else "city-stay",true):return false
    var note:=platform_control("city-next-shift") as Label
    if not check((note==null if decline else note!=null and person in note.text),"Wrong future rota"):return false
    if not await capture_folio("02-reply.png",platform_control("city-answer")):return false
    var first:=await read_pointer_save()
    var meeting:Dictionary=first.PersonalCareer.CityVisits[0]
    var answer:Dictionary=following(first)[0]
    if not check(before.CurrentDate==first.CurrentDate and fees(first).size()==1 and fees(first)[0].Amount==-3 and
        answer.RelatedEntityIds[2]==meeting.Receipt.Value and answer.RestrictedTo.is_empty() and
        answer.Type==("CityInvitationDeclined" if decline else "CityInvitationAccepted"),"Bad shift evidence"):return false
    if not await reload_career() or not await click("campaign-advance-week",true) or not await city():return false
    var next:=await read_pointer_save()
    var hosts:=platform_control("city-regular") as OptionButton
    if not check(fees(next)==fees(first) and next.PersonalCareer.CityVisits==first.PersonalCareer.CityVisits,
        "Time advance accepted an invitation"):return false
    if decline:
        if not check(hosts==null and not platform_control("city-previous-work"),"Refusal generated a return"):return false
        if not await click("city-attend",true):return false
        var other:=await read_pointer_save()
        if not check(other.PersonalCareer.CityVisits[1].Host!=meeting.Host and fees(other).size()==2,
            "No independent second host"):return false
        print("GODOT RETURN PASS declined ",root.size)
        return true
    if not check(hosts and hosts.item_count==2 and person in hosts.get_item_text(1),
        "No choice between a new person and the previous worker"):return false
    if miss:
        if not await click("campaign-advance-week",true) or not await city():return false
        var late:=await read_pointer_save()
        if not check(fees(late)==fees(first) and following(late)==following(first) and
            late.PersonalCareer.CityVisits==first.PersonalCareer.CityVisits and not platform_control("city-regular"),
            "A missed visit was charged or kept open"):return false
        if not await reload_career() or not await city() or not check(not platform_control("city-regular") and
            late==await read_pointer_save(),"An expired invitation came back"):return false
        print("GODOT RETURN PASS missed ",root.size)
        return true
    hosts.grab_focus()
    await step(KEY_SPACE)
    await step(KEY_DOWN)
    await step(KEY_ENTER)
    for i in 12:await process_frame
    var link:=find_button("city-previous-work",true)
    var work:String=answer.RelatedEntityIds[3]
    if not check(link and link.get_meta("source")==work and link.get_meta("meeting")==meeting.Meeting.Value,
        "No link to the original shift"):return false
    if not await capture_folio("03-return.png",platform_control("city-regular")):return false
    if not check(next==await read_pointer_save(),"Review spent money or raised trust"):return false
    if not await click("city-attend",true):return false
    voice=platform_control("city-speaker") as Label
    if not check(voice and voice.text==person and find_button("city-previous-work",true),
        "The original colleague was lost"):return false
    if not await capture_folio("04-repeat.png",voice):return false
    if not await click("city-leave",true):return false
    var final:=await read_pointer_save()
    var visits:Array=final.PersonalCareer.CityVisits
    if not check(visits.size()==2 and visits[1].Host==meeting.Host and visits[1].Meeting!=meeting.Meeting and
        fees(final).size()==2 and fees(final)[1].Id==visits[1].Payment and fees(final)[1].Amount==-3 and
        final.PersonalCareer.Activities==first.PersonalCareer.Activities and following(final).size()==2 and
        following(final)[1].Type=="CityInvitationDeclined" and following(final)[1].RestrictedTo.is_empty(),
        "Wrong person, duplicate work or missing payment"):return false
    if not await reload_career() or not await city() or not await click("city-meeting",true):return false
    var entry:=platform_control("career-path-detail")
    if not check(entry and entry.get_meta("history_id")==visits[1].Meeting.Value,"Second receipt not selected"):return false
    if not await click("city-previous-work",true):return false
    entry=platform_control("career-path-detail")
    if not check(entry and entry.get_meta("history_id")==work and final==await read_pointer_save(),
        "Earlier work lost after reload"):return false
    if not await capture("05-receipt.png"):return false
    print("GODOT RETURN PASS worked ",root.size," ",person," charges=2 shifts=1")
    return true
