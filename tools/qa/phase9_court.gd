extends "phase9_return.gd"

func contribution(before:Dictionary)->bool:
    if not await city() or not await click("city-place-open",true):return false
    var venue:=platform_control("city-place-condition")
    if not check(venue and venue.get_meta("visits")==0 and venue.get_meta("capacity")>0,
        "Expected an unvisited court"):return false
    if not await capture_folio("01-court.png",venue) or not await click("city-place-open",true):return false
    var dates:=platform_control("city-calendar") as ItemList
    if not check(dates and dates.item_count>2,"No later meetings"):return false
    dates.grab_focus()
    await step(KEY_DOWN)
    for i in 6:await process_frame
    var closed:=find_button("city-attend",true)
    var reason:=platform_control("city-reason") as Label
    if not check(closed and closed.disabled and reason and reason.text!="","Locked exhibition has no explanation"):return false
    if not await capture_folio("02-closed.png",reason):return false
    await step(KEY_UP)
    for i in 7:await process_frame
    if not check(before==await read_pointer_save(),"Looking at dates made a reservation"):return false
    if not await click("city-attend",true):return false
    var host:=platform_control("city-speaker") as Label
    var stay:=find_button("city-stay",true)
    if not check(host and stay and "12" in stay.text and "3" in stay.text,"Unclear course terms"):return false
    var name_of_host:=host.text
    if not await capture_folio("03-course.png",host) or not await click("city-stay",true):return false
    var first:=await read_pointer_save()
    var booked:Dictionary=first.PersonalCareer.CityVisits[0]
    var job:Dictionary=first.PersonalCareer.Activities[0]
    if not check(first.Transactions.size()==before.Transactions.size()+2 and fees(first).size()==1 and
        fees(first)[0].Amount==-5 and job.Hours==3 and job.TransactionId==first.Transactions.back().Id and
        first.Transactions.back().Amount==-12 and first.PersonalCareer.EducationSessions==1 and
        following(first)[0].RelatedEntityIds[3]==job.RecordId.Value,"Court fee and study were not separate"):return false
    if not await reload_career() or not await click("campaign-advance-week",true) or not await city():return false
    var hosts:=platform_control("city-regular") as OptionButton
    if hosts:
        if not check(name_of_host in hosts.get_item_text(1),"Unexpected instructor"):return false
        hosts.grab_focus()
        await step(KEY_SPACE)
        await step(KEY_DOWN)
        await step(KEY_ENTER)
        for i in 10:await process_frame
    var last:=find_button("city-previous-work",true)
    if not check(last and last.get_meta("source")==job.RecordId.Value and
        last.get_meta("meeting")==booked.Meeting.Value,"Original class not identified"):return false
    if not await capture_folio("04-return.png",last) or not await click("city-attend",true):return false
    if not await click("city-leave",true) or not await click("read-day",true):return false
    var result:=await read_pointer_save()
    if not check(result.PersonalCareer.CityVisits[1].Host==booked.Host and
        result.PersonalCareer.EducationSessions==1 and first.PersonalCareer.Activities==result.PersonalCareer.Activities and
        following(result)[1].Type=="CityInvitationDeclined" and fees(result).size()==2 and
        fees(result)[1].Amount==-5,"Charged for an unwanted class"):return false
    if not await capture("05-time.png") or not await reload_career():return false
    if not check(result==await read_pointer_save(),"Course or entry changed after reload"):return false
    print("GODOT COURT PASS ",root.size," ",name_of_host," fees=5+5 class=12")
    return true
