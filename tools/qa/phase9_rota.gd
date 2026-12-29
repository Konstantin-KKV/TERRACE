extends "phase8_camera_agreement.gd"

func capacity(before:Dictionary)->bool:
    var args:=OS.get_cmdline_user_args()
    var pack:=args.has("--table")
    var relief:=args.has("--relief")
    if not await team_desk() or not await choose_worker("Nikita",int(pack)):return false
    var notice:=platform_control("crew-details") as Label
    var terms:=platform_control("crew-book") as Button
    var arrow:="17 → 14" if not pack else "22 → 20"
    if not check(notice and terms and not terms.disabled and arrow in notice.text and notice.text==terms.accessibility_description,
        "No preview on the dispatch choice "+(notice.text if notice else "missing")):return false
    if not await capture_folio("01-shift.png",platform_control("event-crew")):return false
    if not await click("crew-book",true) or not await click("campaign-save-command",true):return false
    var stage:=read_slot()
    var cost:=3 if pack else 6
    var booked:Array=stage.MatchdayPlans.filter(func(p):return p.OrganizationId==before.SelectedOrganizationId and p.OptionId=="away-fleet" and p.get("Outcome")==null)
    if not check(stage.Transactions.size()==before.Transactions.size()+1 and stage.Transactions.back().Amount==-cost and
        booked.size()==1 and booked[0].Cost==500 and booked[0].Capacity==20,"Changed the ticket or charged for passengers"):return false
    if not await reload_career() or not await click("nav-group",true):return false
    var register:=node("group-register") as FoldableContainer
    if not check(register!=null,"Missing register"):return false
    register.folded=false
    for frame in 5:await process_frame
    if not await click("group-register-page-1",true):return false
    for frame in 6:await process_frame
    var duty:=platform_control("office-workweek") as Label
    var forecast:=platform_control("office-forecast") as Label
    if not check(duty and "Nikita" in duty.text and duty.get_meta("committed")== (2 if pack else 3) and
        duty.get_meta("contacts")== (2 if pack else 0) and forecast and forecast.get_meta("confirmed")== (17 if pack else 14) and
        forecast.get_meta("eligible")==17,"Wrong forecast or weekly work"):return false
    if not await capture_folio("02-forecast.png",platform_control("office-composition")):return false
    if relief:
        if not await click("office-appoint",true):return false
        for frame in 5:await process_frame
        forecast=platform_control("office-forecast") as Label
        if not check(forecast and int(forecast.get_meta("confirmed"))>14 and platform_control("office-workweek")==null,"Handover did not restore places"):return false
        if not await capture_folio("03-replacement.png",platform_control("office-composition")):return false
        if not await click("campaign-save-command",true):return false
        var reassigned:=read_slot()
        if not check(reassigned.Transactions.size()==stage.Transactions.size() and reassigned.History.back().Type=="RotaAppointed",
            "New officer changed money or failed to take office"):return false
    print("TRAVEL WEEK ",int(forecast.get_meta("confirmed"))," / 17 task ",cost," relief=",relief)
    return true
