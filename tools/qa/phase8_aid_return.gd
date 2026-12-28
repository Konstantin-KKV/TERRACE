extends "phase8_camera_agreement.gd"

func capacity(before:Dictionary)->bool:
    var split:=OS.get_cmdline_user_args().has("--split")
    var alone:=OS.get_cmdline_user_args().has("--alone")
    if not await team_desk() or not await choose_worker("Nikita",0):return false
    var dispatch:=platform_control("crew-book") as Button
    var details:=platform_control("crew-details") as Label
    if not check(dispatch!=null and details!=null and dispatch.disabled==split,"Unexpected willingness to run dispatch"):return false
    if split and not check(choose("split vote","спора об интервью") in details.text,"No reason shown for refusal"):return false
    if not await capture_folio("01-offer.png",platform_control("event-crew")):return false
    if split and not await choose_worker("Nikita",1):return false
    if not await click("crew-book",true):return false
    if not alone:
        if not await choose_worker("Mikhail",0) or not await click("crew-book",true):return false
    var paid:=await read_pointer_save()
    var target:Dictionary=paid.CommunityEvents.back()
    var team:Dictionary=target.Team
    var job:Dictionary=team.Jobs[0]
    var ballot:String=str(job.FollowUp.Ballot.Value).replace("-","")
    if not check(paid.FormatVersion==283 and job.FollowUp.Split==split and job.Task==(3 if split else 2) and
        team.Jobs.size()==(1 if alone else 2) and paid.Relationships==before.Relationships,"Wrong role or instant trust"):return false
    if not await reload_career() or not await team_desk():return false
    if not await click("campaign-advance-week",true):return false
    var state:=await read_pointer_save()
    var edge:Dictionary=state.Relationships.filter(func(r):return r.From==job.Worker.Value and r.To==team.Lead.Value)[0]
    if not check(edge.Trust==(30 if alone else 31 if split else 32),"Trust does not match the two shifts"):return false
    if not await reload_career() or not await team_desk():return false
    var role:="Table" if split else "Dispatch"
    var report:=platform_control("crew-result-"+role) as Label
    if not check(report!=null and (choose("Worked with","Вместе с руководителем") in report.text)!=alone,"Wrong shared work report"):return false
    if not await capture_folio("02-return.png",platform_control("event-crew")) or not await click("crew-aid-"+role,true):return false
    var page:=platform_control("archive-open-document")
    if not check(page!=null and str(page.get_meta("history_id",""))==ballot,"The original ballot was not opened"):return false
    print("AID-RETURN split=",split," alone=",alone," trust=",edge.Trust)
    return await capture_folio("03-ballot.png",page)
