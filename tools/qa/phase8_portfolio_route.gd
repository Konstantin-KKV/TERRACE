extends "phase8_joint_cover_route.gd"

func exercise()->void:
    await super.exercise()
    if failed:return
    var initial:=await snapshot()
    var career:Dictionary=initial.PersonalCareer
    var original:Dictionary=career.Press.Reports[0]
    var sold:Dictionary=career.Press.Publication[1]
    var stage:Dictionary=initial.Choreographies[0]
    var history:=gid(stage.Outcome.HistoryId)
    var key:="profile-art-"+history
    if not need(not career.has("Portfolio") and not named("print-portfolio").get_meta("listed",true),"No opt-in choice"):return
    if not await use("print-portfolio"):return
    var stored:=await snapshot()
    if not need(stored.FormatVersion==106 and stored.PersonalCareer.Portfolio.size()==1 and
        stored.PersonalCareer.Portfolio[0].Post==original.Post.Id and stored.PersonalCareer.Portfolio[0].Sale==sold.Id
        and initial.Transactions==stored.Transactions and initial.StandDesigns==stored.StandDesigns,"Credit, payment or design changed"):return
    if not await use("campaign-load-command"):return
    var end:=Time.get_ticks_msec()+20000
    while Time.get_ticks_msec()<end:
        var status:=named("campaign-status") as Label
        if status!=null and status.text==local("Campaign loaded.","Кампания загружена."):break
        await process_frame
    if not need(Time.get_ticks_msec()<end,"Portfolio failed to load"):return
    if not await use("read-reporting") or not need(named("print-portfolio").get_meta("listed",false),"Choice lost"):return
    if not await shot("11-listed",named("print-cover-proof")):return
    if not await use("campaign-career-mode") or not await use("nav-records") or not await use("read-newspaper"):return
    if not await use("news-directory") or not await use("profile-Newspaper"):return
    if not need(named(key)==null,"Another publication acquired the artwork"):return
    if not await use("profile-Portfolio"):return
    var plate:=named(key)
    var signed:=(named(key+"-credit") as Label).text
    if not need(Array(plate.get_meta("pattern"))==stage.Pattern and original.Byline in signed and
        "×" in signed and "25%" not in signed and named("print-share-total")==null,"Grid, authors or privacy failed"):return
    if not await shot("12-credited",plate):return
    if not await use(key+"-source"):return
    if not need(gid(named("archive-open-document").get_meta("history_id",""))==history,"Wrong artwork source"):return
    if not await shot("13-display",named("archive-open-document")):return
    if not await use("campaign-career-mode") or not await use("read-reporting") or not await use("print-portfolio"):return
    var withdrawn:=await snapshot()
    if not need(not withdrawn.PersonalCareer.has("Portfolio") and initial.Transactions==withdrawn.Transactions and
        initial.PersonalCareer.Press==withdrawn.PersonalCareer.Press and initial.Choreographies==withdrawn.Choreographies,
        "Withdrawal rewrote earlier records"):return
    if not await use("campaign-career-mode") or not await use("nav-records") or not await use("read-newspaper"):return
    if not await use("news-directory"):return
    if not need(named("profile-Portfolio")==null and named(key)==null and named("profile-Author")!=null,"Stale plate or missing report"):return
    print("GODOT PORTFOLIO PASS ",local("EN","RU")," ",root.size," sale=1 revision=1 public=1 reload=1 hidden=1")
