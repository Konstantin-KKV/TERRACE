extends "phase8_platform_route.gd"

func inspect_end(fid:String, expected:int, played:bool, quota:int, tag:String)->bool:
    if not await click("nav-matchday",true):return false
    var found:=false
    for attempt in 4:
        var first:Button
        for b in node("fixture-binding").find_children("*","Button",true,false):
            if not b.has_meta("fixture_id"):continue
            if first==null:first=b
            if b.get_meta("fixture_id")!=fid.replace("-",""):continue
            found=true
            if not b.button_pressed and not await click_button(b):return false
            break
        if found or first==null or first.button_pressed or not await click_button(first):break
    if not check(found,"Cannot revisit the paid fixture"):return false
    var open:=find_button("visiting-detail-switch",true)
    if not check(open!=null,"Missing visiting detail"):return false
    if not open.button_pressed and not await click("visiting-detail-switch",true):return false
    for frame in 7:await process_frame
    var area:=platform_control("visiting-detail")
    var marks:=node("visiting-marks")
    var people:=node("visiting-people")
    if not check(area and marks and people and marks.get_meta("people",-1)==expected and
        marks.get_meta("actual",not played)==played and marks.get_meta("quota",-1)==quota and
        marks.is_visible_in_tree()==(expected>0) and
        people.find_children("*","TextureRect",true,false).size()==expected and
        platform_control("campaign-scroll").get_global_rect().encloses(area.get_global_rect()),
        "Wrong visiting end "+tag+" count="+str(marks.get_meta("people",-1) if marks else -1)+" box="+str(area.get_global_rect() if area else null)):return false
    return await capture(tag+".png")

func capacity(before:Dictionary)->bool:
    var sponsor:=OS.get_cmdline_user_args().has("--register")
    var local:=OS.get_cmdline_user_args().has("--limited")
    var who:String=before.SelectedOrganizationId
    var trip:Dictionary=before.MatchdayPlans.filter(func(p):return p.OrganizationId==who and p.get("Outcome")==null)[0]
    var fid:String=trip.FixtureId
    var quota:=2 if local else -1
    if not await inspect_end(fid,1 if local else 0,false,quota,"01-paid"):return false
    if not check(await read_pointer_save()==before,"Viewing changed the booking"):return false
    if not await click("campaign-advance-day",true):return false
    if sponsor:
        if not await click("campaign-advance-decision",true):return false
        if not await click("matchday-review-access",true) or not await click("trust-credentials",true):return false
    var n:=2 if local or sponsor else 0
    if not await inspect_end(fid,n,false,quota,"02-departure"):return false
    for day in 2:
        if not await click("campaign-advance-day",true):return false
    var played:=await read_pointer_save()
    var record:Dictionary=played.MatchdayPlans.filter(func(p):return p.Id==trip.Id)[0]
    if not check(record.TransactionId==trip.TransactionId and record.get("Outcome")!=null and
        record.Outcome.AttendeeIds.size()==n,"Wrong actual attendance or payment"):return false
    if not await reload_career() or not await inspect_end(fid,n,true,quota,"03-gate"):return false
    if not check(played==await read_pointer_save(),"Looking back altered history"):return false
    print("GODOT PHASE 9.1 PARTY PASS quota=",quota," admission=",sponsor," attendance=",n)
    return true
