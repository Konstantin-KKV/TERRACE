extends "phase73_balance_route.gd"

func contribution(before:Dictionary)->bool:
    if not check(before.FormatVersion==149 and before.CircuitOrigin.Key=="terrace-varzea" and
        before.PersonalCareer.Trips.is_empty(),"Unexpected personal booking"):return false
    var seats:Array=before.MatchdayPlans.filter(func(p):return p.OrganizationId==before.SelectedOrganizationId and p.OptionId=="shared-bus" and p.Outcome==null)
    if not check(seats.size()==1 and abs(seats[0].Cost-27.92)<0.001,"Unexpected group bill"):return false
    var posts:=current_scene.find_children("post-*","Button",true,false)
    if not check(posts.size()>0,"Missing near derby") or not await click_button(posts[0]):return false
    var offer:=node("trip-AwayBus") as Button
    var routine:=node("career-away-practice") as Label
    if not check(offer!=null and not offer.disabled and node("trip-AwayRail")==null and routine!=null and
        "10" in routine.text and choose("bus","автобус") in routine.text,"Missing personal bus, cost or time feedback"):return false
    if not check("40" in node("trip-terms-AwayBus").text and "25" in node("trip-terms-AwayExpress").text,
        "Missing health distinction between two four-hour tickets"):return false
    if not await capture_folio("01-terms.png",routine) or not await click_button(offer):return false
    for frame in 6:await process_frame
    if not await click("campaign-save-command",true):return false
    var paid:=read_slot()
    var trips:Array=paid.PersonalCareer.Trips
    if not check(trips.size()==1 and trips[0].Travel==5 and abs(trips[0].Cost-9.98)<0.001 and trips[0].Hours==4 and
        trips[0].FixtureId.Value==seats[0].FixtureId and paid.MatchdayPlans==before.MatchdayPlans,
        "Group bill, trip cost or time changed"):return false
    if not await reload_career():return false
    posts=current_scene.find_children("post-*","Button",true,false)
    if not check(not posts.is_empty(),"Missing match after reload") or not await click_button(posts[0]):return false
    posts=current_scene.find_children("post-*","Button",true,false)
    if not check(not posts.is_empty() and ("\n"+choose("paid","оплачено")) in posts[0].text and choose("paid","оплачено") in posts[0].accessibility_name,
        "Missing second line or accessible payment status"):return false
    if not check(node("trip-AwayBus")==null and node("trip-AwayRail")==null,"Duplicate sale after load"):return false
    if not await capture_folio("02-reload.png",node("career-fixture-page")):return false
    if not await click("campaign-advance-week",true):return false
    if not await click("campaign-save-command",true):return false
    var resolved:=read_slot()
    var plan:Dictionary=resolved.MatchdayPlans.filter(func(p):return p.Id==seats[0].Id)[0]
    if not check(plan.Outcome!=null and resolved.PersonalCareer.Trips[0].Result!=null and
        resolved.PersonalCareer.Trips.size()==1,"No outcome at the derby"):return false
    if not await capture("03-after.png"):return false
    print("GODOT VARZEA TRIP PASS ",choose("EN","RU")," ",root.size," group=27.92 ticket=9.98 hours=4 reload=1")
    return true
