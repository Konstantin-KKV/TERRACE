extends "phase8_platform_route.gd"

func capacity(before:Dictionary)->bool:
    var work:Dictionary=before.CommunityEvents.back()
    var request:Dictionary=work.Team.Jobs.filter(func(j):return j.get("Appeal")!=null)[0].Appeal
    var club:String=request.Club.Value
    var first:Dictionary=before.Fixtures.filter(func(f):return f.Result==null and club in [f.HomeClubId,f.AwayClubId])[0]
    var up:bool=request.Promoted
    var report:=OS.get_cmdline_user_args().has("--work")
    var key:="matchday-division-work" if report else "matchday-division"
    var source:String=work.Outcome.HistoryId if report else request.Decision.Value
    var expected:=5 if up else -2
    if not await click("nav-matchday",true):return false
    var ruling:=platform_control("matchday-division") as Button
    var volunteer:=platform_control("matchday-division-work") as Button
    if not check(ruling!=null and volunteer!=null and ruling.get_meta("support")==expected and
        ruling.get_meta("fixture")==first.Id.replace("-","") and
        ruling.get_meta("source")==request.Decision.Value.replace("-","") and
        volunteer.get_meta("source")==work.Outcome.HistoryId.replace("-","") and
        (choose("After promotion","После повышения") if up else choose("After relegation","После вылета")) in ruling.text and
        ruling.size.x>240 and volunteer.get_global_rect().end.x<=root.size.x,
        "Expected the opening fixture, table and named volunteer report"):return false
    if not await capture_folio("01-opener.png",ruling):return false
    if not await click(key,true):return false
    var paper:=platform_control("archive-open-document")
    if not check(paper!=null and str(paper.get_meta("history_id",""))==source.replace("-",""),"Wrong historical source"):return false
    var detail:=platform_control("archive-selected-detail") as Label
    if not report and not check(detail!=null and choose("were promoted","Повышение —") in detail.text and
        choose("were relegated","Вылет —") in detail.text,"Untranslated ruling"):return false
    if not await capture_folio("02-proof.png",paper):return false
    if not await click("nav-matchday",true) or not await click("campaign-advance-day",true):return false
    var after:=await read_pointer_save()
    if not check(after.Fixtures.filter(func(f):return f.Id==first.Id)[0].Result!=null,"Missing actual result"):return false
    if not await reload_career() or not check(after==await read_pointer_save(),"Replay mutated"):return false
    print("DIVISION ",first.Date," support=",expected," work=",report)
    return true
