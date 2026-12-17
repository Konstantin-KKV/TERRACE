extends "phase73_balance_route.gd"

func platform_control(key:String)->Control:
    for c in current_scene.find_children(key,"Control",true,false):
        if c.is_visible_in_tree():return c
    return null

func contribution(before:Dictionary)->bool:
    var give:=OS.get_cmdline_user_args().has("--release")
    var who:String=before.PersonalCareer.CharacterId.Value
    var trip:Dictionary=before.PersonalCareer.Trips[0]
    var fid:String=trip.FixtureId.Value
    if not check(before.FormatVersion==149 and abs(trip.Cost-9.98)<0.001 and trip.Hours==4,"Wrong derby booking"):return false
    if not await click("post-"+fid,true):return false
    var platform:=platform_control("guest-platform")
    if not check(platform!=null and int(platform.get_meta("available"))==1 and platform_control("guest-platform-exchange")!=null,
        "Missing personal platform choice"):return false
    if not await capture_folio("01-offer.png",platform):return false
    if not await click("guest-platform-exchange",true):return false
    if not check(platform_control("guest-platform-release")!=null and platform_control("guest-platform-exchange")==null and
        int(platform_control("guest-platform").get_meta("available"))==0,"Seat was not reserved"):return false
    if not await capture_folio("02-held.png",platform_control("guest-platform-release")):return false
    var held:=await read_pointer_save()
    var sector:Dictionary=held.GuestSectors.filter(func(g):return g.Match.Value==fid)[0]
    var proof:Array=held.History.filter(func(h):return h.Type=="VisitorLevelAccess")
    if not check(held.FormatVersion==158 and held.Transactions==before.Transactions and held.MatchdayPlans==before.MatchdayPlans
        and sector.Capacity==6 and sector.Orders.size()==2 and sector.Orders[1].Payment==trip.TransactionId and
        sector.Orders[1].Platform.Number==1 and proof.size()==1 and proof[0].RestrictedTo.is_empty(),
        "Private exchange rewrote seats, debits or source"):return false
    if not await reload_career() or not await click("post-"+fid,true):return false
    if give:
        if not await click("guest-platform-release",true):return false
        if not check(int(platform_control("guest-platform").get_meta("available"))==1 and platform_control("guest-platform-exchange")==null and
            platform_control("guest-platform-release")==null,"Release not final or ticket lost"):return false
    if not await click("campaign-career-mode",true) or not await click("nav-matchday",true):return false
    var line:=platform_control("guest-platform") as Label
    print("PLATFORM AVAILABILITY ",line.text if line!=null else "missing"," hold=",platform_control("guest-platform-exchange")!=null," yield=",platform_control("guest-platform-release")!=null)
    if not check(line!=null and int(line.get_meta("available"))==int(give) and
        (platform_control("guest-platform-exchange")!=null)==give and platform_control("guest-platform-release")==null,
        "Organization gained someone else's seat"):return false
    if not await capture_folio("03-group.png",line):return false
    if give and not await click("guest-platform-exchange",true):return false
    var paid:=await read_pointer_save()
    var changed:Dictionary=paid.GuestSectors.filter(func(g):return g.Match.Value==fid)[0]
    if not check(paid.Transactions==before.Transactions and paid.MatchdayPlans==before.MatchdayPlans and
        paid.PersonalCareer.Trips==before.PersonalCareer.Trips and changed.Orders[0].Guaranteed==4 and
        (changed.Orders[0].get("Platform")!=null)==give and (changed.Orders[1].Platform.Released!=null)==give,
        "Changed passenger quota, price or personal order"):return false
    if not await reload_career() or not await click("nav-matchday",true):return false
    if not check(platform_control("guest-platform-exchange")==null and (platform_control("guest-platform-release")!=null)==give,
        "Wrong exchange owner after loading"):return false
    if not await capture_folio("04-reload.png",platform_control("guest-platform")):return false
    if not await click("campaign-advance-week",true):return false
    var end:=await read_pointer_save()
    var stamps:Array=end.PassportStamps.filter(func(t):return t.FixtureId==fid)
    if not check(stamps.size()==9 and stamps.filter(func(t):return t.CharacterId==who and t.PersonalTripId!=null).size()==1
        and stamps.filter(func(t):return t.OrganizationId==before.SelectedOrganizationId).size()==3 and
        end.History.filter(func(h):return h.Type=="VisitorLevelAccess").size()==1+int(give) and
        end.History.filter(func(h):return h.Type=="VisitorLevelRelease").size()==int(give),
        "Stamp, group entry or decision evidence lost"):return false
    if not await reload_career() or not await click("nav-matchday",true):return false
    var buttons:=node("fixture-binding").find_children("*","Button",true,false)
    var found:=false
    for b in buttons:
        if b.has_meta("fixture_id") and b.get_meta("fixture_id")==fid.replace("-",""):
            found=true
            if not b.button_pressed and not await click_button(b):return false
            break
    if not check(found and platform_control("guest-platform-exchange")==null and platform_control("guest-platform-release")==null,
        "Closed game still offers an exchange"):return false
    if give:
        var scan:=platform_control("guest-platform") as Label
        if not check(scan!=null and choose("used","проход подтверждён") in scan.text,"Missing scan result"):return false
        if not await capture_folio("05-scan.png",scan):return false
    else:
        if not check(platform_control("guest-platform")==null,"Group sees private seat after entry"):return false
        if not await capture_folio("05-scan.png",platform_control("guest-group-places")):return false
    var chart:=platform_control("guest-allocation-chart")
    if not check(chart!=null and int(chart.get_meta("entered"))==4 and int(chart.get_meta("issued"))==5 and
        int(chart.get_meta("step_free"))==1,"Missing or double-counted platform position in sector plan"):return false
    if not await capture_folio("06-chart.png",node("matchday-ground-survey")):return false
    print("GODOT PLATFORM PASS ",choose("EN","RU")," ",root.size," group=",int(give)," private=1 guests=4 reload=3")
    return true
