extends "phase73_balance_route.gd"

func contribution(before:Dictionary)->bool:
    if not await click("read-city-life",true):return false
    if not check(node("outing-topic")!=null and node("outing-follow")==null,"No independent notice"):return false
    if not await capture_folio("01-notice.png",node("outing-topic")):return false
    if not await click("campaign-advance-week",true) or not await click("read-city-life",true):return false
    if not await capture_folio("02-result.png",node("outing-roll")):return false
    if not await click("campaign-save-command",true) or not await reload_career():return false
    var met:=read_slot()
    var held:Array=met.History.filter(func(r):return r.Type=="CityOutingHeld" and r.RestrictedTo==[])
    var failed:Array=met.History.filter(func(r):return r.Type=="CityOutingLapsed" and r.RestrictedTo==[])
    if not check(met.PersonalCareer.Commitments==before.PersonalCareer.Commitments,"A bystander was booked"):return false
    if not await click("campaign-advance-day",true) or not await click("read-city-life",true):return false
    if OS.get_cmdline_user_args().has("--cancelled"):
        if not check(held.is_empty() and failed.size()==1 and node("outing-follow")==null,"Cancelled outing earned a meeting"):return false
        print("GODOT OUTING LAPSED PASS")
        return true
    if not check(held.size()==1 and failed.is_empty(),"Missing independent roll call"):return false
    if not await capture_folio("03-contact.png",node("outing-follow")):return false
    if not await click("outing-follow",true) or not await click("campaign-save-command",true):return false
    if not await reload_career() or not await click("read-city-life",true):return false
    var after:=read_slot()
    if not check(node("outing-follow")==null and after.PersonalCareer.Commitments.size()==1 and
        after.PersonalCareer.Commitments[0].Hours==2 and after.PersonalCareer.Commitments[0].On==after.CurrentDate and
        after.History.filter(func(r):return r.Type=="CityOutingHeld")==held,"Contact wasted or duplicated"):return false
    print("GODOT OUTING PASS ",after.CurrentDate," hours=",after.PersonalCareer.Commitments[0].Hours)
    return true
