extends "phase73_balance_route.gd"

func contribution(before:Dictionary)->bool:
    var flags:=OS.get_cmdline_user_args()
    var credit:=flags.has("--credit")
    var port:=flags.has("--port")
    var broken:=flags.has("--breach")
    if not await click("read-day",true) or not await capture_folio("01-speaker.png",node("leaving-offer")):return false
    var call:=node("leaving-call") as Button
    var shift:=node("leaving-credit") as Button
    if broken:
        if not check(not call.visible and not shift.visible,"Breach could be skipped"):return false
        if not await click("campaign-save-command",true) or not await reload_career():return false
        var waiting:=read_slot()
        if not check(not waiting.PersonalCareer.has("Farewells") and
            waiting.PersonalCareer.LettersHome==before.PersonalCareer.LettersHome,"Breach was overwritten"):return false
        print("GODOT LEAVING BREACH PASS")
        return true
    if not check(call.visible==(not credit) and shift.visible==(not port),"Wrong public or private response"):return false
    if not await click("leaving-credit" if credit else "leaving-call",true):return false
    if not await click("campaign-save-command",true) or not await reload_career():return false
    if not await click("read-day",true) or not await click("leaving-history",true):return false
    var after:=read_slot()
    var notices:Array=after.History.filter(func(r):return r.Type=="WorkshopFarewell" and r.RestrictedTo.size()==1)
    var notes:Array=after.History.filter(func(r):return r.Type=="PrivateLeavingContact" and r.RestrictedTo==[])
    if not check(after.FormatVersion==204 and notes.size()==1 and notices.size()==int(credit) and
        after.PersonalCareer.Farewells.size()==1 and after.PersonalCareer.Farewells[0].ThankGroup==credit and
        after.PersonalCareer.Commitments==before.PersonalCareer.Commitments and after.Transactions==before.Transactions,
        "Consent, work or private reply changed"):return false
    if not await capture_folio("02-response.png",node("leaving-proof")):return false
    var origin:="leaving-club" if port else ("leaving-shift" if credit else "leaving-exit")
    if not await click(origin,true) or not await capture("03-origin.png"):return false
    if not await click("campaign-advance-day",true) or not await click("read-day",true):return false
    if not check(node("leaving-offer")==null,"One exit offered more than one reply"):return false
    print("GODOT LEAVING PASS credit=",credit," port=",port)
    return true
