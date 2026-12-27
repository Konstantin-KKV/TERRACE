extends "phase73_balance_route.gd"

func contribution(before:Dictionary)->bool:
    var tight:=OS.get_cmdline_user_args().has("--tight")
    if not await click("read-city-life",true):return false
    if not check(node("outing-topic")!=null and node("outing-shift")==null,"Work was assumed in advance"):return false
    if not await capture_folio("01-notice.png",node("outing-roll")):return false
    if not await click("campaign-advance-week",true) or not await click("read-city-life",true):return false
    if not await click("campaign-save-command",true) or not await reload_career():return false
    if not await click("read-city-life",true):return false
    var met:=read_slot()
    var shifts:Array=met.History.filter(func(r):return r.Type=="ResidentExtraShift" and r.RestrictedTo==[])
    var held:Array=met.History.filter(func(r):return r.Type=="CityOutingHeld" and r.RestrictedTo==[])
    var lapsed:Array=met.History.filter(func(r):return r.Type=="CityOutingLapsed" and r.RestrictedTo==[])
    if not check((node("outing-shift")!=null)==tight and shifts.size()==int(tight)*2 and
        held.size()==int(not tight) and lapsed.size()==int(tight) and met.PersonalCareer.Commitments==before.PersonalCareer.Commitments,
        "Shift, booking or roll changed after reload"):return false
    if not await capture_folio("02-roll.png",node("outing-roll")):return false
    if not await click("campaign-advance-day",true) or not await click("read-city-life",true):return false
    if not check((node("outing-follow")==null)==tight,"Missing or imaginary conversation"):return false
    if not await capture_folio("03-next.png",node("outing-roll")):return false
    print("GODOT RESIDENT SHIFT PASS ",met.CurrentDate," shifts=",shifts.size()," held=",held.size())
    return true
