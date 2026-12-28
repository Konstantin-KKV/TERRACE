extends "phase8_event_team.gd"

func choose_worker(name_start:String,task:int)->bool:
    var workers:=platform_control("crew-worker") as OptionButton
    var tasks:=platform_control("crew-role") as OptionButton
    if not check(workers!=null and tasks!=null and tasks.item_count>task,"No shift list"):return false
    var who:=-1
    for i in workers.item_count:
        if name_start in workers.get_item_text(i):who=i
    if not check(who>=0,"Missing "+name_start):return false
    tasks.select(task)
    tasks.item_selected.emit(task)
    workers.select(who)
    workers.item_selected.emit(who)
    for t in 4:await process_frame
    return true

func capacity(before:Dictionary)->bool:
    var together:=not OS.get_cmdline_user_args().has("--solo")
    var ready:=OS.get_cmdline_user_args().has("--ready")
    if not await team_desk() or not await choose_worker("Aida",0):return false
    var art:=platform_control("crew-book") as Button
    var detail:=platform_control("crew-details") as Label
    if not check(art!=null and art.disabled!=ready and detail!=null,"Wrong willingness to illustrate"):return false
    if not await capture_folio("01-art.png",platform_control("community-event-archive")):return false
    if ready:
        if not await click("crew-book",true):return false
        var assigned:=await read_pointer_save()
        var illustrator:Dictionary=assigned.CommunityEvents.back().Team.Jobs[0]
        if not check(illustrator.Task==0 and illustrator.get("CameraOnly")==null,"Did not assign artwork"):return false
        return await reload_career()
    if not check(choose("Declined artwork","не берётся за оформление") in detail.text,"Missing decision consequence"):return false
    if not await choose_worker("Aida",1) or not await click("crew-book",true):return false
    if together:
        if not await choose_worker("Mikhail",0) or not await click("crew-book",true):return false
    var paid:=await read_pointer_save()
    var team:Dictionary=paid.CommunityEvents.back().Team
    if not check(paid.FormatVersion==249 and team.Jobs[0].Task==1 and team.Jobs[0].CameraOnly!=null and
        team.Jobs.size()==(2 if together else 1) and paid.CharacterBeliefs==before.CharacterBeliefs,"Wrong work order"):return false
    if not await reload_career() or not await team_desk():return false
    if not await capture_folio("02-order.png",platform_control("event-crew")):return false
    if not await click("campaign-advance-week",true):return false
    var state:=await read_pointer_save()
    var edge:Dictionary=state.Relationships.filter(func(r):return r.From==team.Jobs[0].Worker.Value and r.To==team.Lead.Value)[0]
    if not check(edge.Trust==(11 if together else 9) and state.CharacterBeliefs==before.CharacterBeliefs,
        "An unearned adjustment or changed political position"):return false
    if not await reload_career() or not await team_desk():return false
    var caption:=platform_control("crew-result-Camera") as Label
    if not check(caption!=null and (choose("Worked with","Общая смена") in caption.text)==together,"Wrong colleague report"):return false
    if not await capture_folio("03-done.png",platform_control("event-crew")) or not await click("crew-stand-rule",true):return false
    var page:=platform_control("archive-open-document")
    if not check(page!=null and str(page.get_meta("history_id",""))==str(team.Jobs[0].CameraOnly.Value).replace("-",""),
        "Did not return to the original policy"):return false
    print("CAMERA team=",together," trust=",edge.Trust)
    return await capture_folio("04-decision.png",page)
