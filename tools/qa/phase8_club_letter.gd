extends "phase73_balance_route.gd"

func travel_page()->bool:
    if node("other-team")!=null and node("other-team").is_visible_in_tree():return true
    return await click("read-travel-book",true)

func contribution(before:Dictionary)->bool:
    var pause:=OS.get_cmdline_user_args().has("--pause")
    var wait_only:=OS.get_cmdline_user_args().has("--expire")
    if not await travel_page():return false
    if not check(node("other-strength")!=null and node("club-post-send")!=null,"Missing earned option"):return false
    if not await capture_folio("01-offer.png",node("other-team")):return false
    if wait_only:
        for i in 3:
            if not await click("campaign-advance-week",true):return false
        if not await travel_page():return false
        var late:=await read_pointer_save()
        if not check(node("club-post-send")==null and not late.PersonalCareer.has("ClubLetters") and
            late.PersonalCareer.Conversations==before.PersonalCareer.Conversations,"Automatic interest from an expired letter"):return false
        return await capture_folio("02-expired.png",node("other-team"))
    if not await click("club-post-send",true):return false
    var posted:=await read_pointer_save()
    var letter:Dictionary=posted.PersonalCareer.ClubLetters[0]
    if not check(posted.FormatVersion==236 and posted.PersonalCareer.ClubLetters.size()==1 and
        letter.Meeting==before.PersonalCareer.Conversations.back().Record and letter.Sent==before.CurrentDate and
        not letter.has("Cutting") and posted.Transactions==before.Transactions and
        node("club-post-send")==null,"Instant reply, duplicate post or invented fee"):return false
    if pause:
        if not await click("other-pause",true):return false
        var paused:=await read_pointer_save()
        if not check(paused.PersonalCareer.OtherClubs.back().Response==1 and
            paused.PersonalCareer.ClubLetters==posted.PersonalCareer.ClubLetters,
            "Pause did not leave the reader a copy"):return false
    if not await reload_career() or not await travel_page():return false
    if not await capture_folio("02-waiting.png",node("other-team")):return false
    var after:Dictionary
    for week in 8:
        if not await click("campaign-advance-week",true):return false
        after=await read_pointer_save()
        if after.PersonalCareer.ClubLetters[0].has("Cutting"):break
    if not await travel_page():return false
    var cut:Dictionary=after.PersonalCareer.ClubLetters[0].get("Cutting",{})
    if not check(cut.get("Returned",false) and (after.PersonalCareer.OtherClubs.back().Response==1)==pause and
        after.PersonalCareer.Trips==before.PersonalCareer.Trips and (node("club-post-reader") as Label).text.contains(
        choose("regularly","Регулярно")),"The supporter did not keep an independent interest"):return false
    if not await capture_folio("03-reply.png",node("other-team")):return false
    if not await reload_career() or not await travel_page() or not await click("club-post-source",true):return false
    if not check(current_record()==cut.Record.Value and node("cutting-original")!=null,"Result lost its source"):return false
    if not await capture("04-cutting.png") or not await click("cutting-original",true):return false
    if not check(current_record()==letter.Record.Value and node("cutting-original")==null,"Wrong letter or future answer leaked"):return false
    if not await click("cutting-meeting",true):return false
    if not check(current_record()==letter.Meeting.Value and after==await read_pointer_save(),"Wrong meeting or changed campaign"):return false
    print("CLUB LETTER ",letter.Sent," reply=",cut.On," pause=",pause)
    return await capture("05-meeting.png")
