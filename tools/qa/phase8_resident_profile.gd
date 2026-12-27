extends "phase73_balance_route.gd"

func contribution(before:Dictionary)->bool:
    var linked:=OS.get_cmdline_user_args().has("--linked")
    if not check((before.get("LinkedCircuit")!=null)==linked,"Wrong circuit fixture"):return false
    var supporter:String=before.PersonalCareer.CharacterId.Value
    if not await click("read-membership",true) or not await capture("01-membership.png"):return false
    if not await click("read-city-life",true) or not await capture("02-town.png"):return false
    if not await click("campaign-advance-week",true) or not await click("read-city-life",true):return false
    if not await click("campaign-save-command",true) or not await reload_career():return false
    if not await click("read-membership",true) or not await capture("03-reload.png"):return false
    var after:=read_slot()
    if not check(after.CurrentDate=="2027-07-08" and after.PersonalCareer.CharacterId.Value==supporter and
        after.PersonalCareer.Commitments==before.PersonalCareer.Commitments and
        after.History.slice(0,before.History.size())==before.History and after.PassportStamps.slice(0,before.PassportStamps.size())==before.PassportStamps,
        "An appointment, visit or historical record changed across circuits"):return false
    print("GODOT RESIDENT PROFILE PASS linked=",linked," residents=",after.Characters.size()," history=",after.History.size())
    return true
