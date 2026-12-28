extends "phase8_season_album.gd"

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var lost:=OS.get_cmdline_user_args().has("--lost")
    var case:="applied"
    for test in ["review","handover","departure"]:
        if OS.get_cmdline_user_args().has("--"+test):case=test
    if not await click("nav-group",true) or not await click("read-constitution",true):return false
    if OS.get_cmdline_user_args().has("--past"):
        var binder:=node("charter-register") as OptionButton
        var originals:Array=before.History.filter(func(h):return h.Type=="CharterApproved")
        if not check(binder!=null and binder.item_count==2 and binder.get_item_metadata(1)==originals[0].Id,
            "Missing previous charter"):return false
        binder.select(1)
        binder.item_selected.emit(1)
        for frame in 6:await process_frame
        var count:=node("charter-outcome") as Label
        if not check(count!=null and choose("3 of 4","3 из 4") in count.text,"Recovered the current electorate instead of the original"):return false
        if not await capture_folio("01-register.png",binder) or not await click("charter-effect",true):return false
        var original:String=before.CharterMotions[0].Closed.Record.Value
        if not check(node("archive-open-document").get_meta("history_id","")==original.replace("-",""),"Lost first implementation"):return false
        if not await capture_folio("02-result.png",node("archive-desk")):return false
        print("GODOT CHARTER HISTORY PASS ",original)
        return true
    var first:bool=before.get("CharterMotions")==null
    if first:
        var choice:=node("assembly-governance-kind") as OptionButton
        choice.select(0)
        choice.item_selected.emit(0)
        for frame in 6:await process_frame
        var forecast:=node("charter-vote") as Label
        if not check(forecast!=null and (("2" if lost else "3")+choose(" of 4"," из 4")) in forecast.text,
            "Incorrect proposal preview"):return false
        if not await capture_folio("01-motion.png",node("assembly-group-summary")):return false
        if not await click("charter-submit",true):return false
        if not await click("read-constitution",true):return false
    var seal:=node("charter-outcome") as Label
    if not check(seal!=null and seal.is_visible_in_tree() and (node("assembly-governance-kind") as OptionButton).disabled!=lost,
        "Charter status or pending lock is wrong"):return false
    if not await capture_folio("02-hearing.png",node("assembly-group-summary")):return false
    if not await click("campaign-save-command",true):return false
    var submitted:=read_slot()
    var ballot:Dictionary=submitted.CharterMotions[0]
    var team:Dictionary=submitted.Organizations.filter(func(o):return o.Id==owner)[0]
    if not check(submitted.FormatVersion==293 and ballot.Closed==null and ballot.From==team.Governance and
        ballot.Submitted=="2026-07-02" and ballot.Seats.size()==4,"Future charter applied early"):return false
    var paper:Dictionary=submitted.History.filter(func(h):return h.Type in ["CharterApproved","CharterDeclined"])[0]
    if not check((paper.Type=="CharterDeclined")==lost,"Wrong poll verdict"):return false
    if not lost:
        if not await click("campaign-advance-week" if first else "campaign-advance-day",true):return false
        if not await click("nav-group",true) or not await click("read-constitution",true):return false
        if not await click("campaign-save-command",true):return false
        var effective:=read_slot()
        var after:Dictionary=effective.Organizations.filter(func(o):return o.Id==owner)[0]
        var end:Dictionary=effective.CharterMotions[0].Closed
        var code:int=["applied","handover","review","departure"].find(case)
        if not check(end.Reason==code and after.Cash==team.Cash and after.Governance==(ballot.To if code==0 else ballot.From)
            and effective.CurrentDate=="2026-07-09","Ruling changed the wrong rights or money"):return false
        if not await capture_folio("03-effect.png",node("assembly-group-summary")):return false
        if not await click("charter-effect",true):return false
        if not check(node("archive-open-document").get_meta("history_id","")==end.Record.Value.replace("-",""),"Wrong ruling"):return false
        if not await click("nav-group",true) or not await click("read-constitution",true):return false
    if not await click("charter-paper",true):return false
    if not check(node("archive-open-document").get_meta("history_id","")==paper.Id.replace("-",""),"Wrong charter motion"):return false
    if not await capture_folio("04-ballot.png",node("archive-desk")):return false
    print("GODOT CHARTER PASS ",case," ",paper.Type," ",paper.Id)
    return true
