extends "phase8_platform_route.gd"

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var vote_twice:=OS.get_cmdline_user_args().has("--two")
    var denied:=OS.get_cmdline_user_args().has("--decline")
    var number:=2 if vote_twice else 1
    var fee:=15 if vote_twice else 8
    var evening:Dictionary=before.CommunityEvents.filter(func(e):return e.OrganizationId==owner and e.Outcome==null and e.Team!=null).back()
    var rule:=1
    for arg in OS.get_cmdline_user_args():
        if arg.begins_with("--rule="):rule=arg.trim_prefix("--rule=").to_int()
    var expected:=[choose("Organiser and crew","Организатор и волонтёры"),choose("All members","Общее собрание"),
        choose("Council","Совет"),choose("Trust","Попечители")][rule] as String
    if not await click("nav-culture",true) or not await click("read-programme",true):return false
    var terms:=platform_control("recording-terms") as Label
    if not check(terms!=null and expected in terms.text,"Wrong voting body or no proposed interviews"):return false
    if not await capture_folio("01-terms.png",platform_control("event-crew")):return false
    if not await click("recording-call-"+str(number),true):return false
    var authorised:=await read_pointer_save()
    var vote:Dictionary=authorised.CommunityEvents.filter(func(e):return e.Id==evening.Id)[0].Team.Recording
    if not check(authorised.FormatVersion==248 and vote.Rule==rule and vote.Both==vote_twice and
        authorised.Transactions.size()==before.Transactions.size()+(0 if denied else 1) and
        ((denied and vote.Payment==null) or (not denied and vote.Payment==authorised.Transactions.back().Id and
        authorised.Transactions.back().Amount==-fee)),"Wrong payment, panel or choice"):return false
    if not await reload_career() or not await click("nav-culture",true) or not await click("read-programme",true):return false
    var receipt:=platform_control("recording-outcome") as Label
    if not check(receipt!=null and platform_control("recording-call-1")==null and platform_control("recording-call-2")==null,
        "Binding vote could be repeated"):return false
    if not await capture_folio("02-vote.png",platform_control("event-crew")):return false
    if not await click("campaign-advance-week",true):return false
    var stored:=await read_pointer_save()
    var settled:Dictionary=stored.CommunityEvents.filter(func(e):return e.Id==evening.Id)[0]
    if not check(settled.Outcome!=null and settled.Outcome.Result==1 and settled.Team.Recording==vote and
        stored.History.filter(func(h):return h.Type=="StoryRecordingResult").size()==
        before.History.filter(func(h):return h.Type=="StoryRecordingResult").size()+(0 if denied else 1),
        "Interview staff, delivery or decision changed"):return false
    if not await reload_career() or not await click("nav-culture",true) or not await click("read-programme",true):return false
    var final:=platform_control("recording-outcome") as Label
    var phrase:=choose("Declined","Отклонено") if denied else choose("Recorded ","Записано ")+str(number)+"/"+str(number)
    if not check(final!=null and phrase in final.text,"The final minutes do not match the vote"):return false
    print("INTERVIEW ",rule," requested=",number," declined=",denied," stories=",settled.Outcome.Impact)
    if not await capture_folio("03-done.png",platform_control("event-crew")):return false
    if not await click("recording-minutes" if denied else "recording-result-link",true):return false
    for i in 18:await process_frame
    var item:=platform_control("archive-selected-detail") as Label
    if not check(item!=null and phrase in item.text and expected in item.text,
        "Archive receipt lost the count or responsible panel: "+str(item.text if item else "absent")):return false
    return await capture_folio("04-archive.png",platform_control("archive-desk"))
