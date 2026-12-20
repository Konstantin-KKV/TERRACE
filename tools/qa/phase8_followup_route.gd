extends "phase8_platform_route.gd"

func read_show(fid:String)->bool:
    if not await click("nav-matchday",true):return false
    for b in node("fixture-binding").find_children("*","Button",true,false):
        if b.get_meta("fixture_id","")==fid.replace("-",""):
            return b.button_pressed or await click_button(b)
    return check(false,"Fixture not in the binding")

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var old:Dictionary=before.Choreographies[0]
    var why:String="Cancelled" if old.Outcome==null else ["NoHolders","Incomplete","Programme"][int(old.Outcome.Result)]
    var edition:String={"Incomplete":"ClothOnly","Cancelled":"","Programme":"PermissionWithdrawn","NoHolders":"Absent"}[why]
    var spread:float={"Incomplete":0.5,"Cancelled":0.0,"Programme":1.0,"NoHolders":0.0}[why]
    if not await read_show(old.FixtureId):return false
    var note:=platform_control("stand-shortfall")
    var quote:=platform_control("stand-next-quote")
    var stage:=platform_control("matchday-stand-stage")
    if not check(note!=null and note.get_meta("issue")==why and quote!=null and quote.get_meta("layout")=="coordinated-flags" and
        stage!=null and is_equal_approx(stage.get_meta("coverage",-1.0),spread) and stage.get_meta("edition_result","")==edition,
        "View differs from the original paid performance"):
        if stage!=null:print("SOURCE ",why," ",stage.get_meta("coverage",-1.0)," ",stage.get_meta("edition_result","")," quote=",quote)
        return false
    if why=="Cancelled":
        var saved:=platform_control("stand-withdrawal") as Label
        if not check(saved!=null and "Дождь" in saved.text,"Original note was replaced"):return false
    if why in ["Programme","NoHolders"] and not check("Fan ID" in note.text,"Missing ground rules"):return false
    var next:String=quote.get_meta("fixture_id")
    if not await capture_folio("01-ground.png",platform_control("stand-camera-bar")):return false
    if not await capture_folio("02-reason.png",note):return false
    if not await click("stand-next-offer",true):return false
    var terms:=platform_control("hq-previous-show")
    var buy:=find_button("hq-confirm-choice",true)
    if not check(terms!=null and buy!=null and "60" in buy.text and not buy.disabled,"Wrong order or confirmation unavailable"):return false
    for label in current_scene.find_children("*","Label",true,false):
        if russian and label.is_visible_in_tree() and "A fixture brings members together" in label.text:
            return check(false,"English reflection on the Russian agenda")
    if not await capture_folio("03-comparison.png",terms):return false
    var plan:=await read_pointer_save()
    if not check(plan.Choreographies==before.Choreographies and plan.Transactions==before.Transactions,
        "A comparison spent cash or rewrote a performance"):return false
    if not await click("hq-confirm-choice",true):return false
    var paid:=await read_pointer_save()
    if not check(paid.FormatVersion==161 and paid.Choreographies.size()==2 and paid.Choreographies[0]==old and
        paid.Transactions.size()==before.Transactions.size()+1 and paid.Choreographies[1].get("FollowUp")!=null,
        "Missing new receipt or old performance lost"):return false
    var fresh:Dictionary=paid.Choreographies[1]
    var notes:Array=paid.History.filter(func(r):return r.Type=="StandFollowUp")
    if not check(notes.size()==1 and notes[0].RestrictedTo==[owner] and fresh.LayoutId=="coordinated-flags" and
        fresh.FixtureId.replace("-","")==next and fresh.FollowUp.Original.Value==old.Id and fresh.FollowUp.Forecast==2 and
        paid.Transactions.filter(func(t):return t.Id==fresh.TransactionId and t.Amount==-60).size()==1,
        "Wrong source, date or charge"):return false
    if not await reload_career() or not await read_show(old.FixtureId):return false
    if not check(platform_control("stand-next-offer")==null and platform_control("stand-next-receipt")!=null,
        "Reopening an old performance invited a double payment"):return false
    if not await click("stand-next-note",true):return false
    for i in 4:await process_frame
    var entry:=platform_control("archive-selected-detail") as Label
    if not check(entry!=null and "60" in entry.text and choose("expected","ждали") in entry.text,"Missing private archive reference"):return false
    if not await capture_folio("04-file.png",entry):return false
    if not await read_show(old.FixtureId) or not await click("stand-next-match",true):return false
    if not check(platform_control("stand-previous")!=null,"No return link to the original print"):return false
    var reopen:=await read_pointer_save()
    if not check(reopen.Transactions==paid.Transactions and reopen.Choreographies==paid.Choreographies,"Archive changed paid terms"):return false
    if not await capture_folio("05-plan.png",platform_control("stand-previous")):return false
    for i in 4:
        if not await click("campaign-advance-week",true):return false
    var final:=await read_pointer_save()
    print("FOLLOW UP DATE ",final.CurrentDate," / ",final.Choreographies[1].Outcome)
    if not check(final.CurrentDate=="2026-08-07" and final.Choreographies[1].Outcome!=null and
        final.Choreographies[1].Outcome.Result==2 and final.Choreographies[0]==old and
        final.Transactions.filter(func(t):return t.Id==fresh.TransactionId).size()==1 and
        final.Transactions.filter(func(t):return t.Id==old.TransactionId).size()==1,"Wrong dated performance or duplicate"):return false
    if not await reload_career() or not await read_show(fresh.FixtureId):return false
    stage=platform_control("matchday-stand-stage")
    if not check(stage!=null and is_equal_approx(stage.get_meta("coverage",-1.0),1.0) and platform_control("stand-shortfall")==null,
        "New performance did not deploy or inherited a setback"):return false
    if not await capture_folio("06-show.png",platform_control("stand-camera-bar")):return false
    print("GODOT FOLLOW UP PASS ",choose("EN","RU")," ",root.size," reason=",why," next=complete fee=60 reload=2")
    return true
