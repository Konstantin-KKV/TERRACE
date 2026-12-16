extends "phase8_phoenix_route.gd"

var change_colours:=OS.get_cmdline_user_args().has("--switch")
var memory_id:=""
var pledge_id:=""

func supporter_before(booked:Dictionary)->bool:
    if not await click(choose("Personal career","Личная карьера")):return false
    var candidates:=node("career-candidate") as OptionButton
    for i in candidates.item_count:
        if candidates.get_item_text(i).begins_with("Erik Vale"):
            candidates.select(i)
            candidates.item_selected.emit(i)
            break
    if not await click(choose("Begin as Erik Vale","Начать за: Erik Vale")):return false
    if not await capture_folio("12-field.png",node("port-life")):return false
    if not await click("port-remember",true):return false
    var memorial:=await read_pointer_save()
    var file:Dictionary=memorial.PersonalCareer.Port
    memory_id=file.Memory.Value
    if not check(file.Change==null and node("port-resign")==null and file.Ruling==booked.NorthportLease.Ruling.Id and
        memorial.History.any(func(h):return h.Id==memory_id and h.RestrictedTo==[]),"Wrong private gathering"):return false
    if not await reload_career() or not await click("campaign-advance-day",true):return false
    if not await capture_folio("13-stand.png",node("port-life")):return false
    if not check(node("port-resign")!=null and node("trip-AwayExpress")==null,"Should still support the former club"):return false
    if change_colours:
        if not await click("port-resign",true) or not await click("port-tideway",true):return false
        if not await capture_folio("14-choice.png",node("port-life")):return false
        if not await click("trip-AwayExpress",true):return false
        var signed:=await read_pointer_save()
        var decision:Dictionary=signed.PersonalCareer.Port.Change
        pledge_id=decision.Record.Value
        if not check(decision.Next==booked.PortRegistrations[0].Club and decision.Filing==booked.PortRegistrations[0].Record and
            signed.PersonalCareer.Trips.size()==1 and signed.PersonalCareer.Trips[0].FixtureId.Value==booked.InternationalPrograms[1].FixtureId and
            signed.History.any(func(h):return h.Id==pledge_id and h.RestrictedTo==[]),"Wrong loyalty or fixture"):return false
    else:
        if not await capture_folio("14-choice.png",node("port-memory")):return false
    return await click("campaign-career-mode",true)

func supporter_after(loaded:Dictionary)->bool:
    var player:Dictionary=loaded.PersonalCareer
    if not check(player.Port.Memory.Value==memory_id and player.Trips.size()==int(change_colours) and
        ((player.Port.Change!=null)==change_colours) and
        (not change_colours or player.Port.Change.Record.Value==pledge_id and loaded.PassportStamps.any(func(s):return s.get("PersonalTripId","")==player.Trips[0].Id.Value)),
        "Incorrect attendance or forgotten personal decision"):return false
    if not await click("campaign-career-mode",true):return false
    var header:=node("campaign-allegiance") as Label
    if not check(header!=null and header.text.to_lower().contains("tideway athletic" if change_colours else "northport athletic"),"Stale primary in the header"):return false
    if change_colours:
        if not await click("port-new",true):return false
        if not check(current_record()==pledge_id,"Missing primary decision in journal"):return false
        if not await capture_folio("15-journal.png",node("port-life-proof")):return false
        if not await click("port-original",true):return false
    else:
        if not await click("port-memory",true):return false
        if not await capture_folio("15-journal.png",node("port-life-proof")):return false
    if not check(current_record()==memory_id,"The earlier gathering has disappeared"):return false
    if not await capture_folio("16-origin.png",node("port-life-proof")):return false
    print("GODOT PORT LIFE PASS ",root.size," ",choose("EN","RU")," switched=",change_colours," trips=",player.Trips.size()," private=1 prior=1")
    return true
