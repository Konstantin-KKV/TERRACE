extends "phase8_platform_route.gd"

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var single:=OS.get_cmdline_user_args().has("--archive")
    var both:=single or OS.get_cmdline_user_args().has("--decline")
    var paid:=single or not both
    var count:=2 if both else 1
    var night:Dictionary=before.CommunityEvents.filter(func(m):return m.OrganizationId==owner and m.Outcome==null and m.Team!=null)[0]
    if not await click("nav-culture",true) or not await click("read-programme",true):return false
    var names:=platform_control("recording-archive-pair") as Label
    var pair:=platform_control("recording-aid-pair") as Label
    var button:=platform_control("recording-call-"+str(count)) as Button
    if not check(names!=null and button!=null and "Aida" in names.text and "Mikhail" in names.text and
        (pair==null if single else pair!=null and "Nikita" in pair.text and "Sofia" in pair.text),
        "Wrong pair of volunteers"):return false
    if not await capture_folio("01-members.png",platform_control("recording-terms")):return false
    if not await click("recording-call-"+str(count),true):return false
    var after:=await read_pointer_save()
    var vote:Dictionary=after.CommunityEvents.filter(func(n):return n.Id==night.Id)[0].Team.Recording
    var yes:int=vote.Roll.filter(func(v):return v.Vote==2).size()
    if not check(after.FormatVersion==250 and vote.Both==both and vote.Archive!=null and
        vote.has("Aid")!=single and yes==(4 if paid else 2) and
        after.Transactions.size()==before.Transactions.size()+(1 if paid else 0) and
        (not paid or after.Transactions.back().Amount==(-15 if single else -8)),
        "Proposal, support or funding changed"):return false
    if not await reload_career() or not await click("campaign-advance-week",true):return false
    var end:=await read_pointer_save()
    var done:Dictionary=end.CommunityEvents.filter(func(m):return m.Id==night.Id)[0]
    if not check(done.Outcome.Result==1 and done.Team.Recording==vote,"Missing or rewritten decision"):return false
    if not await reload_career() or not await click("nav-culture",true) or not await click("read-programme",true):return false
    if not await capture_folio("02-result.png",platform_control("recording-terms")):return false
    var link:="recording-archive-first" if single else ("recording-aid-first" if both else "recording-aid-last")
    var earlier:Dictionary=vote.Archive.Earlier if single else (vote.Aid.Earlier if both else vote.Aid.Later)
    if not await click(link,true):return false
    var paper:=platform_control("archive-open-document")
    if not check(paper!=null and str(paper.get_meta("history_id",""))==str(earlier.Value).replace("-",""),
        "Link did not open the supporting shift"):return false
    print("CIRCLE yes=",yes," ordered=",count," paid=",paid," stories=",done.Outcome.Impact)
    return await capture_folio("03-evidence.png",paper)
