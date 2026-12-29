extends "phase8_platform_route.gd"

func contribution(before:Dictionary)->bool:
    if not check(before.CurrentDate=="2026-07-13" and before.PersonalCareer.Trips.is_empty(),"Initial journey expected"):return false
    if not await click("campaign-advance-decision",true):return false
    var line:=(node("campaign-status") as Label).text
    print("LINKED STOP ",line)
    var terms:=current_scene.find_child("itinerary-terms-*",true,false) as Label
    var order:=find_button("itinerary-",true,true)
    if not check(terms!=null and terms.is_visible_in_tree() and order and not order.disabled and
        not order.has_focus() and choose("Two matches by rail","Два матча на поезде") in line and "15" in line,
        "Expected an actionable connection without focusing a payment"):return false
    if not await capture_folio("01-route.png",terms):return false
    var due:=await read_pointer_save()
    if not check(due.CurrentDate=="2026-07-15" and due.PersonalCareer.Trips.is_empty(),"Lost transfer or charged on preview"):return false
    if not await reload_career() or not await click("campaign-advance-decision",true):return false
    if not check(due==await read_pointer_save(),"Review advanced or charged on second visit"):return false
    if OS.get_cmdline_user_args().has("--decline"):
        if not await click("campaign-advance-day",true) or not await click("read-day",true):return false
        var expired:=find_button("itinerary-",true,true)
        var after:=await read_pointer_save()
        if not check(after.CurrentDate=="2026-07-16" and after.PersonalCareer.Trips.is_empty() and expired
            and expired.disabled and not (find_button("trip-AwayExpress",true) as Button).disabled,
            "An expired transfer displaced separate fares"):return false
        return await capture_folio("02-late.png",expired)
    if not await click("itinerary-",true,true):return false
    var paid:=await read_pointer_save()
    var trips:Array=paid.PersonalCareer.Trips
    if not check(trips.size()==2 and paid.Organizations==due.Organizations and
        paid.Transactions.size()==due.Transactions.size()+2,"Expected a pair of private tickets"):return false
    for trip in trips:
        var fees:Array=paid.Transactions.filter(func(t):return t.Id==trip.TransactionId)
        if not check(fees.size()==1 and fees[0].Amount==-trip.Cost,"Receipt did not match the fare"):return false
    if not await reload_career() or not await click("post-"+trips[0].FixtureId.Value,true):return false
    if not check(platform_control("itinerary-receipt")!=null and find_button("trip-",true,true)==null,"Pair lost"):return false
    if not await capture_folio("02-paid.png",platform_control("career-fixture-page")):return false
    if not await click("campaign-advance-week",true):return false
    var half:=await read_pointer_save()
    if not check(half.CurrentDate=="2026-07-22" and half.PersonalCareer.Trips[0].Result==0
        and half.PersonalCareer.Trips[1].get("Result")==null,"Wrong stopover"):return false
    if not await reload_career() or not await click("campaign-advance-week",true):return false
    var end:=await read_pointer_save()
    var who:=str(end.PersonalCareer.CharacterId.Value)
    var marks:Array=end.PassportStamps.filter(func(t):return t.CharacterId==who)
    if not check(end.PersonalCareer.Trips.size()==2 and end.PersonalCareer.Trips[1].Result==0 and
        marks.size()==2 and marks[0].FixtureId!=marks[1].FixtureId,"Each match must stamp once"):return false
    print("LINKED SETTLED ",end.CurrentDate," debits ",trips[0].Cost," ",trips[1].Cost," marks ",marks.size())
    if not await reload_career() or not await click("read-career-path",true) or not await click("career-path-Matches",true):return false
    if not await capture_folio("03-history.png",node("career-path-detail")):return false
    return check(end==await read_pointer_save(),"History changed the trip")
